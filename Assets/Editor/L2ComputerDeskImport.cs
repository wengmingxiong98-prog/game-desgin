using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

[InitializeOnLoad]
public static class L2ComputerDeskImport
{
    const string Image="Assets/Art/L2/UserProvided/ComputerDesk.png";
    const string TilePath="Assets/Art/L2/UserProvided/ComputerDeskTile.asset";
    const string Request="Temp/L2ComputerDeskImport.request";
    static L2ComputerDeskImport(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        if(!File.Exists(Request)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Request);
        try{Run();File.WriteAllText("Temp/L2DadPreview.request","");}
        catch(Exception e){File.WriteAllText("Logs/L2ComputerDeskImport.txt",e.ToString());Debug.LogException(e);}
    }
    [MenuItem("House Arrest/L2/Replace Bookcase With Computer Desk")]
    public static void Run()
    {
        var scene=EditorSceneManager.GetActiveScene();if(scene.name!="L2_House"||EditorApplication.isPlaying)return;
        AssetDatabase.ImportAsset(Image,ImportAssetOptions.ForceSynchronousImport);
        // Trim transparent padding by sprite slicing, preserving the PNG pixels and alpha.
        var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);texture.LoadImage(File.ReadAllBytes(Image));
        var pixels=texture.GetPixels32();int minX=texture.width,minY=texture.height,maxX=0,maxY=0;
        for(int y=0;y<texture.height;y++)for(int x=0;x<texture.width;x++)if(pixels[y*texture.width+x].a>12)
        {minX=Mathf.Min(minX,x);minY=Mathf.Min(minY,y);maxX=Mathf.Max(maxX,x);maxY=Mathf.Max(maxY,y);}
        var rect=new Rect(minX,minY,maxX-minX+1,maxY-minY+1);
        UnityEngine.Object.DestroyImmediate(texture);
        var importer=(TextureImporter)AssetImporter.GetAtPath(Image);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;
        importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.filterMode=FilterMode.Bilinear;
        importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=2048;
        importer.spritePixelsPerUnit=rect.width/1.7f;
#pragma warning disable 618
        importer.spritesheet=new[]{new SpriteMetaData{name="ComputerDesk",rect=rect,alignment=(int)SpriteAlignment.Custom,pivot=new Vector2(.5f,0)}};
#pragma warning restore 618
        importer.SaveAndReimport();
        var sprite=AssetDatabase.LoadAllAssetsAtPath(Image).OfType<Sprite>().First(s=>s.name=="ComputerDesk");
        var room=GameObject.Find("DadTVRoom").transform;var decor=room.Find("TV Room Decoration");
        var book=decor.Find("Bookcase Grid");var bounds=book.GetComponentInChildren<TilemapRenderer>(true).bounds;
        Undo.RecordObject(book.gameObject,"Replace bookcase drawing");book.gameObject.SetActive(false);
        var previous=decor.Find("Computer Desk Grid");if(previous!=null)Undo.DestroyObjectImmediate(previous.gameObject);
        var grid=new GameObject("Computer Desk Grid",typeof(Grid));grid.transform.SetParent(decor,false);grid.transform.position=new Vector3(bounds.center.x,bounds.min.y,0);
        Undo.RegisterCreatedObjectUndo(grid,"Place computer desk tilemap");
        var go=new GameObject("Computer Desk Tiles",typeof(Tilemap),typeof(TilemapRenderer));go.transform.SetParent(grid.transform,false);
        var map=go.GetComponent<Tilemap>();map.tileAnchor=Vector3.zero;
        go.GetComponent<TilemapRenderer>().sortingOrder=20;
        var tile=AssetDatabase.LoadAssetAtPath<Tile>(TilePath);
        if(tile==null){tile=ScriptableObject.CreateInstance<Tile>();AssetDatabase.CreateAsset(tile,TilePath);}
        tile.sprite=sprite;tile.colliderType=Tile.ColliderType.None;EditorUtility.SetDirty(tile);map.SetTile(Vector3Int.zero,tile);
        var body=go.AddComponent<BoxCollider2D>();body.size=new Vector2(1.45f,.32f);body.offset=new Vector2(0,.2f);
        Physics2D.SyncTransforms();
        // Check the same central passage with the actual player-sized capsule.
        var cap=GameObject.Find("L2_Player_Alex").GetComponent<CapsuleCollider2D>();
        var size=Vector2.Scale(cap.size,new Vector2(Mathf.Abs(cap.transform.lossyScale.x),Mathf.Abs(cap.transform.lossyScale.y)));
        var start=new Vector2(-46,33.6f);var end=new Vector2(-49.6f,33.6f);var direction=end-start;
        var hits=Physics2D.CapsuleCastAll(start,size,cap.direction,0,direction.normalized,direction.magnitude)
            .Where(h=>!h.collider.isTrigger&&L2Floors.CountsOn(h.collider,"1F")&&h.collider.GetComponentInParent<L2FrontDoorRoute>()==null&&h.collider.GetComponentInParent<DoorController>()==null).ToArray();
        if(hits.Length>0)throw new Exception("Desk blocks central passage: "+string.Join(",",hits.Select(h=>h.collider.name)));
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Logs");File.WriteAllText("Logs/L2ComputerDeskImport.txt",$"PASS computer desk sprite imported, transparent alpha, original padding trimmed by sprite rect {rect}; drawn as Tilemap, width 1.7; old bookcase hidden including collider; floor footprint only; actual-player capsule passage clear. Position {grid.transform.position}.");
        Selection.activeGameObject=grid;
    }
}
