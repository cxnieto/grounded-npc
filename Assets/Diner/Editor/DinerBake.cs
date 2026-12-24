using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Diner.Core;
using GroundedNpc;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// Makes the cards, the prefabs and the scene from the empty diner, and builds the game.
public static class DinerBake
{
    const string Root = "Assets/Diner/", Scene = Root + "Scenes/Diner.unity", Exe = "Builds/Windows/GroundedNpc.exe";

    static T Load<T>(string path) where T : UnityEngine.Object =>
        AssetDatabase.LoadAssetAtPath<T>(Root + path) is { } a ? a : throw new FileNotFoundException(Root + path);

    /// Keeps the file when it exists, so its links and its history survive.
    static T Card<T>(string path, Action<T> fill) where T : ScriptableObject
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Root + path));
        var card = AssetDatabase.LoadAssetAtPath<T>(Root + path);
        if (!card) AssetDatabase.CreateAsset(card = ScriptableObject.CreateInstance<T>(), Root + path);
        fill(card);
        EditorUtility.SetDirty(card);
        return card;
    }

    static Kit MakeKit() => Card<Kit>("Data/Kit.asset", k =>
    {
        k.personas = Story.Cast().Select(p => Card<PersonaCard>($"Data/{p.id}.asset", c => c.persona = p)).ToArray();
        k.canon = Card<CanonCard>("Data/Canon.asset", c => c.Take(Story.Canon()));
        k.names = new[] { "crumbs", "tako", "donna", "dill" };
        k.sheets = new[] { "crumbs", "tako", "donna", "inspector" }.Select(n => Load<Texture2D>($"Sprites/{n}.png")).ToArray();
        // Sprite-Unlit-Default, from URP.
        k.sprite = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath("9dfc825aed78fcd4ba02077103263b40"));
        k.shadow = Load<Material>("Materials/M_Shadow.mat");
        k.pancakes = Prop("PlateFood.fbx");
        k.key = Prop("Key.obj");
        k.spatula = Prop("Spatula.fbx");
        k.sponge = Prop("Sponge.fbx");
        k.title = Load<Font>("Fonts/LilitaOne-Regular.ttf");
        k.text = Load<Font>("Fonts/Nunito-Bold.ttf");
        k.block = Load<Texture2D>("UI/block.png");
        k.song = Load<AudioClip>("Audio/diner.ogg");
        k.look = Load<VolumeProfile>("Settings/Look.asset");
    });

    static GameObject Prop(string model)
    {
        string path = Root + "Prefabs/Items/" + Path.GetFileNameWithoutExtension(model) + ".prefab";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var body = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>("Models/" + model));
        foreach (var r in body.GetComponentsInChildren<Renderer>()) r.sharedMaterial = Load<Material>("Materials/M_Diner.mat");
        var prefab = PrefabUtility.SaveAsPrefabAsset(body, path);
        UnityEngine.Object.DestroyImmediate(body);
        return prefab;
    }

    [MenuItem("Diner/Bake scene")]
    public static void Bake()
    {
        var kit = MakeKit();
        AssetDatabase.SaveAssets();
        var scene = EditorSceneManager.OpenScene(Root + "Scenes/Set.unity");
        var night = DinerSetup.Build(kit, (prefab, parent) => (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent));
        Directory.CreateDirectory(Root + "Prefabs/Characters");
        foreach (var body in night.GetComponentsInChildren<Doll>())
            PrefabUtility.SaveAsPrefabAssetAndConnect(body.gameObject, $"{Root}Prefabs/Characters/{body.name}.prefab", InteractionMode.AutomatedAction);
        EditorSceneManager.SaveScene(scene, Scene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("Baked " + Scene);
    }

    [MenuItem("Diner/Build Windows")]
    public static void Build()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Exe));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = Exe, target = BuildTarget.StandaloneWindows64 });
        var s = report.summary;
        Debug.Log($"Build {s.result}, errors={s.totalErrors}, warnings={s.totalWarnings}, {s.totalSize / 1048576} MB");
        if (s.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) throw new Exception("The build failed");
    }

    /// Runs in the background, and the editor stays free. The results go to bench/results.
    [MenuItem("Diner/Benchmark the local model")]
    static async void Measure()
    {
        var models = await ChatClient.Models(ChatClient.Ollama);
        string model = models?.FirstOrDefault(m => m.StartsWith("qwen2.5")) ?? models?.FirstOrDefault();
        if (model == null) { Debug.LogWarning("Ollama isn't open, or it has no model on this computer"); return; }
        int bar = Progress.Start("Benchmark", model, Progress.Options.Indefinite);
        try { Debug.Log("Saved " + await Task.Run(() => Benchmark.Run(new[] { "--model", model, "--runs", "3" }, Debug.Log))); }
        catch (Exception e) { Debug.LogException(e); }
        finally { Progress.Finish(bar); }
    }

    /// Opens the build and lets it measure itself.
    [MenuItem("Diner/Measure frames in the build")]
    static void Frames() => System.Diagnostics.Process.Start(Path.GetFullPath(Exe), $"-probe \"{Path.GetFullPath("bench/results/frames.json")}\"");

    /// For the command line. An exception makes Unity close with an error.
    public static void All()
    {
        Bake();
        Build();
    }
}
