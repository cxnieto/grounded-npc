using System;
using System.Collections.Generic;

namespace GroundedNpc
{
    /// What a pair of eyes and ears can reach. Distances in meters, angle in degrees from the center to the edge of the view.
    [Serializable]
    public struct Senses
    {
        public float sight, angle, near, hearing;
        public static Senses Normal => new Senses { sight = 9f, angle = 70f, near = 1.5f, hearing = 7f };

        /// Walls are left to the caller: only the game knows what blocks the view.
        public bool InView(float x, float z, float faceX, float faceZ, float tx, float tz)
        {
            float dx = tx - x, dz = tz - z, d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d <= near) return true;
            if (d > sight) return false;
            float f = (float)Math.Sqrt(faceX * faceX + faceZ * faceZ);
            return f > 1e-5f && (dx * faceX + dz * faceZ) / (d * f) >= Math.Cos(angle * Math.PI / 180.0);
        }

        public bool Hears(float x, float z, float tx, float tz) => (tx - x) * (tx - x) + (tz - z) * (tz - z) <= hearing * hearing;
    }

    /// What one NPC believes about the world. It can be out of date, and that is the point.
    public sealed class Knowledge
    {
        public readonly World World = new World();
        readonly Dictionary<string, double> seen = new Dictionary<string, double>();

        public bool Knows(string id) => World[id] != null;
        public double SeenAt(string id) => seen.TryGetValue(id, out double t) ? t : double.NegativeInfinity;

        /// Contents of something closed are not learned by looking at it.
        public void See(World truth, string id, double now)
        {
            var t = truth[id];
            if (t == null || Hidden(truth, t)) return;
            if (t.kind == Kind.Item && truth[t.holder] is { } h && !Knows(h.id)) Learn(h, now);
            Learn(t, now);
            if (t.kind != Kind.Item && !t.Closed) Missing(truth, t.id);
        }

        /// Things it knows from before the game starts, closed or not.
        public void Told(World truth, string id, double now) { if (truth[id] is { } t) Learn(t, now); }

        /// It looked where something should be, and it isn't there any more.
        public void Gone(World truth, string id)
        {
            var mine = World[id];
            if (mine == null || mine.kind != Kind.Item || truth[id] is { } t && t.holder == mine.holder && t.x == mine.x && t.z == mine.z) return;
            World.Remove(id);
            seen.Remove(id);
        }

        void Missing(World truth, string holder)
        {
            List<string> gone = null;
            foreach (var t in World.Things)
                if (t.kind == Kind.Item && t.holder == holder && truth[t.id]?.holder != holder) (gone ??= new List<string>()).Add(t.id);
            if (gone != null) foreach (var id in gone) Gone(truth, id);
        }

        void Learn(Thing t, double now)
        {
            if (World[t.id] is { } mine) mine.Set(t); else World.Add(t.Copy());
            seen[t.id] = now;
        }

        static bool Hidden(World w, Thing t) => t.kind == Kind.Item && w[t.holder]?.Closed == true;
    }
}
