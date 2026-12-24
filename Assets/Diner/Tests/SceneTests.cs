using System.Linq;
using Diner.Core;
using GroundedNpc;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// The benchmark runs on Story and the game on the scene, so they can't drift apart.
public class SceneTests
{
    [Test]
    public void TheSceneIsTheStory()
    {
        EditorSceneManager.OpenScene("Assets/Diner/Scenes/Diner.unity");
        var things = Object.FindObjectsByType<SceneThing>(FindObjectsSortMode.None).ToDictionary(t => t.thing.id, t => t.thing);
        foreach (var t in Story.World().Things)
        {
            Assert.IsTrue(things.ContainsKey(t.id), t.id);
            Assert.AreEqual(JsonUtility.ToJson(t), JsonUtility.ToJson(things[t.id]));
        }
        Assert.AreEqual(Story.World().Count, things.Count);
        Assert.AreEqual(Story.Cast().Length, Object.FindObjectsByType<Npc>(FindObjectsSortMode.None).Length);
    }

    [Test]
    public void TheCardsAreTheStory()
    {
        foreach (var p in Story.Cast()) Assert.AreEqual(JsonUtility.ToJson(p), JsonUtility.ToJson(AssetDatabase.LoadAssetAtPath<PersonaCard>($"Assets/Diner/Data/{p.id}.asset").persona), p.id);
        var canon = AssetDatabase.LoadAssetAtPath<CanonCard>("Assets/Diner/Data/Canon.asset").Build();
        Assert.AreEqual(Story.Canon().Facts.Select(JsonUtility.ToJson), canon.Facts.Select(JsonUtility.ToJson));
        Assert.AreEqual(Story.Canon().Bans.Select(JsonUtility.ToJson), canon.Bans.Select(JsonUtility.ToJson));
    }
}
