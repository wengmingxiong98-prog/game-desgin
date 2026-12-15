using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class L2SharedSystemSetup {
 const string Request="Temp/L2SharedSystemSetup.request";
 static L2SharedSystemSetup(){EditorApplication.update+=Poll;}
 static void Poll(){if(!File.Exists(Request)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
 if(EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}
 File.Delete(Request);try{Run();}catch(Exception e){File.WriteAllText("Logs/L2SharedSystemSetup.txt","FAIL "+e);Debug.LogException(e);}}
 [MenuItem("House Arrest/L2/Connect Shared Search and Crafting")]
 public static void Run(){
 var scene=EditorSceneManager.GetActiveScene();if(scene.name!="L2_House")throw new Exception("Open L2_House first.");
 var player=UnityEngine.Object.FindFirstObjectByType<L2FrontDoorRoute>();if(player==null)throw new Exception("L2 player missing");
 if(!player.GetComponent<PlayerBackpack>())Undo.AddComponent<PlayerBackpack>(player.gameObject);
 if(!player.GetComponent<L2SharedSearchScope>())Undo.AddComponent<L2SharedSearchScope>(player.gameObject);
 foreach(var old in UnityEngine.Object.FindObjectsByType<L2WardrobeLootUI>(FindObjectsInactive.Include,FindObjectsSortMode.None)) {Undo.RecordObject(old.gameObject,"Disable legacy UI");old.gameObject.SetActive(false);}
 var ui=UnityEngine.Object.FindFirstObjectByType<SearchContainerUI>();
 if(ui==null){var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Shared/SearchSystem_UI.prefab"));Undo.RegisterCreatedObjectUndo(go,"Shared L2 UI");ui=go.GetComponent<SearchContainerUI>();go.name="L2 Shared Search and Crafting UI";}
 var crafting=ui.GetComponent<CraftingUI>();var recipeSO=new SerializedObject(crafting);var recipes=recipeSO.FindProperty("recipes");
 for(int i=0;i<recipes.arraySize;i++){var r=recipes.GetArrayElementAtIndex(i);if(r.FindPropertyRelative("result").enumValueIndex!=(int)SearchItemType.LockpickKit)continue;
 r.FindPropertyRelative("displayName").stringValue="强化撬锁套装（螺丝刀保留）";
 var ingredients=r.FindPropertyRelative("ingredients");for(int j=0;j<ingredients.arraySize;j++){var ing=ingredients.GetArrayElementAtIndex(j);ing.FindPropertyRelative("retainAfterCraft").boolValue=ing.FindPropertyRelative("type").enumValueIndex==(int)SearchItemType.Screwdriver;}}
 recipeSO.ApplyModifiedProperties();
 int count=0;
 foreach(var old in UnityEngine.Object.FindObjectsByType<L2WardrobeSearchContainer>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
 var container=old.GetComponent<SearchContainer>();if(container==null){container=Undo.AddComponent<SearchContainer>(old.gameObject);var so=new SerializedObject(container);so.FindProperty("containerName").stringValue="衣柜";so.FindProperty("initializeWithHangers").boolValue=false;so.FindProperty("interactPoint").objectReferenceValue=old.transform.Find("InteractPoint");var slots=so.FindProperty("slots");slots.arraySize=old.Capacity;for(int i=0;i<old.Capacity;i++)slots.GetArrayElementAtIndex(i).enumValueIndex=(int)L2SharedItems.ToShared(old.GetSlot(i));so.ApplyModifiedProperties();}
 Undo.RecordObject(old,"Disable legacy search");old.enabled=false;Prompt(old,old.transform.Find("InteractPoint"),2.2f);count++;}
 foreach(var wardrobe in UnityEngine.Object.FindObjectsByType<Wardrobe>(FindObjectsInactive.Include,FindObjectsSortMode.None)) {
 if(wardrobe.GetComponent<SearchContainer>()==null){var c=Undo.AddComponent<SearchContainer>(wardrobe.gameObject);var so=new SerializedObject(c);so.FindProperty("containerName").stringValue="衣柜";so.FindProperty("initializeWithHangers").boolValue=false;so.FindProperty("interactPoint").objectReferenceValue=wardrobe.transform.Find("InteractPoint");so.ApplyModifiedProperties();}
 if(!wardrobe.GetComponent<L2BedroomWardrobeInput>())Undo.AddComponent<L2BedroomWardrobeInput>(wardrobe.gameObject);
 Prompt(wardrobe,wardrobe.transform.Find("InteractPoint"),2.2f);
 }
 foreach(var point in UnityEngine.Object.FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
 if(point.Kind==L2RoutePoint.Action.Exit||point.Kind==L2RoutePoint.Action.YardExit||point.Kind==L2RoutePoint.Action.Stairs)continue;
 if(point.Kind==L2RoutePoint.Action.Bedsheet && !point.GetComponent<SearchContainer>()){
 var c=Undo.AddComponent<SearchContainer>(point.gameObject);var so=new SerializedObject(c);so.FindProperty("containerName").stringValue="床";so.FindProperty("initializeWithHangers").boolValue=false;so.FindProperty("slots").GetArrayElementAtIndex(0).enumValueIndex=(int)SearchItemType.Bedsheet;so.ApplyModifiedProperties();}
 var circle=point.GetComponent<CircleCollider2D>();Prompt(point,point.transform,circle?circle.radius*Mathf.Max(Mathf.Abs(point.transform.lossyScale.x),Mathf.Abs(point.transform.lossyScale.y))+.4f:2.2f);count++;}
 foreach(var door in UnityEngine.Object.FindObjectsByType<DoorController>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
 if(UnityEngine.Object.FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include,FindObjectsSortMode.None).Any(p=>p.Door==door))continue;
 Prompt(door,null,2.2f);count++;}
 RegisterItems();
 EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
 File.WriteAllText("Logs/L2SharedSystemSetup.txt","PASS: single shared UI, PlayerBackpack, converted wardrobe containers, "+count+" pixel prompts; Level2 tool retained; no map/furniture transforms changed.");
 Selection.activeGameObject=ui.gameObject;
 }
 static void Prompt(Component target,Transform anchor,float range){
 var effect=target.GetComponent<InteractablePromptEffect>();if(effect==null){effect=Undo.AddComponent<InteractablePromptEffect>(target.gameObject);var template=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Shared/InteractablePromptEffect_Pixel.prefab").GetComponent<InteractablePromptEffect>();EditorUtility.CopySerialized(template,effect);}
 var s=new SerializedObject(effect);s.FindProperty("anchor").objectReferenceValue=anchor;s.FindProperty("useTilemapCenter").boolValue=false;s.FindProperty("useTriggerColliderCenter").boolValue=anchor==null;s.FindProperty("detectRange").floatValue=range;s.FindProperty("showE").boolValue=false;s.ApplyModifiedProperties();}
 static Sprite FindIcon(SearchItemType type,string fallback) {
 var kind=type==SearchItemType.Snack?L2RoutePoint.Action.Snack:L2RoutePoint.Action.YardKey;
 var point=UnityEngine.Object.FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(p=>p.Kind==kind);
 if(point!=null){foreach(var r in point.GetComponentsInChildren<SpriteRenderer>(true))if(r.sprite!=null)return r.sprite;
 foreach(var map in point.GetComponentsInChildren<UnityEngine.Tilemaps.Tilemap>(true))foreach(var pos in map.cellBounds.allPositionsWithin)if(map.GetSprite(pos)!=null)return map.GetSprite(pos);}
 return string.IsNullOrEmpty(fallback)?null:AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(fallback));
 }
 static void RegisterItems(){var db=AssetDatabase.LoadAssetAtPath<SearchItemDatabase>("Assets/Resources/SearchItemDatabase.asset");var so=new SerializedObject(db);var entries=so.FindProperty("entries");
 void Add(SearchItemType type,string name,string guid){for(int i=0;i<entries.arraySize;i++)if(entries.GetArrayElementAtIndex(i).FindPropertyRelative("type").enumValueIndex==(int)type)return;int index=entries.arraySize++;var e=entries.GetArrayElementAtIndex(index);e.FindPropertyRelative("type").enumValueIndex=(int)type;e.FindPropertyRelative("displayName").stringValue=name;e.FindPropertyRelative("icon").objectReferenceValue=FindIcon(type,guid);}
 Add(SearchItemType.Snack,"零食","");Add(SearchItemType.YardKey,"后院钥匙","f32037db1d415de47b89ccdc830d4a6a");so.ApplyModifiedProperties();}
}
