using System;
using System.Collections.Generic;
using System.Linq;

namespace GroundedNpc
{
    /// GOAP: the model says what it wants done, and this finds the cheapest steps that get there from what the NPC knows.
    public static class Planner
    {
        const int MaxNodes = 20000;

        sealed class Op
        {
            public Step Step;
            public int[] Needs, Adds, Drops;
            public float Cost;
        }

        /// Null when there is no way to do it. Empty when it is already done. Steps that aren't allowed can't be part of any plan.
        public static List<Step> Plan(World known, string who, Step want, Func<Step, bool> allowed = null)
        {
            var me = known[who];
            if (me == null) return null;
            if (want.Verb == Verb.Wait) return new List<Step>();
            if (want.Verb == Verb.Go || want.Verb == Verb.Follow)
                return known[want.Target] == null || want.Target == who || allowed?.Invoke(want) == false ? null : new List<Step> { want };

            var ids = new Dictionary<string, int>();
            int Id(string fact) => ids.TryGetValue(fact, out int i) ? i : ids[fact] = ids.Count;

            var goal = Goal(known, who, want);
            if (goal == null) return null;
            int target = Id(goal);
            var ops = Relevant(Ground(known, who, Id).Where(o => allowed == null || allowed(o.Step)).ToList(), target);
            var start = new Bits(ids.Count);
            foreach (var f in Facts(known, who)) if (ids.TryGetValue(f, out int i)) start = start.With(i);
            if (start.Has(target)) return new List<Step>();
            return Search(start, target, ops, ids, known, me);
        }

        static string Goal(World w, string who, Step s) => s.Verb switch
        {
            Verb.Take => w[s.Object]?.kind == Kind.Item ? In(s.Object, who) : null,
            Verb.Put => w[s.Object]?.kind == Kind.Item && w[s.Target]?.surface == true ? In(s.Object, s.Target) : null,
            Verb.Give => w[s.Object]?.kind == Kind.Item && w[s.Target]?.kind == Kind.Character && s.Target != who ? In(s.Object, s.Target) : null,
            Verb.Unlock => w[s.Target]?.canOpen == true ? "unlocked " + s.Target : null,
            Verb.Open => w[s.Target]?.canOpen == true ? "open " + s.Target : null,
            Verb.Close => w[s.Target]?.canOpen == true ? "closed " + s.Target : null,
            Verb.TurnOn => w[s.Target]?.canSwitch == true ? "on " + s.Target : null,
            Verb.TurnOff => w[s.Target]?.canSwitch == true ? "off " + s.Target : null,
            _ => null
        };

        static string In(string item, string where) => $"in {item} {where}";

        static IEnumerable<string> Facts(World w, string who)
        {
            foreach (var t in w.Things)
            {
                if (t.kind == Kind.Item) yield return In(t.id, t.holder.Length > 0 && w[t.holder] != null ? t.holder : t.id);
                if (t.kind == Kind.Character && w.HeldBy(t.id) == null) yield return "free " + t.id;
                if (t.kind != Kind.Fixture) continue;
                yield return (t.Closed ? "closed " : "open ") + t.id;
                if (!t.locked) yield return "unlocked " + t.id;
                yield return (t.on ? "on " : "off ") + t.id;
            }
        }

        static List<Op> Ground(World w, string who, Func<string, int> id)
        {
            var ops = new List<Op>();
            var items = w.Things.Where(t => t.kind == Kind.Item).ToList();
            var fixtures = w.Things.Where(t => t.kind == Kind.Fixture).ToList();
            var others = w.Things.Where(t => t.kind == Kind.Character && t.id != who).ToList();
            string free = "free " + who;

            void Add(Step s, float cost, string[] needs, string[] adds, string[] drops) =>
                ops.Add(new Op { Step = s, Cost = cost, Needs = needs.Select(id).ToArray(), Adds = adds.Select(id).ToArray(), Drops = drops.Select(id).ToArray() });

            foreach (var i in items)
            {
                string mine = In(i.id, who), loose = In(i.id, i.id);
                Add(new Step(Verb.Take, i.id, i.id), 1f, new[] { loose, free }, new[] { mine }, new[] { loose, free });
                foreach (var f in fixtures)
                {
                    string there = In(i.id, f.id), open = "open " + f.id;
                    Add(new Step(Verb.Take, f.id, i.id), 1f, new[] { there, open, free }, new[] { mine }, new[] { there, free });
                    if (f.surface) Add(new Step(Verb.Put, f.id, i.id), 1f, new[] { mine, open }, new[] { there, free }, new[] { mine });
                }
                foreach (var o in others)
                    Add(new Step(Verb.Give, o.id, i.id), 1f, new[] { mine, "free " + o.id }, new[] { In(i.id, o.id), free }, new[] { mine, "free " + o.id });
                if (w[i.opens]?.kind == Kind.Fixture)
                    Add(new Step(Verb.Unlock, i.opens), 1f, new[] { mine }, new[] { "unlocked " + i.opens }, Array.Empty<string>());
            }
            foreach (var f in fixtures)
            {
                string open = "open " + f.id, closed = "closed " + f.id, on = "on " + f.id, off = "off " + f.id;
                if (f.canOpen)
                {
                    Add(new Step(Verb.Open, f.id), 1f, new[] { closed, "unlocked " + f.id }, new[] { open }, new[] { closed });
                    Add(new Step(Verb.Close, f.id), 1f, new[] { open }, new[] { closed }, new[] { open });
                }
                if (!f.canSwitch) continue;
                Add(new Step(Verb.TurnOn, f.id), 1f, new[] { off }, new[] { on }, new[] { off });
                Add(new Step(Verb.TurnOff, f.id), 1f, new[] { on }, new[] { off }, new[] { on });
            }
            return ops;
        }

