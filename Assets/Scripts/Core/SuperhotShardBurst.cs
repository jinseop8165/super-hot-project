using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Cosmetic fragments follow world time without blocking bullets or movement.</summary>
public sealed class SuperhotShardBurst : MonoBehaviour
{
    private sealed class Piece
    {
        public Transform transform;
        public Mesh mesh;
        public Vector3 velocity, spin;
        public float delay, floor;
    }
    private readonly List<Piece> pieces = new List<Piece>();
    private Material material;
    private Vector3 impact, direction;
    private bool lethal;
    private float age;

    public void Initialize(Vector3 point, Vector3 incoming, bool death)
    {
        impact = point;
        direction = incoming;
        lethal = death;
        material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        material.color = new Color(0.85f, 0.015f, 0.025f);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", material.color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.65f);
    }

    public void AddBodyPiece(Vector3[] source, List<int> faces)
    {
        Vector3 center = Vector3.zero;
        foreach (int index in faces) center += source[index];
        center /= faces.Count;
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        var remap = new Dictionary<int, int>();
        var edges = new Dictionary<ulong, Vector3Int>();
        foreach (int index in faces)
        {
            if (remap.ContainsKey(index)) continue;
            remap[index] = vertices.Count;
            Vector3 position = source[index] - center;
            vertices.Add(position);
            vertices.Add(position * 0.88f);
        }
        for (int i = 0; i < faces.Count; i += 3)
        {
            int a = remap[faces[i]], b = remap[faces[i + 1]], c = remap[faces[i + 2]];
            indices.Add(a); indices.Add(b); indices.Add(c);
            indices.Add(c + 1); indices.Add(b + 1); indices.Add(a + 1);
            CountEdge(edges, a, b); CountEdge(edges, b, c); CountEdge(edges, c, a);
        }
        // Cap only the cut boundary, sharing interior vertices instead of extruding
        // every triangle in the high-resolution character mesh separately.
        foreach (Vector3Int edge in edges.Values)
        {
            if (edge.z != 1) continue;
            int a = edge.x, b = edge.y;
            indices.Add(a); indices.Add(a + 1); indices.Add(b);
            indices.Add(b); indices.Add(a + 1); indices.Add(b + 1);
        }
        AddPiece(vertices, center, Mathf.Min(0.22f, Vector3.Distance(center, impact) * 0.12f), indices);
    }

    private static void CountEdge(Dictionary<ulong, Vector3Int> edges, int a, int b)
    {
        ulong key = ((ulong)(uint)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
        if (edges.TryGetValue(key, out Vector3Int edge)) edges[key] = new Vector3Int(edge.x, edge.y, edge.z + 1);
        else edges[key] = new Vector3Int(a, b, 1);
    }

    public void AddChips(int count)
    {
        for (int i = 0; i < count; i++)
        {
            float size = Random.Range(0.025f, 0.075f);
            Vector3 a = new Vector3(-1, -0.5f, -0.5f) * size;
            Vector3 b = new Vector3(1, -0.5f, -0.5f) * size;
            Vector3 c = new Vector3(0, -0.5f, 1) * size;
            Vector3 d = Vector3.up * size * 1.8f;
            var vertices = new List<Vector3>(12);
            Triangle(vertices, a, c, b); Triangle(vertices, a, b, d);
            Triangle(vertices, b, c, d); Triangle(vertices, c, a, d);
            AddPiece(vertices, impact + Random.insideUnitSphere * 0.055f, 0f);
        }
    }

    private static void Triangle(List<Vector3> vertices, Vector3 a, Vector3 b, Vector3 c)
    {
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
    }

    private void AddPiece(List<Vector3> vertices, Vector3 center, float delay, List<int> faces = null)
    {
        var mesh = new Mesh { name = "Red Fracture", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        if (faces != null) mesh.SetTriangles(faces, 0);
        else
        {
            int[] indices = new int[vertices.Count];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            mesh.SetTriangles(indices, 0);
        }
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var shard = new GameObject("Red Shard");
        shard.transform.SetParent(transform, false);
        shard.transform.position = center;
        shard.AddComponent<MeshFilter>().sharedMesh = mesh;
        shard.AddComponent<MeshRenderer>().sharedMaterial = material;
        Vector3 away = (center - impact).normalized;
        float floor = center.y - 10f;
        foreach (RaycastHit hit in Physics.RaycastAll(center + Vector3.up * 0.1f, Vector3.down, 12f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<SuperhotHealth>() != null) continue;
            floor = Mathf.Max(floor, hit.point.y + 0.025f);
        }
        pieces.Add(new Piece {
            transform = shard.transform, mesh = mesh, delay = delay, floor = floor,
            velocity = away * Random.Range(0.8f, 2.2f) + direction * Random.Range(1f, 2.5f) + Vector3.up * Random.Range(0.5f, 1.8f),
            spin = Random.onUnitSphere * Random.Range(100f, 300f)
        });
    }

    private void Update()
    {
        // Stage clear freezes gameplay immediately; let the final cosmetic burst finish.
        float dt = Time.timeScale > 0f ? Time.deltaTime : Time.unscaledDeltaTime * 0.35f;
        age += dt;
        float lifetime = lethal ? 2.4f : 0.8f;
        foreach (Piece piece in pieces)
        {
            if (age < piece.delay) continue;
            piece.velocity += Vector3.down * 5f * dt;
            piece.transform.position += piece.velocity * dt;
            if (piece.transform.position.y < piece.floor)
            {
                Vector3 position = piece.transform.position;
                position.y = piece.floor;
                piece.transform.position = position;
                piece.velocity = new Vector3(piece.velocity.x * 0.7f, Mathf.Abs(piece.velocity.y) * 0.2f, piece.velocity.z * 0.7f);
                piece.spin *= 0.7f;
            }
            piece.transform.Rotate(piece.spin * dt, Space.World);
            piece.transform.localScale = Vector3.one * (1f - Mathf.Clamp01((age - lifetime + 0.45f) / 0.45f));
        }
        if (age >= lifetime) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        foreach (Piece piece in pieces) if (piece.mesh != null) Destroy(piece.mesh);
        if (material != null) Destroy(material);
    }
}
