using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using UnityEngine.U2D.Animation;
using Unity.Cinemachine;
using Item = SearchItemType;
using Kind = L4Point.Kind;
using Motion = L4ActionView.Motion;

// Single L4 input owner. Ordinary doors keep their own E handler at execution order 150.
[DefaultExecutionOrder(-100)]
public sealed class L4Level : MonoBehaviour
{
    public PlayerMovement[] players;
    public GameObject[] classmates;
    public L4Watch director, guard;
    public L4Point panel, gate, cellArt;
    public Transform[] beams;
    [Min(0.1f)] public float searchlightRange=10f;
    const float BeamHalfAngle=14f;
    public Tilemap ground;
    public CinemachineCamera cameraRig;
    public LevelHUDBridge bridge;
    public L4Door[] Doors;
    public L4Point[] bushes;
    [System.NonSerialized] public L4Point ringSource;
    public int activeIndex;
    public PlayerMovement Player { get; private set; }
    public PlayerBackpack Bag { get; private set; }
    public Vector2 Feet => foot.position;
    // In a bush (L4Level motion) or inside one of Kcin's bins (L4BushHiding sets IsHiding).
    bool InCover => view.Hidden || (view.Busy && view.Current==Motion.BushEnter);
    public bool Hidden => InCover || (Player && Player.IsHiding);
    public bool Disguised => worn==Item.GuardUniform;
    public bool PowerOff { get; private set; }
    public bool PanelOpen => panel.used;
    public L4Point Panel => panel;
    public bool Escaped { get; private set; }
    public string ExitName { get; private set; }
    public bool Frozen => Escaped || caught || SearchUIState.HasOpenModal || SearchUIState.InteractionBlocked || bridge.IsGameOver;
    L4WalkGrid grid;
    internal L4WalkGrid Grid => grid ??= new L4WalkGrid(ground);
    L4Door cellDoor;
    Rigidbody2D playerBody;
    // The renderer can lag behind a physics step with interpolation enabled.
    internal Vector2 InteractionFeet => Feet + (playerBody.position - (Vector2)Player.transform.position);
    internal string CurrentObjective => objective;
    readonly List<L4Point> points=new();
    readonly List<RaycastHit2D> line=new();
    readonly ContactFilter2D filter=new() { useTriggers=false };
    Transform foot;
    Vector3 spawn;
    L4ActionView view;
    SpriteLibrary library;
    SpriteLibraryAsset normal;
    Item worn, aimed;
    L4Point held, focus;
    float elapsed, progress, nextLight, nextFootstep, refreshAt;
    string objective;
    bool trick, caught, actionLock, cardSpawned, ringReturned;
    Vector2 throwTarget;
    int hints;
    readonly L4Journal journal=new();
    int pendingLetter=-1, lastSlot=-1;
    float lastSlotTime;
    bool pendingUniform, lockerUsedPick;
    L4Point uniformLocker;
    void OnGUI() => journal.Draw();
    string prompt;
    internal static bool AtStop(float seconds) => seconds>=90 && seconds%90<25;
    public bool TruckHere => AtStop(elapsed);
    public bool Pursued => director.Chasing || guard.Chasing;

    void Awake()
    {
        for(int i=0;i<players.Length;i++)
        {
            string id=players[i].name.Substring("L4_Player_".Length).ToLowerInvariant();
            if (id==CharacterRules.SelectedCharacterId) activeIndex=i;
        }
        for(int i=0;i<players.Length;i++)
        {
            players[i].gameObject.SetActive(i==activeIndex);
            classmates[i].SetActive(i!=activeIndex);
        }
        if (activeIndex!=0) classmates[0].GetComponent<L4Point>().clue=activeIndex;
        Player=players[activeIndex];
        Bag=Player.GetComponent<PlayerBackpack>();
        Player.ApplyCharacterSpeed(CharacterRules.IsMia);
        playerBody=Player.GetComponent<Rigidbody2D>();
        foot=Player.transform.Find("GroundPoint");
        cameraRig.Follow=Player.transform;
        spawn=Player.transform.position;
        library=Player.GetComponent<SpriteLibrary>();
        normal=library.spriteLibraryAsset;
        view=Player.GetComponentInChildren<L4ActionView>(true);
        view.Released+=Release;
        bridge.Countdown=()=>Mathf.Max(0,600-elapsed);
        bridge.IsPlayerHidden=()=>Hidden;
        bridge.IsTraitAvailable=()=>!trick;
    }

