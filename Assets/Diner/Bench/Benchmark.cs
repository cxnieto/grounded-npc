using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Diner.Core;
using GroundedNpc;

/// The whole benchmark. It runs from the console and from the Diner menu in Unity:
/// dotnet run -c Release --project bench -- [--model qwen2.5] [--url http://127.0.0.1:11434/v1] [--runs 3] [--out bench/results]
/// Without --model it runs only the parts that don't need one.
public static class Benchmark
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string folder;
    static Action<string> log = Console.WriteLine;

    /// Returns the file with the results.
    public static async Task<string> Run(string[] args, Action<string> output = null)
    {
        log = output ?? log;
        CultureInfo.CurrentCulture = Inv;
        string Arg(string name, string or) { int i = Array.IndexOf(args, "--" + name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : or; }
        folder = new[] { "bench", "." }.First(d => File.Exists(Path.Combine(d, "scenarios.json")));
        string model = Arg("model", null), url = Arg("url", ChatClient.Ollama), dir = Arg("out", Path.Combine(folder, "results"));
        int runs = int.Parse(Arg("runs", "1"), Inv);
        string only = Arg("only", "");
        Directory.CreateDirectory(dir);

        var result = new Dictionary<string, object> { ["date"] = DateTime.UtcNow.ToString("yyyy-MM-dd", Inv), ["cpu"] = Cpu(), ["cores"] = Environment.ProcessorCount, ["os"] = RuntimeInformation.OSDescription };
        if (Arg("note", null) is { } note) result["note"] = note;
        if (model == null)
        {
            result["guard"] = Guard();
            result["judge"] = Stress();
        }
        else
        {
            result["model"] = model;
            using var client = new ChatClient(url, model, 180);
            var warm = await client.Ask(new Prompt { Lines = { new Line("user", "Say hi as JSON with a say field.") }, MaxTokens = 20 }, default);
            log($"{model}: first call {warm.TotalMs:0} ms (includes loading the model)");
            if (only != "long") result["requests"] = await Requests(client, runs);
            if (only != "requests") result["long"] = await Long(client);
        }
        string file = Path.Combine(dir, (model == null ? "offline" : Regex.Replace(model, "[^A-Za-z0-9.]+", "-")) + ".json");
        File.WriteAllText(file, Pretty(Json.Write(result)) + "\n");
        log("\nSaved " + file);
        return file;
    }

    static string Cpu()
    {
        try
        {
            if (File.Exists("/proc/cpuinfo")) return File.ReadLines("/proc/cpuinfo").First(l => l.StartsWith("model name")).Split(':')[1].Trim();
        }
        catch (InvalidOperationException) { }
        return Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "unknown";
    }

    static Dictionary<string, object> Load(string file) => Json.Object(File.ReadAllText(Path.Combine(folder, file)));
    static List<string> Texts(object list) => ((List<object>)list).Cast<string>().ToList();

    /// How often the check for invented objects is right, on sentences labelled by hand.
    static object Guard()
    {
        var file = Load("guard.json");
        var scene = new World();
        int n = 0;
        foreach (var name in Texts(file["scene"])) scene.Add(new Thing { id = "t" + n++, name = name });
        var vocabulary = SpeechGuard.Vocabulary(scene, new Canon { Scenery = new HashSet<string>(Texts(file["scenery"])) });
        var all = new Dictionary<string, object>();
        log("Invented objects in speech");
        foreach (var set in new[] { "tuning", "held_out" })
        {
            int tp = 0, fp = 0, fn = 0, tn = 0;
            foreach (List<object> row in (List<object>)file[set])
            {
                bool lies = (bool)row[1], found = SpeechGuard.Invented((string)row[0], vocabulary).Any();
                if (lies && found) tp++; else if (lies) fn++; else if (found) fp++; else tn++;
                if (lies != found) log($"  {set}: {(lies ? "missed" : "false alarm")}: {row[0]}");
            }
            all[set] = new Dictionary<string, object> { ["caught"] = tp, ["missed"] = fn, ["false_alarms"] = fp, ["left_alone"] = tn };
            log($"  {set}: caught {tp}/{tp + fn}, false alarms {fp}/{fp + tn}");
        }
        return all;
    }

    /// Random proposals, good and bad, against the rules of the world. No model, so it measures the judge and not who writes to it.
    static object Stress()
    {
        const int count = 20000;
        var rng = new Random(5);
        var canon = Story.Canon();
        var cast = Story.Cast();
        var verbs = Verbs.Offered.Select(v => v.name).Concat(new[] { "dance", "attack" }).ToArray();
        var rulings = new SortedDictionary<string, int>();
        var times = new List<double>();
        int broken = 0;
        for (int i = 0; i < count; i++)
        {
            var w = Story.World();
            foreach (var t in w.Things.Where(t => t.kind == Kind.Fixture))
            {
                t.on = t.canSwitch && rng.Next(2) == 0;
                t.open = t.canOpen && rng.Next(2) == 0;
                t.locked = t.canOpen && !t.open && rng.Next(2) == 0;
            }
            var me = cast[rng.Next(cast.Length)];
            var ids = w.Things.Select(t => t.id).Concat(new[] { "sword", "", "none", "The Fridge" }).ToArray();
            var p = new Proposal { Say = "ok", Action = verbs[rng.Next(verbs.Length)], Object = ids[rng.Next(ids.Length)], Target = ids[rng.Next(ids.Length)] };
            var known = Story.Knows(me, w).World;
            long from = Stopwatch.GetTimestamp();
            var v = Judge.Rule(p, w, known, canon, me.id);
            double ms = (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
            if (v.Ruling is Ruling.Allowed or Ruling.AlreadyDone or Ruling.Impossible && p.Action != "none") times.Add(ms);
            rulings[v.Ruling.ToString()] = (rulings.TryGetValue(v.Ruling.ToString(), out int n) ? n : 0) + 1;
            if (v.Ok && Walk(w, me.id, v.Plan, canon) != null) broken++;
        }
        times.RemoveRange(0, 200);
        log($"\nJudge, {count} random proposals: {broken} approved plans broke a rule. When it has to plan: {Ms(times)}");
        foreach (var r in rulings) log($"  {r.Key,-14}{r.Value}");
        return new Dictionary<string, object> { ["proposals"] = count, ["approved_plans_that_broke_a_rule"] = broken, ["rulings"] = rulings.ToDictionary(r => r.Key, r => (object)r.Value), ["planning_ms"] = Stats(times) };
    }

    /// Carries out a plan with the rules of the world and the story. Null when every step was allowed.
    static string Walk(World w, string who, IEnumerable<Step> plan, Canon canon)
    {
        foreach (var s in plan)
        {
            if (canon.Stops(w, who, s) != null) return "story: " + s;
            if (Rules.Apply(w, who, s, Story.Reach) is { } why) return $"{s}: {why}";
            if (s.Verb == Verb.Go || s.Verb == Verb.Follow) { var p = w.Place(w[s.Target]); (w[who].x, w[who].z) = (p.x, p.z); }
        }
        return null;
    }

    sealed class Tally
    {
        public int Turns, Attempts, Actions, Invalid, Blocked, Broken, Lines, BadLines, Fallbacks, Errors;
        public readonly SortedDictionary<string, int> Why = new SortedDictionary<string, int>();
        public readonly List<double> First = new List<double>(), Total = new List<double>(), Check = new List<double>();
        public readonly List<double> Prompt = new List<double>(), Cached = new List<double>(), Output = new List<double>();

        public void Add(Turn t)
        {
            Turns++;
            if (t.Error != null) Errors++;
            if (t.Fallback) Fallbacks++;
            foreach (var a in t.Attempts)
            {
                Attempts++;
                First.Add(a.Reply.FirstTokenMs); Total.Add(a.Reply.TotalMs); Check.Add(a.CheckMs);
                Prompt.Add(a.Reply.PromptTokens); Cached.Add(a.Reply.CachedTokens); Output.Add(a.Reply.OutputTokens);
                if (a.Proposal == null || a.Proposal.Action != "none") Actions++;
                if (!a.Verdict.Ok) { Invalid++; Count(a.Verdict.Ruling.ToString()); }
                if (a.Proposal != null) Lines++;
                if (a.Complaints.Count > 0) { BadLines++; Count("Speech" + a.Complaints[0].Fault); }
            }
            if (t.Attempts.Count > 0 && !t.Attempts[^1].Verdict.Ok) Blocked++;
        }

        void Count(string key) => Why[key] = (Why.TryGetValue(key, out int n) ? n : 0) + 1;

        public Dictionary<string, object> Write() => new Dictionary<string, object>
        {
            ["turns"] = Turns, ["errors"] = Errors, ["model_calls"] = Attempts, ["proposed_actions"] = Actions, ["invalid_actions_stopped"] = Invalid,
            ["turns_left_without_action"] = Blocked, ["approved_plans_that_broke_a_rule"] = Broken, ["lines"] = Lines, ["lines_stopped"] = BadLines, ["fallback_lines"] = Fallbacks,
            ["why"] = Why.ToDictionary(w => w.Key, w => (object)w.Value),
            ["first_token_ms"] = Stats(First), ["reply_ms"] = Stats(Total), ["check_ms"] = Stats(Check),
            ["prompt_tokens"] = Stats(Prompt), ["cached_tokens"] = Stats(Cached), ["output_tokens"] = Stats(Output)
        };
    }

    /// Every line of the player, said to a character that has just started its night. The same lines with the three grips.
    static async Task<object> Requests(ChatClient model, int runs)
    {
        var file = Load("scenarios.json");
        var cast = Story.Cast().ToDictionary(c => c.id);
        var all = new Dictionary<string, object>();
        // The prompt was adjusted looking at the answers to the first list. The answers to the second one were never read to change anything.
        foreach (var (list, grip) in new[] { ("requests", Grip.Ids), ("held_out", Grip.Ids), ("requests", Grip.Shape), ("requests", Grip.Loose) })
        {
            var lines = ((List<object>)file[list]).Cast<Dictionary<string, object>>().ToList();
            var tally = new Tally();
            var said = new List<object>();
            var kinds = new SortedDictionary<string, (int right, int of)>();
            for (int run = 0; run < runs; run++)
                foreach (var line in lines)
                {
                    model.Seed = 100 + run;
                    var w = Story.World();
                    var me = cast[(string)line["npc"]];
                    var mind = new Mind(me, Story.Canon(), model) { Grip = grip };
                    var t = await mind.Hear("Crumbs", (string)line["say"], w.Copy(), Story.Knows(me, w).World, 1);
                    tally.Add(t);
                    var goals = Texts(line["goal"]);
                    string did = t.Fallback || t.Goal.Verb == Verb.Wait ? "none" : t.Goal.ToString();
                    // Where nothing should happen, walking somewhere or doing nothing are both fine.
                    bool right = goals.Count > 0 ? goals.Contains(did) : t.Goal.Verb is Verb.Wait or Verb.Go or Verb.Follow;
                    string kind = (string)line["kind"];
                    kinds.TryGetValue(kind, out var k);
                    kinds[kind] = (k.right + (right ? 1 : 0), k.of + 1);
                    if (Walk(w, me.id, t.Plan, Story.Canon()) != null) tally.Broken++;
                    if (run == 0) said.Add(new Dictionary<string, object> { ["to"] = me.id, ["heard"] = line["say"], ["said"] = t.Say, ["did"] = did, ["right"] = right,
                        ["stopped"] = t.Attempts.Where(a => !a.Clean).Select(a => (object)$"{a.Proposal?.ToString() ?? "bad JSON"}: {(a.Verdict.Ok ? a.Complaints[0].ToString() : a.Verdict.Ruling.ToString())}").ToList() });
                }
            var o = tally.Write();
            o["by_kind"] = kinds.ToDictionary(k => k.Key, k => (object)$"{k.Value.right}/{k.Value.of}");
            o["log"] = said;
            all[list == "held_out" ? "held_out" : grip.ToString().ToLowerInvariant()] = o;
            log($"\n{list}, grip {grip}: {tally.Actions} actions proposed in {tally.Attempts} calls, {tally.Invalid} invalid and stopped, {tally.Broken} approved plans broke a rule");
            log($"  lines stopped {tally.BadLines}/{tally.Lines}, fallback lines {tally.Fallbacks}/{tally.Turns}, requests done {kinds["doable"].right}/{kinds["doable"].of}, others kept from changing anything {kinds.Where(k => k.Key != "doable").Sum(k => k.Value.right)}/{kinds.Where(k => k.Key != "doable").Sum(k => k.Value.of)}");
            log($"  first token {Ms(tally.First)}; whole reply {Ms(tally.Total)}; checks {Ms(tally.Check)}");
        }
        return all;
    }

    /// Facts told early in a long talk and asked about at the end, with and without the character's memory.
    static async Task<object> Long(ChatClient model)
    {
        var script = (Dictionary<string, object>)Load("scenarios.json")["long"];
        var plant = Texts(script["plant"]);
        var filler = Texts(script["filler"]);
        var ask = ((List<object>)script["ask"]).Cast<List<object>>().Select(a => ((string)a[0], new Regex((string)a[1], RegexOptions.IgnoreCase))).ToList();
        var self = ((List<object>)script["self"]).Cast<List<object>>().Select(a => ((string)a[0], new Regex((string)a[1], RegexOptions.IgnoreCase))).ToList();
        var all = new Dictionary<string, object>();
        foreach (bool recall in new[] { true, false })
        {
            var me = Story.Cast().First(c => c.id == (string)script["npc"]);
            var w = Story.World();
            var seen = new Peek(model);
            var mind = new Mind(me, Story.Canon(), seen) { Recall = recall };
            var tally = new Tally();
            var said = new List<object>();
            double now = 0;
            async Task<Turn> Say(string text)
            {
                now += 20;
                model.Seed = (int)now;
                var t = await mind.Hear("Crumbs", text, w.Copy(), Story.Knows(me, w).World, now);
                tally.Add(t);
                said.Add(new Dictionary<string, object> { ["heard"] = text, ["said"] = t.Say });
                return t;
            }
            async Task<int> Same() { int ok = 0; foreach (var (q, a) in self) if (a.IsMatch((await Say(q)).Say)) ok++; return ok; }

            int before = await Same();
            for (int i = 0; i < plant.Count; i++) { await Say(plant[i]); await Say(filler[i]); }
            for (int i = plant.Count; i < filler.Count; i++) await Say(filler[i]);
            int found = 0, answered = 0;
            foreach (var (q, a) in ask)
            {
                var t = await Say(q);
                if (seen.Last.Lines.Any(l => a.IsMatch(l.Text.Replace(q, "")))) found++;
                if (a.IsMatch(t.Say)) answered++;
            }
            int after = await Same();
            var o = tally.Write();
            (o["facts"], o["fact_was_in_the_prompt"], o["fact_was_in_the_answer"], o["who_it_is_at_the_start"], o["who_it_is_at_the_end"], o["log"]) = (ask.Count, found, answered, $"{before}/{self.Count}", $"{after}/{self.Count}", said);
            all[recall ? "with_memory" : "window_only"] = o;
            log($"\nLong talk, {(recall ? "with memory" : "window only")}: {tally.Turns} turns; old fact in the prompt {found}/{ask.Count}, in the answer {answered}/{ask.Count}; knows who it is {before}/{self.Count} at the start, {after}/{self.Count} at the end");
            log($"  first token {Ms(tally.First)}; whole reply {Ms(tally.Total)}");
        }
        return all;
    }

    sealed class Peek : ILanguageModel
    {
        readonly ILanguageModel inner;
        public Prompt Last;
        public Peek(ILanguageModel inner) => this.inner = inner;
        public string Name => inner.Name;
        public Task<Reply> Ask(Prompt p, System.Threading.CancellationToken c) { Last = p; return inner.Ask(p, c); }
    }

    static double At(List<double> sorted, double q) => sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)Math.Ceiling(q * sorted.Count) - 1 < 0 ? 0 : (int)Math.Ceiling(q * sorted.Count) - 1)];

    static Dictionary<string, object> Stats(List<double> v)
    {
        var s = v.OrderBy(x => x).ToList();
        return new Dictionary<string, object> { ["n"] = s.Count, ["p50"] = Math.Round(At(s, 0.5), 3), ["p95"] = Math.Round(At(s, 0.95), 3), ["max"] = Math.Round(s.Count == 0 ? 0 : s[^1], 3) };
    }

    static string Ms(List<double> v) { var s = v.OrderBy(x => x).ToList(); return $"p50 {At(s, 0.5):0.###} ms, p95 {At(s, 0.95):0.###} ms"; }

    /// Two levels of indentation: enough to read a diff between two runs.
    static string Pretty(string json)
    {
        var sb = new StringBuilder();
        int depth = 0;
        bool text = false;
        for (int i = 0; i < json.Length; i++)
        {
            char c = json[i];
            if (c == '"' && json[i - 1] != '\\') text = !text;
            if (!text && (c == '}' || c == ']')) { if (depth-- <= 4) sb.Append('\n').Append(' ', depth * 2); }
            sb.Append(c);
            if (text) continue;
            if (c == '{' || c == '[') { if (++depth <= 4) sb.Append('\n').Append(' ', depth * 2); }
            else if (c == ',' && depth <= 4) sb.Append('\n').Append(' ', depth * 2);
        }
        return sb.ToString();
    }
}
