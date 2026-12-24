using System.Collections.Generic;
using System.Linq;
using GroundedNpc;

namespace Diner.Core
{
    /// Everything that is true in the diner tonight. The scene and the benchmark are both made from this.
    public static class Story
    {
        public const string Player = "crumbs", Served = "served", Music = "music", Safe = "safe", Signed = "signed";
        public const float Reach = 1.9f;

        public static World World() => new World().Add(
            new Thing { id = "crumbs", name = "Crumbs", kind = Kind.Character, aliases = new[] { "janitor" }, x = 0.8f, z = -0.6f },
            new Thing { id = "tako", name = "Tako", kind = Kind.Character, aliases = new[] { "cook" }, x = -2.2f, z = 2.55f },
            new Thing { id = "donna", name = "Donna", kind = Kind.Character, aliases = new[] { "waitress" }, x = 1.2f, z = 2.4f },
            new Thing { id = "dill", name = "Mr. Dill", kind = Kind.Character, aliases = new[] { "inspector" }, x = 4f, z = -1.9f },
            new Thing { id = "fridge", name = "fridge", kind = Kind.Fixture, canOpen = true, locked = true, surface = true, x = -6.3f, z = 3.5f },
            new Thing { id = "sink", name = "sink", kind = Kind.Fixture, surface = true, x = -4.5f, z = 3.5f },
            new Thing { id = "griddle", name = "griddle", kind = Kind.Fixture, aliases = new[] { "stove", "grill" }, canSwitch = true, on = true, surface = true, x = -2.2f, z = 3.5f },
            new Thing { id = "jukebox", name = "jukebox", kind = Kind.Fixture, canSwitch = true, x = 1.6f, z = 3.55f },
            new Thing { id = "counter", name = "counter", kind = Kind.Fixture, surface = true, x = -1f, z = 1.3f },
            new Thing { id = "corner_table", name = "corner table", kind = Kind.Fixture, surface = true, x = 2.7f, z = -1.9f },
            new Thing { id = "booth_table", name = "booth table", kind = Kind.Fixture, surface = true, x = -4.7f, z = -2.25f },
            new Thing { id = "pancakes", name = "pancakes", kind = Kind.Item, aliases = new[] { "plate of pancakes" }, holder = "fridge", x = -6.3f, z = 3.5f },
            new Thing { id = "fridge_key", name = "fridge key", kind = Kind.Item, holder = "sink", opens = "fridge", x = -4.5f, z = 3.5f },
            new Thing { id = "spatula", name = "spatula", kind = Kind.Item, holder = "griddle", x = -2.2f, z = 3.5f },
            new Thing { id = "sponge", name = "sponge", kind = Kind.Item, holder = "booth_table", x = -4.7f, z = -2.25f });

        public static Canon Canon()
        {
            var c = new Canon { Scenery = new HashSet<string>("booth stool chair dumpster lamp menu mop bucket trash bag car clipboard apron song music register signature paper".Split(' ')) };
            c.Facts.Add(new Fact { text = "It is past midnight and the diner is about to close." });
            c.Facts.Add(new Fact { text = "Mr. Dill is an inspector. If he doesn't sign his paper tonight, the diner closes for good." });
            c.Facts.Add(new Fact { text = "Crumbs is the janitor. Tako cooks. Donna waits tables." });
            c.Facts.Add(new Fact { text = "The fridge is locked at night. Its key is by the sink.", knownBy = new[] { "tako", "donna" } });
            c.Facts.Add(new Fact { text = "There is one last plate of pancakes in the fridge.", knownBy = new[] { "tako" } });
            c.Facts.Add(new Fact { text = "You will sign when you have eaten, the griddle is off and there is music. You haven't eaten since noon.", knownBy = new[] { "dill" } });
            c.Facts.Add(new Fact { text = "You wrote the letter that called the inspector, because you wanted a new griddle.", flag = Signed, knownBy = new[] { "tako" }, giveaways = new[] { "wrote the letter", "wrote that letter", "sent the letter", "my letter", "new griddle" } });
            c.Facts.Add(new Fact { text = "You have a ticket to Lisbon for tomorrow and haven't told anybody.", flag = Music, knownBy = new[] { "donna" }, giveaways = new[] { "lisbon", "leaving tomorrow" } });

            foreach (var v in new[] { Verb.Take, Verb.Put, Verb.Give, Verb.Unlock, Verb.Open, Verb.Close, Verb.TurnOn, Verb.TurnOff })
                c.Bans.Add(new Ban { who = "dill", verb = v, reason = "an inspector doesn't touch anything" });
            c.Bans.Add(new Ban { who = "donna", verb = Verb.TurnOff, target = "griddle", reason = "only Tako touches the griddle" });
            c.Bans.Add(new Ban { who = "donna", verb = Verb.TurnOn, target = "griddle", reason = "only Tako touches the griddle" });
            c.Bans.Add(new Ban { who = "tako", verb = Verb.TurnOn, target = "jukebox", reason = "Tako hates the jukebox, Donna is the one who plays it" });
            c.Bans.Add(new Ban { verb = Verb.Give, item = "fridge_key", until = Signed, reason = "the key doesn't leave the kitchen" });
            return c;
        }

