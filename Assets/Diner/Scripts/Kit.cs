using GroundedNpc;
using UnityEngine;
using UnityEngine.Rendering;

/// The art and the cards the diner is made with.
[CreateAssetMenu(menuName = "Diner/Kit")]
public class Kit : ScriptableObject
{
    [Tooltip("Same order as the names")] public string[] names;
    public Texture2D[] sheets;
    public Material sprite, shadow;
    public PersonaCard[] personas;
    public CanonCard canon;
    public GameObject pancakes, key, spatula, sponge;
    public Font title, text;
    public Texture2D block;
    public AudioClip song;
    public VolumeProfile look;

    public Texture2D Sheet(string who) => sheets[System.Array.IndexOf(names, who)];
}
