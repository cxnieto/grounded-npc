using System;
using System.Collections.Generic;
using System.Linq;

namespace GroundedNpc
{
    /// Something true in the story. With a flag, nobody can say it before the flag is up.
    [Serializable]
    public sealed class Fact
    {
        public string text;
        /// Empty when anybody can say it from the start.
        public string flag = "";
        /// Words that give it away. If one shows up in a line before its time, the line is thrown out.
        public string[] giveaways = Array.Empty<string>();
        /// Characters who know it. Empty means everybody.
        public string[] knownBy = Array.Empty<string>();

        public bool KnownTo(string who) => knownBy.Length == 0 || Array.IndexOf(knownBy, who) >= 0;
    }

    /// An action the story doesn't allow yet. Empty fields match anything.
    [Serializable]
    public sealed class Ban
    {
        public Verb verb;
        public string who = "", item = "", target = "", until = "";
        public string reason;

        public bool Stops(World w, string npc, Step s) =>
            s.Verb == verb && (who.Length == 0 || who == npc) && (item.Length == 0 || item == s.Object) && (target.Length == 0 || target == s.Target)
            && !(until.Length > 0 && w.Flags.Contains(until));
    }

    public sealed class Canon
    {
        public List<Fact> Facts = new List<Fact>();
        public List<Ban> Bans = new List<Ban>();
        /// Things that are part of the scenery and can be named, although nobody can use them.
        public HashSet<string> Scenery = new HashSet<string>();

        public IEnumerable<Fact> Open(World w, string who) => Facts.Where(f => (f.flag.Length == 0 || w.Flags.Contains(f.flag)) && f.KnownTo(who));
        public IEnumerable<Fact> Locked(World w) => Facts.Where(f => f.flag.Length > 0 && !w.Flags.Contains(f.flag));
        public Ban Stops(World w, string npc, Step s) => Bans.FirstOrDefault(b => b.Stops(w, npc, s));
    }

    [Serializable]
    public sealed class Persona
    {
        public string id, name, role, voice;
        public string[] goals = Array.Empty<string>();
        /// Things it knows about from the start, even if it can't see them.
        public string[] knows = Array.Empty<string>();
        public Senses senses = Senses.Normal;
        /// Said when the model fails or its line is thrown out.
        public string shrug = "Hm. Say that again?";
        public string cant = "I can't do that.";
        public string unknown = "I don't see that around here.";
    }
}
