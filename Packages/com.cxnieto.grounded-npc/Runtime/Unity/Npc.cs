using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AI;

namespace GroundedNpc
{
    /// A character: it hears, thinks away from the main thread and carries out what was approved, one step at a time.
    [RequireComponent(typeof(SceneThing), typeof(NavMeshAgent))]
    public class Npc : MonoBehaviour
    {
        const float Close = 1.25f, StuckAfter = 12f;

        [SerializeField] PersonaCard card;
        [SerializeField] float eyeHeight = 1.4f;

        readonly Queue<Step> steps = new Queue<Step>();
        readonly CancellationTokenSource gone = new CancellationTokenSource();
        NpcWorld world;
        NavMeshAgent agent;
        Task<Turn> thinking;
        Step goal;
        float walking, pause;
        bool replanned;
        readonly Vector3[] around = new Vector3[12];
        readonly float[] far = new float[12];
        NavMeshPath path;

        public string Id => card.persona.id;
        public Persona Persona => card.persona;
        public Mind Mind { get; private set; }
        public Vector3 Eyes => transform.position + Vector3.up * eyeHeight;
        public Vector3 Facing { get; private set; } = Vector3.back;
        public Vector3 Velocity => agent.velocity;
        public bool Thinking => thinking != null;
        public Step? Doing => steps.Count > 0 ? steps.Peek() : (Step?)null;
        public Turn Last { get; private set; }

        /// The line to show. It has already been checked.
        public event Action<string> Said;
        public event Action<Turn> Answered;

        public void Set(PersonaCard card) => this.card = card;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            path = new NavMeshPath();
            agent.updateRotation = false;
        }

        void Start()
        {
            world = FindAnyObjectByType<NpcWorld>();
            // The floor is built when the scene starts, and an agent that wakes up before it never finds it.
            agent.enabled = true;
            Mind = new Mind(Persona, world.Canon, new KeywordModel());
            Mind.Knows.Told(world.World, Id, 0);
            foreach (var id in Persona.knows) Mind.Knows.Told(world.World, id, 0);
            world.Add(this);
        }

        void OnDestroy()
        {
            gone.Cancel();
            if (world) world.Remove(this);
        }

