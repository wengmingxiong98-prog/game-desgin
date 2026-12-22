// SWE 305 House Arrest - Level 3
// Unity Editor utility: Menu -> HouseArrest / L3 / Create L3 Scene from L2 Map
// Copies Assets/Scenes/L2_House.unity (falling back to Base.unity if absent) -> Assets/Scenes/L3_Countermeasures.unity
// WITHOUT modifying L2_House.unity, Base.unity, or any shared prefabs/scripts.
// Strips L2-only gameplay objects while preserving 100% of Level 2's fully decorated rooms, furniture, garage, garden,
// and walkable ZStairs, then wires all L3 gameplay systems, NPCs, cameras, exits, and floor switching.

#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.SceneManagement;
using UnityEngine.U2D.Animation;

namespace HouseArrest.L3.Editor
{
    public static class L3_BaseMapIntegrator
    {
        private const string L2MapScenePath = "Assets/Scenes/L2_House.unity";
        private const string BaseScenePath = "Assets/Scenes/Base.unity";
        private const string TargetScenePath = "Assets/Scenes/L3_Countermeasures.unity";
        private const string ConfigAssetPath = "Assets/Scripts/Levels/L3/L3_DefaultConfig.asset";
        private const string MarkerSpritePath = "Assets/Scripts/Levels/L3/L3_WhiteboxSquare.png";
        private const string ZoneFrameSpritePath = "Assets/Scripts/Levels/L3/L3_ZoneFrame.png";
        private const string ClueNoteSpritePath = "Assets/Scripts/Levels/L3/L3_ClueNoteSprite.png";
        private const string StairsSpritePath = "Assets/Scripts/Levels/L3/L3_StairsSprite.png";
        private const string BoardedWindowSpritePath = "Assets/Scripts/Levels/L3/L3_BoardedWindowSprite.png";

        private const string PlayerAlexPrefabPath = "Assets/Characters/Player_Alex.prefab";
        private const string PlayerLeoPrefabPath = "Assets/Characters/Player_Leo.prefab";
        private const string PlayerMiaPrefabPath = "Assets/Characters/Player_Mia.prefab";
        private const string PlayerNinaPrefabPath = "Assets/Characters/Player_Nina.prefab";
        private const string SharedHUDPrefabPath = "Assets/HUD UI/Prefabs/HUD.prefab";
        private const string AlexLibPath = "Assets/Characters/Alex_SpriteLibrary.spriteLib";
        private const string LeoLibPath = "Assets/Characters/Leo_SpriteLibrary.spriteLib";
        private const string MiaLibPath = "Assets/Characters/Mia_SpriteLibrary.spriteLib";
        private const string NinaLibPath = "Assets/Characters/Nina_SpriteLibrary.spriteLib";

        // Real art prefabs & sprites from main/character branches
        private const string MomPrefabPath = "Assets/Characters/NPCs/Mom/NPC_Mom.prefab";
        private const string DadPrefabPath = "Assets/Characters/NPCs/Dad/DadGenerated/NPC_Dad.prefab";
        private const string AlicePrefabPath = "Assets/Characters/NPCs/Alice/NPC_Alice.prefab";
        private const string DogePrefabPath = "Assets/Characters/NPCs/Doge/NPC_Doge.prefab";
        private const string CameraPrefabPath = "Assets/Characters/NPCs/SecurityCamera/Interactable_Camera.prefab";
        private const string WardrobePrefabPath = "Assets/Prefabs/Interactables/HidingSpot_Wardrobe.prefab";
        private const string CakePrefabPath = "Assets/Prefabs/Interactables/Pickups/Pickup_Cake.prefab";
        private const string SharedSearchSystemUIPath = "Assets/Prefabs/Shared/SearchSystem_UI.prefab";
        private const string PixelSparklePrefabPath = "Assets/Prefabs/Shared/InteractablePromptEffect_Pixel.prefab";

        private const string HangerSpritePath = "Assets/Prefabs/Interactables/Art/Pickups/Pickup_Hanger.png";
        private const string SockSpritePath = "Assets/Prefabs/Interactables/Art/Camera_SockOverlay.png";
        private const string TextbookSpritePath = "Assets/Art/L2/UserProvided/LivingRoomReference/LR_Books.png";
        private const string LockpickSpritePath = "Assets/Prefabs/Interactables/Art/Pickups/Pickup_ImprovisedLockpick.png";
        private const string ScrewdriverSpritePath = "Assets/Prefabs/Interactables/Art/Pickups/Pickup_Screwdriver.png";
        private const string KeyYellowSpritePath = "Assets/Prefabs/Interactables/Art/Pickups/Pickup_Key_Yellow.png";
        private const string CrowbarSpritePath = "Assets/Prefabs/Interactables/Art/Pickups/Pickup_Crowbar.png";
        private const string ChestSpritePath = "Assets/Scenes/Sprites/chest.png";
        private const string ToolboxLockedSpritePath = "Assets/Prefabs/Interactables/Art/Toolbox_Locked.png";

        // L2 Emotes & Audio clips (reused read-only from Assets/Art/L2 & Assets/Audio/L2)
        private const string EmoteAlertPath = "Assets/Art/L2/ThirdParty/Kenney/Emotes/emote_alert.png";
        private const string EmoteQuestionPath = "Assets/Art/L2/ThirdParty/Kenney/Emotes/emote_question.png";
        private const string EmoteSleepPath = "Assets/Art/L2/ThirdParty/Kenney/Emotes/emote_sleep.png";
        private const string EmoteBarkPath = "Assets/Art/L2/ThirdParty/Kenney/Emotes/emote_bark.png";
        private const string EmoteHeartPath = "Assets/Art/L2/ThirdParty/Kenney/Emotes/emote_heart.png";
        private const string AudioFootstepPath = "Assets/Audio/L2/ThirdParty/footstep.ogg";
        private const string AudioSnorePath = "Assets/Audio/L2/ThirdParty/snore.ogg";
        private const string AudioTvStaticPath = "Assets/Audio/L2/ThirdParty/tv_static.wav";
        private const string AudioDogBarkPath = "Assets/Audio/L2/ThirdParty/dog_bark.wav";

        private static bool _useRoomSlotSorting;

        [MenuItem("HouseArrest/L3/Create L3 Scene from L2 Map", priority = 1)]
        public static void CreateL3FromL2Map()
        {
            BuildL3Scene(preferL2Map: true);
        }

        public static void CreateL3FromBaseMap()
        {
            BuildL3Scene(preferL2Map: true);
        }

        public static void BuildL3SceneSilent(bool preferL2Map = true)
        {
            BuildL3Scene(preferL2Map, interactiveDialogs: false);
        }

        private static void BuildL3Scene(bool preferL2Map, bool interactiveDialogs = true)
        {
            bool usingL2Map = preferL2Map && File.Exists(L2MapScenePath);
            string sourceScenePath = usingL2Map ? L2MapScenePath : BaseScenePath;

            if (!File.Exists(sourceScenePath))
            {
                if (interactiveDialogs) EditorUtility.DisplayDialog("找不到底图场景", $"未找到 {L2MapScenePath} 或 {BaseScenePath}。", "知道了");
                return;
            }

            if (interactiveDialogs && File.Exists(TargetScenePath))
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "覆盖确认",
                    $"{TargetScenePath} 已存在，是否基于最新的 {(usingL2Map ? "Level 2 完整装修地图 (L2_House.unity)" : "Base.unity")} 重新生成？（原底图不会被修改）",
                    "重新生成",
                    "取消"
                );
                if (!overwrite) return;
            }

            // An existing L3 scene keeps its .meta GUID and all build profile references.
            if (File.Exists(TargetScenePath))
            {
                File.Copy(sourceScenePath, TargetScenePath, overwrite: true);
                AssetDatabase.ImportAsset(TargetScenePath, ImportAssetOptions.ForceSynchronousImport);
            }
            else if (!AssetDatabase.CopyAsset(sourceScenePath, TargetScenePath))
            {
                if (interactiveDialogs) EditorUtility.DisplayDialog("复制失败", $"无法复制 {sourceScenePath} 到 {TargetScenePath}。", "知道了");
                return;
            }
            AssetDatabase.Refresh();

            Scene scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

            Sprite markerSprite = EnsureMarkerSprite();
            Sprite zoneFrameSprite = EnsureZoneFrameSprite();
            Sprite clueNoteSprite = EnsureClueNoteSprite();
            Sprite stairsSprite = EnsureStairsSprite();
            Sprite boardedWindowSprite = EnsureBoardedWindowSprite();
            Sprite chestSprite = LoadFirstSprite(ChestSpritePath) ?? zoneFrameSprite;
            Sprite lockedToolboxSprite = LoadFirstSprite(ToolboxLockedSpritePath) ?? chestSprite;
            L3_LevelConfig config = EnsureDefaultConfig();

