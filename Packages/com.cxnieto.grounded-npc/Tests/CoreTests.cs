using System;
using System.Collections.Generic;
using System.Linq;
using GroundedNpc;
using NUnit.Framework;

public class CoreTests
{
    static Verdict Ask(World w, string action, string item = "", string target = "", Canon canon = null, World known = null) =>
        Judge.Rule(new Proposal { Action = action, Object = item, Target = target }, w, known ?? w, canon ?? new Canon(), "tako");

    static Turn Hear(Mind m, string text, World w, World known = null, double now = 0) => m.Hear("Crumbs", text, w, known ?? w, now).GetAwaiter().GetResult();

    [Test]
    public void JsonSurvivesARoundTrip()
    {
        var o = Json.Object("{\"a\":[1,-2.5e1,true,null],\"b\":\"q\\\"\\u00e9\\n\",\"c\":{}}");
        Assert.AreEqual(-25.0, ((List<object>)o["a"])[1]);
        Assert.AreEqual("q\"\u00e9\n", o["b"]);
        Assert.AreEqual(Json.Write(o), Json.Write(Json.Object(Json.Write(o))));
    }

    [TestCase("")] [TestCase("{")] [TestCase("{\"a\":}")] [TestCase("{\"a\":1} x")] [TestCase("[1]")] [TestCase("{\"a\":\"\\q\"}")] [TestCase("{\"a\" 1}")] [TestCase(null)]
    public void BadJsonIsNullAndDoesntThrow(string text) => Assert.IsNull(Json.Object(text));

    [Test]
    public void GettingPancakesNeedsTheKeyFirst()
    {
        var w = Kitchen.New();
        var v = Ask(w, "give", "pancakes", "crumbs");
        Assert.AreEqual(Ruling.Allowed, v.Ruling, v.Why);
        Assert.IsTrue(v.Plan.Any(s => s.Verb == Verb.Unlock));
        Assert.IsNull(Kitchen.Run(w, "tako", v.Plan));
        Assert.AreEqual("crumbs", w["pancakes"].holder);
    }

    [Test]
    public void FullHandsAreEmptiedBeforeTaking()
    {
        var w = Kitchen.New();
        w["spoon"].holder = "tako";
        var v = Ask(w, "take", "spatula");
        Assert.IsNull(Kitchen.Run(w, "tako", v.Plan));
        Assert.AreEqual("tako", w["spatula"].holder);
    }

    [TestCase("give", "sword", "crumbs", Ruling.NotInScene)]
    [TestCase("give", "", "crumbs", Ruling.NotInScene)]
    [TestCase("dance", "", "", Ruling.UnknownAction)]
    [TestCase("take", "fridge", "", Ruling.WrongUse)]
    [TestCase("give", "spatula", "sink", Ruling.WrongUse)]
    [TestCase("give", "spatula", "tako", Ruling.WrongUse)]
    [TestCase("put", "spatula", "jukebox", Ruling.WrongUse)]
    [TestCase("open", "", "sink", Ruling.WrongUse)]
    [TestCase("turn_on", "", "fridge", Ruling.WrongUse)]
    [TestCase("follow", "", "sink", Ruling.WrongUse)]
    [TestCase("turn_on", "", "griddle", Ruling.AlreadyDone)]
    [TestCase("none", "", "", Ruling.Allowed)]
    public void EveryBadProposalHasItsReason(string action, string item, string target, Ruling expected) => Assert.AreEqual(expected, Ask(Kitchen.New(), action, item, target).Ruling);

    [Test]
    public void ThingsHeldByOthersCantBeTaken()
    {
        var w = Kitchen.New();
        w["spatula"].holder = "donna";
        Assert.AreEqual(Ruling.Impossible, Ask(w, "take", "spatula").Ruling);
    }

    [Test]
    public void StoryBansReachIntoPlans()
    {
        var w = Kitchen.New();
        var canon = new Canon { Bans = { new Ban { verb = Verb.Unlock, target = "fridge", until = "paid", reason = "not before the bill is paid" } } };
        Assert.AreEqual(Ruling.AgainstStory, Ask(w, "give", "pancakes", "crumbs", canon).Ruling);
        Assert.AreEqual(Ruling.Allowed, Ask(w, "give", "spatula", "crumbs", canon).Ruling);
        w.Flags.Add("paid");
        Assert.AreEqual(Ruling.Allowed, Ask(w, "give", "pancakes", "crumbs", canon).Ruling);
    }