        public void Face(Vector3 at)
        {
            var to = at - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) Facing = to.normalized;
        }

        /// False when it is still thinking about the last thing.
        public bool Hear(string speaker, string text)
        {
            if (thinking != null) return false;
            long from = Stopwatch.GetTimestamp();
            Mind.Knows.Told(world.World, Id, Time.timeAsDouble);
            if (world.Find(speaker) is { } s) { Face(s.transform.position); Mind.Knows.See(world.World, speaker, Time.timeAsDouble); speaker = s.thing.name; }
            var (scene, known, now) = (world.World.Copy(), Mind.Knows.World.Copy(), Time.timeAsDouble);
            thinking = Task.Run(() => Mind.Hear(speaker, text, scene, known, now, gone.Token));
            world.Spend(from);
            return true;
        }

        void Update()
        {
            long from = Stopwatch.GetTimestamp();
            if (thinking != null && thinking.IsCompleted) Answer();
            if (steps.Count > 0) Act();
            if (agent.velocity.sqrMagnitude > 0.05f) Facing = agent.velocity.normalized;
            world.Spend(from);
        }

        void Answer()
        {
            var task = thinking;
            thinking = null;
            if (task.IsFaulted) { UnityEngine.Debug.LogException(task.Exception); Said?.Invoke(Persona.shrug); return; }
            if (task.IsCanceled) return;
            Last = task.Result;
            Said?.Invoke(Last.Say);
            world.Say(Id, Last.Say);
            if (Last.Goal.Verb != Verb.Wait) Begin(Last.Goal, Last.Plan);
            Answered?.Invoke(Last);
        }

        void Begin(Step goal, List<Step> plan)
        {
            this.goal = goal;
            replanned = false;
            Load(plan);
        }

        void Load(List<Step> plan)
        {
            steps.Clear();
            foreach (var s in plan) steps.Enqueue(s);
            walking = 0f;
            pause = 0.6f;
        }

        public void Stop()
        {
            steps.Clear();
            if (agent.isOnNavMesh) agent.ResetPath();
        }

        void Act()
        {
            if ((pause -= Time.deltaTime) > 0f) return;
            var s = steps.Peek();
            if (s.Verb == Verb.Go || s.Verb == Verb.Follow) { Walk(s); return; }
            var target = world.Find(s.Target);
            if (target) Face(target.transform.position);
            if (world.Do(Id, s) is { } why) { Trouble(why); return; }
            steps.Dequeue();
            pause = 0.45f;
            if (steps.Count == 0) Mind.Live(Time.timeAsDouble, "You finished: " + goal);
        }

        void Walk(Step s)
        {
            var place = world.World.Place(world.World[s.Target]);
            var at = world.Find(place.id).transform.position;
            float gap = Vector3.Distance(new Vector3(at.x, 0f, at.z), new Vector3(transform.position.x, 0f, transform.position.z));
            if (s.Verb == Verb.Follow)
            {
                if (gap > 1.8f) agent.SetDestination(at); else if (agent.hasPath) agent.ResetPath();
                return;
            }
            walking += Time.deltaTime;
            bool arrived = gap <= Close || gap <= world.Reach * 0.95f && !agent.pathPending && agent.velocity.sqrMagnitude < 0.01f && walking > 0.3f;
            if (arrived)
            {
                agent.ResetPath();
                Face(at);
                steps.Dequeue();
                walking = 0f;
                pause = 0.1f;
                if (steps.Count == 0) Mind.Live(Time.timeAsDouble, "You went to " + place.name);
                return;
            }
            if (walking > StuckAfter) { Trouble("can't get to " + place.name); return; }
            if (agent.hasPath || agent.pathPending) return;
            if (Reaches(at)) agent.SetPath(path); else Trouble("can't get to " + place.name);
        }

        /// Looks for free floor around the thing, closest to the character first, and keeps the way to it.
        /// The nearest point of the floor isn't enough: it can be on the other side of a wall.
        bool Reaches(Vector3 at)
        {
            for (float r = 0.7f; r < world.Reach * 0.95f; r += 0.35f)
            {
                int n = 0;
                for (int i = 0; i < around.Length; i++)
                {
                    var p = at + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * r;
                    if (!NavMesh.SamplePosition(new Vector3(p.x, transform.position.y, p.z), out var hit, 0.25f, NavMesh.AllAreas)) continue;
                    around[n] = hit.position;
                    far[n++] = (hit.position - transform.position).sqrMagnitude;
                }
                Array.Sort(far, around, 0, n);
                for (int i = 0; i < n; i++) if (agent.CalculatePath(around[i], path) && path.status == NavMeshPathStatus.PathComplete) return true;
            }
            return false;
        }

        /// The world wasn't as it thought. It looks at what is in front, plans once more, and if that fails too it says so.
        void Trouble(string why)
        {
            var target = steps.Peek().Target;
            var now = Time.timeAsDouble;
            Mind.Knows.Told(world.World, Id, now);
            Mind.Knows.See(world.World, target, now);
            if (world.World.HeldBy(target) is { } held) Mind.Knows.See(world.World, held.id, now);
            var plan = replanned ? null : Planner.Plan(Mind.Knows.World, Id, goal, s => world.Canon.Stops(world.World, Id, s) == null);
            Stop();
            if (plan != null) { replanned = true; Load(plan); return; }
            Mind.Live(now, $"You tried to {goal} and couldn't: {why}");
            Said?.Invoke(Persona.cant);
        }

        internal void Witness(string who, Step s)
        {
            var now = Time.timeAsDouble;
            foreach (var id in new[] { who, s.Target, s.Object }) if (id != null) Mind.Knows.Told(world.World, id, now);
            if (who != Id) Mind.Live(now, $"{world.World[who].name} did this: {s}", 0.5f);
        }
    }
}
