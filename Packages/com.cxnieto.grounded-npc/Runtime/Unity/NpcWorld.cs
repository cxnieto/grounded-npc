using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Profiling;
using UnityEngine;

namespace GroundedNpc
{
    /// Keeps the world in step with the scene, carries out the actions and spreads what characters see over the frames.
    [DefaultExecutionOrder(-50)]
    public class NpcWorld : MonoBehaviour
    {
        static readonly ProfilerMarker marker = new ProfilerMarker("GroundedNpc.Senses");

        [SerializeField] CanonCard canon;
        [SerializeField, Tooltip("How close somebody has to be to use something, in meters")] float reach = 1.9f;
        [SerializeField, Tooltip("Main thread time for the senses of everybody, in milliseconds per frame")] float senseBudget = 0.3f;
        [SerializeField, Tooltip("What blocks the view")] LayerMask walls = Physics.DefaultRaycastLayers;

        readonly Dictionary<string, SceneThing> scene = new Dictionary<string, SceneThing>();
        readonly List<SceneThing> order = new List<SceneThing>();
        readonly List<Npc> npcs = new List<Npc>();
        int npc, thing;

        public World World { get; private set; }
        public Canon Canon { get; private set; }
        public float Reach => reach;
        public IReadOnlyList<Npc> Npcs => npcs;
        /// Who did what, already done.
        public event Action<string, Step> Done;
        /// Main thread time the package used in the last frame: senses, bodies and copies.
        public double LastFrameMs { get; private set; }
        long spent;

        public void Set(CanonCard card, float reach) => (canon, this.reach) = (card, reach);

        void Awake()
        {
            World = new World();
            Canon = canon ? canon.Build() : new Canon();
            foreach (var t in FindObjectsByType<SceneThing>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) Add(t);
            foreach (var t in order) Place(t);
        }

        public void Add(SceneThing t)
        {
            World.Add(t.thing);
            scene.Add(t.thing.id, t);
            order.Add(t);
            t.Show();
        }

        public void Add(Npc n) => npcs.Add(n);
        public void Remove(Npc n) => npcs.Remove(n);
        public SceneThing Find(string id) => id != null && scene.TryGetValue(id, out var t) ? t : null;

        void Update()
        {
            LastFrameMs = spent * 1000.0 / Stopwatch.Frequency;
            spent = 0;
            long from = Stopwatch.GetTimestamp();
            using (marker.Auto())
            {
                foreach (var t in order)
                {
                    var p = t.transform.position;
                    (t.thing.x, t.thing.z) = (p.x, p.z);
                }
                Sense(from);
            }
            Spend(from);
        }

        internal void Spend(long from) => spent += Stopwatch.GetTimestamp() - from;

        /// One character looks at one thing at a time, and it stops when the budget is gone. With more characters each one looks less often, but the frame costs the same.
        void Sense(long from)
        {
            if (npcs.Count == 0 || order.Count == 0) return;
            long limit = from + (long)(senseBudget * Stopwatch.Frequency / 1000);
            for (int checks = npcs.Count * order.Count; checks > 0 && Stopwatch.GetTimestamp() < limit; checks--)
            {
                if (npc >= npcs.Count) { npc = 0; if (++thing >= order.Count) thing = 0; }
                var n = npcs[npc++];
                var t = order[thing % order.Count];
                if (t.gameObject == n.gameObject || !n.isActiveAndEnabled) continue;
                Look(n, t);
            }
        }

        void Look(Npc n, SceneThing t)
        {
            var eye = n.Eyes;
            var face = n.Facing;
            var to = t.Seen;
            if (!n.Persona.senses.InView(eye.x, eye.z, face.x, face.z, to.x, to.z)) return;
            // The thing itself, or the furniture it is on, stops the ray right before it gets there.
            if (Physics.Linecast(eye, to, out var hit, walls, QueryTriggerInteraction.Ignore) && (hit.point - to).sqrMagnitude > 1f && !hit.transform.IsChildOf(t.transform)) return;
            n.Mind.Knows.See(World, t.thing.id, Time.timeAsDouble);
        }

        /// The only way the world changes. Null when it was done, or the reason why it wasn't.
        public string Do(string who, Step step)
        {
            if (Canon.Stops(World, who, step) is { } ban) return ban.reason;
            if (step.Verb == Verb.Go || step.Verb == Verb.Follow) return null;
            if (Rules.Apply(World, who, step, reach) is { } why) return why;
            if (step.Object != null) Place(scene[step.Object]);
            scene[step.Target].Show();
            foreach (var n in npcs)
                if (n.Id == who || n.Persona.senses.InView(n.Eyes.x, n.Eyes.z, n.Facing.x, n.Facing.z, scene[who].thing.x, scene[who].thing.z)) n.Witness(who, step);
            Done?.Invoke(who, step);
            return null;
        }

        void Place(SceneThing t)
        {
            if (t.thing.kind != Kind.Item) return;
            var h = Find(t.thing.holder);
            t.transform.SetParent(h ? h.Slot : transform, !h);
            if (h) t.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            t.gameObject.SetActive(!(h && h.thing.Closed));
        }

        /// A line said out loud. Whoever is close enough remembers it.
        public void Say(string who, string text, Npc except = null)
        {
            var from = Find(who);
            if (!from) return;
            foreach (var n in npcs)
                if (n != except && n.Id != who && n.Persona.senses.Hears(n.Eyes.x, n.Eyes.z, from.thing.x, from.thing.z)) n.Mind.Memory.Add(Time.timeAsDouble, from.thing.name, text, 0.3f);
        }
    }
}