    void OnEnable()
    {
        // Rebuild runtime-only references after an editor script reload without relocking doors.
        if (!Player) return;
        playerBody=Player.GetComponent<Rigidbody2D>();
        if (cellArt && cellArt.TryGetComponent<L4PropController>(out var cellVisual))
            cellVisual.UseVisualsOnly();
        if (didStart) RefreshPoints();
    }

    void RefreshPoints()
    {
        points.Clear();
        points.AddRange(FindObjectsByType<L4Point>(FindObjectsSortMode.InstanceID));
        foreach (var p in points)
            if (p.kind==Kind.Cell && p.door) { cellDoor=p.door; break; }
    }

    void Start()
    {
        // Include points created by other components in Awake.
        RefreshPoints();
        foreach (var pivot in beams)
        {
            var lightSprite=pivot.GetComponentInChildren<SpriteRenderer>(true);
            if (!lightSprite || !lightSprite.sprite) continue;
            var size=lightSprite.sprite.bounds.size;
            float width=2f*searchlightRange*Mathf.Tan(BeamHalfAngle*Mathf.Deg2Rad);
            pivot.localScale=new Vector3(width/size.x,searchlightRange/size.y,1f);
        }
        director.Bind(this);
        guard.Bind(this);
        foreach(var p in points)
            if(p.door) p.door.TrySetLocked(true);
        ringSource=bushes[Random.Range(0,4)];
        ringSource.contents.TryAddItem(Item.Ring);
        RememberLootSources();
        Bag.RefreshCapacity();
        StartCoroutine(ConnectHud());
    }

    IEnumerator ConnectHud()
    {
        yield return null;
        bridge.Hud.inventorySlotRequested.AddListener(Select);
        yield return null;
        Notify("E interact   |   Tab backpack   |   1-6 use item");
    }

    void OnDestroy()
    {
        journal.Close();
        if(view) view.Released-=Release;
        if(bridge && bridge.Hud) bridge.Hud.inventorySlotRequested.RemoveListener(Select);
    }

    void Notify(string text) => bridge.Notify(text,3);
    public void Alert(L4Watch who)
    {
        bridge.PlayDetected();
        if(who==guard) director.Hear(Feet,true);
    }
    void Noise(Vector2 point) { director.Hear(point); guard.Hear(point); }

    // Ignore the tall character trigger, room zones, and the intended target only.
    public bool Clear(Vector2 origin, Vector2 end, Transform ignore)
    {
        Physics2D.Linecast(origin,end,filter,line);
        foreach(var h in line)
        {
            if(h.transform==Player.transform || (ignore && h.collider.transform.IsChildOf(ignore))) continue;
            if(h.rigidbody && h.rigidbody.bodyType!=RigidbodyType2D.Static) continue;
            return false;
        }
        return true;
    }

    internal L4Point Nearest(bool steal, Vector2 feet)
    {
        L4Point best=null;
        float score=float.PositiveInfinity;
        foreach(var p in points)
        {
            if(!p || !p.isActiveAndEnabled || p==gate || p==cellArt) continue;
            var delta=p.Anchor-feet;
            float d=delta.sqrMagnitude;
            bool cell=p.kind==Kind.Cell && p.door;
            if(cell)
            {
                // Cover the full two-tile threshold, including approaches from either corner.
                if(Mathf.Abs(delta.x)>1.45f || Mathf.Abs(delta.y)>1.8f) continue;
            }
            else if(d>p.reach*p.reach) continue;
            if(p.kind==Kind.Director || p.kind==Kind.Guard)
            {
                var npc=p.GetComponent<L4Watch>();
                if(!npc.HasKey || npc.Trapped) continue;
                if(steal) d-=20; else d+=4;
            }
            if(p.door && !cell)
            {
                if(!p.door.IsLocked) continue;
                if(Mathf.Abs(delta.x)>1.45f || Mathf.Abs(delta.y)>1.45f) continue;
            }
            if(d>=score || !Clear(feet+Vector2.up*.15f,p.Anchor,p.transform)) continue;
            best=p;
            score=d;
        }
        return best;
    }

