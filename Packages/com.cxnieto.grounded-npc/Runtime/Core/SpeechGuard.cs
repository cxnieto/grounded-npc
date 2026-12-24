using System;
using System.Collections.Generic;
using System.Linq;

namespace GroundedNpc
{
    public enum Fault { Secret, Invented, OutOfCharacter, Rambling, Empty }

    public readonly struct Complaint
    {
        public readonly Fault Fault;
        public readonly string Word;
        public Complaint(Fault fault, string word) { Fault = fault; Word = word; }
        public override string ToString() => $"{Fault}: {Word}";
    }

    /// Reads a line before anybody hears it. It looks for secrets told early, objects that don't exist and a model talking about itself.
    /// Object checks are for English. Secrets are plain words, so they work in any language.
    public static class SpeechGuard
    {
        static readonly string[] outside = { "language model", "as an ai", "an ai assistant", "i'm an ai", "i am an ai", "artificial intelligence", "chatbot", "json", "system prompt", "openai", "video game", "npc" };
        /// Always there in one way or another, so naming them is never a lie.
        static readonly HashSet<string> basics = new HashSet<string>("room door wall window floor ceiling roof street road building house stairs clothes".Split(' '));
        static readonly HashSet<string> claims = new HashSet<string>(("have has had 've got get gets getting give gives gave hand hands bring brings brought fetch grab take takes took use find found leave left put hide hid hidden keep keeps kept see saw seen " +
            "hold holding carry carrying pick there's here's that's is are was 's 'll").Split(' '));
        static readonly HashSet<string> marks = new HashSet<string>("a an the my your his her their our this that these those some another".Split(' '));
        static readonly HashSet<string> denials = new HashSet<string>("no not never nothing without none cannot nobody".Split(' '));
        static readonly HashSet<string> ends = new HashSet<string>("in on at by under behind near next from to with for and or but of off into over is are was were has had it that when where if so because then before after while open opens needs need".Split(' '));
        static readonly HashSet<string> comparing = new HashSet<string>("like as than".Split(' '));

        public static List<Complaint> Check(string line, World scene, Canon canon)
        {
            var found = new List<Complaint>();
            if (string.IsNullOrWhiteSpace(line)) { found.Add(new Complaint(Fault.Empty, "")); return found; }
            string flat = " " + string.Join(" ", Words.Split(line.Replace('\u2019', '\''))) + " ";
            foreach (var f in canon.Locked(scene))
                foreach (var g in f.giveaways)
                    if (flat.Contains(" " + string.Join(" ", Words.Split(g)) + " ")) { found.Add(new Complaint(Fault.Secret, g)); break; }
            foreach (var o in outside) if (flat.Contains(" " + o + " ")) found.Add(new Complaint(Fault.OutOfCharacter, o));
            if (Loops(flat)) found.Add(new Complaint(Fault.Rambling, "the same words again and again"));
            foreach (var w in Invented(line, Vocabulary(scene, canon))) found.Add(new Complaint(Fault.Invented, w));
            return found;
        }

        /// Four words in a row that come up three times. Small models get stuck like that.
        static bool Loops(string flat)
        {
            var words = flat.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var seen = new Dictionary<string, int>();
            for (int i = 0; i + 4 <= words.Length; i++)
            {
                string four = string.Join(" ", words, i, 4);
                seen.TryGetValue(four, out int n);
                if (n == 2) return true;
                seen[four] = n + 1;
            }
            return false;
        }

        public static HashSet<string> Vocabulary(World scene, Canon canon)
        {
            var all = new HashSet<string>(basics);
            void Learn(string s) { foreach (var w in Words.Split(s)) all.Add(Words.Root(w)); }
            foreach (var t in scene.Things) { Learn(t.name); foreach (var a in t.aliases) Learn(a); }
            foreach (var s in canon.Scenery) Learn(s);
            foreach (var f in canon.Facts) if (f.flag.Length == 0 || scene.Flags.Contains(f.flag)) Learn(f.text);
            return all;
        }

        /// A physical noun that the line says is there, in a sentence that states it. "I don't have a knife" and "do you have a knife?" are fine.
        public static IEnumerable<string> Invented(string line, HashSet<string> vocabulary)
        {
            foreach (var (text, asks) in Sentences(line.Replace('\u2019', '\'')))
            {
                if (asks) continue;
                var words = Expand(Words.Split(text));
                if (words.Any(w => denials.Contains(w) || w.EndsWith("n't"))) continue;
                bool claim = words.Any(claims.Contains);
                for (int i = 0; i < words.Count; i++)
                {
                    if (!marks.Contains(words[i]) && !(i > 0 && words[i - 1].EndsWith("'s") && words[i - 1].Length > 2)) continue;
                    if (i > 0 && comparing.Contains(words[i - 1])) continue;
                    int from = marks.Contains(words[i]) ? i + 1 : i, to = from;
                    while (to < words.Count && to - from < 4 && !ends.Contains(words[to]) && !marks.Contains(words[to])) to++;
                    if (to == from) continue;
                    // The noun closes the phrase, but a verb can come after it: take the last physical word.
                    string head = null;
                    for (int k = to - 1; k >= from && head == null; k--) if (vocabulary.Contains(Words.Root(words[k]))) break; else if (Nouns.Physical(words[k])) head = words[k];
                    if (head != null && (claim || from <= 1)) yield return head;
                }
            }
        }

        static List<string> Expand(List<string> words)
        {
            var all = new List<string>();
            foreach (var w in words)
            {
                int cut = w.IndexOf('\'');
                if (cut > 0 && (w.EndsWith("'ve") || w.EndsWith("'ll") || w == "there's" || w == "here's" || w == "that's")) { all.Add(w.Substring(0, cut)); all.Add(w.Substring(cut)); }
                else all.Add(w);
            }
            return all;
        }

        static IEnumerable<(string, bool)> Sentences(string line)
        {
            int from = 0;
            for (int i = 0; i < line.Length; i++)
            {
                if (".!?,;:\n".IndexOf(line[i]) < 0) continue;
                // A comma only splits; the question mark still belongs to all of it.
                int q = line.IndexOfAny(new[] { '.', '!', '?', '\n' }, i);
                yield return (line.Substring(from, i - from), q >= 0 && line[q] == '?');
                from = i + 1;
            }
            if (from < line.Length) yield return (line.Substring(from), false);
        }
    }
}
