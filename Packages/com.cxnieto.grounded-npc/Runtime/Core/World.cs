using System;
using System.Collections.Generic;
using System.Linq;

namespace GroundedNpc
{
    public enum Kind { Character, Item, Fixture }

    /// Anything an NPC can talk about or act on. If it isn't one of these, it doesn't exist.
    [Serializable]
    public sealed class Thing
    {
        public string id, name;
        public Kind kind;
        public string[] aliases = Array.Empty<string>();
        /// Items only: the fixture or character that has it. Empty when it is lying on its own.
        public string holder = "";
        public bool canOpen, open, locked, canSwitch, on, surface;
        /// Items only: the fixture this one unlocks.
        public string opens = "";
        public float x, z;

        public Thing Copy() => (Thing)MemberwiseClone();
        public bool Closed => canOpen && !open;

        /// The parts that change during the game.
        public void Set(Thing t) => (holder, open, locked, on, x, z) = (t.holder, t.open, t.locked, t.on, t.x, t.z);
    }

    /// The truth. The game owns it, and NPCs only get copies of the parts they have perceived.
    public sealed class World
    {
        readonly Dictionary<string, Thing> things = new Dictionary<string, Thing>();
        public readonly HashSet<string> Flags = new HashSet<string>();

        public IEnumerable<Thing> Things => things.Values;
        public int Count => things.Count;
        public Thing this[string id] => id != null && things.TryGetValue(id, out var t) ? t : null;

        public World Add(params Thing[] all)
        {
            foreach (var t in all) things.Add(t.id, t);
            return this;
        }

        public void Remove(string id) => things.Remove(id);

        public World Copy()
        {
            var w = new World();
            foreach (var t in things.Values) w.things.Add(t.id, t.Copy());
            foreach (var f in Flags) w.Flags.Add(f);
            return w;
        }

        public Thing HeldBy(string who) => things.Values.FirstOrDefault(t => t.kind == Kind.Item && t.holder == who);

        /// Where you have to stand to reach something: next to whatever holds it.
        public Thing Place(Thing t) => t.kind == Kind.Item && this[t.holder] is { } h ? h : t;
    }

    /// The rules of the world, written without looking at the planner. The game applies steps through here, so a bad plan can't break anything.
    public static class Rules
    {
        /// Null when the step is allowed, or the reason why it isn't.
        public static string Why(World w, string who, Step s, float reach)
        {
            var me = w[who];
            var target = w[s.Target];
            var item = w[s.Object];
            if (me == null || me.kind != Kind.Character) return "nobody to do it";
            if (s.Verb == Verb.Wait) return null;
            if (target == null) return "no such thing: " + s.Target;
            if (s.Verb == Verb.Go || s.Verb == Verb.Follow) return target.id == who ? "already there" : target.kind == Kind.Item && target.holder == who ? "in hand" : null;
            var place = w.Place(target);
            float dx = place.x - me.x, dz = place.z - me.z;
            if (dx * dx + dz * dz > reach * reach) return "too far from " + target.name;
            var hand = w.HeldBy(who);
            switch (s.Verb)
            {
                case Verb.Take:
                    if (item == null || item.kind != Kind.Item) return "can't be carried";
                    if (hand != null) return "hands are full";
                    if (item.holder.Length == 0) return target.id == item.id ? null : "not there";
                    if (item.holder != target.id) return "not there";
                    if (target.kind == Kind.Character) return "somebody else has it";
                    return target.Closed ? target.name + " is closed" : null;
                case Verb.Put:
                    if (item == null || hand != item) return "not in hand";
                    if (target.kind != Kind.Fixture || !target.surface) return "nothing fits there";
                    return target.Closed ? target.name + " is closed" : null;
                case Verb.Give:
                    if (item == null || hand != item) return "not in hand";
                    if (target.kind != Kind.Character || target.id == who) return "nobody to give it to";
                    return w.HeldBy(target.id) != null ? "their hands are full" : null;
                case Verb.Unlock:
                    if (!target.locked) return "not locked";
                    return hand != null && hand.opens == target.id ? null : "needs the key";
                case Verb.Open:
                    if (!target.canOpen || target.open) return "can't be opened";
                    return target.locked ? "locked" : null;
                case Verb.Close: return target.canOpen && target.open ? null : "can't be closed";
                case Verb.TurnOn: return target.canSwitch && !target.on ? null : "can't be turned on";
                case Verb.TurnOff: return target.canSwitch && target.on ? null : "can't be turned off";
                default: return "unknown action";
            }
        }

        public static string Apply(World w, string who, Step s, float reach)
        {
            string why = Why(w, who, s, reach);
            if (why != null) return why;
            var t = w[s.Target];
            var item = w[s.Object];
            switch (s.Verb)
            {
                case Verb.Take: item.holder = who; break;
                case Verb.Put: case Verb.Give: item.holder = t.id; break;
                case Verb.Unlock: t.locked = false; break;
                case Verb.Open: t.open = true; break;
                case Verb.Close: t.open = false; break;
                case Verb.TurnOn: t.on = true; break;
                case Verb.TurnOff: t.on = false; break;
            }
            return null;
        }
    }
}