    void SetPrompt(string text)
    {
        if (!bridge.Hud || prompt==text) return;
        prompt=text;
        if(string.IsNullOrEmpty(text)) bridge.Hud.HideInteractionPrompt();
        else bridge.Hud.ShowInteractionPrompt(text);
    }

    void Update()
    {
        if (actionLock && !view.Busy && !view.Hidden && !caught && !Escaped)
        {
            actionLock=false;
            Player.SetMovementLocked(false);
        }
        var k=Keyboard.current;
        if(journal.Handle(k,!Frozen && !view.Busy && !Hidden && !Player.MovementLocked && Time.timeScale>0))
        {
            aimed=Item.None;
            ResetHold();
            SetPrompt(null);
            return;
        }
        // Letter 1 is a real item in the coat closet: picking it up is what finds it.
        if(!journal.Found(0) && Bag.HasItem(Item.Letter1)) journal.Discover(0);
        if(!SearchContainerUI.IsOpen && pendingLetter>=0)
        {
            journal.Discover(pendingLetter);
            pendingLetter=-1;
        }
        if(pendingUniform && !SearchContainerUI.IsOpen && Bag.HasItem(Item.GuardUniform))
        {
            journal.Discover(2);
            pendingUniform=false;
            if(uniformLocker) uniformLocker.State("Empty");
        }
        if(Frozen || k==null || Time.timeScale<=0 || k.tabKey.wasPressedThisFrame || k.bKey.wasPressedThisFrame)
        {
            if(!view.Busy) aimed=Item.None;
            ResetHold();
            SetPrompt(null);
            return;
        }
        elapsed+=Time.deltaTime;
        Lights();
        if(elapsed>=refreshAt)
        {
            refreshAt=elapsed+.4f;
            string next=Bag.HasItem(Item.AccessCard)?"Swipe the access card at the south gate.":
                director.Trapped?"Pick up the access card outside the cell.":
                cellDoor && !cellDoor.IsLocked ?
                    (cellDoor.IsOpen?"Lure the director into the cell. Latch it from outside.":"Reopen the cell door and lure the director inside."):
                Bag.HasItem(Item.MasterKey)?"Unlock the isolation cell with the master key.":
                Bag.HasItem(Item.DeliveryPass) && ringReturned?"Wear the courier uniform. "+(TruckHere?"Truck at kitchen!":"Truck in "+Mathf.CeilToInt(90-elapsed%90)+"s."):
                Bag.HasItem(Item.Ring)?"Return the ring to the cook.":
                ringReturned?"Get the courier uniform and pass from storage.":
                Bag.HasItem(Item.WarehouseKey)?"Unlock storage east of the canteen.":
                (hints&4)!=0?"Search the yard bushes for the lost ring.":
                PowerOff?"Wear the guard uniform. Steal the director's key.":
                PanelOpen?"Dodge a charge in front of the open power box.":
                Bag.HasItem(Item.Crowbar)?"Pry open the power box in the boiler room.":
                Bag.HasItem(Item.Screwdriver)?"Search the tool cabinet in the boiler room.":
                Bag.HasItem(Item.GuardUniform)?"Find a screwdriver in the common room tool drawer.":
                Bag.HasLockpick?"Open the laundry uniform locker.":
                "Find a hanger and craft a lockpick in the common room.";
            if(next!=objective) { objective=next; bridge.SetObjective(next); }
        }
        if (worn!=Item.None && !Bag.HasItem(worn)) Dress(Item.None);
        if (view.Busy)
        {
            if(Mouse.current?.rightButton.wasPressedThisFrame==true && view.CancelThrow()) aimed=Item.None;
            SetPrompt(null);
            return;
        }
        if (Player.IsHiding && !InCover) { SetPrompt(null); return; } // the bin shows its own exit key
        if (InCover)
        {
            SetPrompt("F  Leave cover");
            if (k.fKey.wasPressedThisFrame) view.Play(Motion.BushExit);
            return;
        }
        if (Player.MovementLocked || Player.IsStudying) return;
        if (elapsed>nextFootstep && Player.GetComponent<Rigidbody2D>().linearVelocity.sqrMagnitude>5)
        {
            nextFootstep=elapsed+1;
            if ((director.Feet-Feet).sqrMagnitude<12) director.Hear(Feet);
            if ((guard.Feet-Feet).sqrMagnitude<12) guard.Hear(Feet);
        }
        for(int i=0;i<Bag.Capacity;i++) if(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame) Select(i);
        if(aimed!=Item.None) { ResetHold(); Aim(); return; }
        bool shift=k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
        focus=Nearest(shift,InteractionFeet);
        if(!focus)
        {
            ResetHold();
            string doorHint=null;
            foreach(var door in Doors)
            {
                if(door.IsLocked) continue;
                Vector2 near=Feet-(Vector2)door.transform.position;
                if(near.sqrMagnitude<=1.45f*1.45f) {doorHint=door.IsOpen?"E  Close door":"E  Open door";break;}
            }
            SetPrompt(doorHint);
            return;
        }
        bool enemy=focus.kind==Kind.Director || focus.kind==Kind.Guard;
        string hint=enemy?"Shift + E  Steal key":focus.kind==Kind.Bush?"Hold E  Search   F  Hide":
            focus.kind==Kind.Cargo?"F  Enter crate":"E  "+focus.label;
        if(focus.kind==Kind.Uniform && !focus.used && CharacterRules.IsAlex && !trick) hint+="   Q  Trick";
        if(focus.kind==Kind.Cell)
            hint=director.Trapped?"Latched from outside":focus.door.IsLocked?"E  Unlock with Master Key":focus.door.IsOpen?"E  Close / latch":"E  Open";
        if(focus.kind==Kind.Friend && (hints&(1<<focus.clue))==0) hint="E  Offer snack";
        SetPrompt(hint);
        if (SearchUIState.IsInteractionUsedThisFrame) return;
        if(focus.kind==Kind.Uniform && k.qKey.wasPressedThisFrame && CharacterRules.IsAlex && !trick && !focus.used)
        {
            trick=true;
            focus.used=true;
            SearchUIState.MarkInteractionUsed();
            Open(focus);
            return;
        }
        if(k.fKey.wasPressedThisFrame && (focus.kind==Kind.Bush || focus.kind==Kind.Cargo))
        {
            ResetHold();
            if(focus.kind==Kind.Cargo) EnterTruck();
            else if(Pursued) Notify("Break line of sight first.");
            else Act(Motion.BushEnter);
            return;
        }
        if(enemy || focus.kind==Kind.Bush)
        {
            if(!k.eKey.isPressed || (enemy && !shift)) { ResetHold(); return; }
            SearchUIState.MarkInteractionUsed();
            if(enemy && !CanSteal(focus)) { ResetHold(); return; }
            if(held!=focus) { ResetHold(); held=focus; }
            if(progress<0) return;
            progress+=Time.deltaTime/(enemy?1f:2f);
            SetPrompt((enemy?"Stealing ":"Searching ")+Mathf.Min(100,(int)(100*progress))+"%");
            if(progress>=1)
            {
                progress=-1;
                if(enemy) Steal(focus);
                else { Noise(Feet); Open(focus); }
            }
            return;
        }
        ResetHold();
        if(!SearchUIState.InteractPressed) return;
        SearchUIState.MarkInteractionUsed();
        Player.PlayInteract();
        Use(focus);
    }

