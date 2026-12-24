using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GroundedNpc
{
    /// How much the model is held by the server while it writes. The judge checks everything in the three of them.
    public enum Grip
    {
        /// Any JSON.
        Loose,
        /// The right fields and a real action, with any object.
        Shape,
        /// Also, only things this character knows about and that go with the action.
        Ids
    }

    public sealed class Exchange
    {
        public string Speaker, Heard, Reply;
    }

    /// The fixed part goes first and history only grows, so the server can reuse what it already read. What changes every turn goes last.
    public static class Prompter
    {
        public static Prompt Build(Persona me, Canon canon, World scene, World known, IReadOnlyList<Exchange> history, IEnumerable<Moment> recalled, string speaker, string heard, Grip grip, string correction = null)
        {
            var p = new Prompt();
            p.Lines.Add(new Line("system", System(me)));
            foreach (var e in history)
            {
                p.Lines.Add(new Line("user", $"{e.Speaker}: {e.Heard}"));
                p.Lines.Add(new Line("assistant", e.Reply));
            }
            p.Lines.Add(new Line("user", Now(me, canon, scene, known, recalled) + $"\n{speaker}: {heard}" + (correction == null ? "" : $"\n\nYour last answer was rejected: {correction}. Answer again.")));
            if (grip != Grip.Loose) p.Schema = Schema(known, me.id, grip);
            return p;
        }

        static string System(Persona me)
        {
            var sb = new StringBuilder();
            sb.Append($"You are {me.name}, {me.role}. {me.voice}\n");
            foreach (var g in me.goals) sb.Append($"You want to {g}.\n");
            sb.Append("Stay in character. Say one or two short sentences.\n" +
                "Only the people and things in THINGS exist. If somebody asks for anything else, say you don't have it or haven't seen it.\n" +
                "Only what is in TRUE and REMEMBER has happened. If you don't know something, say so.\n" +
                "Answer with JSON: action, then object and target if the action uses them, then say, which is what you say out loud.\nActions:\n");
            foreach (var (name, _, item, target, help) in Verbs.Offered) sb.Append($"- {name}{(item ? " object" : "")}{(target ? " target" : "")}: {help}\n");
            sb.Append("When you are asked for something that an action can do with THINGS, do it now with that action. You can grumble, but you do it.\n" +
                "The action is the final result, never a step on the way: walking, keys and doors are done for you. Something far, closed or locked is not a reason to refuse.\n" +
                "Never say you will do something, or that it is done, with action none.\n" +
                "Use none for small talk, for questions, for what isn't in THINGS and for what is in YOU WON'T.\n" +
                "Examples, from another place:\n" +
                "Rosa: Could you shut the curtain?\n{\"action\":\"close\",\"target\":\"curtain\",\"say\":\"All right, all right.\"}\n" +
                "Rosa: The doctor needs the lamp, and it's in the locked chest.\n{\"action\":\"give\",\"object\":\"lamp\",\"target\":\"doctor\",\"say\":\"I'll take it to him.\"}\n" +
                "Rosa: Come here a second.\n{\"action\":\"follow\",\"target\":\"rosa\",\"say\":\"What now?\"}\n" +
                "Rosa: Lend me your boat.\n{\"action\":\"none\",\"say\":\"What boat?\"}");
            return sb.ToString();
        }

        static string Now(Persona me, Canon canon, World scene, World known, IEnumerable<Moment> recalled)
        {
            var sb = new StringBuilder("THINGS (id: what you know)\n");
            foreach (var t in known.Things.OrderBy(t => t.kind).ThenBy(t => t.id, StringComparer.Ordinal))
                if (t.id != me.id) sb.Append($"{t.id}: {Describe(t, known, me.id)}\n");
            sb.Append("TRUE\n");
            foreach (var f in canon.Open(scene, me.id)) sb.Append($"- {f.text}\n");
            var refused = canon.Bans.Where(b => (b.who.Length == 0 || b.who == me.id) && (b.item.Length == 0 || known[b.item] != null) && (b.target.Length == 0 || known[b.target] != null)
                && !(b.until.Length > 0 && scene.Flags.Contains(b.until))).GroupBy(b => (b.item, b.target, b.reason)).ToList();
            if (refused.Count > 0) sb.Append("YOU WON'T\n");
            foreach (var r in refused) sb.Append($"- {string.Join(", ", r.Select(b => Verbs.Name(b.verb)))} {r.Key.item} {r.Key.target}".TrimEnd().Replace("  ", " ") + $": {r.Key.reason}\n");
            var past = recalled.ToList();
            if (past.Count > 0) sb.Append("REMEMBER\n");
            foreach (var m in past) sb.Append(m.who.Length == 0 ? $"- {m.text}\n" : $"- {(m.who == me.name ? "You" : m.who)} said: {m.text}\n");
            return sb.ToString();
        }

        static string Describe(Thing t, World w, string who)
        {
            if (t.kind == Kind.Character) return t.name + ", a person" + (w.HeldBy(t.id) is { } h ? $" holding {h.id}" : "");
            if (t.kind == Kind.Item) return t.name + (t.holder == who ? ", in your hand" : t.holder.Length > 0 ? $", with {t.holder}" : ", on the floor");
            var state = new List<string>();
            if (t.canOpen) state.Add(t.locked ? "locked" : t.open ? "open" : "closed");
            if (t.canSwitch) state.Add(t.on ? "on" : "off");
            return state.Count == 0 ? t.name : $"{t.name}, {string.Join(", ", state)}";
        }

        static Dictionary<string, object> Schema(World known, string who, Grip grip)
        {
            if (grip == Grip.Shape)
                return Shape(Verbs.Offered.Select(o => o.name), Text(32), Text(32));
            // One shape per action, with only the things it works on. An action with nothing to work on isn't offered.
            var all = new List<object>();
            foreach (var (name, verb, item, target, _) in Verbs.Offered)
            {
                var items = known.Things.Where(t => t.kind == Kind.Item).Select(t => t.id).ToList();
                var targets = known.Things.Where(t => t.id != who && Fits(verb, t)).Select(t => t.id).ToList();
                if (item && items.Count == 0 || target && targets.Count == 0) continue;
                all.Add(Shape(new[] { name }, item ? Enum(items) : null, target ? Enum(targets) : null));
            }
            return new Dictionary<string, object> { ["anyOf"] = all };
        }

        static bool Fits(Verb v, Thing t) => v switch
        {
            Verb.Follow or Verb.Give => t.kind == Kind.Character,
            Verb.Put => t.surface,
            Verb.Open or Verb.Close => t.canOpen,
            Verb.TurnOn or Verb.TurnOff => t.canSwitch,
            _ => true
        };

        static Dictionary<string, object> Enum(IEnumerable<string> of) => new Dictionary<string, object> { ["type"] = "string", ["enum"] = of.ToList() };
        // Without a limit a small model keeps talking until the tokens run out, and the JSON never closes.
        static Dictionary<string, object> Text(int most) => new Dictionary<string, object> { ["type"] = "string", ["maxLength"] = most };

        /// The words go last, so they are about an action that is already chosen.
        static Dictionary<string, object> Shape(IEnumerable<string> actions, Dictionary<string, object> item, Dictionary<string, object> target)
        {
            var fields = new Dictionary<string, object> { ["action"] = Enum(actions) };
            if (item != null) fields["object"] = item;
            if (target != null) fields["target"] = target;
            fields["say"] = Text(200);
            return new Dictionary<string, object>
            {
                ["type"] = "object", ["properties"] = fields, ["additionalProperties"] = false,
                // A field that can be left out is left out, even when the action needs it.
                ["required"] = fields.Keys.ToArray()
            };
        }
    }
}
