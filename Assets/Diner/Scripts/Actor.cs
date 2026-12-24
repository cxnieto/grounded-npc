using GroundedNpc;
using UnityEngine;

/// Draws an NPC: turns its body into frames of its sheet.
[RequireComponent(typeof(Npc), typeof(Doll))]
public class Actor : MonoBehaviour
{
    Npc npc;
    Doll doll;
    NpcWorld world;

    void Awake() => (npc, doll) = (GetComponent<Npc>(), GetComponent<Doll>());
    void Start() => world = FindAnyObjectByType<NpcWorld>();

    void Update()
    {
        doll.Walk(npc.Velocity, world.World.HeldBy(npc.Id) != null);
        if (npc.Velocity.sqrMagnitude < 0.05f) doll.Look(npc.Facing);
    }
}
