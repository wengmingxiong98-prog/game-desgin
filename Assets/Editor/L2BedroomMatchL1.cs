using System;using System.IO;using System.Linq;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.Tilemaps;
[InitializeOnLoad]public static class L2BedroomMatchL1{
 [Serializable]class Plan{public Map[] maps;}[Serializable]class Map{public string id;public Cell[] cells;}[Serializable]class Cell{public int x,y,z;public string guid;}
 static L2BedroomMatchL1(){EditorApplication.update+=Poll;}
 static void Poll(){if(!File.Exists("Temp/L2BedroomUIApply.request")||EditorApplication.isCompiling||EditorApplication.isUpdating)return;if(EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}File.Delete("Temp/L2BedroomUIApply.request");try{Run();}catch(Exception e){File.WriteAllText("Logs/L2BedroomMatchL1.txt",e.ToString());Debug.LogException(e);}}
 public static void Run(){var scene=EditorSceneManager.GetActiveScene();if(scene.name!="L2_House")throw new Exception("Open Level2 first");var room=GameObject.Find("1F").transform.Find("PlayerRoom");var maps=room.GetComponentsInChildren<Tilemap>(true);var names=new[]{"Decorations-High","Furnitures-Low","Decorations-Low","Furnitures-High"};var plan=JsonUtility.FromJson<Plan>(File.ReadAllText("Assets/Editor/L1BedroomReference.json"));int total=0;
 for(int i=0;i<plan.maps.Length;i++){var map=maps.Single(m=>m.name==names[i]);Undo.RecordObject(map,"Match Level1 bedroom furnishing tiles");map.ClearAllTiles();foreach(var cell in plan.maps[i].cells){if(string.IsNullOrEmpty(cell.guid))continue;var tile=AssetDatabase.LoadAssetAtPath<TileBase>(AssetDatabase.GUIDToAssetPath(cell.guid));if(tile==null)throw new Exception("Missing tile "+cell.guid);map.SetTile(new Vector3Int(cell.x,cell.y,cell.z),tile);total++;}}
 var closet=room.Find("HidingSpot_Wardrobe");if(closet==null){var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Interactables/HidingSpot_Wardrobe.prefab");closet=((GameObject)PrefabUtility.InstantiatePrefab(prefab,room)).transform;Undo.RegisterCreatedObjectUndo(closet.gameObject,"Add reference wardrobe prefab");}Undo.RecordObject(closet,"Match reference wardrobe location");closet.localPosition=new Vector3(11.945417f,-1.4567463f,0);closet.localRotation=Quaternion.identity;closet.localScale=Vector3.one;foreach(var sr in closet.GetComponentsInChildren<SpriteRenderer>())sr.sortingOrder=12;if(closet.GetComponent<L2BedroomWardrobeInput>()==null)Undo.AddComponent<L2BedroomWardrobeInput>(closet.gameObject);
 var craft=UnityEngine.Object.FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(p=>p.Kind==L2RoutePoint.Action.Craft);Undo.RecordObject(craft.transform,"Align existing L2 crafting interaction to reference desk");craft.transform.position=room.TransformPoint(new Vector3(5.49f,-2.19f,0));
 
 if (!closet.GetComponent<SearchContainer>())
 {
     var container = Undo.AddComponent<SearchContainer>(closet.gameObject);
     var so = new SerializedObject(container);
     so.FindProperty("containerName").stringValue = "Wardrobe";
     so.FindProperty("initializeWithHangers").boolValue = true;
     so.FindProperty("interactPoint").objectReferenceValue = closet.Find("InteractPoint");
     so.ApplyModifiedProperties();
 }
 if (!closet.GetComponent<L2BedroomWardrobeInput>()) Undo.AddComponent<L2BedroomWardrobeInput>(closet.gameObject);
 var player=UnityEngine.Object.FindFirstObjectByType<L2FrontDoorRoute>();if(player.GetComponent<L2BedroomInventory>()==null)Undo.AddComponent<L2BedroomInventory>(player.gameObject);
 foreach(var point in UnityEngine.Object.FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(point.Kind==L2RoutePoint.Action.Hanger){Undo.RecordObject(point.gameObject,"Use wardrobe search instead of loose hanger marker");point.gameObject.SetActive(false);}
Physics2D.SyncTransforms();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();File.WriteAllText("Logs/L2BedroomMatchL1.txt",$"PASS {total} reference tiles matched across four bedroom maps; static closet replaced with original wardrobe prefab at Level1 local position; existing L2 crafting action moved to Level1 desk. Level1-style wardrobe loot UI and four-slot backpack connected to L2 route state; loose hanger disabled. Bedroom bounds/walls and other rooms retained.");Selection.activeGameObject=room.gameObject;SceneView.lastActiveSceneView?.Frame(new Bounds(room.TransformPoint(new Vector3(7.5f,-5,0)),new Vector3(15,15,1)),false);
 }
}


