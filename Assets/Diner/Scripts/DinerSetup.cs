using System;
using Diner.Core;
using GroundedNpc;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

/// Puts the characters, the things and the camera in the empty diner. The editor uses it to bake the scene.
public static class DinerSetup
{
    public static Transform Build(Kit kit, Func<GameObject, Transform, GameObject> spawn)
    {
        var root = new GameObject("Night").transform;
        Transform Child(string name, Transform parent = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent ? parent : root, false);
            return t;
        }

        var brain = Child("World").gameObject;
        brain.SetActive(false);
        brain.AddComponent<NpcWorld>().Set(kit.canon, Story.Reach);
        brain.AddComponent<LocalModel>();
        var floor = brain.AddComponent<NavFloor>();
        (floor.center, floor.size) = (Vector3.zero, new Vector3(14f, 4f, 8f));

        var door = Child("Front door").gameObject.AddComponent<BoxCollider>();
        (door.center, door.size) = (new Vector3(6f, 1.5f, 4.1f), new Vector3(1.9f, 3f, 0.3f));

        var world = Story.World();
        Janitor janitor = null;
        foreach (var t in world.Things)
        {
            var at = new Vector3(t.x, 0f, t.z);
            Transform body;
            if (t.kind == Kind.Item) body = Item(kit, t, spawn, Child);
            else
            {
                body = Child(t.name);
                body.position = at;
            }
            body.gameObject.SetActive(false);
            var scene = body.gameObject.AddComponent<SceneThing>();
            scene.thing = t;
            if (t.kind == Kind.Fixture)
            {
                scene.slot = Child("Slot", body);
                scene.slot.localPosition = Slot(t.id);
                if (t.id == "griddle") scene.whenOn = new[] { Glow(Child("Fire", body), new Vector3(0f, 1.5f, -0.3f), new Color(1f, 0.45f, 0.15f), 5f) };
                if (t.id == "jukebox") scene.whenOn = new[] { Glow(Child("Lights", body), new Vector3(0f, 1.6f, -0.9f), new Color(1f, 0.3f, 0.7f), 5f) };
            }
            if (t.kind == Kind.Character)
            {
                scene.eyeLevel = 1.2f;
                Draw(kit, body, t.id, Child);
                scene.slot = Child("Hands", body);
                scene.slot.localPosition = new Vector3(0f, 1.95f, 0f);
                if (t.id == Story.Player) janitor = Player(body); else Extra(kit, body, t.id);
            }
            body.gameObject.SetActive(true);
        }

        var view = Child("Camera");
        view.tag = "MainCamera";
        var camera = view.gameObject.AddComponent<Camera>();
        (camera.fieldOfView, camera.clearFlags, camera.backgroundColor) = (40f, CameraClearFlags.SolidColor, new Color(0.07f, 0.05f, 0.13f));
        view.gameObject.AddComponent<AudioListener>();
        var rig = view.gameObject.AddComponent<CamRig>();
        rig.target = janitor.transform;
        view.SetPositionAndRotation(rig.offset, Quaternion.LookRotation(Vector3.up * 0.6f - rig.offset));

        var song = Child("Music").gameObject.AddComponent<AudioSource>();
        (song.clip, song.loop, song.playOnAwake, song.volume) = (kit.song, true, false, 0.5f);
        if (kit.look)
        {
            var volume = Child("Look").gameObject.AddComponent<Volume>();
            (volume.isGlobal, volume.sharedProfile) = (true, kit.look);
        }
        var game = Child("Game").gameObject;
        game.SetActive(false);
        game.AddComponent<DinerGame>().Set(kit, janitor, rig, song);
        brain.SetActive(true);
        game.SetActive(true);
        return root;
    }

    static Vector3 Slot(string id) => id switch
    {
        "fridge" => new Vector3(0f, 1f, -0.5f),
        "corner_table" or "booth_table" => new Vector3(0f, 0.8f, 0f),
        _ => new Vector3(0f, 1.06f, -0.1f)
    };

    static Transform Item(Kit kit, Thing t, Func<GameObject, Transform, GameObject> spawn, Func<string, Transform, Transform> child)
    {
        var body = child(t.name, null);
        body.position = new Vector3(t.x, 0f, t.z);
        var model = spawn(t.id switch { "pancakes" => kit.pancakes, "fridge_key" => kit.key, "spatula" => kit.spatula, _ => kit.sponge }, body);
        // These two were made for close-ups.
        if (t.id is "sponge" or "spatula") model.transform.localScale = Vector3.one * 0.5f;
        return body;
    }

    static GameObject Glow(Transform t, Vector3 at, Color color, float power)
    {
        t.localPosition = at;
        var light = t.gameObject.AddComponent<Light>();
        (light.type, light.color, light.intensity, light.range) = (LightType.Point, color, power, 5f);
        return t.gameObject;
    }

    static void Draw(Kit kit, Transform body, string who, Func<string, Transform, Transform> child)
    {
        var sprite = child("Sprite", body);
        var face = sprite.gameObject.AddComponent<SpriteRenderer>();
        face.sharedMaterial = kit.sprite;
        sprite.gameObject.AddComponent<Billboard>();
        var shade = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
        shade.name = "Shadow";
        UnityEngine.Object.DestroyImmediate(shade.GetComponent<Collider>());
        shade.SetParent(body, false);
        shade.localPosition = Vector3.up * 0.04f;
        shade.localRotation = Quaternion.Euler(90f, 0f, 0f);
        shade.localScale = new Vector3(1.3f, 0.9f, 1f);
        shade.GetComponent<Renderer>().sharedMaterial = kit.shadow;
        body.gameObject.AddComponent<Doll>().Set(face, kit.Sheet(who));
        body.gameObject.layer = 2;
    }

    static Janitor Player(Transform body)
    {
        var c = body.gameObject.AddComponent<CharacterController>();
        (c.height, c.radius, c.center) = (1.6f, 0.32f, new Vector3(0f, 0.85f, 0f));
        return body.gameObject.AddComponent<Janitor>();
    }

    static void Extra(Kit kit, Transform body, string who)
    {
        var agent = body.gameObject.AddComponent<NavMeshAgent>();
        agent.enabled = false;
        (agent.radius, agent.height, agent.speed, agent.acceleration, agent.stoppingDistance) = (0.28f, 1.6f, 3f, 20f, 0.1f);
        body.gameObject.AddComponent<Npc>().Set(Array.Find(kit.personas, p => p.persona.id == who));
        body.gameObject.AddComponent<Actor>();
    }
}