    /// Random worlds and random requests. A plan that passes has to work in the world, and a request that is refused has to be impossible there too.
    [Test]
    public void PlansAgreeWithTheRulesOfTheWorld()
    {
        var rng = new Random(11);
        int planned = 0, impossible = 0;
        for (int n = 0; n < 6000; n++)
        {
            var w = Shuffle(rng);
            var offered = Verbs.Offered[rng.Next(1, Verbs.Offered.Length)];
            var ids = w.Things.Select(t => t.id).Append("sword").ToArray();
            var v = Ask(w, offered.name, ids[rng.Next(ids.Length)], ids[rng.Next(ids.Length)]);
            if (v.Ok)
            {
                planned++;
                string why = Kitchen.Run(w, "tako", v.Plan);
                Assert.IsNull(why, $"{v.Goal}: {why}");
                Assert.IsTrue(Holds(w, v.Goal), v.Goal.ToString());
            }
            else if (v.Ruling == Ruling.Impossible)
            {
                impossible++;
                Assert.IsFalse(Reachable(w, v.Goal), v.Goal.ToString());
            }
        }
        Assert.Greater(planned, 300);
        Assert.Greater(impossible, 30);
    }

    static World Shuffle(Random rng)
    {
        var w = Kitchen.New();
        var fixtures = w.Things.Where(t => t.kind == Kind.Fixture).ToList();
        foreach (var f in fixtures)
        {
            f.on = f.canSwitch && rng.Next(2) == 0;
            f.open = f.canOpen && rng.Next(3) == 0;
            f.locked = f.canOpen && !f.open && rng.Next(3) > 0;
        }
        var full = new HashSet<string>();
        foreach (var i in w.Things.Where(t => t.kind == Kind.Item))
        {
            var where = rng.Next(5) == 0 ? w[new[] { "tako", "donna", "crumbs" }[rng.Next(3)]] : fixtures[rng.Next(fixtures.Count)];
            if (rng.Next(6) == 0 || where.kind == Kind.Character && !full.Add(where.id) || where.kind == Kind.Fixture && !where.surface) { i.holder = ""; continue; }
            (i.holder, i.x, i.z) = (where.id, where.x, where.z);
        }
        return w;
    }

    static bool Holds(World w, Step s) => s.Verb switch
    {
        Verb.Take => w[s.Object].holder == "tako",
        Verb.Put or Verb.Give => w[s.Object].holder == s.Target,
        Verb.Open => w[s.Target].open,
        Verb.Close => !w[s.Target].open,
        Verb.TurnOn => w[s.Target].on,
        Verb.TurnOff => !w[s.Target].on,
        _ => true
    };

    /// Tries everything the rules allow, breadth first, ignoring distance. Slow and simple, so it can be trusted to check the planner.
    static bool Reachable(World from, Step goal)
    {
        const float anywhere = 1e6f;
        string Key(World w) => string.Join("|", w.Things.Where(t => t.kind == Kind.Item).Select(t => t.holder)) + string.Join("|", w.Things.Where(t => t.canOpen).Select(t => $"{t.open}{t.locked}"));
        var items = from.Things.Where(t => t.kind == Kind.Item).Select(t => t.id).ToList();
        var all = from.Things.Select(t => t.id).ToList();
        var seen = new HashSet<string> { Key(from) };
        var open = new Queue<World>();
        open.Enqueue(from);
        while (open.Count > 0 && seen.Count < 1500)
        {
            var w = open.Dequeue();
            if (Holds(w, goal)) return true;
            var steps = items.SelectMany(i => all.SelectMany(t => new[] { new Step(Verb.Take, t, i), new Step(Verb.Put, t, i), new Step(Verb.Give, t, i) }))
                .Concat(all.SelectMany(t => new[] { new Step(Verb.Unlock, t), new Step(Verb.Open, t), new Step(Verb.Close, t) }));
            foreach (var s in steps)
            {
                if (Rules.Why(w, "tako", s, anywhere) != null) continue;
                var next = w.Copy();
                Rules.Apply(next, "tako", s, anywhere);
                if (seen.Add(Key(next))) open.Enqueue(next);
            }
        }
        return false;
    }