            // Auto-detect upstairs (contains PlayerRoom) vs downstairs (contains Kitchen/Garage)
            // Works identically on L2_House.unity (GF=upstairs, 1F=downstairs) and Base.unity (1F=upstairs, GF=downstairs)!
            GameObject upstairsRoot = FindFloorContaining("PlayerRoom") ?? GameObject.Find("GF") ?? GameObject.Find("1F");
            GameObject downstairsRoot = FindFloorContaining("Kitchen") ?? FindFloorContaining("Garage") ?? GameObject.Find("1F") ?? GameObject.Find("GF");

            Vector2 us = upstairsRoot != null ? (Vector2)upstairsRoot.transform.position : Vector2.zero;
            Vector2 ds = downstairsRoot != null ? (Vector2)downstairsRoot.transform.position : new Vector2(-8.15f, -1f);

            // Strip L2-only gameplay objects while keeping 100% of L2's decorated rooms, furniture, garage, garden,
            // 6 lockpick room doors, bedroom wardrobe hangers & ZStairs
            if (usingL2Map)
            {
                DestroyIfExists("FrontDoorRoute");
                DestroyIfExists("L2ExtraRoutes");
                DestroyIfExists("L2 Wardrobe Search UI");
                DestroyIfExists("L2Floors");
                DestroyIfExists("StairCorridor");
                PreserveRoomZones(upstairsRoot);
                PreserveRoomZones(downstairsRoot);
                DestroyChildIfExists(upstairsRoot, "L2_Content");
                DestroyChildIfExists(upstairsRoot, "Dad Public Patrol");
                DestroyChildIfExists(downstairsRoot, "L2_Content");
                if (upstairsRoot != null)
                {
                    Transform tvRoom = upstairsRoot.transform.Find("DadTVRoom");
                    if (tvRoom != null)
                    {
                        var toRemove = new List<GameObject>();
                        foreach (Transform child in tvRoom)
                        {
                            if (child == null) continue;
                            string n = child.name;
                            if (n.Contains("Snack") || n.Contains("BlindSpot") || n.Contains("DadSpawn"))
                            {
                                toRemove.Add(child.gameObject);
                            }
                        }
                        foreach (var go in toRemove) Object.DestroyImmediate(go);
                    }
                }

                // Strip all L2 runtime MonoBehaviours (L2FrontDoorRoute, L2HUD, L2Floor*, L2PlayerPhysics, etc.)
                // so zero L2 gameplay runs on top of L3
                StripAllL2RuntimeScripts(scene);

                foreach (var prompt in Object.FindObjectsByType<InteractablePromptEffect>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (prompt.gameObject.name == "StudyWindow")
                        Object.DestroyImmediate(prompt);
                }

                // Keep the source map geometry. Level-specific restrictions belong on L3 interaction objects.
            }

            // Disable any L1-specific UI inherited from Base.unity inside L3_Countermeasures ONLY
            GameObject l1Ui = GameObject.Find("L1_UI");
            if (l1Ui != null) l1Ui.SetActive(false);

            // Remove any leftover L3 nodes if re-running
            DestroyIfExists("--- L3_MANAGERS ---");
            DestroyIfExists("--- L3_GAMEPLAY_OBJECTS ---");
            DestroyIfExists("--- L3_UPSTAIRS_OBJECTS ---");
            DestroyIfExists("--- L3_DOWNSTAIRS_OBJECTS ---");
            DestroyIfExists("L3_Player");

            // Remove any missing MonoBehaviours left over from stripped L2 scripts so Console has 0 warnings
            RemoveAllMissingScriptsInScene(scene);

            // Configure latest b582330 RoomWallVisibilityManager & RoomSlotSortingManager from L2_House.unity:
            // L3_FloorController disables inactive-floor zone colliders automatically, so set restrictToFloor = false
            // (zero dependency on L2Floors, zero modifications to shared scripts!)
            _useRoomSlotSorting = ConfigureRoomWallAndSortingManagers(downstairsRoot);
            if (usingL2Map) ConfigureYardFenceLayers(downstairsRoot);
            var carFootprint = downstairsRoot?.transform
                .Find("Garage/Screenshot Garage Dressing/BlackCar_On_Lift/Solid Car Body")?.GetComponent<BoxCollider2D>();
            if (carFootprint != null)
            {
                carFootprint.offset = new Vector2(-0.07f, 1.73f);
                carFootprint.size = new Vector2(4.85f, 2.12f);
            }

            // Only normalize furniture sorting orders when running on legacy maps without RoomSlotSortingManager
            if (usingL2Map && !_useRoomSlotSorting)
            {
                NormalizeL2FurnitureSortingOrders(scene);
            }

            // Configure unified team pixel-art HUD (LevelHUDBridge + L3_HUDBridgeAdapter) matching L1 & L2
            ConfigureSharedLevelHUD();

