using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Cinemachine;
using Object = UnityEngine.Object;

// Imports only Base Map Made (4982a5f); L3 assets and scripts are not used.
public static class L2BaseMapIntegration
{
    const string Target = "Assets/Scenes/L2_House.unity";
    struct Room { public string oldName, floor; public Rect oldRect, target; public Room(string n,string f,Rect a,Rect b){oldName=n;floor=f;oldRect=a;target=b;} }
    static Rect R(float x,float y,float w,float h)=>new Rect(x,y,w,h);
    static readonly Room[] Rooms = {
        new Room("Bathroom1F","GF",R(0,-14,10,14),R(25,9,8,9)),
        new Room("Kitchen","GF",R(0,-28,10,14),R(25,-1,8,9)),
        new Room("StairNook1F","GF",R(0,-40,10,12),R(25,-9,8,7)),
        new Room("Foyer","GF",R(10,-40,8,40),R(35,-9,7,27)),
        new Room("Living","GF",R(18,-28,16,28),R(42,-9,13,27)),
        new Room("Backyard_1","GF",R(34,-37,9,23),R(56,-19,8,26)),
        new Room("Backyard_2","GF",R(22,-37,12,9),R(45,-19,10,8)),
        new Room("ParentsRoom","1F",R(60,-14,14,14),R(-21,6,14,11)),
        new Room("Bathroom2F","1F",R(60,-28,14,14),R(-13,-2,6,7)),
        new Room("StairNook2F","1F",R(60,-40,14,12),R(-5,-10,6,7)),
        new Room("Hallway","1F",R(74,-40,8,40),R(-5,-10,6,27)),
        new Room("AliceRoom","1F",R(82,-16,12,16),R(3,8,10,9)),
        new Room("Study","1F",R(82,-26,12,10),R(3,0,10,7)),
        new Room("Bedroom","1F",R(82,-40,12,14),R(3,-10,10,8))
    };
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static Room RoomFor(Vector2 p,string floor)=>Rooms.Where(r=>r.floor==floor).OrderBy(r=>r.oldRect.Contains(p)?-1:Vector2.Distance(p,new Vector2(Mathf.Clamp(p.x,r.oldRect.xMin,r.oldRect.xMax),Mathf.Clamp(p.y,r.oldRect.yMin,r.oldRect.yMax)))).First();
    static Vector3 Position(Vector3 p,Room r,Transform floor){var u=(p.x-r.oldRect.xMin)/r.oldRect.width;var v=(p.y-r.oldRect.yMin)/r.oldRect.height;return floor.TransformPoint(new Vector3(r.target.xMin+u*r.target.width,r.target.yMin+v*r.target.height,p.z));}
    static void Move(GameObject g,Scene s){g.transform.SetParent(null,true);SceneManager.MoveGameObjectToScene(g,s);}
    [MenuItem("House Arrest/L2/Integrate Base Map Only (4982a5f)")]
    public static void Run()
    {
        var old=EditorSceneManager.OpenScene(Target);
        if(old.GetRootGameObjects().Any(g=>g.name=="1F"))throw new Exception("Base map already integrated. Restore the saved pre-integration scene to repeat this conversion.");
        var oldPlayer=All<PlayerMovement>(old).Single(m=>m.name=="L2_Player_Alex").gameObject;
        var oldDoors=All<DoorController>(old);
        var oldFloors=All<Transform>(old).Where(t=>t.name=="Floor_1F"||t.name=="Floor_2F").ToArray();
        var source=EditorSceneManager.OpenScene("Assets/Scenes/Base.unity",OpenSceneMode.Additive);
        // Older local Base scenes have the two root labels reversed.
        var roots = source.GetRootGameObjects();
        var kitchenFloor = roots.Single(g => g.transform.Find("Kitchen") != null);
        var bedroomFloor = roots.Single(g => g.transform.Find("PlayerRoom") != null);
        kitchenFloor.name = "GF";
        bedroomFloor.name = "1F";
        var sourcePlayer=All<PlayerMovement>(source).Single();var spawn=sourcePlayer.transform.position;
        Object.DestroyImmediate(sourcePlayer.gameObject);
        foreach(var c in source.GetRootGameObjects().Where(g=>g.GetComponent<Camera>()||g.GetComponent<CinemachineCamera>()).ToArray())Object.DestroyImmediate(c);
        foreach(var root in old.GetRootGameObjects().Where(g=>g.GetComponent<Camera>()||g.GetComponent<CinemachineCamera>()).ToArray())Move(root,source);
        Move(oldPlayer,source);oldPlayer.transform.position=spawn;
        var renderer=oldPlayer.GetComponent<SpriteRenderer>(); if(renderer)renderer.sortingOrder=5;
        foreach(var r in oldPlayer.GetComponentsInChildren<SpriteRenderer>())r.sortingOrder=r.name=="Shadow"?0:5;
        var srcDoors=All<DoorController>(source);
        // Nightstand contains an accidental duplicate of the public bathroom door.
        foreach(var d in srcDoors.Where(d=>d.transform.parent.parent.name=="Nightstand").ToArray())Object.DestroyImmediate(d.gameObject);
        srcDoors=All<DoorController>(source);
        var centres=new Dictionary<string,Vector2>{
            {"PlayerRoom",new Vector2(2,-5.5f)},{"StudyRoom",new Vector2(2,3.5f)},
            {"AliceRoom",new Vector2(2,12.5f)},{"MainBedRoom",new Vector2(-6,9.5f)},
            {"PublicWashroom",new Vector2(-6,1.5f)},{"WashRoom",new Vector2(34,15)},
            {"Kitchen",new Vector2(34,5)},{"yard",new Vector2(56,-3)}
        };
        var oldNames=new Dictionary<string,string>{{"AliceRoom","Door_AliceRoom"},{"MainBedRoom","Door_ParentsRoom"},{"PublicWashroom","Door_Bathroom2F"},{"WashRoom","Door_Bathroom1F"},{"yard","Door_Backyard"}};
        foreach(var d in srcDoors){
            string room=d.transform.parent.parent.name;var floor=d.transform.root;
            if(oldNames.TryGetValue(room,out var prefix)){
                var previous=oldDoors.Single(o=>o.name.StartsWith(prefix));d.name=previous.name;d.isLocked=previous.isLocked;d.requiredItem=previous.requiredItem;
            }else{d.name="Door_"+room;d.isLocked=false;d.requiredItem="";}
            FitDoor(d,floor.TransformPoint(centres[room]),false);
        }
        var front=oldDoors.Single(d=>d.name.StartsWith("Door_Front"));Move(front.gameObject,source);
        var downstairs=source.GetRootGameObjects().Single(g=>g.name=="GF").transform;
        front.transform.SetParent(downstairs,true);FitDoor(front,downstairs.TransformPoint(new Vector3(40.5f,18.5f)),true);
        // The locked front door occupies the opening; a second invisible barrier beyond it prevents leaving the map.
        var air=downstairs.Find("AirWall").GetComponent<Tilemap>();var wallTile=air.GetTile(new Vector3Int(40,18));
        for(int x=39;x<=41;x++){air.SetTile(new Vector3Int(x,18),null);air.SetTile(new Vector3Int(x,19),wallTile);}
        foreach(var f in oldFloors){
            string level=f.name=="Floor_2F"?"1F":"GF";
            var dest=source.GetRootGameObjects().Single(g=>g.name==level).transform;
            var content=new GameObject("L2_Content");SceneManager.MoveGameObjectToScene(content,source);content.transform.SetParent(dest,false);
            foreach(var group in f.Cast<Transform>().Where(t=>new[]{"Items","Interactables","HidingSpots","Markers","Waypoints_Dad","Waypoints_Mom","Zones","Rooms","Furniture","Decor"}.Contains(t.name)).ToArray()){
                foreach(var child in group.Cast<Transform>().ToArray()){
                    var room=RoomFor(child.position,level);
                    if(group.name=="Rooms"){
                        room=Rooms.Single(r=>child.name=="Room_"+r.oldName);child.position=dest.TransformPoint(room.target.center);
                        var box=child.GetComponent<BoxCollider2D>();if(box)box.size=room.target.size;
                    }else child.position=Position(child.position,room,dest);
                    // The new base already furnishes the player's bedroom; retain L2 items and interaction markers there.
                    if(room.oldName=="Bedroom"&&(group.name=="Furniture"||group.name=="Decor")){Object.DestroyImmediate(child.gameObject);continue;}
                    if(room.oldName=="Bedroom"&&group.name=="HidingSpots")foreach(var sr in child.GetComponentsInChildren<SpriteRenderer>())sr.enabled=false;
                    foreach(var sr in child.GetComponentsInChildren<SpriteRenderer>())sr.sortingOrder=group.name=="Items"?6:2;
                }
                Move(group.gameObject,source);group.SetParent(content.transform,true);
            }
        }
        // Spawn belongs to the new bedroom, rather than the previous map's coordinates.
        foreach(var t in All<Transform>(source).Where(t=>t.name.StartsWith("PlayerSpawn")))t.position=spawn;
        AlignBedroomItems(source);
        foreach(var map in All<Tilemap>(source)){
            bool nonSolid=Ancestors(map.transform).Any(t=>t.name.Trim()=="Non-Collision");
            if(nonSolid)foreach(var col in map.GetComponents<Collider2D>())col.enabled=false;
            if(map.name=="AirWall"){
                map.GetComponent<TilemapRenderer>().enabled=false;
                var rb=map.GetComponent<Rigidbody2D>();if(rb==null)rb=map.gameObject.AddComponent<Rigidbody2D>();rb.bodyType=RigidbodyType2D.Static;
                var tc=map.GetComponent<TilemapCollider2D>();tc.compositeOperation=Collider2D.CompositeOperation.Merge;
                var cc=map.GetComponent<CompositeCollider2D>();if(cc==null)cc=map.gameObject.AddComponent<CompositeCollider2D>();cc.geometryType=CompositeCollider2D.GeometryType.Polygons;
                var refresh=map.GetComponent<WallCollisionRefresh>();if(refresh==null)refresh=map.gameObject.AddComponent<WallCollisionRefresh>();refresh.Rebuild();
            }
        }
        var cam=All<Camera>(source).Single();cam.transform.position=spawn+Vector3.back*10;
        var rig=All<CinemachineCamera>(source).Single();rig.Follow=oldPlayer.transform;rig.transform.position=spawn+Vector3.back*10;
        foreach(var c in All<Component>(source))if(c!=null&&PrefabUtility.IsPartOfPrefabInstance(c))PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        EditorSceneManager.CloseScene(old,true);SceneManager.SetActiveScene(source);
        EditorSceneManager.SaveScene(source,Target);AssetDatabase.SaveAssets();
        Validate();Debug.Log("[L2Base] SAVED Base Map 4982a5f integrated into L2_House; old L2 content retained; L3 excluded.");
    }
    static void AlignBedroomItems(Scene scene){
        var floor=scene.GetRootGameObjects().Single(g=>g.name=="1F").transform;
        foreach(var t in All<Transform>(scene)){
            if(t.name.StartsWith("SafeBox_UnderBed"))t.position=floor.TransformPoint(new Vector3(12,-9.8f,0));
            if(t.name.StartsWith("Item_Bedsheet")){t.position=floor.TransformPoint(new Vector3(12,-9.2f,0));foreach(var sr in t.GetComponentsInChildren<SpriteRenderer>())sr.sortingOrder=12;}
        }
    }
    [MenuItem("House Arrest/L2/Align L2 Items With Base Bedroom")]
    public static void RepairBedroomItems(){var scene=EditorSceneManager.OpenScene(Target);AlignBedroomItems(scene);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();}
    static IEnumerable<Transform> Ancestors(Transform t){while(t!=null){yield return t;t=t.parent;}}
    public static void RefitSavedDoors()
    {
        var scene = EditorSceneManager.OpenScene(Target);
        foreach (var door in All<DoorController>(scene))
        {
            var collider = (BoxCollider2D)door.solidCollider;
            var centre = door.transform.TransformPoint(collider.offset);
            FitDoor(door, centre, door.name.StartsWith("Door_Front"));
            foreach (var component in door.GetComponents<Component>())
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        Validate();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save the fitted Level 2 doors.");
        L2BaseMapVerification.Run();
    }

    static void FitDoor(DoorController door, Vector3 centre, bool horizontal)
    {
        float span = 3f;
        if (!horizontal)
        {
            var air = door.transform.root.Find("AirWall").GetComponent<Tilemap>();
            var right = air.WorldToCell(centre + Vector3.right * .05f);
            var left = air.WorldToCell(centre - Vector3.right * .05f);
            bool IsJamb(int row) =>
                air.HasTile(new Vector3Int(left.x, row, left.z)) ||
                air.HasTile(new Vector3Int(right.x, row, right.z));

            int first = right.y;
            int last = right.y;
            if (IsJamb(first))
                throw new InvalidOperationException("Door centre intersects a wall: " + door.name);
            var bounds = air.cellBounds;
            while (first > bounds.yMin && !IsJamb(first - 1)) first--;
            while (last < bounds.yMax - 1 && !IsJamb(last + 1)) last++;
            if (!IsJamb(first - 1) || !IsJamb(last + 1))
                throw new InvalidOperationException("Could not find both jambs: " + door.name);

            float bottom = air.CellToWorld(new Vector3Int(right.x, first, right.z)).y;
            float top = air.CellToWorld(new Vector3Int(right.x, last + 1, right.z)).y;
            centre.y = (bottom + top) * .5f;
            span = top - bottom;
        }

        bool wasOpen = door.isOpen;
        var renderer = door.GetComponent<SpriteRenderer>();
        renderer.sprite = door.closedSprite;
        door.transform.rotation = Quaternion.Euler(0, 0, horizontal ? 90 : 0);
        // Only the span across the opening changes. Keep the original leaf thickness.
        door.transform.localScale = new Vector3(2, span / door.closedSprite.bounds.size.y, 1);
        door.transform.position += centre - renderer.bounds.center;
        if (Mathf.Abs((horizontal ? renderer.bounds.size.x : renderer.bounds.size.y) - span) > .01f)
            throw new InvalidOperationException("Door sprite does not match opening: " + door.name);

        float scaleX = Mathf.Abs(door.transform.lossyScale.x);
        float scaleY = Mathf.Abs(door.transform.lossyScale.y);
        var solid = (BoxCollider2D)door.solidCollider;
        solid.offset = door.closedSprite.bounds.center;
        solid.size = new Vector2(.45f / scaleX, span / scaleY);
        solid.enabled = !wasOpen;
        foreach (var trigger in door.GetComponents<BoxCollider2D>().Where(c => c.isTrigger))
        {
            trigger.offset = solid.offset;
            trigger.size = new Vector2(4f / scaleX, (span + 2f) / scaleY);
        }
        renderer.sprite = wasOpen ? door.openSprite : door.closedSprite;
        renderer.sortingOrder = 6;
        Debug.Log("[L2DoorFit] " + door.name + " opening span=" + span);
    }
    public static void Validate(){
        var s=SceneManager.GetActiveScene();var ts=All<Transform>(s);
        if(!s.GetRootGameObjects().Any(g=>g.name=="1F")||!s.GetRootGameObjects().Any(g=>g.name=="GF"))throw new Exception("Base floors missing");
        if(All<PlayerMovement>(s).Length!=1||All<Camera>(s).Length!=1||All<CinemachineCamera>(s).Length!=1)throw new Exception("Player/camera duplicate or missing");
        if(All<DoorController>(s).Length!=9)throw new Exception("Expected 8 base room doors plus L2 front door");
        if(!ts.Any(t=>t.name.StartsWith("Item_Hanger_01"))||!ts.Any(t=>t.name.StartsWith("SafeBox_UnderBed")))throw new Exception("L2 interaction content missing");
        foreach(var go in ts){if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go.gameObject)>0)throw new Exception("Missing script: "+go.name);}
        foreach(var c in All<MonoBehaviour>(s))if(c!=null&&c.GetType().Name.StartsWith("L3_"))throw new Exception("L3 script was imported");
        foreach(var a in All<Tilemap>(s).Where(t=>t.name=="AirWall"))if(a.GetComponent<TilemapRenderer>().enabled||a.GetComponent<CompositeCollider2D>().pathCount==0)throw new Exception("Boundary invisible/solid verification failed");
        Debug.Log("[L2Base] PASS: map roots, one Alex, follow camera, nine doors, L2 items, hidden solid boundaries, no missing scripts, no L3 scripts.");
    }
}