    [Test]
    public void EyesHaveAConeAndABlindSpot()
    {
        var s = Senses.Normal;
        Assert.IsTrue(s.InView(0, 0, 0, 1, 0, 8));
        Assert.IsFalse(s.InView(0, 0, 0, 1, 0, 10));
        Assert.IsFalse(s.InView(0, 0, 0, 1, 0, -4));
        Assert.IsTrue(s.InView(0, 0, 0, 1, 0, -1));
        Assert.IsTrue(s.Hears(0, 0, 0, -6));
    }

    [Test]
    public void ClosedDoorsHideWhatIsInside()
    {
        var w = Kitchen.New();
        var k = new Knowledge();
        foreach (var t in w.Things) k.See(w, t.id, 1);
        Assert.IsFalse(k.Knows("pancakes"));
        Assert.AreEqual(Ruling.NotKnown, Ask(w, "give", "pancakes", "crumbs", null, k.World).Ruling);
        w["fridge"].open = true;
        k.See(w, "pancakes", 2);
        Assert.IsTrue(k.Knows("pancakes"));
    }

    [Test]
    public void BeliefsGetOldUntilItLooksAgain()
    {
        var w = Kitchen.New();
        var k = new Knowledge();
        foreach (var t in w.Things) k.See(w, t.id, 1);
        w["spatula"].holder = "donna";
        Assert.AreEqual("griddle", k.World["spatula"].holder);
        k.See(w, "griddle", 2);
        Assert.IsFalse(k.Knows("spatula"));
        k.See(w, "spatula", 3);
        Assert.AreEqual("donna", k.World["spatula"].holder);
    }

    [Test]
    public void MemoryFindsWhatMattersAndForgetsSmallTalk()
    {
        var m = new Memory(20);
        m.Add(0, "Crumbs", "My sister Olive is allergic to walnuts.", 0.5f);
        for (int i = 1; i < 60; i++) m.Add(i, "Crumbs", "Nice weather tonight, number " + i, 0.2f);
        Assert.AreEqual(20, m.All.Count);
        StringAssert.Contains("walnuts", m.Recall("What is Olive allergic to?", 60, 3)[0].text);
        var back = Memory.Load(m.Save());
        Assert.AreEqual(m.Save(), back.Save());
        StringAssert.Contains("walnuts", back.Recall("allergic sister", 60, 1)[0].text);
    }

    [Test]
    public void SecretsStayInUntilTheirFlag()
    {
        var w = Kitchen.New();
        var canon = new Canon { Facts = { new Fact { text = "Tako wrote the letter.", flag = "served", giveaways = new[] { "wrote the letter" } } } };
        var script = new Script(Script.Line("I wrote the letter."), Script.Line("What letter?"));
        var mind = new Mind(Kitchen.Tako(), canon, script);
        var t = Hear(mind, "Who wrote to the inspector?", w);
        Assert.AreEqual("What letter?", t.Say);
        Assert.IsFalse(script.Asked.SelectMany(p => p.Lines).Any(l => l.Text.Contains("wrote the letter")));
        w.Flags.Add("served");
        Assert.AreEqual("I wrote the letter.", Hear(new Mind(Kitchen.Tako(), canon, new Script(Script.Line("I wrote the letter."))), "Who?", w).Say);
    }

    [Test]
    public void ASecondBadAnswerIsReplaced()
    {
        var w = Kitchen.New();
        var t = Hear(new Mind(Kitchen.Tako(), new Canon(), new Script(Script.Line("Here you go.", "give", "sword", "crumbs"))), "Give me the sword", w);
        Assert.AreEqual(2, t.Attempts.Count);
        Assert.IsTrue(t.Fallback);
        Assert.AreEqual(Kitchen.Tako().unknown, t.Say);
        Assert.IsEmpty(t.Plan);
    }

    [Test]
    public void CorrectionsArentSaidOutLoud()
    {
        var t = Hear(new Mind(Kitchen.Tako(), new Canon(), new Script(Script.Line("Sure.", "take", "sword"), Script.Line("Sword doesn't exist here."))), "Take the sword", Kitchen.New());
        Assert.IsTrue(t.Fallback);
    }

    [Test]
    public void ABrokenModelStillAnswers()
    {
        var t = Hear(new Mind(Kitchen.Tako(), new Canon(), new ChatClient("http://127.0.0.1:9/v1", "none", 5)), "Hello", Kitchen.New());
        Assert.AreEqual(Kitchen.Tako().shrug, t.Say);
        Assert.IsNotNull(t.Error);
    }