        public static Persona[] Cast() => new[]
        {
            new Persona
            {
                id = "tako", name = "Tako", role = "the cook of a small diner", voice = "You are gruff and proud of your food, and you complain while you help.", goals = new[] { "keep the kitchen in order", "go home soon" },
                knows = new[] { "crumbs", "donna", "dill", "fridge", "sink", "griddle", "jukebox", "counter", "corner_table", "booth_table", "pancakes", "fridge_key", "spatula" },
                shrug = "What? Speak up, the griddle is loud.", cant = "No. Not happening.", unknown = "Never seen one of those in my kitchen."
            },
            new Persona
            {
                id = "donna", name = "Donna", role = "the waitress of a small diner", voice = "You are warm, quick, a little sarcastic and always ready to help.", goals = new[] { "keep the customers happy", "hear a good song before the night ends" },
                knows = new[] { "crumbs", "tako", "dill", "fridge", "sink", "griddle", "jukebox", "counter", "corner_table", "booth_table", "fridge_key", "sponge" },
                shrug = "Sorry, hon, my head is somewhere else. What was that?", cant = "Can't do that one, hon.", unknown = "Haven't seen that around here, hon."
            },
            new Persona
            {
                id = "dill", name = "Mr. Dill", role = "a food inspector visiting a small diner", voice = "You are formal, dry and hungry, but polite.", goals = new[] { "finish the inspection" },
                knows = new[] { "crumbs", "tako", "donna", "corner_table", "counter", "griddle", "jukebox" },
                shrug = "I beg your pardon?", cant = "That would be most irregular.", unknown = "I see no such thing on these premises."
            }
        };

        /// Something to say when you don't want to type, or can't.
        public static string[] Openers(string npc, bool signed) => npc switch
        {
            "tako" => new[] { signed ? "Who wrote the letter to the inspector?" : "What's left in the fridge?", "Can you turn off the griddle?", "Bring the pancakes to Mr. Dill, please." },
            "donna" => new[] { "Play something on the jukebox, Donna!", "Could you give me the sponge?", "Are you going anywhere tomorrow?" },
            _ => new[] { "What do you need before you sign?", "Would you turn off the griddle yourself?", "Do you like the music?" }
        };

        /// The last thing to find out, once the paper is signed.
        public static bool Ends(World w, string npc, string heard) => w.Flags.Contains(Signed) && npc == "tako" && Words.Keys(heard).Any(k => k == "letter" || k == "inspector" || k == "griddle");

        /// What a character knows when the night starts.
        public static Knowledge Knows(Persona p, World w)
        {
            var k = new Knowledge();
            k.Told(w, p.id, 0);
            foreach (var id in p.knows) k.Told(w, id, 0);
            return k;
        }

        /// The story moves with the world and not with what anybody says. Returns the flags that just went up.
        public static List<string> Advance(World w)
        {
            var up = new List<string>();
            void Raise(string flag, bool when) { if (when && w.Flags.Add(flag)) up.Add(flag); }
            Raise(Served, w["pancakes"].holder == "dill" || w["pancakes"].holder == "corner_table");
            Raise(Music, w["jukebox"].on);
            Raise(Safe, !w["griddle"].on);
            Raise(Signed, new[] { Served, Music, Safe }.All(w.Flags.Contains) && w["jukebox"].on && !w["griddle"].on);
            return up;
        }
    }
}