        /// Walks back from the goal and keeps only what could help, so the search doesn't try to tidy the whole room.
        static List<Op> Relevant(List<Op> ops, int target)
        {
            var wanted = new HashSet<int> { target };
            var kept = new HashSet<Op>();
            for (bool grew = true; grew;)
            {
                grew = false;
                foreach (var op in ops)
                {
                    if (kept.Contains(op) || !op.Adds.Any(wanted.Contains)) continue;
                    kept.Add(op);
                    wanted.UnionWith(op.Needs);
                    grew = true;
                }
            }
            return ops.Where(kept.Contains).ToList();
        }

        sealed class Node
        {
            public Bits Facts;
            public string At;
            public float X, Z, Cost;
            public Node From;
            public Step Step;
            public bool Walked;
        }

        static List<Step> Search(Bits start, int target, List<Op> ops, Dictionary<string, int> ids, World w, Thing me)
        {
            var open = new Heap();
            var done = new HashSet<(Bits, string)>();
            open.Push(new Node { Facts = start, At = "", X = me.x, Z = me.z });
            while (open.Count > 0 && done.Count < MaxNodes)
            {
                var n = open.Pop();
                if (n.Facts.Has(target)) return Trace(n);
                if (!done.Add((n.Facts, n.At))) continue;
                foreach (var op in ops)
                {
                    bool ok = true;
                    foreach (int need in op.Needs) if (!n.Facts.Has(need)) { ok = false; break; }
                    if (!ok) continue;
                    var place = w[op.Step.Target];
                    float dx = place.x - n.X, dz = place.z - n.Z;
                    var facts = n.Facts;
                    foreach (int d in op.Drops) facts = facts.Without(d);
                    foreach (int a in op.Adds) facts = facts.With(a);
                    if (done.Contains((facts, place.id))) continue;
                    open.Push(new Node { Facts = facts, At = place.id, X = place.x, Z = place.z, From = n, Step = op.Step, Walked = place.id != n.At, Cost = n.Cost + op.Cost + (float)Math.Sqrt(dx * dx + dz * dz) });
                }
            }
            return null;
        }

        static List<Step> Trace(Node n)
        {
            var steps = new List<Step>();
            for (; n.From != null; n = n.From)
            {
                steps.Add(n.Step);
                if (n.Walked) steps.Add(new Step(Verb.Go, n.Step.Target));
            }
            steps.Reverse();
            return steps;
        }

        readonly struct Bits : IEquatable<Bits>
        {
            readonly ulong[] words;
            public Bits(int count) => words = new ulong[(count + 63) / 64];
            Bits(ulong[] from) => words = (ulong[])from.Clone();
            public bool Has(int i) => (words[i >> 6] >> (i & 63) & 1) != 0;
            public Bits With(int i) { var b = new Bits(words); b.words[i >> 6] |= 1ul << (i & 63); return b; }
            public Bits Without(int i) { var b = new Bits(words); b.words[i >> 6] &= ~(1ul << (i & 63)); return b; }
            public bool Equals(Bits other) => words.AsSpan().SequenceEqual(other.words);
            public override bool Equals(object o) => o is Bits b && Equals(b);
            public override int GetHashCode() { ulong h = 14695981039346656037; foreach (ulong x in words) h = (h ^ x) * 1099511628211; return (int)(h ^ h >> 32); }
        }

        /// PriorityQueue doesn't exist in Unity's profile. Ties go to the one that was added first, so plans are always the same.
        sealed class Heap
        {
            readonly List<(float cost, int order, Node node)> a = new List<(float, int, Node)>();
            int pushed;
            public int Count => a.Count;
            bool Less(int i, int j) => a[i].cost != a[j].cost ? a[i].cost < a[j].cost : a[i].order < a[j].order;
            void Swap(int i, int j) => (a[i], a[j]) = (a[j], a[i]);

            public void Push(Node n)
            {
                a.Add((n.Cost, pushed++, n));
                for (int i = a.Count - 1; i > 0 && Less(i, (i - 1) / 2); i = (i - 1) / 2) Swap(i, (i - 1) / 2);
            }

            public Node Pop()
            {
                var top = a[0].node;
                a[0] = a[a.Count - 1];
                a.RemoveAt(a.Count - 1);
                for (int i = 0; ;)
                {
                    int l = 2 * i + 1, m = i;
                    if (l < a.Count && Less(l, m)) m = l;
                    if (l + 1 < a.Count && Less(l + 1, m)) m = l + 1;
                    if (m == i) return top;
                    Swap(i, m);
                    i = m;
                }
            }
        }
    }
}
