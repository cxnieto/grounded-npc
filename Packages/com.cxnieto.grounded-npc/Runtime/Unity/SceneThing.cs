using System;
using UnityEngine;

namespace GroundedNpc
{
    /// Puts an object of the scene in the world the characters reason about. Without one of these, for them it doesn't exist.
    [DisallowMultipleComponent]
    public class SceneThing : MonoBehaviour
    {
        public Thing thing = new Thing();
        [Tooltip("Where the items it holds go. Itself when empty")] public Transform slot;
        public GameObject[] whenOn = Array.Empty<GameObject>(), whenOff = Array.Empty<GameObject>(), whenOpen = Array.Empty<GameObject>(), whenClosed = Array.Empty<GameObject>();
        [Tooltip("Height that has to be in sight for a character to see it")] public float eyeLevel = 1f;

        public Transform Slot => slot ? slot : transform;
        public Vector3 Seen => transform.position + Vector3.up * eyeLevel;

        public void Show()
        {
            foreach (var g in whenOn) g.SetActive(thing.on);
            foreach (var g in whenOff) g.SetActive(!thing.on);
            foreach (var g in whenOpen) g.SetActive(thing.open);
            foreach (var g in whenClosed) g.SetActive(!thing.open);
        }
    }
}
