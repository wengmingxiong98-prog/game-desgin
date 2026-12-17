using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public static class L2BoundaryFrames
{
    public static void Apply(Scene scene)
    {
        const string materialPath = "Assets/Art/L2/BoundaryFrameMaterial.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            AssetDatabase.CreateAsset(material, materialPath);
        }
        var grounds = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Tilemap>(true)).Where(m => m.name == "Ground").ToArray();
        foreach (var ground in grounds)
        {
            var vertices = new List<Vector3>(); var colours = new List<Color>(); var triangles = new List<int>();
            void Strip(Vector3 a, Vector3 b, float width, Color colour)
            {
                Vector3 normal = Vector3.Cross(b - a, Vector3.forward).normalized * width * 0.5f;
                int n = vertices.Count;
                vertices.Add(a - normal); vertices.Add(a + normal); vertices.Add(b + normal); vertices.Add(b - normal);
                for (int i = 0; i < 4; i++) colours.Add(colour);
                triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            foreach (var cell in ground.cellBounds.allPositionsWithin)
            {
                if (!ground.HasTile(cell)) continue;
                Vector3 p = ground.CellToLocal(cell);
                foreach (var d in new[] { Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down })
                {
                    if (ground.HasTile(cell + d)) continue;
                    Vector3 a, b;
                    if (d == Vector3Int.left) { a = p; b = p + Vector3.up; }
                    else if (d == Vector3Int.right) { a = p + Vector3.right; b = p + Vector3.right + Vector3.up; }
                    else if (d == Vector3Int.up) { a = p + Vector3.up; b = p + Vector3.up + Vector3.right; }
                    else { a = p; b = p + Vector3.right; }
                    Strip(a, b, 0.14f, new Color(0.16f, 0.075f, 0.05f));
                    Strip(a - (Vector3)d * 0.035f, b - (Vector3)d * 0.035f, 0.035f, new Color(0.46f, 0.28f, 0.14f));
                }
            }
            string meshPath = "Assets/Art/L2/BoundaryFrame_" + ground.transform.parent.name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, meshPath); }
            mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colours); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var frame = ground.transform.parent.Find("BoundaryFrame");
            if (frame == null) { frame = new GameObject("BoundaryFrame").transform; frame.SetParent(ground.transform.parent, false); }
            var filter = frame.GetComponent<MeshFilter>(); if (filter == null) filter = frame.gameObject.AddComponent<MeshFilter>();
            var renderer = frame.GetComponent<MeshRenderer>(); if (renderer == null) renderer = frame.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh; renderer.sharedMaterial = material; renderer.sortingOrder = 3;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.enabled = false; // User requested no visible boundary lines.
        }
    }
}
