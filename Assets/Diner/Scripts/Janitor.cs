using GroundedNpc;
using UnityEngine;

/// Crumbs. Can walk, talk and hold what others hand over. Everything else has to be asked for.
[RequireComponent(typeof(CharacterController), typeof(Doll), typeof(SceneThing))]
public class Janitor : MonoBehaviour
{
    [SerializeField] float speed = 5.2f;
    CharacterController body;
    Doll doll;
    NpcWorld world;
    Vector3 velocity;

    public bool CanMove { get; set; } = true;

    void Awake() => (body, doll) = (GetComponent<CharacterController>(), GetComponent<Doll>());
    void Start() => world = FindAnyObjectByType<NpcWorld>();

    public void Look(Vector3 at) => doll.Look(Vector3.Scale(at - transform.position, new Vector3(1f, 0f, 1f)));

    void Update()
    {
        Vector2 m = CanMove ? Controls.Move : Vector2.zero;
        velocity = Vector3.MoveTowards(velocity, new Vector3(m.x, 0f, m.y) * speed, Time.deltaTime * 45f);
        body.Move((velocity + Vector3.down * 3f) * Time.deltaTime);
        doll.Walk(velocity, world.World.HeldBy(Diner.Core.Story.Player) != null);
    }
}
