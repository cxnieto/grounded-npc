using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GroundedNpc;

/// A small place to test in: the cook, the waitress, and pancakes behind a locked door.
static class Kitchen
{
    public const float Reach = 1.6f;

    public static World New() => new World().Add(
        new Thing { id = "tako", name = "Tako", kind = Kind.Character, x = 0, z = 0 },
        new Thing { id = "donna", name = "Donna", kind = Kind.Character, x = 4, z = 0 },
        new Thing { id = "crumbs", name = "Crumbs", kind = Kind.Character, x = 2, z = -3 },
        new Thing { id = "fridge", name = "fridge", kind = Kind.Fixture, canOpen = true, locked = true, surface = true, x = -5, z = 3 },
        new Thing { id = "sink", name = "sink", kind = Kind.Fixture, surface = true, x = -3, z = 3 },
        new Thing { id = "griddle", name = "griddle", kind = Kind.Fixture, canSwitch = true, on = true, surface = true, x = 0, z = 3 },
        new Thing { id = "jukebox", name = "jukebox", kind = Kind.Fixture, canSwitch = true, x = 5, z = 3 },
        new Thing { id = "counter", name = "counter", kind = Kind.Fixture, surface = true, x = 0, z = 1.5f },
        new Thing { id = "pancakes", name = "pancakes", kind = Kind.Item, holder = "fridge", x = -5, z = 3 },
        new Thing { id = "fridge_key", name = "fridge key", kind = Kind.Item, holder = "sink", opens = "fridge", x = -3, z = 3 },
        new Thing { id = "spatula", name = "spatula", kind = Kind.Item, holder = "griddle", x = 0, z = 3 },
        new Thing { id = "spoon", name = "spoon", kind = Kind.Item, x = 1, z = -1 });

    /// Does a plan with the rules of the world, moving like the game does. Returns the first step that wasn't allowed.
    public static string Run(World w, string who, IEnumerable<Step> plan)
    {
        foreach (var s in plan)
        {
            string why = Rules.Apply(w, who, s, Reach);
            if (why != null) return s + ": " + why;
            if (s.Verb == Verb.Go) { var p = w.Place(w[s.Target]); (w[who].x, w[who].z) = (p.x, p.z); }
            if (w.HeldBy(who) is { } held) (held.x, held.z) = (w[who].x, w[who].z);
            if (s.Object != null) { var p = w.Place(w[s.Object]); (w[s.Object].x, w[s.Object].z) = (p.x, p.z); }
        }
        return null;
    }

    public static Persona Tako() => new Persona { id = "tako", name = "Tako", role = "the cook", voice = "You are short and gruff." };
}

/// Says what the test tells it to, in order.
sealed class Script : ILanguageModel
{
    readonly Queue<string> lines;
    public readonly List<Prompt> Asked = new List<Prompt>();
    public Script(params string[] lines) => this.lines = new Queue<string>(lines);
    public string Name => "script";

    public Task<Reply> Ask(Prompt p, CancellationToken cancel)
    {
        Asked.Add(p);
        return Task.FromResult(new Reply { Text = lines.Count > 1 ? lines.Dequeue() : lines.Peek() });
    }

    public static string Line(string say, string action = "none", string item = "none", string target = "none") =>
        $"{{\"say\":\"{say}\",\"action\":\"{action}\",\"object\":\"{item}\",\"target\":\"{target}\"}}";
}
