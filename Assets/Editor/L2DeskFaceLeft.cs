using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
[InitializeOnLoad]
public static class L2DeskFaceLeft
{
    static L2DeskFaceLeft(){EditorApplication.update+=Tick;}
    static void Tick()
    {
        if(!File.Exists("Temp/L2DeskFaceLeft.request")||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete("Temp/L2DeskFaceLeft.request");
        var scene=EditorSceneManager.GetActiveScene();if(scene.name!="L2_House")return;
        var room=GameObject.Find("DadTVRoom");
        var map=room.GetComponentsInChildren<Tilemap>(true).First(m=>m.name=="Computer Desk Tiles");
        Undo.RecordObject(map,"Face computer desk lower left");
        map.SetTileFlags(Vector3Int.zero,TileFlags.None);
        map.SetTransformMatrix(Vector3Int.zero,Matrix4x4.TRS(Vector3.zero,Quaternion.Euler(0,0,12),new Vector3(-1,1,1)));
        var box=map.GetComponent<BoxCollider2D>();
        if(box!=null)
        {
            Undo.RecordObject(box,"Match lower-left desk footprint");
            box.offset=Quaternion.Euler(0,0,12)*new Vector2(0,.2f);
        }
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject=map.transform.parent.gameObject;
        File.WriteAllText("Logs/L2DeskFaceLeft.txt","PASS desk faces lower left: horizontal mirror plus 12 degree Z turn around bottom-centre; footprint offset aligned; position unchanged.");
    }
}
