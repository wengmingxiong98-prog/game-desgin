using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

// Produces ordinary Tile assets from the original art with pixels outside each join removed.
public static class L2StairTileCutter
{
    const string Folder = "Assets/Art/L2/Tiles/StairCuts";
    public static void Apply(Tilemap map, float bottom, float top)
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Art/L2/Tiles", "StairCuts");
        int cuts = 0, removed = 0;
        foreach (var cell in map.cellBounds.allPositionsWithin)
        {
            var tile = map.GetTile<Tile>(cell);
            if (tile == null || tile.sprite == null) continue;
            var sprite = tile.sprite;
            var matrix = map.GetTransformMatrix(cell);
            var origin = (Vector3)cell + map.tileAnchor;
            var polygon = new List<Vector2>
            {
                -sprite.pivot / sprite.pixelsPerUnit,
                new Vector2(sprite.rect.width - sprite.pivot.x, -sprite.pivot.y) / sprite.pixelsPerUnit,
                (sprite.rect.size - sprite.pivot) / sprite.pixelsPerUnit,
                new Vector2(-sprite.pivot.x, sprite.rect.height - sprite.pivot.y) / sprite.pixelsPerUnit
            };
            float Height(Vector2 p) => map.transform.TransformPoint(origin + matrix.MultiplyPoint3x4(p)).y;
            bool clipped = polygon.Exists(p => Height(p) > top || Height(p) < bottom);
            if (!clipped) continue;
            polygon = Clip(polygon, p => top - Height(p));
            polygon = Clip(polygon, p => Height(p) - bottom);
            if (polygon.Count < 3) { map.SetTile(cell, null); removed++; continue; }
            // Resample the existing pixel art and discard only pixels beyond the join.
            // A tight imported sprite rebuilds its mesh around the remaining shape.
            const int scale = 8;
            int width = Mathf.RoundToInt(sprite.rect.width);
            int height = Mathf.RoundToInt(sprite.rect.height);
            var rt = RenderTexture.GetTemporary(sprite.texture.width, sprite.texture.height, 0);
            Graphics.Blit(sprite.texture, rt);
            var previousTarget = RenderTexture.active;
            RenderTexture.active = rt;
            var readable = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            readable.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            readable.Apply();
            RenderTexture.active = previousTarget;
            RenderTexture.ReleaseTemporary(rt);
            var cropped = new Texture2D(width * scale, height * scale, TextureFormat.RGBA32, false);
            for (int py = 0; py < cropped.height; py++)
            for (int px = 0; px < cropped.width; px++)
            {
                var local = (new Vector2((px + .5f) / scale, (py + .5f) / scale) - sprite.pivot) / sprite.pixelsPerUnit;
                float h = Height(local);
                var colour = h >= bottom && h <= top
                    ? readable.GetPixel((int)sprite.rect.x + px / scale, (int)sprite.rect.y + py / scale)
                    : Color.clear;
                cropped.SetPixel(px, py, colour);
            }
            cropped.Apply();
            string stem = Folder + "/Cut_" + cell.x + "_" + cell.y;
            string png = stem + ".png";
            System.IO.File.WriteAllBytes(png, cropped.EncodeToPNG());
            Object.DestroyImmediate(cropped);
            Object.DestroyImmediate(readable);
            AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(png);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = sprite.pixelsPerUnit * scale;
            importer.spritePivot = sprite.pivot / sprite.rect.size;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            string path = stem + ".asset";
            var cutTile = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (cutTile == null)
            {
                cutTile = ScriptableObject.CreateInstance<Tile>();
                AssetDatabase.CreateAsset(cutTile, path);
            }
            cutTile.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(png);
            cutTile.color = tile.color;
            cutTile.colliderType = Tile.ColliderType.None;
            cutTile.flags = TileFlags.None;
            EditorUtility.SetDirty(cutTile);
            map.SetTile(cell, cutTile);
            map.SetTransformMatrix(cell, matrix);
            cuts++;
        }
        AssetDatabase.SaveAssets();
        map.RefreshAllTiles();
        Debug.Log("[StairCut] clipped tiles=" + cuts + " removed tiles=" + removed);
    }

    static List<Vector2> Clip(List<Vector2> input, System.Func<Vector2, float> distance)
    {
        var output = new List<Vector2>();
        if (input.Count == 0) return output;
        var previous = input[input.Count - 1];
        float a = distance(previous);
        foreach (var point in input)
        {
            float b = distance(point);
            if ((a >= 0) != (b >= 0))
                output.Add(Vector2.LerpUnclamped(previous, point, a / (a - b)));
            if (b >= 0) output.Add(point);
            previous = point;
            a = b;
        }
        return output;
    }
}
