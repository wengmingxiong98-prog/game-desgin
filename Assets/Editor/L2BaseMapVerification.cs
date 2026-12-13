using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Tilemaps;
public static class L2BaseMapVerification {
 static void Check(bool ok,string m){if(!ok)throw new Exception(m);Debug.Log("[L2BaseTest] PASS "+m);}
 public static void Run(){
  var scene=EditorSceneManager.OpenScene("Assets/Scenes/L2_House.unity");L2BaseMapIntegration.Validate();
  var all=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
  var player=all.Single(t=>t.name=="L2_Player_Alex");var body=player.GetComponent<Rigidbody2D>();var capsule=player.GetComponent<CapsuleCollider2D>();
  Physics2D.SyncTransforms();Vector2 offset=(Vector2)capsule.bounds.center-body.position;var previous=Physics2D.simulationMode;Physics2D.simulationMode=SimulationMode2D.Script;
  try{
   var ground=scene.GetRootGameObjects().Single(g=>g.name=="GF").transform.Find("Ground").GetComponent<Tilemap>();
   Check(ground.HasTile(ground.WorldToCell(player.position)),"Player spawn is on the new bedroom floor");
   foreach(var door in all.Select(t=>t.GetComponent<DoorController>()).Where(d=>d!=null)){
    bool open=door.isOpen;var centre=(Vector2)door.solidCollider.bounds.center;bool front=door.name.StartsWith("Door_Front");var normal=front?Vector2.up:Vector2.right;
    void Reset(){body.position=centre-normal*2.2f-offset;body.linearVelocity=Vector2.zero;Physics2D.SyncTransforms();}
    void Walk(){for(int i=0;i<70;i++){body.linearVelocity=normal*3;Physics2D.Simulate(.02f);}body.linearVelocity=Vector2.zero;Physics2D.SyncTransforms();}
    door.isOpen=false;door.ApplyDoorState();Reset();Walk();
    float closed=Vector2.Dot((Vector2)capsule.bounds.center-centre,normal);Check(closed<0,"Closed door stops Alex: "+door.name+" distance="+closed);
    if(!front){door.isOpen=true;door.ApplyDoorState();Reset();Walk();float crossed=Vector2.Dot((Vector2)capsule.bounds.center-centre,normal);Check(crossed>.3f,"Open doorway crosses without wall obstruction: "+door.name+" distance="+crossed);}
    door.isOpen=open;door.ApplyDoorState();
   }
   foreach(var floor in scene.GetRootGameObjects().Where(g=>g.name=="GF"||g.name=="1F")){
    var wall=floor.transform.Find("AirWall").GetComponent<Tilemap>();var composite=wall.GetComponent<CompositeCollider2D>();Check(composite.pathCount>0,"Solid merged collision exists on "+floor.name);
    // The lowest perimeter row is continuous on both floors.
    wall.CompressBounds();int y=wall.cellBounds.yMin;var cells=wall.cellBounds.allPositionsWithin;Vector3Int selected=default;bool found=false;
    foreach(var c in cells)if(c.y==y&&wall.HasTile(c)&&!wall.HasTile(c+Vector3Int.up)&&!wall.HasTile(c+Vector3Int.up*2)&&!wall.HasTile(c+Vector3Int.up+Vector3Int.left)&&!wall.HasTile(c+Vector3Int.up+Vector3Int.right)){selected=c;found=true;break;}
    Check(found,"Boundary sample found on "+floor.name);var edge=(Vector2)wall.GetCellCenterWorld(selected);body.position=edge+Vector2.up*2-offset;Physics2D.SyncTransforms();
    for(int i=0;i<90;i++){body.linearVelocity=Vector2.down*3;Physics2D.Simulate(.02f);}Physics2D.SyncTransforms();Check(capsule.bounds.center.y>edge.y,"Player cannot leave floor into black area: "+floor.name);
   }
   Check(all.Count(t=>t.name=="L2_Content")==2,"Both floors retain second-level content groups");
   Check(!AssetDatabase.FindAssets("L3_",new[]{"Assets"}).Any(),"No third-level assets imported");
  }finally{Physics2D.simulationMode=previous;}
  Debug.Log("[L2BaseTest] ALL CHECKS PASSED (unsaved physics test)");
 }
}
