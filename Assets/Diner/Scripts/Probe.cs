using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Diner.Core;
using GroundedNpc;
using UnityEngine;

/// Measures what the characters cost on the main thread: Diner.exe -probe result.json. It adds copies of the cast until the room is crowded.
public class Probe : MonoBehaviour
{
    const int Rate = 60, Frames = 600, Settle = 120, Every = 15;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-probe");
        if (i < 0 || i + 1 >= args.Length) return;
        var probe = new GameObject("Probe").AddComponent<Probe>();
        probe.file = args[i + 1];
        DontDestroyOnLoad(probe);
    }

    string file;

    IEnumerator Start()
    {
        yield return new WaitForSeconds(2f);
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = Rate;
        var world = FindAnyObjectByType<NpcWorld>();
        var extras = new List<GameObject>();
        var cast = world.Npcs.ToArray();
        // The model runs in another process, so it is left out: this is only the main thread.
        foreach (var n in cast) n.Mind.Model = new KeywordModel();
        var rows = new List<object>();
        foreach (int count in new[] { 3, 10, 25, 50 })
        {
            while (world.Npcs.Count < count)
            {
                var from = cast[extras.Count % cast.Length];
                extras.Add(Crowd(from, extras.Count));
                yield return null;
            }
            for (int f = 0; f < Settle; f++) yield return null;
            var cost = new List<double>();
            var frame = new List<double>();
            for (int f = 0; f < Frames; f++)
            {
                // Four orders per second, so there is always somebody walking and somebody planning.
                if (f % Every == 0) world.Npcs[f / Every % world.Npcs.Count].Hear(Story.Player, f / Every % 2 == 0 ? "Go to the counter" : "Go to the corner table");
                yield return null;
                cost.Add(world.LastFrameMs);
                frame.Add(Time.unscaledDeltaTime * 1000.0);
            }
            rows.Add(new Dictionary<string, object> { ["npcs"] = count, ["frames"] = Frames, ["orders"] = Frames / Every, ["package_ms"] = Stats(cost), ["over_1_ms"] = cost.Count(c => c > 1.0), ["frame_ms"] = Stats(frame) });
        }
        var all = new Dictionary<string, object> { ["cpu"] = SystemInfo.processorType, ["gpu"] = SystemInfo.graphicsDeviceName, ["unity"] = Application.unityVersion, ["editor"] = Application.isEditor, ["rows"] = rows };
        File.WriteAllText(file, Json.Write(all));
        Debug.Log("Probe saved " + file);
        Application.Quit();
    }

    static GameObject Crowd(Npc from, int i)
    {
        from.gameObject.SetActive(false);
        var copy = Instantiate(from.gameObject, from.transform.position + new Vector3(i % 5 * 0.4f, 0f, 0.1f), Quaternion.identity);
        from.gameObject.SetActive(true);
        var card = ScriptableObject.CreateInstance<PersonaCard>();
        card.persona = JsonUtility.FromJson<Persona>(JsonUtility.ToJson(from.Persona));
        card.persona.id = "extra" + i;
        var thing = copy.GetComponent<SceneThing>();
        thing.thing = new Thing { id = card.persona.id, name = "Extra " + i, kind = Kind.Character };
        FindAnyObjectByType<NpcWorld>().Add(thing);
        copy.GetComponent<Npc>().Set(card);
        copy.SetActive(true);
        return copy;
    }

    static Dictionary<string, object> Stats(List<double> v)
    {
        v.Sort();
        double At(double q) => System.Math.Round(v[Mathf.Clamp(Mathf.CeilToInt((float)(q * v.Count)) - 1, 0, v.Count - 1)], 4);
        return new Dictionary<string, object> { ["p50"] = At(0.5), ["p95"] = At(0.95), ["p99"] = At(0.99), ["max"] = At(1) };
    }
}
