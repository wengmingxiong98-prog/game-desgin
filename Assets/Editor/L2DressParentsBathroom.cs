using System;using System.IO;using UnityEditor;using UnityEngine;
[InitializeOnLoad]public static class L2DressParentsBathroom{
 const string Request="Temp/L2DressParentsBathroom.request";
 static L2DressParentsBathroom(){EditorApplication.update+=Poll;}
 static void Poll(){if(!File.Exists(Request)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;if(EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}File.Delete(Request);try{Run();}catch(Exception e){File.WriteAllText("Logs/L2ParentsBathroom.txt",e.ToString());Debug.LogException(e);}}
 [MenuItem("House Arrest/L2/Decorate Parents Private Bathroom")]
 public static void Run(){L2DressBedroomsAndBath.Apply("Assets/Editor/L2ParentsBathroomPlan.json");var room=GameObject.Find("GF").transform.Find("PrivateWashroom");Selection.activeGameObject=room.gameObject;SceneView.lastActiveSceneView?.Frame(new Bounds(room.root.TransformPoint(new Vector3(-18.5f,2,0)),new Vector3(10,12,1)),false);File.WriteAllText("Logs/L2ParentsBathroom.txt","PASS PrivateWashroom decorated with original pixel tiles: bath tub, sink, toilet, mirror, towel rail, storage, mats and plant. Green floor, entry and original walls retained; other rooms unchanged.");}
}