    void ResetHold() { held=null; progress=0; }
    bool CanSteal(L4Point p)
    {
        var npc=p.GetComponent<L4Watch>();
        if(npc.director && (!PowerOff || !Disguised))
        { SetPrompt("Need blackout + guard uniform"); return false; }
        if(!npc.Behind(Feet) || Pursued) { SetPrompt("Stay behind, unseen"); return false; }
        return true;
    }
    void Steal(L4Point p)
    {
        if(!CanSteal(p)) return;
        var npc=p.GetComponent<L4Watch>();
        var key=npc.director?Item.MasterKey:Item.WarehouseKey;
        if(!Bag.TryAddItem(key)) { Notify("Backpack full."); return; }
        npc.LoseKey();
        Notify("Taken: "+SearchItemNames.DisplayName(key));
    }

    void Open(L4Point p)
    {
        SearchContainerUI.Instance.Open(Player,Bag,p.contents);
        if(!SearchContainerUI.IsOpen) return;
        if(p.kind==Kind.Tools) pendingLetter=1;
        if(p.kind==Kind.Uniform) { pendingUniform=true; uniformLocker=p; p.State("OpenWithUniform"); }
    }
    bool Need(Item item)
    {
        if(Bag.HasItem(item)) return true;
        Notify("Need "+SearchItemNames.DisplayName(item)+".");
        return false;
    }

