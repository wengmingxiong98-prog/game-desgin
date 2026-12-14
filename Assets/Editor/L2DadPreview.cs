using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class L2DadPreview
{
    const string Request = "Temp/L2DadPreview.request";
    static L2DadAI dad;
    static Camera camera;
    static L2DadPreview() { EditorApplication.update += Tick; }
    [MenuItem("House Arrest/L2/Preview Dad Routine")]
    public static void Open()
    {
        if (UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().name != "L2_House") return;
        SessionState.SetBool("L2DadPreview", true);
        if (!EditorApplication.isPlaying) EditorApplication.EnterPlaymode();
    }
    static void Tick()
    {
        if (File.Exists(Request) && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete(Request); Open();
        }
        if (!EditorApplication.isPlaying) { dad=null; camera=null; return; }
        if (!SessionState.GetBool("L2DadPreview", false)) return;
        if (dad==null)
        {
            dad=Object.FindFirstObjectByType<L2DadAI>();
            if (dad==null || string.IsNullOrEmpty(dad.Floor)) { dad=null; return; }
            L2Floors.Set(dad.Floor);
            camera=Camera.main;
            foreach(var component in camera.GetComponents<MonoBehaviour>()) component.enabled=false;
            camera.orthographic=true; camera.orthographicSize=4.5f;
            dad.viewDistance=0; dad.catchDistance=0; dad.showViewCone=false;
            dad.PlaceForTest(dad.sofaSpot.position,L2DadAI.State.WatchTV,12);
            var cone=dad.GetComponent<LineRenderer>(); if(cone!=null) cone.enabled=false;
            EditorApplication.playModeStateChanged += Reset;
            var type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            EditorWindow.GetWindow(type).Focus();
        }
        if (camera!=null) camera.transform.position=new Vector3(dad.transform.position.x,dad.transform.position.y+1.5f,-10);
    }
    static void Reset(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.ExitingPlayMode)return;
        SessionState.SetBool("L2DadPreview",false);
        EditorApplication.playModeStateChanged-=Reset;
    }
}
