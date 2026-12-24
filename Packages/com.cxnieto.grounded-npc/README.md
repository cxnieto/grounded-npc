# Grounded NPC

Characters that talk with a local language model and only do what the scene and the story allow.

1. Add a `NpcWorld`, a `LocalModel` and a `NavFloor` to an object in the scene. `NavFloor` builds the walkable floor from the colliders, and it isn't needed if you bake your own NavMesh.
2. Give a `SceneThing` to everything characters can use or talk about. Fill in the id, the name and what it can do: open, switch on, hold things. Items need the id of what holds them.
3. Create a persona (`Create > Grounded NPC > Persona`). Its id has to be the one in its `SceneThing`.
4. Put `Npc`, `SceneThing` and a `NavMeshAgent` (turned off) on the character, and give it the persona.
5. Create a canon (`Create > Grounded NPC > Canon`) with the facts, the secrets and the bans, and give it to `NpcWorld`.

```csharp
npc.Said += line => bubble.text = line;
npc.Answered += turn => Debug.Log($"{turn.Ruling} {string.Join(" > ", turn.Plan)}");
npc.Hear("player", "Could you open the door?");
```

`world.World.Flags.Add("signed")` raises a flag of the story. `npc.Mind.Memory.Save()` gives the memory as JSON, and `Memory.Load` brings it back.

`Runtime/Core` has no Unity in it, so it can be tested and measured from a console.
