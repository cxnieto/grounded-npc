using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GroundedNpc
{
    /// Stands in when there is no model: it looks for a verb and the names of things. Good enough to finish the demo and to test without a server.
    public sealed class KeywordModel : ILanguageModel
    {
        static readonly (string words, string action)[] verbs =
        {
            ("turn off,switch off,shut off,stop the", "turn_off"), ("turn on,switch on,start the,play", "turn_on"), ("follow,come with", "follow"),
            ("open", "open"), ("close,shut", "close"), ("give,bring,serve,take,hand", "give"), ("put,leave,set", "put"), ("grab,get,pick up,fetch", "take"), ("go to,walk to,go", "go")
        };

        public string Name => "keywords";

        public Task<Reply> Ask(Prompt prompt, CancellationToken cancel)
        {
            var parts = prompt.Lines[prompt.Lines.Count - 1].Text.Split('\n');
            var said = parts.Last(l => l.Contains(": ") && !l.StartsWith("Your last answer")).Split(new[] { ": " }, 2, StringSplitOptions.None);
            string heard = " " + string.Join(" ", Words.Split(said[1])) + " ";
            var all = parts.Skip(1).TakeWhile(l => l != "TRUE").Select(l => l.Split(new[] { ": " }, 2, StringSplitOptions.None)).Where(l => l.Length == 2)
                .Select(l => (id: l[0], name: string.Join(" ", Words.Split(l[1].Split(',')[0])), person: l[1].Contains(", a person"), item: l[1].Contains(", with ") || l[1].EndsWith("floor") || l[1].EndsWith("hand"))).ToList();
            // Longest names first, and each one uses up its words: "fridge key" isn't also the fridge.
            string left = heard;
            var things = all.Where(t => t.person && t.name == said[0].ToLowerInvariant() && heard.Contains(" me ")).ToList();
            foreach (var t in all.OrderByDescending(t => t.name.Length))
                foreach (var name in new[] { t.name, t.name.Split(' ').Last() })
                {
                    if (!left.Contains(" " + name + " ")) continue;
                    left = left.Replace(" " + name + " ", " | ");
                    things.Add(t);
                    break;
                }
            string action = things.Count == 0 ? "none" : verbs.FirstOrDefault(v => v.words.Split(',').Any(w => heard.Contains(" " + w + " "))).action ?? "none";
            string item = things.FirstOrDefault(t => t.item).id ?? "none", target = things.FirstOrDefault(t => !t.item).id ?? "none";
            if (action == "take" && things.Any(t => t.person)) action = "give";
            if (action == "give" && things.All(t => !t.person)) action = target == "none" ? "take" : "put";
            if (action == "go" && target == "none" || (action == "give" || action == "put" || action == "take") && item == "none") action = "none";
            var asked = new HashSet<string>(Words.Keys(heard));
            string fact = parts.SkipWhile(l => l != "TRUE").TakeWhile(l => l != "YOU WON'T").Where(l => l.StartsWith("- ")).Select(l => l.Substring(2)).OrderBy(l => Words.Keys(l).Count(asked.Contains)).LastOrDefault();
            // Facts are written to the character, so they have to be turned around to be said.
            string say = action != "none" ? "On it." : fact != null && Words.Keys(fact).Any(asked.Contains) ? fact.Replace("You ", "I ").Replace(" you ", " I ") : "I'm listening.";
            var text = Json.Write(new Dictionary<string, object> { ["say"] = say, ["action"] = action, ["object"] = item, ["target"] = target });
            return Task.FromResult(new Reply { Text = text });
        }
    }
}
