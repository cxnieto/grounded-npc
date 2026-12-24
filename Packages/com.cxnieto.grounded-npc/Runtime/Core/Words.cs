using System;
using System.Collections.Generic;

namespace GroundedNpc
{
    public static class Words
    {
        static readonly HashSet<string> common = new HashSet<string>(("a an the and or but if then so of to in on at by for from with as is are was were be been am do does did have has had i you he she it we they me him her us them my your his its our their " +
            "this that these those what who when where why how not no yes can could will would should may might must just very too also there here about up down out over some any all more please tell say said know think did didn't don't").Split(' '));

        public static List<string> Split(string text)
        {
            var words = new List<string>();
            int from = -1;
            for (int i = 0; i <= text.Length; i++)
            {
                bool letter = i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '\'' && from >= 0);
                if (letter && from < 0) from = i;
                if (letter || from < 0) continue;
                words.Add(text.Substring(from, i - from).TrimEnd('\'').ToLowerInvariant());
                from = -1;
            }
            return words;
        }

        public static IEnumerable<string> Keys(string text)
        {
            foreach (var w in Split(text)) if (!common.Contains(w)) yield return Root(w);
        }

        /// Enough to match a plural or a verb form with its word. It isn't a real stemmer.
        public static string Root(string w)
        {
            if (w.EndsWith("'s")) w = w.Substring(0, w.Length - 2);
            if (w.Length > 4 && w.EndsWith("ies")) return w.Substring(0, w.Length - 3) + "y";
            if (w.Length > 4 && (w.EndsWith("ches") || w.EndsWith("shes") || w.EndsWith("sses") || w.EndsWith("xes"))) return w.Substring(0, w.Length - 2);
            if (w.Length > 3 && w.EndsWith("s") && !w.EndsWith("ss") && !w.EndsWith("us")) return w.Substring(0, w.Length - 1);
            return w;
        }
    }
}
