#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using HouseArrest.MenuUI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.U2D.Animation;
using Item=SearchItemType;
using Kind=L4Point.Kind;

// Explicit, disposable Play Mode test. Does not save player data or modify the scene asset.
public static class L4PlayCheck
{
    const string Flag="HouseArrest.L4.PendingCheck";
    static int frames;

    static void CheckBoilerRoute(L4Level level)
    {
        var npc=level.director;
        var motor=new ParentMotor2D(npc.GetComponent<Rigidbody2D>(),npc.GetComponent<CapsuleCollider2D>(),new L4WalkGrid(level.ground));
        if (!motor.CanReachForTest(new Vector2(10,-14),new Vector2(1,-44)))
            throw new InvalidOperationException("No A* route from north corridor to boiler room");
        Debug.Log("[L4 test] A* north corridor to boiler room passed");
    }

    [MenuItem("L4 Tools/Check NPC Route")]
    public static void BatchCheckRoute()
    {
        if (Application.isBatchMode)
            EditorSceneManager.OpenScene("Assets/Scenes/L4_Main.unity");
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().name!="L4_Main") return;
        Physics2D.SyncTransforms();
        CheckBoilerRoute(UnityEngine.Object.FindFirstObjectByType<L4Level>());
    }

    [MenuItem("L4 Tools/Test Truck and Nina #&7",false,23)]
    static void RunTruck()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().name!="L4_Main" || SceneManager.GetActiveScene().isDirty) return;
        SessionState.SetBool(Flag+".truck",true);
        Run();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ChooseNina()
    {
        if(SessionState.GetBool(Flag+".truck",false))
            GameSession.selectedCharacter=AssetDatabase.LoadAssetAtPath<CharacterData>("Assets/MenuUI/Data/Characters/Nina.asset");
    }
    [MenuItem("L4 Tools/Play Main Scene #&6",false,22)]
    static void Play()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().name!="L4_Main") return;
        var original=EditorSceneManager.playModeStartScene;
        SessionState.SetString(Flag+".start", original?AssetDatabase.GetAssetPath(original):"");
        EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/L4_Main.unity");
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("L4 Tools/Test Main in Play Mode #&5",false,21)]
    static void Run()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty ||
           SceneManager.GetActiveScene().name!="L4_Main")
        {
            Debug.LogError("[L4 test] Open a saved L4_Main in edit mode.");
            return;
        }
        SessionState.SetBool(Flag,true);
        Play();
    }

    [InitializeOnLoadMethod]
    static void Install()
    {
        EditorApplication.playModeStateChanged-=State;
        EditorApplication.playModeStateChanged+=State;
    }

    static void State(PlayModeStateChange mode)
    {
        if(mode==PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseBool(Flag);
            SessionState.EraseBool(Flag+".truck");
            var path=SessionState.GetString(Flag+".start","-");
            if(path!="-") EditorSceneManager.playModeStartScene=path==""?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            SessionState.EraseString(Flag+".start");
        }
        if(mode!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Flag,false)) return;
        SessionState.EraseBool(Flag);
        frames=0;
        EditorApplication.update+=Tick;
    }

    [MenuItem("L4 Tools/Test Cell Door #&8",false,24)]
    static void RunCell()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty ||
           SceneManager.GetActiveScene().name!="L4_Main") return;
        SessionState.SetBool(Flag+".cell",true);
        Run();
    }

    static System.Collections.IEnumerator CheckCellInput(L4Level l)
    {
        var keyboard=InputSystem.AddDevice<Keyboard>();
        try
        {
            var cell=UnityEngine.Object.FindObjectsByType<L4Point>(FindObjectsSortMode.None)
                .Single(p=>p.kind==Kind.Cell && p.door);
            var rb=l.Player.GetComponent<Rigidbody2D>();
            var cache=typeof(L4Watch).GetField("motor",BindingFlags.NonPublic|BindingFlags.Instance);
            foreach(var npc in new[]{l.director,l.guard})
            {
                cache.SetValue(npc,null);
                npc.Hear(npc.Feet+Vector2.right);
            }
            yield return new WaitForFixedUpdate();
            yield return null;
            Check(cache.GetValue(l.director)!=null && cache.GetValue(l.guard)!=null,"both NPC motors recover");
            rb.position+=cell.Anchor-Vector2.up-l.InteractionFeet;
            Physics2D.SyncTransforms();
            yield return null;
            yield return new WaitForFixedUpdate();
            Check(l.Nearest(false,l.InteractionFeet)==cell,"cell interaction from corridor at "+l.InteractionFeet);
            foreach(float x in new[]{-1f,0f,1f})
                Check(l.Nearest(false,cell.Anchor+new Vector2(x,-1.5f))==cell,"cell approach x="+x);
            Check(l.Bag.TryAddItem(Item.MasterKey,false),"give test master key");
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return null;
            Check(cell.door.IsOpen && !cell.door.IsLocked && !l.Bag.HasItem(Item.MasterKey),"E unlocks cell and consumes key");
            Check(l.cellArt.GetComponent<L4PropController>().CurrentState==L4PropState.Open &&
                  l.cellArt.GetComponentsInChildren<BoxCollider2D>(true).All(box=>!box.enabled) && l.Grid.Walkable(cell.Anchor),"cell art and passage open");
            Check(l.CurrentObjective.StartsWith("Lure the director"),"objective after consuming key: "+l.CurrentObjective);
            yield return new WaitForSeconds(.3f);
            var leaf=l.cellArt.transform.Find("LayeredRig/DoorLeafHinge/DoorLeaf");
            Check(leaf && Quaternion.Angle(leaf.localRotation,Quaternion.identity)>60,"hinged door swings open");
            l.Use(cell);
            yield return null;
            Check(l.CurrentObjective.StartsWith("Reopen"),"objective after closing unlocked door");
            l.Use(cell);
            l.director.GetComponent<Rigidbody2D>().position=cell.Anchor+Vector2.up*2;
            yield return new WaitForFixedUpdate();
            yield return null;
            Physics2D.SyncTransforms();
            l.Use(cell);
            Check(l.director.Trapped && cell.door.IsLocked,"cell relatches from outside");
            yield return new WaitForSeconds(.3f);
            Check(Quaternion.Angle(leaf.localRotation,Quaternion.identity)<1 && l.cellArt.transform.Find("LayeredRig/OuterLatch").GetComponent<SpriteRenderer>().enabled,"closed door and visible bolt");
            Debug.Log("[L4 test] CELL PASS");
        }
        finally { InputSystem.RemoveDevice(keyboard); EditorApplication.ExitPlaymode(); }
    }

    [MenuItem("L4 Tools/Test Catch Inventory #&9",false,25)]
    static void RunCatch()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty ||
           SceneManager.GetActiveScene().name!="L4_Main") return;
        SessionState.SetBool(Flag+".catch",true);
        Run();
    }

    static System.Collections.IEnumerator CheckCatch(L4Level l)
    {
        try
        {
            var points=UnityEngine.Object.FindObjectsByType<L4Point>(FindObjectsSortMode.None);
            var locker=points.First(p=>p.kind==Kind.Uniform);
            var safe=points.First(p=>p.kind==Kind.Safe).contents;
            var closet=points.First(p=>p.label=="Coat closet").contents;
            var bag=l.Bag;
            var hud=LevelHUDBridge.Instance;
            int before=hud.RemainingChances;
            Check(safe.TryAddItem(1,Item.Snack),"safe deposit");
            Check(locker.contents.TryRemoveAt(0,out var uniform) && bag.TryAddItem(uniform,false),"take uniform");
            locker.used=true;
            l.Select(0);
            Check(l.Disguised,"uniform worn");
            Check(closet.TryRemoveAt(0,out var hanger) && hanger==Item.Hanger,"take hanger");
            bag.AddLockpick();
            l.director.LoseKey();
            l.guard.LoseKey();
            bag.TryAddItem(Item.MasterKey,false);
            bag.TryAddItem(Item.WarehouseKey,false);
            l.Caught();
            yield return new WaitForSeconds(2.2f);
            Check(hud.RemainingChances==before-1 && !l.Disguised && bag.UsedSlots==0,"one strike, empty bag and normal outfit");
            Check(l.director.HasKey && l.guard.HasKey,"both keys returned");
            Check(closet.GetSlot(0)==Item.Hanger && locker.contents.GetSlot(0)==Item.GuardUniform,"hanger and uniform restored");
            Check(safe.GetSlot(1,0)==Item.Snack,"safe contents retained");
            var cell=points.First(p=>p.kind==Kind.Cell && p.door);
            var tools=points.First(p=>p.kind==Kind.Tools);
            var drawer=points.First(p=>p.contents && p.contents.GetSlot(0)==Item.Screwdriver);
            drawer.contents.TryRemoveAt(0,out _);
            tools.contents.TryRemoveAt(0,out _);
            tools.used=true;
            bag.TryAddItem(Item.Crowbar,false);
            l.Use(l.Panel);
            l.Blackout();
            var fx=l.Panel.GetComponentsInChildren<ParticleSystem>(true);
            Check(fx.Length==3 && fx.All(ps=>ps.isPlaying && ps.particleCount>0),"arc, sparks and smoke on impact");
            var storage=points.First(p=>p.kind==Kind.Storage);
            var kitchen=points.First(p=>p.kind==Kind.Kitchen);
            l.guard.LoseKey();
            bag.TryAddItem(Item.WarehouseKey,false);
            l.Use(storage);
            l.ringSource.contents.TryRemoveAt(1,out _);
            bag.TryAddItem(Item.Ring,false);
            l.Use(points.First(p=>p.kind==Kind.Cook));
            l.Use(kitchen);
            Check(l.PowerOff && storage.door.IsOpen && kitchen.door.IsOpen,"blackout and open storage/kitchen");
            l.director.LoseKey();
            bag.TryAddItem(Item.MasterKey,false);
            l.Use(cell);
            l.director.transform.position=cell.Anchor+Vector2.up*2;
            Physics2D.SyncTransforms();
            l.Use(cell);
            L4Point Card()=>UnityEngine.Object.FindObjectsByType<L4Point>(FindObjectsSortMode.None).Single(p=>p.pickup==Item.AccessCard);
            l.Use(Card());
            Check(bag.HasItem(Item.AccessCard),"card collected");
            l.Caught();
            yield return new WaitForSeconds(2.2f);
            Check(hud.RemainingChances==before-2 && !l.director.Trapped && l.director.HasKey && l.guard.HasKey,"second strike releases director and restores keys");
            Check(!bag.HasItem(Item.AccessCard) && !UnityEngine.Object.FindObjectsByType<L4Point>(FindObjectsSortMode.None).Any(p=>p.pickup==Item.AccessCard),"card reset");
            Check(!l.PowerOff && !l.PanelOpen && l.beams.All(b=>b.gameObject.activeSelf),"panel and power restored");
            Check(l.Doors.Count(d=>d.IsLocked)==3 && l.Doors.All(d=>!d.IsOpen) && cell.door.IsLocked && kitchen.door.IsLocked && storage.door.IsLocked,"all doors reset");
            Check(!tools.used && drawer.contents.GetSlot(0)==Item.Screwdriver && tools.contents.GetSlot(0)==Item.Crowbar && l.ringSource.contents.GetSlot(1)==Item.Ring,"tools and ring available again");
            Check(fx.All(ps=>!ps.gameObject.activeInHierarchy && ps.particleCount==0),"blackout effects cleared on respawn");
            Debug.Log("[L4 test] CATCH PASS");
        }
        finally { EditorApplication.ExitPlaymode(); }
    }

    static void Tick()
    {
        if(EditorApplication.isPlaying && (++frames<6 || Time.frameCount<5) && frames<300) return;
        EditorApplication.update-=Tick;
        if(!EditorApplication.isPlaying) return;
        try
        {
            var level=UnityEngine.Object.FindFirstObjectByType<L4Level>();
            if(!level) throw new Exception("No L4 scene");
            if(SessionState.GetBool(Flag+".catch",false))
            {
                SessionState.EraseBool(Flag+".catch");
                level.StartCoroutine(CheckCatch(level));
                return;
            }
            bool cellTest=SessionState.GetBool(Flag+".cell",false);
            SessionState.EraseBool(Flag+".cell");
            level.StartCoroutine(cellTest?CheckCellInput(level):PressAndCheck(level));
        }
        catch(Exception e) { Debug.LogError("[L4 test] FAIL "+e); EditorApplication.ExitPlaymode(); }
    }

    static System.Collections.IEnumerator PressAndCheck(L4Level level)
    {
        var keyboard=InputSystem.AddDevice<Keyboard>();
        bool opened=false;
        try
        {
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Tab));
            yield return null;
            yield return null;
            opened=SearchContainerUI.IsOpen;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.B));
            yield return null;
            yield return null;
        }
        finally { InputSystem.RemoveDevice(keyboard); }
        try
        {
            bool closed=!SearchContainerUI.IsOpen;
            Debug.Log("[L4 test] Tab opened="+opened+" B closed="+closed);
            if(SearchContainerUI.IsOpen) SearchContainerUI.Instance.Close();
            if(SessionState.GetBool(Flag+".truck",false)) VerifyTruck(level); else Verify();
            Check(opened && closed,"Tab and B input");
            Debug.Log("[L4 test] PASS");
        }
        catch(Exception e) { Debug.LogError("[L4 test] FAIL "+e); }
        finally { EditorApplication.ExitPlaymode(); }
    }

    static void Check(bool pass,string message)
    {
        if(!pass) throw new InvalidOperationException(message);
        Debug.Log("[L4 test] OK "+message);
    }

    static void VerifyTruck(L4Level l)
    {
        var bag=l.Bag;
        var points=UnityEngine.Object.FindObjectsByType<L4Point>(FindObjectsSortMode.None);
        var ui=SearchContainerUI.Instance;
        Check(CharacterRules.IsNina && l.Player.name=="L4_Player_Nina" && bag.Capacity==6,"Nina six slots");
        Check(points.Where(p=>p.kind==Kind.Safe).All(p=>p.contents.GetSectionCapacity(1)==3),"Nina three safe slots");
        Check(points.Count(p=>p.kind==Kind.Friend)==3 && points.Single(p=>p.name=="Classmate Alex").clue==2,"Alex covers Nina hint");
        var friend=points.Single(p=>p.name=="Classmate Alex");
        bag.TryAddItem(Item.Snack,false);
        bag.TryAddItem(Item.Snack,false);
        l.Use(friend);
        l.Use(friend);
        Check(bag.CountOf(Item.Snack)==1,"hint charged once");
        l.ringSource.contents.TryRemoveAt(1,out var ring);
        bag.TryAddItem(ring,false);
        l.Use(points.First(p=>p.kind==Kind.Cook));
        l.Use(points.First(p=>p.kind==Kind.Kitchen));
        Check(!bag.HasItem(Item.KitchenKey) && !bag.HasItem(Item.Ring),"ring traded for kitchen access");
        bag.TryAddItem(Item.WarehouseKey,false);
        l.Use(points.First(p=>p.kind==Kind.Storage));
        l.Use(points.Single(p=>p.label=="Delivery kit"));
        var move=typeof(SearchContainerUI).GetMethod("MoveFromContainer",BindingFlags.NonPublic|BindingFlags.Instance);
        move.Invoke(ui,new object[]{0,0});
        ui.Close();
        Check(bag.HasItem(Item.CourierUniform),"courier uniform transferred");
        l.Select(Enumerable.Range(0,bag.Capacity).Single(slot=>bag.GetSlot(slot)==Item.CourierUniform));
        Check(l.Player.GetComponent<SpriteLibrary>().spriteLibraryAsset==l.Player.GetComponentInChildren<L4ActionView>().looks[2].library,"courier library");
        void TimeAt(float t) => typeof(L4Level).GetField("elapsed",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(l,t);
        TimeAt(90);
        l.EnterTruck();
        Check(!l.Escaped,"no pass rejected");
        l.Use(points.Single(p=>p.label=="Delivery kit"));
        move.Invoke(ui,new object[]{0,1});
        ui.Close();
        TimeAt(115);
        l.EnterTruck();
        Check(!l.Escaped && bag.HasItem(Item.DeliveryPass),"missed truck preserves pass");
        TimeAt(180);
        l.EnterTruck();
        Check(!l.PowerOff && l.Escaped && l.ExitName=="Delivery truck","powered truck exit");
        bag.TryAddItem(Item.AccessCard,false);
        l.Use(points.First(p=>p.kind==Kind.Reader && p!=l.gate));
        Check(l.ExitName=="Delivery truck","single settlement");
    }

    static void Verify()
    {
        var l=UnityEngine.Object.FindFirstObjectByType<L4Level>();
        Check(l && SceneManager.GetActiveScene().name=="L4_Main","correct play scene");
        var points=UnityEngine.Object.FindObjectsByType<L4Point>(FindObjectsSortMode.None);
        L4Point One(Kind k)=>points.First(p=>p.kind==k && p!=l.gate && p!=l.cellArt);
        var bag=l.Bag;
        var ui=SearchContainerUI.Instance;
        Check(l.players.Count(p=>p.isActiveAndEnabled)==1 && l.classmates.Count(o=>o.activeSelf)==3,"1 selected player and 3 classmates");
        Check(l.players.All(p=>p.GetComponentInChildren<L4ActionView>(true).looks.All(a=>a.library && a.clips.Length==5 && a.clips.All(c=>c))),"4 x 3 x 5 actions");
        Check(PlayerBackpack.Instance==bag && bag.Capacity==(CharacterRules.IsNina?6:4) && LevelHUDBridge.IsActive && ui && CraftingUI.Instance,"shared inventory and HUD");
        Check(l.bushes.Length==12 && l.bushes.Count(b=>b.contents.GetSlot(1)==Item.Ring)==1,"12 bushes and a single ring");
        Check(l.Doors.Length==12 && l.Doors.Count(d=>d.IsLocked)==3 && l.Doors.All(d=>!d.IsOpen),"door state");
        Check(points.Where(p=>p.kind==Kind.Safe).All(p=>p.contents.GetSectionCapacity(1)==(CharacterRules.IsNina?3:2)),"safe capacity");
        Check(Enumerable.Range(19,10).All(i=>SearchItemDatabase.Instance.GetIcon((Item)i)),"L4 item icons");
        var closet=points.Single(p=>p.label=="Coat closet");
        int missed=0;
        foreach(var p in points.Where(p=>p!=l.cellArt && p!=l.gate && p.kind!=Kind.Guard && p.kind!=Kind.Director))
        {
            bool reachable=false;
            for(int i=-4;i<=4 && !reachable;i++) for(int j=-4;j<=4 && !reachable;j++)
            {
                var anchor=p.Anchor+new Vector2(i,j)*.5f;
                if(!l.Grid.Walkable(anchor)) continue;
                reachable=l.Nearest(false,anchor)==p;
            }
            if(!reachable) { missed++; Debug.LogWarning("[L4 test] UNREACHABLE "+p.name+" at "+p.Anchor); }
        }
        Debug.Log("[L4 test] unreachable count="+missed);
        l.Use(closet);
        Check(SearchContainerUI.IsOpen && l.Player.MovementLocked,"shared container open");
        var move=typeof(SearchContainerUI).GetMethod("MoveFromContainer",BindingFlags.NonPublic|BindingFlags.Instance);
        move.Invoke(ui,new object[]{0,0});
        Check(bag.HasHanger && closet.contents.GetSlot(0)==Item.None,"shared UI transfer");
        ui.Close();
        l.Use(One(Kind.Desk));
        Check(CraftingUI.IsOpen && CraftingUI.Instance.Recipes.Any(r=>r.result==Item.Lockpick),"shared lockpick recipe");
        typeof(CraftingUI).GetMethod("TryCraft",BindingFlags.NonPublic|BindingFlags.Instance)
            .Invoke(CraftingUI.Instance,new object[]{CraftingUI.Instance.Recipes.First(r=>r.result==Item.Lockpick)});
        Check(!bag.HasHanger && bag.HasLockpick,"real crafting consumes hanger");
        bag.ConsumeLockpick();
        CraftingUI.Instance.Close();
        l.Use(One(Kind.Uniform));
        Check(!SearchContainerUI.IsOpen,"no bypass of uniform locker");
        bag.ConsumeHanger();
        bag.AddLockpick();
        l.Use(One(Kind.Uniform));
        move.Invoke(ui,new object[]{0,0});
        ui.Close();
        l.Select(Enumerable.Range(0,bag.Capacity).Single(slot=>bag.GetSlot(slot)==Item.GuardUniform));
        Check(l.Disguised && !bag.HasLockpick && l.Player.GetComponent<SpriteLibrary>().spriteLibraryAsset==l.Player.GetComponentInChildren<L4ActionView>().looks[1].library,"locker and outfit");
        bag.TryAddItem(Item.Ring);
        while(!bag.IsFull) bag.TryAddItem(Item.Stone,false);
        var bush=l.ringSource;
        int before=bush.contents.UsedSlots;
        l.Use(closet);
        move.Invoke(ui,new object[]{0,1});
        Check(closet.contents.GetSlot(1)==Item.Hanger && before==2,"full bag retains loot");
        ui.Close();
        l.Use(One(Kind.Cook));
        Check(bag.IsFull && bag.HasItem(Item.KitchenKey) && !bag.HasItem(Item.Ring),"full bag exchange");
        l.Use(One(Kind.Storage));
        Check(One(Kind.Storage).door.IsLocked,"wrong key rejected");
        l.Use(One(Kind.Kitchen));
        Check(One(Kind.Kitchen).door.IsOpen && !bag.HasItem(Item.KitchenKey),"kitchen opens");
        var door=One(Kind.Kitchen).door;
        var rb=l.Player.GetComponent<Rigidbody2D>();
        rb.position+=(Vector2)door.transform.position-l.Feet-Vector2.up*.18f;
        Physics2D.SyncTransforms();
        Check(!door.TrySetOpen(false),"occupant blocks close");
        l.Use(One(Kind.Reader));
        Check(!l.Escaped,"missing card rejected");
        CheckBoilerRoute(l);
        Check(!L4Level.AtStop(89) && L4Level.AtStop(90) && !L4Level.AtStop(115) && L4Level.AtStop(630),"truck timing after countdown");
        Check(!l.Grid.Walkable(new Vector2(36.5f,-31)),"locked storage blocks navigation");
        bag.ConsumeItem(Item.Stone,bag.CountOf(Item.Stone));
        bag.TryAddItem(Item.WarehouseKey,false);
        l.Use(One(Kind.Storage));
        Check(One(Kind.Storage).door.IsOpen && l.Grid.Walkable(new Vector2(36.5f,-31)),"unlocked storage passable");
        bag.TryAddItem(Item.Crowbar,false);
        l.Use(l.Panel);
        Check(l.PanelOpen && !l.PowerOff,"opening panel does not cut power");
        l.Blackout();
        Check(l.PowerOff && l.beams.All(b=>!b.gameObject.activeSelf),"both beams disabled");
        bag.TryAddItem(Item.MasterKey,false);
        var cell=One(Kind.Cell);
        l.Use(cell);
        Check(cell.door.IsOpen,"cell opens with master key");
        l.director.transform.position=new Vector3(8,-8,0);
        Physics2D.SyncTransforms();
        l.Use(cell);
        Check(l.director.Trapped && cell.door.IsLocked,"outside latch traps director");
        var card=UnityEngine.Object.FindObjectsByType<L4Point>(FindObjectsSortMode.None).Single(p=>p.pickup==Item.AccessCard);
        l.Use(card);
        l.Use(One(Kind.Reader));
        Check(l.Escaped && l.ExitName=="Main gate","card reader exit");
        Check(missed==0,"all nearby interaction targets reachable");
    }
}
#endif
