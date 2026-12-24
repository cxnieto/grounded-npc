using System;
using System.Collections.Generic;
using System.Linq;

namespace GroundedNpc
{
    public enum Verb { Wait, Go, Follow, Take, Put, Give, Unlock, Open, Close, TurnOn, TurnOff }

    public readonly struct Step
    {
        public readonly Verb Verb;
        public readonly string Object, Target;
        public Step(Verb verb, string target = null, string item = null) { Verb = verb; Target = target; Object = item; }
        public override string ToString() => Verb switch
        {
            Verb.Wait => "wait",
            Verb.Take => Object == Target ? "take " + Object : $"take {Object} from {Target}",
            Verb.Put => $"put {Object} in {Target}",
            Verb.Give => $"give {Object} to {Target}",
            _ => Verbs.Name(Verb) + " " + Target
        };
    }

    public static class Verbs
    {
        /// What the model may ask for. Unlock is left out: it is a means, and the planner adds it when a plan needs it.
        public static readonly (string name, Verb verb, bool item, bool target, string help)[] Offered =
        {
            ("none", Verb.Wait, false, false, "only talk"),
            ("go", Verb.Go, false, true, "walk to target"),
            ("follow", Verb.Follow, false, true, "walk with target"),
            ("take", Verb.Take, true, false, "pick up object and keep it"),
            ("put", Verb.Put, true, true, "leave object in target, wherever object is now"),
            ("give", Verb.Give, true, true, "bring object to the person in target, wherever object is now"),
            ("open", Verb.Open, false, true, "open target"),
            ("close", Verb.Close, false, true, "close target"),
            ("turn_on", Verb.TurnOn, false, true, "turn target on"),
            ("turn_off", Verb.TurnOff, false, true, "turn target off")
        };

        public static string Name(Verb v)
        {
            foreach (var o in Offered) if (o.verb == v) return o.name;
            return v.ToString().ToLowerInvariant();
        }

        public static bool Parse(string name, out Verb verb, out bool item, out bool target)
        {
            name = (name ?? "").Trim().ToLowerInvariant().Replace(' ', '_');
            foreach (var o in Offered)
                if (o.name == name) { (verb, item, target) = (o.verb, o.item, o.target); return true; }
            (verb, item, target) = (Verb.Wait, false, false);
            return false;
        }
    }
}
