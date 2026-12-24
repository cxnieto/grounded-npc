using System;
using System.Collections.Generic;
using System.Linq;

namespace GroundedNpc
{
    [Serializable]
    public sealed class Moment
    {
        public double time;
        /// Who said or did it.
        public string who, text;
        /// 0 to 1. Small talk is low, things that change the story are high.
        public float weight;
    }

    /// One character's own memory: BM25 over what it lived through, helped by how recent and how important each moment is.
    /// The game writes to it while the character is thinking on another thread, so everything goes through a lock.
    public sealed class Memory
    {
        const float K1 = 1.2f, B = 0.75f;
        readonly List<Moment> moments = new List<Moment>();
        readonly List<string[]> keys = new List<string[]>();
        readonly Dictionary<string, int> spread = new Dictionary<string, int>();
        readonly int capacity;
        int length;

        public Memory(int capacity = 400) => this.capacity = capacity;
        public List<Moment> All { get { lock (moments) return new List<Moment>(moments); } }

        public Moment Add(double time, string who, string text, float weight = 0.3f)
        {
            var m = new Moment { time = time, who = who, text = text, weight = weight };
            Add(m);
            return m;
        }

        public void Add(Moment m)
        {
            var k = Words.Keys(m.who + " " + m.text).ToArray();
            lock (moments)
            {
                moments.Add(m);
                keys.Add(k);
                length += k.Length;
                foreach (var w in k.Distinct()) spread[w] = (spread.TryGetValue(w, out int n) ? n : 0) + 1;
                if (moments.Count > capacity) Forget();
            }
        }

        /// The least important goes first, and the oldest of those.
        void Forget()
        {
            int worst = 0;
            for (int i = 1; i < moments.Count; i++) if (moments[i].weight < moments[worst].weight) worst = i;
            length -= keys[worst].Length;
            foreach (var w in keys[worst].Distinct()) if (--spread[w] == 0) spread.Remove(w);
            moments.RemoveAt(worst);
            keys.RemoveAt(worst);
        }

        /// The moments that have to do with the text, oldest first. Some can be skipped because the prompt already has them.
        public List<Moment> Recall(string text, double now, int count, ICollection<Moment> skip = null)
        {
            var query = Words.Keys(text).Distinct().ToArray();
            lock (moments) return Search(query, now, count, skip);
        }

        List<Moment> Search(string[] query, double now, int count, ICollection<Moment> skip)
        {
            float mean = moments.Count == 0 ? 1f : Math.Max(1f, length / (float)moments.Count);
            var best = new List<(double score, int i)>();
            for (int i = 0; i < moments.Count; i++)
            {
                if (skip?.Contains(moments[i]) == true) continue;
                double match = 0;
                foreach (var q in query)
                {
                    int tf = keys[i].Count(k => k == q);
                    if (tf == 0) continue;
                    double idf = Math.Log(1 + (moments.Count - spread[q] + 0.5) / (spread[q] + 0.5));
                    match += idf * tf * (K1 + 1) / (tf + K1 * (1 - B + B * keys[i].Length / mean));
                }
                if (match <= 0) continue;
                double age = Math.Max(0, now - moments[i].time);
                best.Add((match * (1 + moments[i].weight) * (0.7 + 0.3 * Math.Exp(-age / 1800)), i));
            }
            return best.OrderByDescending(b => b.score).ThenByDescending(b => b.i).Take(count).OrderBy(b => b.i).Select(b => moments[b.i]).ToList();
        }

        public string Save() => Json.Write(All.Select(m => new Dictionary<string, object> { ["time"] = m.time, ["who"] = m.who, ["text"] = m.text, ["weight"] = m.weight }));

        public static Memory Load(string json, int capacity = 400)
        {
            var memory = new Memory(capacity);
            if (Json.Object("{\"all\":" + json + "}")?["all"] is List<object> all)
                foreach (var o in all.OfType<Dictionary<string, object>>())
                    if (o.TryGetValue("text", out var text) && text is string s)
                        memory.Add(o.TryGetValue("time", out var t) && t is double time ? time : 0, o.TryGetValue("who", out var w) ? w as string ?? "" : "", s, o.TryGetValue("weight", out var v) && v is double weight ? (float)weight : 0.3f);
            return memory;
        }
    }
}
