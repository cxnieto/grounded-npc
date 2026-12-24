using System.Collections.Generic;

namespace GroundedNpc
{
    /// What the model asked for, still as it wrote it.
    public sealed class Proposal
    {
        public string Say = "", Action = "none", Object = "", Target = "";

        public static Proposal Parse(string reply)
        {
            var o = Json.Object(Trim(reply));
            if (o == null || !(o.TryGetValue("say", out var say) && say is string line)) return null;
            string Text(string key) => o.TryGetValue(key, out var v) && v is string s && s != "none" ? s.Trim() : "";
            string action = Text("action");
            return new Proposal { Say = line.Trim(), Action = action.Length == 0 ? "none" : action, Object = Text("object"), Target = Text("target") };
        }

        /// Without a schema, models like to wrap the JSON in a code block or say something around it.
        static string Trim(string s)
        {
            if (s == null) return null;
            int a = s.IndexOf('{'), b = s.LastIndexOf('}');
            return a >= 0 && b > a ? s.Substring(a, b - a + 1) : s;
        }

        public override string ToString() => Action == "none" ? "none" : $"{Action}({string.Join(", ", new[] { Object, Target }).Trim(' ', ',')})";
    }

    public enum Ruling { Allowed, AlreadyDone, BadFormat, UnknownAction, NotInScene, NotKnown, WrongUse, AgainstStory, Impossible }

    public readonly struct Verdict
    {
        public readonly Ruling Ruling;
        public readonly string Why;
        public readonly Step Goal;
        public readonly List<Step> Plan;
        public bool Ok => Ruling == Ruling.Allowed || Ruling == Ruling.AlreadyDone;
        public Verdict(Ruling ruling, string why, Step goal = default, List<Step> plan = null) { Ruling = ruling; Why = why; Goal = goal; Plan = plan ?? new List<Step>(); }
    }

    /// Decides if a proposal becomes a plan. The scene is only used to tell an invented object from one the NPC hasn't seen; plans use what it knows.
    public static class Judge
    {
        public static Verdict Rule(Proposal p, World scene, World known, Canon canon, string who)
        {
            if (p == null) return new Verdict(Ruling.BadFormat, "the reply wasn't valid JSON with a say field");
            if (!Verbs.Parse(p.Action, out var verb, out bool needsItem, out bool needsTarget)) return new Verdict(Ruling.UnknownAction, $"there is no action called {p.Action}");
            if (verb == Verb.Wait) return new Verdict(Ruling.Allowed, "", new Step(Verb.Wait));

            string item = p.Object, target = p.Target;
            // Models mix up the two fields when an action has only one.
            if (needsTarget && !needsItem && target.Length == 0) target = item;
            if (needsItem && !needsTarget && item.Length == 0) item = target;
            if (!needsTarget) target = known[item] is { } t ? known.Place(t).id : item;
            if (!needsItem) item = null;

            if (needsItem && Missing(item, scene, known) is { } a) return a;
            if (Missing(target, scene, known) is { } b) return b;
            var goal = new Step(verb, target, item);
            if (Misuse(known, who, goal) is { } wrong) return new Verdict(Ruling.WrongUse, wrong, goal);
            if (canon.Stops(scene, who, goal) is { } ban) return new Verdict(Ruling.AgainstStory, ban.reason, goal);

            var plan = Planner.Plan(known, who, goal, s => canon.Stops(scene, who, s) == null);
            if (plan != null) return new Verdict(plan.Count == 0 ? Ruling.AlreadyDone : Ruling.Allowed, "", goal, plan);
            foreach (var s in Planner.Plan(known, who, goal) ?? new List<Step>())
                if (canon.Stops(scene, who, s) is { } blocked) return new Verdict(Ruling.AgainstStory, blocked.reason, goal);
            return new Verdict(Ruling.Impossible, $"there is no way to {goal} right now", goal);
        }

        static Verdict? Missing(string id, World scene, World known) =>
            known[id] != null ? (Verdict?)null
            : scene[id] != null ? new Verdict(Ruling.NotKnown, $"you haven't seen {id}")
            : new Verdict(Ruling.NotInScene, id.Length == 0 ? "the action needs an object or a target" : $"{id} doesn't exist here");

        static string Misuse(World w, string who, Step s)
        {
            var t = w[s.Target];
            var item = w[s.Object];
            if (s.Object != null && item.kind != Kind.Item) return $"{item.name} can't be carried";
            switch (s.Verb)
            {
                case Verb.Go: case Verb.Follow:
                    if (t.id == who) return "that is you";
                    if (t.holder == who) return $"you have {t.name} in your hand";
                    return s.Verb == Verb.Follow && t.kind != Kind.Character ? "only people can be followed" : null;
                case Verb.Put: return t.kind == Kind.Fixture && t.surface ? null : $"nothing can be put in {t.name}";
                case Verb.Give: return t.kind == Kind.Character && t.id != who ? null : "things can only be given to somebody else";
                case Verb.Open: case Verb.Close: return t.canOpen ? null : $"{t.name} doesn't open or close";
                case Verb.TurnOn: case Verb.TurnOff: return t.canSwitch ? null : $"{t.name} doesn't turn on or off";
                default: return null;
            }
        }
    }
}