    internal void Use(L4Point p)
    {
        switch(p.kind)
        {
            case Kind.Container: case Kind.Safe: Open(p); break;
            case Kind.Desk: CraftingUI.Instance.Open(Player,Bag); break;
            case Kind.Uniform:
                if(!p.used && !Bag.ConsumeLockpick()) { Notify("Craft a lockpick at the common room desk."); break; }
                if(!p.used) lockerUsedPick=true;
                p.used=true;
                Open(p);
                break;
            case Kind.Tools:
                // Tools are consumables: the screwdriver is used up opening the cabinet.
                if(!p.used) { if(!Need(Item.Screwdriver)) break; Bag.ConsumeItem(Item.Screwdriver); Notify("Used: Screwdriver"); }
                p.used=true; Open(p); p.State("Open");
                break;
            case Kind.Pickup:
                if(!Bag.TryAddItem(p.pickup)) { Notify("Backpack full."); break; }
                points.Remove(p);
                p.gameObject.SetActive(false);
                Destroy(p.gameObject);
                break;
            case Kind.Kitchen: case Kind.Storage: case Kind.Cell:
                Door(p);
                break;
            case Kind.Friend: Talk(p); break;
            case Kind.Cook: Cook(p); break;
            case Kind.Panel:
                if(!PanelOpen) { if(!Need(Item.Crowbar)) break; Bag.ConsumeItem(Item.Crowbar); } // the crowbar is used up prying the cover
                if(PowerOff) { Notify("The power is already off."); break; }
                panel.used=true;
                panel.State("Open","Open","Closed","Broken");
                bridge.PlayDetected();
                director.InvestigatePanel();
                refreshAt=0;
                Notify("Alarm! Bait the director into charging the open panel.");
                break;
            case Kind.Reader:
                if(Escaped) return;
                if(!Need(Item.AccessCard)) { p.State("Deny","Allow","Deny","Idle"); break; }
                p.State("Allow","Allow","Deny","Idle");
                gate.State("Open","Closed","Open");
                gate.GetComponent<BoxCollider2D>().enabled=false;
                Finish("Main gate");
                break;
        }
    }

    internal void Door(L4Point p)
    {
        if (director.Trapped && p.kind==Kind.Cell) { Notify("Latched from outside."); return; }
        if (p.door.IsLocked)
        {
            Item key=p.kind==Kind.Storage?Item.WarehouseKey:p.kind==Kind.Kitchen?Item.KitchenKey:Item.MasterKey;
            if(!Need(key) || !p.door.TrySetLocked(false)) return;
            Bag.ConsumeItem(key);
            p.door.TrySetOpen(true);
        }
        else if(p.kind==Kind.Cell && InteractionFeet.y<p.Anchor.y && director.Feet.y>p.Anchor.y+.5f &&
            Mathf.Abs(director.Feet.x-p.Anchor.x)<3 && director.Feet.y< -1)
        {
            if(!p.door.TrySetLocked(true)) { Notify("Clear the doorway."); return; }
            director.Trap();
            if(!cardSpawned) { Drop(Item.AccessCard,cellArt.transform.Find("CardDropPoint").position); cardSpawned=true; }
            Notify("Director confined. Pick up the access card.");
        }
        else if(!p.door.TrySetOpen(!p.door.IsOpen)) Notify("Doorway occupied.");
        if(p.kind==Kind.Cell)
        {
            refreshAt=0;
            cellArt.State(director.Trapped?"LatchedOutside":p.door.IsOpen?"Open":"Locked","LatchedOutside","Open","Locked");
        }
    }

    void Talk(L4Point point)
    {
        int bit=1<<point.clue;
        if((hints&bit)==0 && !Bag.ConsumeItem(Item.Snack)) { Notify("Offer a snack to hear a tip."); return; }
        hints|=bit;
        Notify(point.clue==1?"The guard carries the warehouse key.":point.clue==2?
            "The cook lost a ring in the yard. Search the bushes.":"Delivery trucks stop behind the kitchen.");
    }