            // 0. Ensure Shared SearchSystem_UI.prefab exists (reuse L2's instance if present, else instantiate fresh)
            SearchContainerUI existingSearchUi = Object.FindFirstObjectByType<SearchContainerUI>(FindObjectsInactive.Include);
            if (existingSearchUi != null)
            {
                existingSearchUi.gameObject.name = "SearchSystem_UI";
                existingSearchUi.gameObject.SetActive(true);
            }
            else
            {
                GameObject searchUiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SharedSearchSystemUIPath);
                if (searchUiPrefab != null)
                {
                    GameObject searchUi = (GameObject)PrefabUtility.InstantiatePrefab(searchUiPrefab);
                    searchUi.name = "SearchSystem_UI";
                }
            }

            // 1. Create L3 Managers
            GameObject managers = new GameObject("--- L3_MANAGERS ---");
            L3_CoreBridge bridge = managers.AddComponent<L3_CoreBridge>();
            bridge.SetConfig(config);
            L3_KeypadOverlay keypad = managers.AddComponent<L3_KeypadOverlay>();
            L3_LevelController levelController = managers.AddComponent<L3_LevelController>();
            L3_WhiteboxHUD hud = managers.AddComponent<L3_WhiteboxHUD>();
            managers.AddComponent<L3_SceneDoorGuard>();

            // Wrap all existing DoorControllers from L2 map:
            // - Preserve the shared door visuals and restore L3 access to rooms unavailable in L2.
            // - Keep Door_Front locked for L3 Exit1_FrontDoor (double-lock / Mom backup key)
            // - Unlock Door_Backyard (L2 used Yard Key which doesn't exist in L3; L3 Exit3_YardDoor handles reinforced lock)
            var existingDoors = Object.FindObjectsByType<DoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var door in existingDoors)
            {
                if (door == null) continue;
                door.interactionHandledExternally = true;
                door.enabled = false;
                if (L3_DoorAdapter.IsFixedOpenPassage(door)) continue;
                string doorName = door.gameObject.name;
                if (doorName.Contains("Door_Front"))
                {
                    door.isLocked = true;
                    door.needsLockpick = false;
                    door.ApplyDoorState();
                    continue;
                }
                door.isLocked = false;
                if (doorName.Contains("Door_Backyard")) door.needsLockpick = false;
                if (doorName.StartsWith("Door_ParentsRoom"))
                {
                    door.name = "Door_ParentsRoom (主卧 · 强化锁)";
                    door.needsLockpick = false;
                }
                else if (doorName.StartsWith("Door_AliceRoom"))
                {
                    door.name = "Door_AliceRoom (需简易开锁器)";
                    door.needsLockpick = true;
                }
                else if (doorName.StartsWith("Garage_Door"))
                {
                    door.name = "Garage_Door (需简易开锁器)";
                    door.needsLockpick = true;
                }
                door.ApplyDoorState();
                var adapter = door.GetComponent<L3_DoorAdapter>();
                if (adapter == null)
                {
                    adapter = door.gameObject.AddComponent<L3_DoorAdapter>();
                }
                if (doorName.StartsWith("Door_ParentsRoom"))
                {
                    adapter.ConfigureAsReinforcedLock(true);
                }
                else if (doorName.Contains("Door_Backyard"))
                {
                    door.name = "Door_Backyard (后院门 · 强化锁 / 后院钥匙)";
                    adapter.ConfigureAsReinforcedLock(true, allowYardKey: true);
                }
            }

            // Convert L2's built-in Wardrobe prefabs into L3 hiding spots (disabling conflicting Wardrobe/SearchContainer on L3 instances)
            AdaptExistingWardrobesForL3();

            // Nudge L2's decorative Slippers slightly right so they sit cleanly off the wall line in L3
            var slippersGo = GameObject.Find("Slippers");
            if (slippersGo != null)
            {
                slippersGo.transform.position += new Vector3(0.55f, 0f, 0f);
            }

            // Remove/hide leftover L2 Snack pickups (L3 uses Premium Sausage in kitchen cabinet)
            foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (tr != null && tr.name.StartsWith("Item_Snack"))
                {
                    tr.gameObject.SetActive(false);
                    try { Object.DestroyImmediate(tr.gameObject); } catch { }
                }
            }

            // 2. Create Floor-Separated Gameplay Containers
            GameObject upstairsGameplay = new GameObject("--- L3_UPSTAIRS_OBJECTS ---");
            GameObject downstairsGameplay = new GameObject("--- L3_DOWNSTAIRS_OBJECTS ---");

            // Check if real walkable ZStairs from L2_House.unity exists
            GameObject zStairs = GameObject.Find("ZStairs");
            if (zStairs != null)
            {
                WireZStairsAndFloorController(managers, upstairsRoot, downstairsRoot, upstairsGameplay, downstairsGameplay, zStairs);
            }

            // =========================================================================
            // UPSTAIRS (GF in L2_House.unity, anchored to `us`, walkable x: -22..13, y: -11..16)
            // Aligned cleanly with L2's decorated bedroom, study, Alice room, and parents' master bedroom!
            // =========================================================================
            Transform spawnPoint = CreatePoint("Spawn_PlayerBedroom", upstairsGameplay.transform, us + new Vector2(9.77f, -6.10f));

            // Player Bedroom (PlayerRoom): keep Sock; Hangers are inside the bedroom wardrobe SearchContainer
            CreateSpriteProp("SafeBox_Bedroom", upstairsGameplay.transform, us + new Vector2(11.4f, -8.4f), 1.15f, new Color(0.76f, 0.9f, 1f, 1f), chestSprite, "安全箱\nSafeBox")
                .AddComponent<L3_SafeBoxInteractable>();
            CreateZoneInteractable("CraftingDesk_Bedroom", upstairsGameplay.transform, us + new Vector2(5.5f, -2.2f), new Vector2(1.6f, 1.05f), new Color(1f, 0.85f, 0.45f, 0.9f), zoneFrameSprite, "书桌制作台\nCrafting")
                .AddComponent<L3_CraftingDesk>();
            CreateArtPickup("Pickup_Sock_Bedroom", upstairsGameplay.transform, us + new Vector2(4.2f, -4.5f), L3_ItemId.Sock, "Laundry Basket", SockSpritePath, markerSprite);

            // Study Room (StudyRoom: L2 Bookcase at (4.7,5.4), Writing desk at (11.0,0.7))
            // Use clean invisible hiding trigger over L2's existing Bookcase so zero extra furniture is added on L2's map!
            CreateSpritePickup("Pickup_SafeClue_Study", upstairsGameplay.transform, us + new Vector2(9.5f, 2.5f), L3_ItemId.SafeClue, "Study Desk", clueNoteSprite, 0.9f);
            CreateArtPickup("Pickup_Screwdriver_Study", upstairsGameplay.transform, us + new Vector2(11.5f, 3.8f), L3_ItemId.Screwdriver, "Study Drawer", ScrewdriverSpritePath, markerSprite);
            CreateCollectibleProp("Collectible_Textbook_1_Study", upstairsGameplay.transform, us + new Vector2(6.8f, 1.5f), "Textbook #1", TextbookSpritePath);
            CreateHidingSpot("Hide_StudyWardrobe", upstairsGameplay.transform, us + new Vector2(4.7f, 4.45f), "Study Bookcase", zoneFrameSprite, new Vector2(0f, 0.75f));

            // Parents' Bedroom (MainBedRoom: L2 Double Bed at (-16.5,12.2))
            // Safe (passcode 1203 from Study) holds Key #1; Key #2 is pickpocketed from Mom or Dad!
            CreateCollectibleProp("Collectible_Textbook_2_MainBedroom", upstairsGameplay.transform, us + new Vector2(-11.0f, 9.0f), "Textbook #2", TextbookSpritePath);
            CreateSpriteProp("Safe_ParentsBedroom_Key1", upstairsGameplay.transform, us + new Vector2(-19.8f, 12.2f), 1.3f, new Color(0.84f, 0.87f, 0.94f, 1f), chestSprite, "保险柜\n(钥匙#1)")
                .AddComponent<L3_SafeCodePuzzle>();
            var confSafeObj = CreateSpriteProp("ConfiscatedSafe_ParentsBedroom", upstairsGameplay.transform, us + new Vector2(-19.8f, 15.0f), 1.2f, Color.white, lockedToolboxSprite, "没收保险柜\n(可选)");
            confSafeObj.AddComponent<L3_SafeCodePuzzle>().ConfigureAsConfiscatedSafe(true);
            CreateHidingSpot("Hide_ParentsBed", upstairsGameplay.transform, us + new Vector2(-16.5f, 12.2f), "Parents' Bed", zoneFrameSprite, new Vector2(0f, -1.6f));

            // Alice's Bedroom (Single Bed at (11.0,12.2), Desk/Bookcase at (8.0,14.2)) + Real NPC_Alice in upstairs hallway
            CreateHidingSpot("Hide_AliceBed", upstairsGameplay.transform, us + new Vector2(11.0f, 12.2f), "Alice's Bed", zoneFrameSprite, new Vector2(-1.4f, 0f));
            CreateArtPickup("Pickup_Screwdriver_AliceRoom", upstairsGameplay.transform, us + new Vector2(8.0f, 14.0f), L3_ItemId.Screwdriver, "Alice's Desk", ScrewdriverSpritePath, markerSprite);
            CreateArtPickup("Pickup_Sock_AliceRoom", upstairsGameplay.transform, us + new Vector2(4.5f, 10.5f), L3_ItemId.Sock, "Alice's Room", SockSpritePath, markerSprite);
            Transform[] aliceWPs =
            {
                CreatePoint("WP_Alice_1", upstairsGameplay.transform, us + new Vector2(-3.0f, 15.0f)),
                CreatePoint("WP_Alice_2", upstairsGameplay.transform, us + new Vector2(-3.0f, 10.0f)),
                CreatePoint("WP_Alice_3", upstairsGameplay.transform, us + new Vector2(-3.0f, 4.0f)),
                CreatePoint("WP_Alice_4", upstairsGameplay.transform, us + new Vector2(-3.0f, -2.5f))
            };
            // Load L2 Emote sprites & Audio clips for L3 NPCs
            Sprite emoteAlert = LoadFirstSprite(EmoteAlertPath);
            Sprite emoteQuestion = LoadFirstSprite(EmoteQuestionPath);
            Sprite emoteSleep = LoadFirstSprite(EmoteSleepPath);
            Sprite emoteBark = LoadFirstSprite(EmoteBarkPath);
            Sprite emoteHeart = LoadFirstSprite(EmoteHeartPath);
            AudioClip stepClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFootstepPath);
            AudioClip snoreClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioSnorePath);
            AudioClip tvClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioTvStaticPath);
            AudioClip barkClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDogBarkPath);

            var aliceObj = CreateArtInteractable("NPC_Alice", upstairsGameplay.transform, us + new Vector2(-3.0f, 14.0f), AlicePrefabPath, new Vector2(1.2f, 1.2f), new Color(0.95f, 0.45f, 0.78f, 0.9f), markerSprite, "Alice", scaleOverride: 0.48f);
            var aliceComp = aliceObj.AddComponent<L3_AliceBribeInteractable>();
            aliceComp.ConfigureWaypoints(aliceWPs);
            var aliceDoor = upstairsRoot == null ? null : System.Array.Find(
                upstairsRoot.GetComponentsInChildren<DoorController>(true),
                door => door.name.StartsWith("Door_AliceRoom"));
            aliceComp.ConfigureBedroomDoor(aliceDoor != null ? aliceDoor.transform : null);
            aliceComp.ConfigureBounds(us + new Vector2(-5.0f, -4.0f), us + new Vector2(-1.0f, 15.8f));
            aliceComp.ConfigureFeedback(emoteAlert, emoteHeart, stepClip);

            // Camera #1 (Real Interactable_Camera prefab in upstairs hallway)
            var cam1 = CreateArtInteractable("Camera_1_Upstairs", upstairsGameplay.transform, us + new Vector2(-0.22f, 16.42f), CameraPrefabPath, new Vector2(0.9f, 0.9f), new Color(1f, 0.95f, 0.25f, 0.9f), markerSprite, "摄像头#1");
            cam1.AddComponent<L3_SecurityCamera>().Configure("Hallway Camera", -90f, 35f, 0.9f, 8.0f, 22f);

            // Fallback interactive stairs ONLY when running on old Base.unity without L2's walkable ZStairs
            Camera mainCam = Camera.main;
            if (zStairs == null)
            {
                GameObject stairsUpObj = CreateStretchedSpriteProp("Stairs_Upstairs_To_Downstairs", upstairsGameplay.transform, us + new Vector2(-3.0f, -9.0f), new Vector2(2.4f, 1.6f), Color.white, stairsSprite, "楼梯\n下楼去一楼");
                Transform stairsUpLanding = CreatePoint("StairLanding_Upstairs", upstairsGameplay.transform, us + new Vector2(-3.0f, -6.5f));
                GameObject stairsDownObj = CreateStretchedSpriteProp("Stairs_Downstairs_To_Upstairs", downstairsGameplay.transform, ds + new Vector2(37.0f, -7.5f), new Vector2(2.4f, 1.6f), Color.white, stairsSprite, "楼梯\n上楼回二楼");
                Transform stairsDownLanding = CreatePoint("StairLanding_Downstairs", downstairsGameplay.transform, ds + new Vector2(37.0f, -5.0f));
                stairsUpObj.AddComponent<L3_StairTransition>().Configure("[E] Go downstairs", stairsDownLanding, mainCam);
                stairsDownObj.AddComponent<L3_StairTransition>().Configure("[E] Go upstairs", stairsUpLanding, mainCam);
            }

            // =========================================================================
            // DOWNSTAIRS (1F in L2_House.unity, anchored to `ds`, local offsets x: 25..63, y: -19..17)
            // Aligned cleanly with L2's decorated Kitchen, Living Room, Garage (car on lift), and Garden!
            // =========================================================================

            // EXIT 1: Double-Lock Front Door (aligned with L2's Door_Front at (40.0, 17.0))
            if (usingL2Map && downstairsRoot != null)
            {
                // Seal the outer edge left open for the L2 exit sequence. L3 finishes at the door interaction.
                var frontBoundary = new GameObject("FrontDoor_OuterBoundary");
                frontBoundary.transform.SetParent(downstairsRoot.transform, false);
                frontBoundary.transform.localPosition = new Vector2(42f, 19f);
                frontBoundary.AddComponent<BoxCollider2D>().size = new Vector2(2.6f, 0.16f);
            }
            CreateZoneInteractable("Exit1_FrontDoor", downstairsGameplay.transform, ds + new Vector2(40.0f, 15.0f), new Vector2(3.0f, 1.1f), new Color(1f, 0.36f, 0.32f, 0.95f), zoneFrameSprite, "出口1：双锁大门")
                .AddComponent<L3_FrontDoorExit>();

            // EXIT 2: Garage Gate (inside L2's Racing/Repair Garage, left exit wall)
            CreateZoneInteractable("Exit2_GarageGate", downstairsGameplay.transform, ds + new Vector2(26.0f, -15.0f), new Vector2(1.4f, 3.2f), new Color(0.35f, 0.72f, 1f, 0.95f), zoneFrameSprite, "出口2：车库门")
                .AddComponent<L3_GarageGateExit>();

            // EXIT 3: Reinforced Yard Door (inside L2's Garden Yard, right fence gate)
            CreateZoneInteractable("Exit3_YardDoor", downstairsGameplay.transform, ds + new Vector2(62.2f, -5.0f), new Vector2(1.4f, 3.0f), new Color(0.35f, 0.95f, 0.52f, 0.95f), zoneFrameSprite, "出口3：外围院门（无锁）")
                .AddComponent<L3_YardDoorExit>();

            // Kitchen:
            // 1) Silver Fridge (NO lock -> invisible SearchContainer trigger directly on L2's silver fridge, opens shared Search UI with Cake)
            // 2) Locked Storage Cabinet (Basic Lock -> BasicLockpick or Alex trait -> Premium Sausage for Doge)
            var fridgeObj = new GameObject("Kitchen_Fridge_Cake");
            fridgeObj.transform.SetParent(downstairsGameplay.transform);
            fridgeObj.transform.position = new Vector3(ds.x + 25.4f, ds.y + 6.7f, 0f);
            var fridgeCol = fridgeObj.AddComponent<BoxCollider2D>();
            fridgeCol.isTrigger = true;
            fridgeCol.size = new Vector2(1.4f, 1.8f);
            AttachPixelSparkleEffect(fridgeObj.transform, detectRange: 2.2f);
            ConfigureSearchContainer(fridgeObj, "Fridge", SearchItemType.Cake, slotCount: 4);

            var coffeeCounter = System.Array.Find(downstairsRoot.GetComponentsInChildren<Transform>(true),
                child => child.name == "CoffeeCounter");
            Vector2 cupboardFront = coffeeCounter != null
                ? (Vector2)coffeeCounter.position + Vector2.down * 0.3f
                : ds + new Vector2(31.07f, 6.7f);
            var kitchenCab = new GameObject("Kitchen_LockedCabinet_Basic");
            kitchenCab.transform.SetParent(downstairsGameplay.transform);
            kitchenCab.transform.position = cupboardFront;
            var cabinetTrigger = kitchenCab.AddComponent<BoxCollider2D>();
            cabinetTrigger.isTrigger = true;
            cabinetTrigger.size = new Vector2(1.6f, 0.42f);
            AttachPixelSparkleEffect(kitchenCab.transform, detectRange: 2.2f);
            var cabinetPrompt = kitchenCab.GetComponentInChildren<InteractablePromptEffect>();
            if (cabinetPrompt != null)
            {
                var promptSettings = new SerializedObject(cabinetPrompt);
                promptSettings.FindProperty("glowOffset").vector3Value = Vector3.up * 0.5f;
                promptSettings.FindProperty("screenOffset").vector2Value = Vector2.zero;
                promptSettings.ApplyModifiedPropertiesWithoutUndo();
            }
            ConfigureSearchContainer(kitchenCab, "Cabinet", SearchItemType.Sausage);
            kitchenCab.GetComponent<SearchContainer>().enabled = false;
            var cabinet = kitchenCab.AddComponent<L3_KitchenCabinet>();
            cabinet.Configure("Kitchen Cabinet", L3_ItemId.PremiumSausage,
                L3_Constants.FlagKitchenCabinetOpen, L3_Constants.FlagDogeBribed, openSearchUI: true);
            var lockObject = new GameObject("Cabinet Lock");
            lockObject.transform.SetParent(kitchenCab.transform, false);
            lockObject.transform.localPosition = Vector3.up * 0.43f;
            lockObject.transform.localScale = new Vector3(0.35f, 0.35f, 1f);
            var lockRenderer = lockObject.AddComponent<SpriteRenderer>();
            lockRenderer.sprite = LoadFirstSprite("Assets/HUD UI/Art/padlock_icon.png");
            lockRenderer.sortingLayerName = _useRoomSlotSorting ? "Characters" : "Default";
            lockRenderer.sortingOrder = 1520;
            cabinet.ConfigureLockVisual(lockRenderer);

            // Garage: Screwdriver on Tool_Bench (Crowbar removed), Garage Door uses Basic Lock, Garage Exit uses Reinforced Lock or Alice's Remote
            CreateArtPickup("Pickup_Screwdriver_Garage", downstairsGameplay.transform, ds + new Vector2(33.0f, -13.8f), L3_ItemId.Screwdriver, "Workbench", ScrewdriverSpritePath, markerSprite);
            CreateCollectibleProp("Collectible_Textbook_3_LivingRoom", downstairsGameplay.transform, ds + new Vector2(48.0f, 11.10f), "Textbook #3", TextbookSpritePath);
            CreateHidingSpot("Hide_GarageShelf", downstairsGameplay.transform, ds + new Vector2(41.6f, -17.55f), "Garage Crates", zoneFrameSprite, new Vector2(0f, -0.65f));
            CreateHidingSpot("Hide_KitchenShelf", downstairsGameplay.transform, ds + new Vector2(30f, 2.45f), "Kitchen Island", zoneFrameSprite, new Vector2(0f, 0.75f));

            // Mom patrols the entrance before cooking in the kitchen.
            Transform momKitchenDoorway = CreatePoint("Doorway_Mom_Kitchen", downstairsGameplay.transform, ds + new Vector2(33.5f, 4.0f));
            // Mom stands directly below the Island chopping board on the checkered rug facing UP
            Transform momCookSpot = CreatePoint("Spot_Mom_Cooking", downstairsGameplay.transform, ds + new Vector2(30.0f, 2.65f));
            Transform[] momWPs =
            {
                CreatePoint("WP_Mom_1", downstairsGameplay.transform, ds + new Vector2(40.0f, 14.0f)),
                CreatePoint("WP_Mom_2", downstairsGameplay.transform, ds + new Vector2(40.0f, 4.0f)),
                CreatePoint("WP_Mom_3", downstairsGameplay.transform, ds + new Vector2(35.5f, 4.0f))
            };
            var momObj = CreateArtInteractable("NPC_Mom", downstairsGameplay.transform, ds + new Vector2(40.0f, 14.0f), MomPrefabPath, new Vector2(1.3f, 1.3f), new Color(0.9f, 0.25f, 0.38f, 0.9f), markerSprite, "Mom", scaleOverride: 0.50f);
            var momSched = momObj.AddComponent<L3_PickpocketWindowScheduler>();
            momSched.Configure(L3_ParentRole.Mom, L3_ItemId.Key2, momWPs, momCookSpot, Vector2.up, momKitchenDoorway);
            momSched.ConfigureFeedback(emoteAlert, emoteQuestion, emoteSleep, stepClip);

            // Dad sits squarely on the red sofa cushion and enters/exits via the front of the sofa (never climbs over the backrest!)
            Transform dadSofaFront = CreatePoint("Spot_Dad_SofaFront", downstairsGameplay.transform, ds + new Vector2(51.6f, 12.6f));
            Transform dadDozeSpot = CreatePoint("Spot_Dad_TVSofa", downstairsGameplay.transform, ds + new Vector2(48.5f, 13.85f));
            Transform[] dadWPs =
            {
                CreatePoint("WP_Dad_1", downstairsGameplay.transform, ds + new Vector2(45.5f, 15.0f)),
                CreatePoint("WP_Dad_2", downstairsGameplay.transform, ds + new Vector2(51.5f, 15.0f)),
                CreatePoint("WP_Dad_3", downstairsGameplay.transform, ds + new Vector2(51.5f, 6.5f)),
                CreatePoint("WP_Dad_4", downstairsGameplay.transform, ds + new Vector2(45.5f, 6.5f))
            };
            var dadObj = CreateArtInteractable("NPC_Dad", downstairsGameplay.transform, ds + new Vector2(45.5f, 15.0f), DadPrefabPath, new Vector2(1.4f, 1.4f), new Color(0.8f, 0.38f, 0.2f, 0.9f), markerSprite, "Dad", scaleOverride: 0.50f);
            var dadSched = dadObj.AddComponent<L3_PickpocketWindowScheduler>();
            dadSched.Configure(L3_ParentRole.Dad, L3_ItemId.Key2, dadWPs, dadDozeSpot, Vector2.down, dadSofaFront);
            dadSched.ConfigureFeedback(emoteAlert, emoteQuestion, emoteSleep, stepClip, snoreClip, tvClip);

            // Doge (Real NPC_Doge prefab inside L2's Garden Yard -> Premium Sausage #18, aligned to L2 scale 0.50)
            var dogeObj = CreateArtInteractable("NPC_Doge", downstairsGameplay.transform, ds + new Vector2(58.0f, -14.5f), DogePrefabPath, new Vector2(1.2f, 1.2f), new Color(0.9f, 0.7f, 0.25f, 0.9f), markerSprite, "Doge", scaleOverride: 0.50f);
            dogeObj.AddComponent<L3_DogeBribeInteractable>().ConfigureFeedback(emoteBark, emoteHeart, barkClip,
                LoadFirstSprite("Assets/Art/L2/ThirdParty/Kenney/kenney_1bit_key_yellow.png"));

            // Cameras #2 (Entrance) & #3 (Yard) using Real Interactable_Camera prefab
            var cam2 = CreateArtInteractable("Camera_2_Entrance", downstairsGameplay.transform, ds + new Vector2(44.0f, 16.5f), CameraPrefabPath, new Vector2(0.9f, 0.9f), new Color(1f, 0.95f, 0.25f, 0.9f), markerSprite, "摄像头#2");
            cam2.AddComponent<L3_SecurityCamera>().Configure("Entrance Camera", -120f, 40f, 0.85f, 8.5f, 22f);

            var cam3 = CreateArtInteractable("Camera_3_Yard", downstairsGameplay.transform, ds + new Vector2(59.5f, 2.0f), CameraPrefabPath, new Vector2(0.9f, 0.9f), new Color(1f, 0.95f, 0.25f, 0.9f), markerSprite, "摄像头#3");
            cam3.AddComponent<L3_SecurityCamera>().Configure("Yard Camera", -90f, 30f, 1.0f, 8.0f, 22f);

            // 3. Reuse existing Player_Alex / L2_Player_Alex (prevents duplicate players!)
            PlayerMovement existingMovement = Object.FindFirstObjectByType<PlayerMovement>();
            GameObject playerInstance;
            if (existingMovement != null)
            {
                playerInstance = existingMovement.gameObject;
                playerInstance.name = "L3_Player";
                spawnPoint.position = playerInstance.transform.position;

                // Deduplicate extra PlayerBackpack components if L2_House added a second one on top of Player_Alex.prefab
                var backpacks = playerInstance.GetComponents<PlayerBackpack>();
                for (int i = 1; i < backpacks.Length; i++)
                {
                    Object.DestroyImmediate(backpacks[i]);
                }
            }
            else
            {
                GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerAlexPrefabPath);
                if (playerPrefab != null)
                {
                    playerInstance = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                    playerInstance.name = "L3_Player";
                    playerInstance.transform.position = spawnPoint.position;
                }
                else
                {
                    playerInstance = new GameObject("L3_Player");
                    playerInstance.transform.position = spawnPoint.position;
                }
            }

            // Align player scale strictly with L1 & L2 (0.18, 0.18)
            Vector3 psCur = playerInstance.transform.localScale;
            playerInstance.transform.localScale = new Vector3(0.18f, 0.18f, psCur.z > 0.01f ? psCur.z : 1f);
            playerInstance.tag = L3_Constants.PlayerTag;
            var agent = playerInstance.GetComponent<L3_PlayerAgent>();
            if (agent == null) agent = playerInstance.AddComponent<L3_PlayerAgent>();
            agent.ConfigureAudio(stepClip);
            GameObject[] allCharPrefabs =
            {
                AssetDatabase.LoadAssetAtPath<GameObject>(PlayerAlexPrefabPath),
                AssetDatabase.LoadAssetAtPath<GameObject>(PlayerLeoPrefabPath),
                AssetDatabase.LoadAssetAtPath<GameObject>(PlayerMiaPrefabPath),
                AssetDatabase.LoadAssetAtPath<GameObject>(PlayerNinaPrefabPath)
            };
            agent.Configure(
                bridge,
                keypad,
                AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(AlexLibPath),
                AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(LeoLibPath),
                AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(MiaLibPath),
                AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(NinaLibPath),
                interactRadius: 2.2f,
                prefabs: allCharPrefabs
            );

            // 4. Bind CinemachineCamera (L2_FollowCamera or CinemachineCamera) tracking target to L3_Player
            BindCinemachineCamera(playerInstance.transform);

            // 5. Wire LevelController & HUD
            levelController.ConfigureReferences(bridge, playerInstance.transform, spawnPoint, mainCam);
            if (zStairs != null)
            {
                var stairs = zStairs.transform;
                var arrival = CreatePoint("Mom_StairArrival", stairs, stairs.TransformPoint(new Vector3(-6.15f, -8.5f)));
                var doorway = CreatePoint("Mom_StairDoorway", stairs, stairs.TransformPoint(new Vector3(-4.5f, -8.5f)));
                levelController.ConfigureMomStairs(arrival, doorway);
            }
            hud.ConfigureForAgent(bridge, levelController, agent);

            EditorSceneManager.SaveScene(scene, TargetScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[HouseArrest.L3] Created {TargetScenePath} from {sourceScenePath}! Template and all shared assets were NOT modified.");
            if (interactiveDialogs)
            {
                EditorUtility.DisplayDialog(
                    "L3 场景接入完成（已加载 Level 2 完整地图）",
                    $"已基于 {(usingL2Map ? "Level 2 完整装修地图 (L2_House.unity)" : "Base.unity")} 生成独立场景：\n{TargetScenePath}\n\n" +
                    "• L2_House.unity、Base.unity、Player Prefabs 与所有共享脚本均未修改\n" +
                    "• 已完整保留 Level 2 全部房间装修、车库、花园与可走 Z 形实体楼梯\n" +
                    "• 已将 L3 全部道具、保险柜、厨房灶台/客厅沙发扒窃点与三大出口对齐 L2 家具\n" +
                    "• 已接入共用背包/制作台 UI、UI-11 失败结算、躲藏暗角与父母动态视线锥\n\n" +
                    "直接点击 Play 即可完整游玩 L3 全流程！",
                    "完成"
                );
            }
        }

        private static void WireZStairsAndFloorController(
            GameObject managers,
            GameObject upstairsRoot,
            GameObject downstairsRoot,
            GameObject upstairsGameplay,
            GameObject downstairsGameplay,
            GameObject zStairs)
        {
            var upList = new List<GameObject>();
            var downList = new List<GameObject>();
            if (upstairsRoot != null) upList.Add(upstairsRoot);
            if (upstairsGameplay != null) upList.Add(upstairsGameplay);
            if (downstairsRoot != null) downList.Add(downstairsRoot);
            if (downstairsGameplay != null) downList.Add(downstairsGameplay);

            string upName = upstairsRoot != null ? upstairsRoot.name : "1F";
            string downName = downstairsRoot != null ? downstairsRoot.name : "GF";

            Transform flightUp = zStairs.transform.Find($"Flight_A ({upName})")
                ?? zStairs.transform.Find("Flight_A (1F)")
                ?? zStairs.transform.Find("Flight_A (GF)");
            Transform flightDown = zStairs.transform.Find($"Flight_B ({downName})")
                ?? zStairs.transform.Find("Flight_B (GF)")
                ?? zStairs.transform.Find("Flight_B (1F)");
            if (flightUp != null) upList.Add(flightUp.gameObject);
            if (flightDown != null) downList.Add(flightDown.gameObject);

            var floorCtrl = managers.AddComponent<L3_FloorController>();
            floorCtrl.ConfigureRoots(upList.ToArray(), downList.ToArray(), L3_FloorId.Upstairs);

            // Attach L3_FloorTrigger onto all ZStairs Trigger_* zones (matches current L2 naming: 1F=Upstairs, GF=Downstairs)
            foreach (Transform child in zStairs.transform)
            {
                if (child == null || !child.name.StartsWith("Trigger_")) continue;
                var col = child.GetComponent<Collider2D>();
                if (col == null) continue;
                col.isTrigger = true;

                bool isDownstairs = child.name.Contains("_" + downName);
                bool isDoor = child.name.EndsWith("_door");
                var trig = child.GetComponent<L3_FloorTrigger>() ?? child.gameObject.AddComponent<L3_FloorTrigger>();
                trig.Configure(isDownstairs ? L3_FloorId.Downstairs : L3_FloorId.Upstairs, isDoor);
            }
        }

        private static void AdaptExistingWardrobesForL3()
        {
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null) continue;
                string typeName = mb.GetType().Name;
                if (typeName != "Wardrobe") continue;

                GameObject go = mb.gameObject;
                mb.enabled = false;

                bool isBedroomWardrobe = go.name == "HidingSpot_Wardrobe"
                    || (go.transform.parent != null && go.transform.parent.name.Contains("PlayerRoom"));

                foreach (var childMb in go.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (childMb == null) continue;
                    string cn = childMb.GetType().Name;
                    if (cn == "GroundYSort" || cn == "Wardrobe")
                    {
                        childMb.enabled = false;
                    }
                    else if (cn == "SearchContainer" && !isBedroomWardrobe &&
                        !go.name.Contains("AliceRoom"))
                    {
                        // Keep Bedroom Wardrobe's SearchContainer (4 Hangers!) enabled to fund L2's 6 lockpick doors!
                        childMb.enabled = false;
                    }
                }

                if (!_useRoomSlotSorting)
                {
                    foreach (var sg in go.GetComponentsInChildren<UnityEngine.Rendering.SortingGroup>(true))
                        if (sg != null) { sg.sortingLayerName = "Default"; sg.sortingOrder = 1500; }
                    foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
                        if (sr != null) { sr.sortingLayerName = "Default"; sr.sortingOrder = 1500; }
                }

                // The starting wardrobe keeps both its searchable inventory and the L3 hide interaction.
                if (System.Array.Find(go.GetComponents<Collider2D>(), collider => collider.isTrigger) == null)
                {
                    var box = go.AddComponent<BoxCollider2D>();
                    box.isTrigger = true;
                    box.size = new Vector2(1.4f, 1.4f);
                }

                string spotLabel = go.name.Contains("MainBedRoom") ? "Parents' Wardrobe"
                    : go.name.Contains("AliceRoom") ? "Alice's Wardrobe"
                    : go.name.Contains("LivingRoom") ? "Living Room Wardrobe"
                    : "Bedroom Wardrobe";

                var spot = go.GetComponent<L3_HidingSpot>() ?? go.AddComponent<L3_HidingSpot>();
                spot.Configure(spotLabel);
            }
        }

        private static void NormalizeL2FurnitureSortingOrders(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    if (r.sortingOrder < -10)
                    {
                        int mapped = 100 + Mathf.Clamp((r.sortingOrder + 6000) / 5, 0, 1200);
                        r.sortingLayerName = "Default";
                        r.sortingOrder = mapped;
                    }
                }
                foreach (var sg in root.GetComponentsInChildren<UnityEngine.Rendering.SortingGroup>(true))
                {
                    if (sg == null) continue;
                    if (sg.sortingOrder < -10)
                    {
                        int mapped = 100 + Mathf.Clamp((sg.sortingOrder + 6000) / 5, 0, 1200);
                        sg.sortingLayerName = "Default";
                        sg.sortingOrder = mapped;
                    }
                }
            }
        }

        private static void ConfigureYardFenceLayers(GameObject downstairsRoot)
        {
            var source = downstairsRoot?.transform.Find("yard/Non-Collision /Fence")?.GetComponent<Tilemap>();
            if (source == null || source.transform.parent.Find("Fence (Rear)") != null) return;

            var rear = Object.Instantiate(source, source.transform.parent);
            rear.name = "Fence (Rear)";
            rear.GetComponent<TilemapRenderer>().sortingOrder = -1556;
            foreach (var cell in source.cellBounds.allPositionsWithin)
            {
                if (!source.HasTile(cell)) continue;
                bool isRear = (cell.y == -12 && cell.x >= 45 && cell.x <= 57) ||
                              (cell.y == 6 && cell.x >= 57 && cell.x <= 64);
                if (isRear) source.SetTile(cell, null);
                else rear.SetTile(cell, null);
            }

            var collisionRenderer = downstairsRoot.transform.Find("yard/Collision/Fence")?.GetComponent<TilemapRenderer>();
            if (collisionRenderer != null) collisionRenderer.enabled = false;
        }

        private static void PreserveRoomZones(GameObject floor)
        {
            var zones = floor?.transform.Find("L2_Content/Rooms");
            if (zones != null) zones.SetParent(floor.transform, true);
        }

        private static bool ConfigureRoomWallAndSortingManagers(GameObject downstairsRoot)
        {
            var wallMgr = Object.FindFirstObjectByType<RoomWallVisibilityManager>(FindObjectsInactive.Include);
            if (wallMgr != null)
            {
                var so = new SerializedObject(wallMgr);
                var prop = so.FindProperty("restrictToPlayerFloor");
                if (prop != null) prop.boolValue = false;
                var garageZone = downstairsRoot?.transform.Find("Rooms/Room_Garage")?.GetComponent<Collider2D>();
                var garageWall = downstairsRoot?.transform.Find("Garage/Non-Collision /Wall")?.GetComponent<Tilemap>();
                if (garageZone != null && garageWall != null)
                {
                    var mappings = so.FindProperty("mappings");
                    int index = mappings.arraySize++;
                    var garage = mappings.GetArrayElementAtIndex(index);
                    garage.FindPropertyRelative("enteredRoomName").stringValue = "Garage";
                    var zones = garage.FindPropertyRelative("roomZones");
                    zones.arraySize = 1;
                    zones.GetArrayElementAtIndex(0).objectReferenceValue = garageZone;
                    var walls = garage.FindPropertyRelative("wallTilemapsToHide");
                    walls.arraySize = 1;
                    walls.GetArrayElementAtIndex(0).objectReferenceValue = garageWall;
                    garage.FindPropertyRelative("decorationTilemapsToHide").arraySize = 0;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var sortMgr = Object.FindFirstObjectByType<RoomSlotSortingManager>(FindObjectsInactive.Include);
            if (sortMgr != null)
            {
                var so = new SerializedObject(sortMgr);
                var prop = so.FindProperty("restrictToFloor");
                if (prop != null) prop.boolValue = false;
                so.FindProperty("yardDepthProps").objectReferenceValue =
                    downstairsRoot?.transform.Find("yard/Non-Collision /Garden Dressing");
                so.FindProperty("garageDepthProps").objectReferenceValue =
                    downstairsRoot?.transform.Find("Garage/Screenshot Garage Dressing");
                so.ApplyModifiedPropertiesWithoutUndo();
                return SortingLayer.NameToID("Characters") != 0;
            }
            return false;
        }

        private static void ConfigureSharedLevelHUD()
        {
            var bridge = Object.FindFirstObjectByType<LevelHUDBridge>(FindObjectsInactive.Include);
            GameObject hudRoot;
            if (bridge != null)
            {
                hudRoot = bridge.gameObject;
                hudRoot.name = "Level HUD";
                hudRoot.SetActive(true);
            }
            else
            {
                hudRoot = new GameObject("Level HUD");
                bridge = hudRoot.AddComponent<LevelHUDBridge>();
            }

            GameObject hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SharedHUDPrefabPath);
            var so = new SerializedObject(bridge);
            var prefabProp = so.FindProperty("hudPrefab");
            if (prefabProp != null && hudPrefab != null) prefabProp.objectReferenceValue = hudPrefab;
            var nameProp = so.FindProperty("levelName");
            if (nameProp != null) nameProp.stringValue = "L3 — House Lockdown:Countermeasures";
            var objProp = so.FindProperty("objective");
            if (objProp != null) objProp.stringValue = "Escape the house and get to the party";
            so.ApplyModifiedPropertiesWithoutUndo();

            if (hudRoot.GetComponent<L3_HUDBridgeAdapter>() == null)
            {
                hudRoot.AddComponent<L3_HUDBridgeAdapter>();
            }
        }

        private static void StripAllL2RuntimeScripts(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                var mbs = root.GetComponentsInChildren<MonoBehaviour>(true);
                for (int i = 0; i < mbs.Length; i++)
                {
                    var mb = mbs[i];
                    if (mb == null) continue;
                    string tn = mb.GetType().Name;
                    if (tn.StartsWith("L2"))
                    {
                        Object.DestroyImmediate(mb);
                    }
                }
            }
        }

        private static void RemoveAllMissingScriptsInScene(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                RemoveMissingScriptsRecursive(root);
            }
        }

        private static void RemoveMissingScriptsRecursive(GameObject go)
        {
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            foreach (Transform child in go.transform)
            {
                if (child != null) RemoveMissingScriptsRecursive(child.gameObject);
            }
        }

        private static void BindCinemachineCamera(Transform target)
        {
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || mb.GetType().Name != "CinemachineCamera") continue;
                var so = new SerializedObject(mb);
                var prop = so.FindProperty("Target.TrackingTarget");
                if (prop != null)
                {
                    prop.objectReferenceValue = target;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                break;
            }
        }

        private static GameObject FindFloorContaining(string childRoomName)
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.transform.Find(childRoomName) != null)
                {
                    return root;
                }
            }
            return null;
        }

        private static void DestroyIfExists(string objectName)
        {
            // Iterate all scene roots so INACTIVE L2 leftovers (e.g. StairCorridor, L2 Wardrobe Search UI) are removed too!
            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].name == objectName)
                {
                    Object.DestroyImmediate(roots[i]);
                }
            }
        }

        private static void DestroyChildIfExists(GameObject parent, string childName)
        {
            if (parent == null) return;
            Transform child = parent.transform.Find(childName);
            if (child != null) Object.DestroyImmediate(child.gameObject);
        }

        private static Transform CreatePoint(string name, Transform parent, Vector2 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);
            return go.transform;
        }

        private static GameObject CreateInteractable(string name, Transform parent, Vector2 pos, Vector2 size, Color color, Sprite sprite, string label)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingLayerName = "Default";
            sr.sortingOrder = 1500;

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;

            AttachWorldLabel(go.transform, label, size.x, size.y, size.y * 0.65f + 0.35f);
            return go;
        }

        private static GameObject CreateArtInteractable(string name, Transform parent, Vector2 pos, string prefabPath, Vector2 fallbackSize, Color fallbackColor, Sprite fallbackSprite, string label, float scaleOverride = -1f)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                return CreateInteractable(name, parent, pos, fallbackSize, fallbackColor, fallbackSprite, label);
            }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.position = new Vector3(pos.x, pos.y, 0f);
            if (scaleOverride > 0f)
            {
                go.transform.localScale = new Vector3(scaleOverride, scaleOverride, 1f);
            }

            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                string typeName = mb.GetType().Name;
                if (typeName == "GroundYSort" || typeName == "SecurityCamera" || typeName == "Wardrobe" || typeName == "KitchenToolbox" || typeName == "PickupItem" || typeName == "SearchContainer")
                {
                    mb.enabled = false;
                }
            }

            string sortLayer = _useRoomSlotSorting ? "Characters" : "Default";
            if (_useRoomSlotSorting && go.GetComponent<UnityEngine.Rendering.SortingGroup>() == null)
            {
                var rootSg = go.AddComponent<UnityEngine.Rendering.SortingGroup>();
                rootSg.sortingLayerName = sortLayer;
                rootSg.sortingOrder = 1500;
            }
            foreach (var sg in go.GetComponentsInChildren<UnityEngine.Rendering.SortingGroup>(true))
            {
                if (sg != null) { sg.sortingLayerName = sortLayer; sg.sortingOrder = 1500; }
            }
            foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr != null)
                {
                    sr.sortingLayerName = sortLayer;
                    if (!_useRoomSlotSorting) sr.sortingOrder = 1500;
                }
            }

            var allCols = go.GetComponentsInChildren<Collider2D>(true);
            if (allCols.Length == 0)
            {
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                float invScale = go.transform.localScale.x > 0.01f ? 1f / go.transform.localScale.x : 1f;
                box.size = new Vector2(1.4f * invScale, 1.4f * invScale);
            }
            else
            {
                foreach (var c in allCols)
                {
                    if (c != null) c.isTrigger = true;
                }
            }

            return go;
        }

        private static void CreateArtHidingSpot(string name, Transform parent, Vector2 pos, string displayName, string prefabPath, Sprite fallbackSprite)
        {
            var go = CreateArtInteractable(name, parent, pos, prefabPath, new Vector2(1.4f, 1.1f), new Color(0.45f, 0.8f, 1f, 0.88f), fallbackSprite, $"H:{displayName}");
            go.AddComponent<L3_HidingSpot>().Configure(displayName);
        }

        private static void CreateArtPickup(string name, Transform parent, Vector2 pos, L3_ItemId itemId, string locationHint, string spriteAssetPath, Sprite fallbackSprite)
        {
            Sprite sp = LoadFirstSprite(spriteAssetPath) ?? fallbackSprite;
            CreateSpritePickup(name, parent, pos, itemId, locationHint, sp, 0.95f);
        }

        private static void CreateSpritePickup(string name, Transform parent, Vector2 pos, L3_ItemId itemId, string locationHint, Sprite sprite, float targetWorldSize)
        {
            var go = CreateSpriteProp(name, parent, pos, targetWorldSize, Color.white, sprite, L3_Constants.GetItemDisplayName(itemId));
            go.AddComponent<L3_ItemPickup>().Configure(itemId, locationHint);
        }

        private static void CreateHidingSpot(string name, Transform parent, Vector2 pos, string displayName, Sprite zoneFrameSprite, Vector2 sparkleOffset = default)
        {
            var go = CreateZoneInteractable(name, parent, pos, new Vector2(1.5f, 1.15f), new Color(0.45f, 0.85f, 1f, 0.88f), zoneFrameSprite, $"躲藏:{displayName}", sparkleOffset);
            go.AddComponent<L3_HidingSpot>().Configure(displayName);
        }

        private static GameObject CreateZoneInteractable(string name, Transform parent, Vector2 pos, Vector2 size, Color color, Sprite frameSprite, string label, Vector2 sparkleOffset = default)
        {
            // Zero placeholder box! Uses a clean invisible trigger over L2's real furniture/doors
            // paired with the team's unified 4-frame pixel sparkle (InteractablePromptEffect_Pixel.prefab).
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = size;

            AttachPixelSparkleEffect(go.transform, detectRange: Mathf.Max(2.2f, Mathf.Max(size.x, size.y) * 0.85f), localOffset: sparkleOffset);
            return go;
        }

        private static GameObject CreateStretchedSpriteProp(string name, Transform parent, Vector2 pos, Vector2 worldSize, Color tint, Sprite sprite, string label, bool belowFurniture = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);

            Vector2 spSize = sprite != null ? (Vector2)sprite.bounds.size : Vector2.one;
            float sx = worldSize.x / Mathf.Max(0.01f, spSize.x);
            float sy = worldSize.y / Mathf.Max(0.01f, spSize.y);
            go.transform.localScale = new Vector3(sx, sy, 1f);

            string sortLayer = (!belowFurniture && _useRoomSlotSorting) ? "Characters" : "Default";
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = tint;
            sr.sortingLayerName = sortLayer;
            sr.sortingOrder = belowFurniture ? 5 : (_useRoomSlotSorting ? 0 : 1500);
            if (!belowFurniture && _useRoomSlotSorting)
            {
                var sg = go.AddComponent<UnityEngine.Rendering.SortingGroup>();
                sg.sortingLayerName = sortLayer;
                sg.sortingOrder = 1500;
            }

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = spSize;

            AttachPixelSparkleEffect(go.transform, detectRange: 2.2f);
            return go;
        }

        private static void CreateCollectibleProp(string name, Transform parent, Vector2 pos, string label, string spritePath)
        {
            Sprite sp = LoadFirstSprite(spritePath);
            var go = CreateSpriteProp(name, parent, pos, 0.85f, Color.white, sp, $"{label}\n(收集品)");
            go.AddComponent<L3_CollectibleInteractable>().Configure(label, SearchItemType.Textbook);
        }

        private static void ConfigureSearchContainer(GameObject target, string displayName, SearchItemType itemInSlot0, int slotCount = 4)
        {
            var sc = target.GetComponent<SearchContainer>();
            if (sc == null) sc = target.AddComponent<SearchContainer>();
            var so = new SerializedObject(sc);
            so.FindProperty("containerName").stringValue = displayName;
            so.FindProperty("initializeWithHangers").boolValue = false;
            so.FindProperty("interactRange").floatValue = 2.2f;
            var slotsProp = so.FindProperty("slots");
            slotsProp.arraySize = Mathf.Max(1, slotCount);
            for (int i = 0; i < slotsProp.arraySize; i++)
            {
                slotsProp.GetArrayElementAtIndex(i).enumValueIndex = i == 0 ? (int)itemInSlot0 : (int)SearchItemType.None;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject CreateSpriteProp(string name, Transform parent, Vector2 pos, float targetWorldSize, Color tint, Sprite sprite, string label)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);

            Vector2 spSize = sprite != null ? (Vector2)sprite.bounds.size : Vector2.one;
            float maxDim = Mathf.Max(0.01f, Mathf.Max(spSize.x, spSize.y));
            float uniformScale = targetWorldSize / maxDim;
            go.transform.localScale = new Vector3(uniformScale, uniformScale, 1f);

            string sortLayer = _useRoomSlotSorting ? "Characters" : "Default";
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = tint;
            sr.sortingLayerName = sortLayer;
            sr.sortingOrder = _useRoomSlotSorting ? 0 : 1500;
            if (_useRoomSlotSorting)
            {
                var sg = go.AddComponent<UnityEngine.Rendering.SortingGroup>();
                sg.sortingLayerName = sortLayer;
                sg.sortingOrder = 1500;
            }

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            float minLocal = 1.25f / Mathf.Max(0.01f, uniformScale);
            col.size = new Vector2(Mathf.Max(spSize.x, minLocal), Mathf.Max(spSize.y, minLocal));

            AttachPixelSparkleEffect(go.transform, detectRange: 2.2f);
            return go;
        }

        private static void AttachPixelSparkleEffect(Transform parent, float detectRange = 2.2f, Vector2 localOffset = default)
        {
            GameObject sparklePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PixelSparklePrefabPath);
            if (sparklePrefab == null) return;

            GameObject fx = (GameObject)PrefabUtility.InstantiatePrefab(sparklePrefab, parent);
            fx.name = "SparklePrompt";
            fx.transform.localPosition = localOffset;
            // Counter parent non-uniform scale so sparkle stays crisp
            Vector3 ps = parent.localScale;
            fx.transform.localScale = new Vector3(
                1f / Mathf.Max(0.01f, Mathf.Abs(ps.x)),
                1f / Mathf.Max(0.01f, Mathf.Abs(ps.y)),
                1f
            );

            var comp = fx.GetComponent<InteractablePromptEffect>();
            if (comp != null)
            {
                var so = new SerializedObject(comp);
                var rangeProp = so.FindProperty("detectRange");
                if (rangeProp != null) rangeProp.floatValue = detectRange;
                var showEProp = so.FindProperty("showE");
                if (showEProp != null) showEProp.boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void AttachWorldLabel(Transform parent, string label, float parentScaleX, float parentScaleY, float worldYOffset)
        {
            GameObject lblHolder = new GameObject("Label");
            lblHolder.transform.SetParent(parent);
            lblHolder.transform.localPosition = Vector3.zero;
            lblHolder.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, parentScaleX), 1f / Mathf.Max(0.01f, parentScaleY), 1f);

            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(lblHolder.transform);
            textObj.transform.localPosition = Vector3.up * worldYOffset;
            textObj.transform.localScale = Vector3.one * 0.15f;

            var tm = textObj.AddComponent<TextMesh>();
            tm.text = label;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 20;
            tm.characterSize = 0.82f;
            tm.color = Color.white;

            var mr = textObj.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingLayerName = "Default";
                mr.sortingOrder = 1520;
            }
        }

        private static Sprite LoadFirstSprite(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (direct != null) return direct;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (obj is Sprite sp) return sp;
            }
            return null;
        }

        private static Sprite EnsureZoneFrameSprite()
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(ZoneFrameSpritePath);
            if (existing != null) return existing;

            const int w = 32, h = 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool outer = x < 2 || x >= w - 2 || y < 2 || y >= h - 2;
                    bool corner = (x < 6 || x >= w - 6) && (y < 6 || y >= h - 6) && (x < 3 || x >= w - 3 || y < 3 || y >= h - 3);
                    if (corner)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.95f));
                    else if (outer)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.65f));
                    else
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.14f));
                }
            }
            tex.Apply();
            return SaveAndImportPixelSprite(tex, ZoneFrameSpritePath, 32f);
        }

        private static Sprite EnsureClueNoteSprite()
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(ClueNoteSpritePath);
            if (existing != null) return existing;

            const int w = 16, h = 16;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color border = new Color(0.45f, 0.34f, 0.14f, 1f);
            Color paper = new Color(1f, 0.96f, 0.72f, 1f);
            Color fold = new Color(0.88f, 0.78f, 0.45f, 1f);
            Color ink = new Color(0.28f, 0.24f, 0.2f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (x < 2 || x > 13 || y < 1 || y > 14) { tex.SetPixel(x, y, clear); continue; }
                    if (x > 10 && y > 11 && (x - 10) + (y - 11) > 3) { tex.SetPixel(x, y, clear); continue; }
                    if (x == 2 || x == 13 || y == 1 || y == 14) { tex.SetPixel(x, y, border); continue; }
                    if (x >= 10 && y >= 11) { tex.SetPixel(x, y, fold); continue; }
                    bool line = (y == 10 || y == 7 || y == 4) && x >= 4 && x <= 11 && !(y == 4 && x > 9);
                    tex.SetPixel(x, y, line ? ink : paper);
                }
            }
            tex.Apply();
            return SaveAndImportPixelSprite(tex, ClueNoteSpritePath, 16f);
        }

        private static Sprite EnsureStairsSprite()
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(StairsSpritePath);
            if (existing != null) return existing;

            const int w = 32, h = 24;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color rail = new Color(0.36f, 0.22f, 0.1f, 1f);
            Color railHi = new Color(0.54f, 0.35f, 0.18f, 1f);
            Color treadLight = new Color(0.74f, 0.53f, 0.3f, 1f);
            Color treadMid = new Color(0.62f, 0.43f, 0.22f, 1f);
            Color riserDark = new Color(0.38f, 0.24f, 0.12f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (x < 3 || x >= w - 3)
                    {
                        tex.SetPixel(x, y, (x == 1 || x == w - 2) ? railHi : rail);
                        continue;
                    }
                    int stepRow = y % 4;
                    if (stepRow == 0) tex.SetPixel(x, y, riserDark);
                    else if (stepRow == 3) tex.SetPixel(x, y, treadLight);
                    else tex.SetPixel(x, y, treadMid);
                }
            }
            tex.Apply();
            return SaveAndImportPixelSprite(tex, StairsSpritePath, 16f);
        }

        private static Sprite EnsureBoardedWindowSprite()
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(BoardedWindowSpritePath);
            if (existing != null) return existing;

            const int w = 16, h = 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color frame = new Color(0.35f, 0.24f, 0.16f, 1f);
            Color glass = new Color(0.42f, 0.65f, 0.82f, 0.78f);
            Color plank = new Color(0.72f, 0.5f, 0.26f, 1f);
            Color plankEdge = new Color(0.45f, 0.29f, 0.14f, 1f);
            Color nail = new Color(0.2f, 0.22f, 0.26f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool isFrame = x < 2 || x >= w - 2 || y < 2 || y >= h - 2;
                    Color c = isFrame ? frame : glass;

                    bool inPlank = (y >= 5 && y <= 9) || (y >= 14 && y <= 18) || (y >= 23 && y <= 27);
                    if (inPlank)
                    {
                        bool edge = y == 5 || y == 9 || y == 14 || y == 18 || y == 23 || y == 27 || x == 0 || x == w - 1;
                        c = edge ? plankEdge : plank;
                        bool isNail = (x == 2 || x == w - 3) && (y == 7 || y == 16 || y == 25);
                        if (isNail) c = nail;
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return SaveAndImportPixelSprite(tex, BoardedWindowSpritePath, 16f);
        }

        private static Sprite SaveAndImportPixelSprite(Texture2D tex, string assetPath, float pixelsPerUnit)
        {
            string dir = Path.GetDirectoryName(assetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = pixelsPerUnit;
                importer.filterMode = FilterMode.Point;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Sprite EnsureMarkerSprite()
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(MarkerSpritePath);
            if (existing != null) return existing;

            string dir = Path.GetDirectoryName(MarkerSpritePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            Texture2D tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[16 * 16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.Apply();

            File.WriteAllBytes(MarkerSpritePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(MarkerSpritePath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(MarkerSpritePath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 16f;
                importer.filterMode = FilterMode.Point;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(MarkerSpritePath);
        }

        private static L3_LevelConfig EnsureDefaultConfig()
        {
            L3_LevelConfig existing = AssetDatabase.LoadAssetAtPath<L3_LevelConfig>(ConfigAssetPath);
            if (existing != null) return existing;

            L3_LevelConfig cfg = ScriptableObject.CreateInstance<L3_LevelConfig>();
            AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
            AssetDatabase.SaveAssets();
            return cfg;
        }
    }
}
#endif
