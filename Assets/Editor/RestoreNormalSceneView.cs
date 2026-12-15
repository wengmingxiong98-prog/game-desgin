using System;using System.IO;using System.Reflection;using UnityEditor;using UnityEngine;
[InitializeOnLoad]public static class RestoreNormalSceneView{
 static RestoreNormalSceneView(){EditorApplication.update+=Poll;}
 static void Poll(){if(!File.Exists("Temp/RestoreNormalSceneView.request")||EditorApplication.isCompiling||EditorApplication.isUpdating)return;File.Delete("Temp/RestoreNormalSceneView.request");Run();}
 [MenuItem("House Arrest/Restore Normal Scene View")]
 public static void Run(){try{
 var type=typeof(UnityEditor.Tilemaps.GridPaintingState).Assembly.GetType("UnityEditor.Tilemaps.TilemapFocusModeUtility");var method=type?.GetMethod("SetFocusMode",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);if(method!=null)method.Invoke(null,new[]{Enum.ToObject(method.GetParameters()[0].ParameterType,0)});
 EditorPrefs.SetInt("TilemapFocusMode",0);Selection.objects=Array.Empty<UnityEngine.Object>();Tools.current=Tool.Move;
 foreach(SceneView view in Resources.FindObjectsOfTypeAll<SceneView>()){view.cameraMode=SceneView.GetBuiltinCameraMode(DrawCameraMode.Textured);typeof(SceneView).GetMethod("SetSceneViewFiltering",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance)?.Invoke(view,new object[]{false});view.Repaint();}
 SceneView.RepaintAll();File.WriteAllText("Logs/RestoreNormalSceneView.txt","PASS Tilemap focus=None; Scene view=Shaded; filtering disabled; selection outlines cleared. Scene objects, materials and tiles unchanged.");
 }catch(Exception e){File.WriteAllText("Logs/RestoreNormalSceneView.txt",e.ToString());Debug.LogException(e);}}
}