    void Cook(L4Point point)
    {
        var animator=point.GetComponent<Animator>();
        if(ringReturned) { Notify("Trucks stop every 90 seconds for 25 seconds."); return; }
        if(!Bag.ConsumeItem(Item.Ring))
        {
            animator.Play((hints&4)!=0?"RingTalk":"Talk",0,0);
            Notify("Have you found my ring in the yard?");
            StartCoroutine(EndTalk(animator));
            return;
        }
        // Trading frees a slot before the key is added, even at full capacity.
        Bag.TryAddItem(Item.KitchenKey);
        ringReturned=true;
        animator.Play("Thanks",0,0);
        Notify("Kitchen key received! Truck every 90s, stays 25s.");
    }
    IEnumerator EndTalk(Animator animator)
    {
        yield return new WaitForSeconds(2);
        if(!ringReturned && animator) animator.Play("TalkEnd",0,0);
    }

    // The box is mounted above a solid wall. Anchor marks its accessible front.
    internal Vector2 PanelApproach()
    {
        Vector2 front=panel.Anchor;
        for(float distance=5;distance>=3;distance-=.5f)
        {
            var spot=front+Vector2.down*distance;
            if(Grid.Walkable(spot) && Clear(spot,front,panel.transform)) return spot;
        }
        return front;
    }

    internal void ChargeWarning() => Notify("Charge locked! Dodge sideways now!");

    public void Blackout()
    {
        if(PowerOff || !PanelOpen) return;
        PowerOff=true;
        panel.State("Broken","Closed","Open","Broken");
        foreach(var beam in beams) beam.gameObject.SetActive(false);
        guard.InvestigatePanel();
        refreshAt=0;
        Notify("Power down. Wear the guard uniform to steal the master key.");
    }

    void Lights()
    {
        if(PowerOff) return;
        for(int i=0;i<beams.Length;i++)
        {
            var beam=beams[i];
            beam.localRotation=Quaternion.Euler(0,0,Mathf.Sin(elapsed*.8f+i*Mathf.PI)*55);
            if(Hidden || Disguised || elapsed<nextLight) continue;
            var v=Feet-(Vector2)beam.position;
            if(v.magnitude<searchlightRange && Vector2.Angle(v,-beam.up)<BeamHalfAngle && Clear(beam.position,Feet,beam.parent))
            {
                nextLight=elapsed+3;
                guard.Hear(Feet,true);
                Notify("Searchlight! Move out of the beam.");
            }
        }
    }

    internal void Select(int slot)
    {
        if(Frozen || Hidden || view.Busy || Player.MovementLocked || Time.timeScale<=0) return;
        var item=Bag.GetSlot(slot);
        aimed=Item.None;
        if(item==Item.None) return;
        bool twice=slot==lastSlot && Time.unscaledTime-lastSlotTime<.4f;
        lastSlot=slot; lastSlotTime=Time.unscaledTime;
        if(item==Item.Letter1) { if(twice) { lastSlot=-1; journal.Read(0); } return; }
        if(item==Item.GuardUniform || item==Item.CourierUniform)
            Dress(item==worn?Item.None:item);
        else if(item==Item.Stone || item==Item.Twig) aimed=item;
    }

    void Dress(Item item)
    {
        worn=item;
        library.spriteLibraryAsset=item==Item.None?normal:view.looks[item==Item.GuardUniform?1:2].library;
        Notify(item==Item.None?"Back in ordinary clothes.":SearchItemNames.DisplayName(item)+" equipped.");
    }

