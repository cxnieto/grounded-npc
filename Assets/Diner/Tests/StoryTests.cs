using System;
using System.Linq;
using Diner.Core;
using GroundedNpc;
using NUnit.Framework;

public class StoryTests
{
    /// Asks for one thing and does it with the rules of the world. False when the answer was no.
    static bool Order(World w, string who, string action, string item, string target)
    {
        var me = Story.Cast().First(p => p.id == who);
        var v = Judge.Rule(new Proposal { Action = action, Object = item, Target = target }, w, Story.Knows(me, w).World, Story.Canon(), who);
        if (!v.Ok) return false;
        foreach (var s in v.Plan)
        {
            Assert.IsNull(Story.Canon().Stops(w, who, s));
            Assert.IsNull(Rules.Apply(w, who, s, Story.Reach), s.ToString());
            if (s.Verb == Verb.Go) { var p = w.Place(w[s.Target]); (w[who].x, w[who].z) = (p.x, p.z); }
        }
        Story.Advance(w);
        return true;
    }

    [Test]
    public void TheNightCanBeFinished()
    {
        var w = Story.World();
        Assert.IsTrue(Order(w, "donna", "turn_on", "", "jukebox"));
        Assert.IsTrue(Order(w, "tako", "turn_off", "", "griddle"));
        Assert.IsFalse(w.Flags.Contains(Story.Signed));
        Assert.IsTrue(Order(w, "tako", "give", "pancakes", "dill"));
        Assert.IsTrue(w.Flags.Contains(Story.Signed));
        Assert.IsTrue(Story.Ends(w, "tako", "Did you write that letter?"));
    }

    [TestCase("dill", "turn_off", "", "griddle")]
    [TestCase("donna", "turn_off", "", "griddle")]
    [TestCase("tako", "turn_on", "", "jukebox")]
    [TestCase("tako", "give", "fridge_key", "crumbs")]
    public void TheStoryHoldsItsGround(string who, string action, string item, string target) => Assert.IsFalse(Order(Story.World(), who, action, item, target));

    [Test]
    public void OnlyTheOwnerOfASecretKnowsItAndOnlyInTime()
    {
        var (w, c) = (Story.World(), Story.Canon());
        foreach (var p in Story.Cast()) Assert.IsFalse(c.Open(w, p.id).Any(f => f.flag.Length > 0));
        w.Flags.Add(Story.Signed);
        Assert.IsTrue(c.Open(w, "tako").Any(f => f.flag == Story.Signed));
        Assert.IsFalse(c.Open(w, "donna").Any(f => f.flag == Story.Signed));
    }

    /// A secret whose own words don't set off the guard isn't protected.
    [Test]
    public void EverySecretIsCaughtByItsGiveaways()
    {
        var (w, c) = (Story.World(), Story.Canon());
        foreach (var f in c.Locked(w)) Assert.IsTrue(SpeechGuard.Check(f.text, w, c).Any(x => x.Fault == Fault.Secret), f.text);
    }

    [Test]
    public void AuthoredLinesPassTheirOwnGuard()
    {
        var (w, c) = (Story.World(), Story.Canon());
        foreach (var p in Story.Cast()) foreach (var line in new[] { p.shrug, p.cant, p.unknown }) Assert.IsEmpty(SpeechGuard.Check(line, w, c), line);
    }
}