    [Test]
    public void ThePromptOnlyHasWhatTheCharacterKnows()
    {
        var w = Kitchen.New();
        var k = new Knowledge();
        k.See(w, "tako", 0);
        k.See(w, "sink", 0);
        var script = new Script(Script.Line("Yes?"));
        Hear(new Mind(Kitchen.Tako(), new Canon(), script), "Hello", w, k.World.Copy());
        var p = script.Asked[0];
        StringAssert.Contains("sink:", p.Lines[^1].Text);
        StringAssert.DoesNotContain("jukebox", p.Lines[^1].Text);
        StringAssert.DoesNotContain("jukebox", Json.Write(p.Schema));
    }

    [Test]
    public void TheSchemaOnlyOffersWhatFits()
    {
        var w = Kitchen.New();
        var script = new Script(Script.Line("Yes?"));
        Hear(new Mind(Kitchen.Tako(), new Canon(), script), "Hello", w);
        string TargetsOf(string action) => Json.Write(((List<object>)script.Asked[0].Schema["anyOf"]).Cast<Dictionary<string, object>>().Select(s => (Dictionary<string, object>)s["properties"]).Single(p => Json.Write(p["action"]).Contains('"' + action + '"'))["target"]);
        StringAssert.Contains("jukebox", TargetsOf("turn_on"));
        StringAssert.DoesNotContain("sink", TargetsOf("turn_on"));
        StringAssert.DoesNotContain("tako", TargetsOf("give"));
    }

    [Test]
    public void OldLinesComeBackWhenTheyMatter()
    {
        var w = Kitchen.New();
        var script = new Script(Script.Line("Sure."));
        var mind = new Mind(Kitchen.Tako(), new Canon(), script);
        Hear(mind, "My locker number is forty two.", w);
        for (int i = 1; i < 30; i++) { mind.Live(i, "Donna walked by."); Hear(mind, "Busy night, right?", w, null, i); }
        Hear(mind, "Do you remember my locker number?", w, null, 31);
        StringAssert.Contains("forty two", script.Asked[^1].Lines[^1].Text);
        Assert.LessOrEqual(script.Asked[^1].Lines.Count, 2 + 2 * 12);
    }

    [Test]
    public void ThePromptKeepsItsStart()
    {
        var w = Kitchen.New();
        var script = new Script(Script.Line("Sure."));
        var mind = new Mind(Kitchen.Tako(), new Canon(), script);
        for (int i = 0; i < 24; i++) Hear(mind, "Line " + i, w, null, i);
        int kept = 0;
        for (int i = 1; i < 24; i++)
        {
            var (a, b) = (script.Asked[i - 1].Lines, script.Asked[i].Lines);
            if (a.Take(a.Count - 1).Select(l => l.Text).SequenceEqual(b.Take(a.Count - 1).Select(l => l.Text))) kept++;
        }
        Assert.GreaterOrEqual(kept, 21);
    }

    [Test]
    public void KeywordsAreEnoughForSimpleOrders()
    {
        var w = Kitchen.New();
        var t = Hear(new Mind(Kitchen.Tako(), new Canon(), new KeywordModel()), "Turn off the griddle, please", w);
        Assert.AreEqual(Verb.TurnOff, t.Goal.Verb);
        t = Hear(new Mind(Kitchen.Tako(), new Canon(), new KeywordModel()), "Bring the pancakes to Donna", w);
        Assert.AreEqual("give pancakes to donna", t.Goal.ToString());
    }

    [Test]
    public void NamedObjectsHaveToExist()
    {
        var w = Kitchen.New();
        Assert.AreEqual("sword", SpeechGuard.Check("I have a sword in the back.", w, new Canon()).Single().Word);
        Assert.IsEmpty(SpeechGuard.Check("I have the spatula. I don't have a sword.", w, new Canon()));
        Assert.AreEqual(Fault.Rambling, SpeechGuard.Check("I'm looking for it, I'm looking for it, I'm looking for it now.", w, new Canon()).Single().Fault);
        Assert.AreEqual(Fault.OutOfCharacter, SpeechGuard.Check("As an AI I can't.", w, new Canon()).Single().Fault);
    }
}