    bool Act(Motion motion)
    {
        if(!view.Play(motion)) return false;
        actionLock=true;
        Player.SetMovementLocked(true);
        return true;
    }
    bool ValidThrow(Vector2 dest)
    {
        float distance=Vector2.Distance(Feet,dest);
        return distance>=.6f && distance<=8 && Grid.Walkable(dest) && Clear(Feet,dest,null);
    }
    void Aim()
    {
        if(Keyboard.current?.escapeKey.wasPressedThisFrame==true)
        {
            aimed=Item.None;
            SearchUIState.MarkModalEscape();
            return;
        }
        SetPrompt("Left click: throw   Right: cancel");
        var mouse=Mouse.current;
        if(mouse==null || mouse.rightButton.wasPressedThisFrame) { aimed=Item.None; return; }
        if(!mouse.leftButton.wasPressedThisFrame || UnityEngine.EventSystems.EventSystem.current?.IsPointerOverGameObject()==true) return;
        throwTarget=Camera.main.ScreenToWorldPoint(mouse.position.ReadValue());
        if(!ValidThrow(throwTarget)) { Notify("Choose open ground within 8 tiles."); return; }
        Act(Motion.Throw);
    }
    void Release(Vector3 hand)
    {
        Item item=aimed;
        aimed=Item.None;
        if((item!=Item.Stone && item!=Item.Twig) || !ValidThrow(throwTarget) || !Bag.ConsumeItem(item)) return;
        StartCoroutine(Flight(item,hand,throwTarget));
    }
    IEnumerator Flight(Item item,Vector2 from,Vector2 to)
    {
        var obj=Drop(item,from);
        obj.enabled=false;
        for(float t=0;t<1;t+=Time.deltaTime*3)
        {
            obj.transform.position=Vector2.Lerp(from,to,t)+Vector2.up*(4*t*(1-t));
            yield return null;
        }
        obj.transform.position=to;
        obj.enabled=true;
        Noise(to);
    }
    L4Point Drop(Item item, Vector2 pos)
    {
        var obj=new GameObject(SearchItemNames.DisplayName(item));
        obj.transform.position=pos;
        var draw=obj.AddComponent<SpriteRenderer>();
        draw.sprite=SearchItemDatabase.Instance.GetIcon(item);
        draw.sortingLayerName="Characters";
        if(draw.sprite) obj.transform.localScale=Vector3.one*(.58f/draw.sprite.bounds.size.x);
        obj.AddComponent<L4DepthSort>();
        var p=obj.AddComponent<L4Point>();
        p.kind=Kind.Pickup;
        p.label="Take "+obj.name;
        p.pickup=item;
        p.reach=1.25f;
        points.Add(p);
        return p;
    }

    internal void EnterTruck()
    {
        if(Escaped) return;
        if(worn!=Item.CourierUniform) { Notify("Wear a courier uniform."); return; }
        if(!Need(Item.DeliveryPass)) return;
        if(Pursued) { Notify("Lose the patrol first."); return; }
        if(!TruckHere) { Notify("Next truck in "+Mathf.CeilToInt(90-elapsed%90)+"s."); return; }
        if(Act(Motion.CrateEnter)) Finish("Delivery truck");
    }

    [System.Serializable]
    struct LootSource
    {
        public SearchContainer container;
        public int section, slot;
        public Item item;
    }
    List<LootSource> lootSources=new();

    void RememberLootSources()
    {
        // Capture after bush randomization and the ring roll. Never refill a safe deposit slot.
        lootSources.Clear();
        foreach(var c in FindObjectsByType<SearchContainer>(FindObjectsSortMode.InstanceID))
        {
            if(c.gameObject.scene!=gameObject.scene) continue;
            for(int section=0;section<c.SectionCount;section++)
            {
                if(section==c.SafeBoxSection) continue;
                for(int slot=0;slot<c.GetSectionCapacity(section);slot++)
                {
                    var item=c.GetSlot(section,slot);
                    if(item!=Item.None)
                        lootSources.Add(new LootSource{container=c,section=section,slot=slot,item=item});
                }
            }
        }
    }

    void ReturnConfiscated(Item item)
    {
        switch(item)
        {
            case Item.MasterKey: director.keyVisual.SetActive(true); return;
            case Item.WarehouseKey: guard.keyVisual.SetActive(true); return;
            case Item.AccessCard: return; // Earn another card by confining the director again.
            case Item.KitchenKey: return; // ResetDoorsAndPower restores the ring for the trade.
            case Item.Lockpick: item=Item.Hanger; break;
        }
        SearchContainer fallback=null;
        foreach(var source in lootSources)
        {
            if(source.item!=item || !source.container) continue;
            fallback=source.container;
            if(!fallback.TryAddItemAt(source.section,source.slot,item)) continue;
            if(item==Item.GuardUniform && fallback.TryGetComponent<L4Point>(out var locker))
                locker.State("OpenWithUniform");
            return;
        }
        // A player may have filled the original slot with another item.
        if(fallback && fallback.SafeBoxSection!=0 && fallback.TryAddItem(item)) return;
        Drop(item,spawn);
    }

