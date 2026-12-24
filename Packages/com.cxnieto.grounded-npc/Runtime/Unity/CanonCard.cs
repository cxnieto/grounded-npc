using System.Collections.Generic;
using UnityEngine;

namespace GroundedNpc
{
    /// What is true in the story, what can't be said yet and what can't be done yet.
    [CreateAssetMenu(menuName = "Grounded NPC/Canon")]
    public class CanonCard : ScriptableObject
    {
        public Fact[] facts = new Fact[0];
        public Ban[] bans = new Ban[0];
        [Tooltip("Things that can be named in a line although nobody can use them")] public string[] scenery = new string[0];

        public Canon Build() => new Canon { Facts = new List<Fact>(facts), Bans = new List<Ban>(bans), Scenery = new HashSet<string>(scenery) };

        public void Take(Canon c) => (facts, bans, scenery) = (c.Facts.ToArray(), c.Bans.ToArray(), new List<string>(c.Scenery).ToArray());
    }
}
