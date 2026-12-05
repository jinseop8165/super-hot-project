using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Snapshots the animated body into red fragments at the lethal hit.</summary>
public sealed class SuperhotEnemyShatter : MonoBehaviour
{
    private SuperhotHealth health;

    public void Initialize(SuperhotHealth target)
    {
        health = target;
        health.Damaged += OnHit;
    }

    private void OnHit()
    {
        var effect = new GameObject(health.IsDead ? "Enemy Shattered Body" : "Enemy Hit Chips");
        SceneManager.MoveGameObjectToScene(effect, gameObject.scene);
        var burst = effect.AddComponent<SuperhotShardBurst>();
        burst.Initialize(health.LastHitPoint, health.LastHitDirection, health.IsDead);
        if (!health.IsDead)
        {
            burst.AddChips(10);
            return;
        }

        foreach (SkinnedMeshRenderer skin in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!skin.enabled || skin.sharedMesh == null) continue;
            var snapshot = new Mesh();
            skin.BakeMesh(snapshot);
            Vector3[] vertices = snapshot.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = skin.transform.TransformPoint(vertices[i]);
            int[] triangles = snapshot.triangles;
            Bounds bounds = skin.bounds;
            var groups = new Dictionary<int, List<int>>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 center = (vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f;
                Vector3 relative = center - bounds.min;
                int x = Mathf.Clamp((int)(relative.x / Mathf.Max(bounds.size.x, 0.01f) * 5), 0, 4);
                int y = Mathf.Clamp((int)(relative.y / Mathf.Max(bounds.size.y, 0.01f) * 9), 0, 8);
                int z = Mathf.Clamp((int)(relative.z / Mathf.Max(bounds.size.z, 0.01f) * 3), 0, 2);
                int key = x + y * 5 + z * 45;
                if (!groups.TryGetValue(key, out List<int> faces)) groups[key] = faces = new List<int>();
                faces.Add(triangles[i]); faces.Add(triangles[i + 1]); faces.Add(triangles[i + 2]);
            }
            foreach (List<int> faces in groups.Values) burst.AddBodyPiece(vertices, faces);
            Destroy(snapshot);
        }
        burst.AddChips(16);
    }

    private void OnDestroy()
    {
        if (health != null) health.Damaged -= OnHit;
    }
}