    void ConfiscateBackpack()
    {
        if(worn!=Item.None) Dress(Item.None);
        ResetHold();
        pendingUniform=false;
        lastSlot=-1;
        for(int i=0;i<Bag.Capacity;i++)
            if(Bag.TryRemoveAt(i,out var item)) ReturnConfiscated(item);
        refreshAt=0;
    }

    void ResetDoorsAndPower()
    {
        // Move all three actors clear of thresholds before occupancy checks.
        playerBody.position=spawn;
        director.ResetPatrol();
        guard.ResetPatrol();
        Physics2D.SyncTransforms();
        foreach(var door in Doors)
            if(door.IsOpen) door.TrySetOpen(false);

        bool restoreCrowbar=PanelOpen;
        PowerOff=false;
        panel.used=false;
        panel.State("Closed","Closed","Open","Broken");
        foreach(var beam in beams) beam.gameObject.SetActive(true);
        nextLight=0;
        cellArt.State("Locked","LatchedOutside","Open","Locked");

        // Preserve stored items. A deposited key must not also respawn on its owner.
        var stored=new HashSet<Item>();
        foreach(var c in FindObjectsByType<SearchContainer>(FindObjectsSortMode.None))
        {
            if(c.gameObject.scene!=gameObject.scene) continue;
            for(int section=0;section<c.SectionCount;section++)
                for(int i=0;i<c.GetSectionCapacity(section);i++)
                    stored.Add(c.GetSlot(section,i));
        }
        director.keyVisual.SetActive(!stored.Contains(Item.MasterKey));
        guard.keyVisual.SetActive(!stored.Contains(Item.WarehouseKey));
        cardSpawned=stored.Contains(Item.AccessCard);
        for(int i=points.Count-1;i>=0;i--)
        {
            var p=points[i];
            if(!p) continue;
            if(p.kind==Kind.Pickup && p.pickup==Item.AccessCard)
            {
                points.RemoveAt(i);
                p.gameObject.SetActive(false);
                Destroy(p.gameObject);
                continue;
            }
            if(p.door) p.door.TrySetLocked(true);
            if(!p.used) continue;
            if(p.kind==Kind.Tools || p.kind==Kind.Uniform)
            {
                p.used=false;
                p.State("Locked");
                if(p.kind==Kind.Tools && !stored.Contains(Item.Screwdriver))
                    ReturnConfiscated(Item.Screwdriver);
            }
        }
        if(lockerUsedPick) ReturnConfiscated(Item.Hanger);
        lockerUsedPick=false;
        if(restoreCrowbar && !stored.Contains(Item.Crowbar)) ReturnConfiscated(Item.Crowbar);
        if(ringReturned && !stored.Contains(Item.KitchenKey))
        {
            ringReturned=false;
            if(!stored.Contains(Item.Ring)) ReturnConfiscated(Item.Ring);
        }
        refreshAt=0;
    }

    public void Caught()
    {
        if(Frozen || Hidden) return;
        caught=true;
        aimed=Item.None;
        actionLock=false;
        view.ResetView();
        Player.SetMovementLocked(true);
        bool gameOver=bridge.LoseChance();
        ConfiscateBackpack();
        if(!gameOver) StartCoroutine(Respawn());
    }
    IEnumerator Respawn()
    {
        Notify("Caught! Backpack items confiscated. Returning to your dorm.");
        yield return new WaitForSeconds(2);
        ResetDoorsAndPower();
        Player.SetMovementLocked(false);
        caught=false;
    }
    void Finish(string exit)
    {
        if(Escaped) return;
        ExitName=exit;
        Escaped=true;
        Player.SetMovementLocked(true);
        bridge.SetObjective("Escaped via "+exit+"!");
        Notify("Escaped via "+exit+"!");
        StartCoroutine(ScoreAfterExit());
    }
    IEnumerator ScoreAfterExit()
    {
        yield return new WaitForSeconds(1.35f);
        journal.ShowResult(ExitName,bridge.MaximumChances-bridge.RemainingChances,elapsed);
    }
}
