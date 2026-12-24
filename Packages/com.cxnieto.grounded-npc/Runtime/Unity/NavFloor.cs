using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace GroundedNpc
{
    /// Builds the walkable floor from the colliders when the scene starts, so moving furniture never leaves an old bake behind.
    [DefaultExecutionOrder(-100)]
    public class NavFloor : MonoBehaviour
    {
        public Vector3 center = Vector3.zero, size = new Vector3(20f, 4f, 20f);
        public float agentRadius = 0.28f;
        [Tooltip("Colliders under this height are floor")] public float floorHeight = 0.05f;
        public LayerMask layers = Physics.DefaultRaycastLayers;
        NavMeshData data;
        NavMeshDataInstance placed;

        void Awake()
        {
            var bounds = new Bounds(center, size);
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(bounds, layers, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            for (int i = 0; i < sources.Count; i++)
            {
                var s = sources[i];
                // Tops of tables would be islands to walk on.
                if (s.component is Collider c && c.bounds.max.y > floorHeight) s.area = 1;
                sources[i] = s;
            }
            sources.RemoveAll(s => s.component && (s.component.GetComponentInParent<NavMeshAgent>() || s.component is CharacterController));
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = agentRadius;
            data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (data) placed = NavMesh.AddNavMeshData(data);
        }

        void OnDestroy() { if (placed.valid) placed.Remove(); }
        void OnDrawGizmosSelected() => Gizmos.DrawWireCube(center, size);
    }
}
