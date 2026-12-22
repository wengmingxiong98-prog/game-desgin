// SWE 305 House Arrest - Level 3
// Unity Editor utility: Menu -> HouseArrest / L3 / Build L3 Whitebox Scene
// Generates Assets/Scenes/L3_Countermeasures.unity matching the L3 Design Doc (1F + GF)
// with all 3 exits, 3 cameras, Mom/Dad pickpocket windows, Alice, Doge, Kitchen Cabinet,
// Parents' Safe, Hiding Spots, Nailed Windows, Stairs, and Whitebox Test Harness pre-wired.

#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HouseArrest.L3.Editor
{
    public static class L3_WhiteboxSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/L3_Countermeasures.unity";
        private const string ConfigAssetPath = "Assets/Scripts/Levels/L3/L3_DefaultConfig.asset";
        private const string WhiteboxSpritePath = "Assets/Scripts/Levels/L3/L3_WhiteboxSquare.png";

        public static void BuildWhiteboxScene()
        {
            Sprite squareSprite = EnsureWhiteboxSprite();
            L3_LevelConfig config = EnsureDefaultConfig();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Configure Main Camera for 2D top-down
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.orthographic = true;
                mainCam.orthographicSize = 7.5f;
                mainCam.backgroundColor = new Color(0.11f, 0.12f, 0.15f);
                mainCam.transform.position = new Vector3(17f, 2.5f, -10f);
            }

            // Root Managers
            GameObject managersRoot = new GameObject("--- L3_MANAGERS ---");
            L3_CoreBridge bridge = managersRoot.AddComponent<L3_CoreBridge>();
            bridge.SetConfig(config);
            L3_KeypadOverlay keypad = managersRoot.AddComponent<L3_KeypadOverlay>();
            L3_LevelController levelController = managersRoot.AddComponent<L3_LevelController>();
            L3_WhiteboxHUD hud = managersRoot.AddComponent<L3_WhiteboxHUD>();

            // Build Floor 1F (x: 0..22, y: 0..20)
            GameObject floor1FRoot = new GameObject("--- 1F (二楼) ---");
            BuildFloor1F(floor1FRoot.transform, squareSprite, out Transform playerSpawn, out Transform stair1FPos, out GameObject stair1FObj);

            // Build Floor GF (x: 34..58, y: 0..22)
            GameObject floorGFRoot = new GameObject("--- GF (一楼) ---");
            BuildFloorGF(floorGFRoot.transform, squareSprite, out Transform stairGFPos, out GameObject stairGFObj);

            // Wire Stair Transitions between 1F and GF
            var toGF = stair1FObj.AddComponent<L3_StairTransition>();
            toGF.Configure("[E] Go downstairs", stairGFPos, mainCam);

            var to1F = stairGFObj.AddComponent<L3_StairTransition>();
            to1F.Configure("[E] Go upstairs", stair1FPos, mainCam);

            // Build Whitebox Player at Spawn S (Player Bedroom)
            GameObject playerObj = CreateRect(
                "L3_WhiteboxPlayer",
                null,
                playerSpawn.position,
                new Vector2(0.75f, 0.75f),
                new Color(0.2f, 0.65f, 1f),
                squareSprite,
                sortingOrder: 10,
                addCollider: true,
                isTrigger: false
            );
            playerObj.tag = L3_Constants.PlayerTag;
            var rb = playerObj.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            var whiteboxPlayer = playerObj.AddComponent<L3_WhiteboxPlayer>();
            whiteboxPlayer.Configure(bridge, keypad, mainCam);
            AddWorldLabel(playerObj.transform, "Player", Vector3.up * 0.6f, Color.cyan);

            // Wire Controller & HUD
            levelController.ConfigureReferences(bridge, playerObj.transform, playerSpawn, mainCam);
            hud.Configure(bridge, levelController, whiteboxPlayer);

            // Save Scene
            string sceneDir = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(sceneDir) && !Directory.Exists(sceneDir))
            {
                Directory.CreateDirectory(sceneDir);
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[HouseArrest.L3] Whitebox scene generated successfully at {ScenePath}! Press Play to test all L3 routes.");
            EditorUtility.DisplayDialog(
                "L3 Whitebox Scene Ready",
                $"已成功生成白盒测试场景：\n{ScenePath}\n\n操作：WASD 移动 | Shift 静步 | E 交互\n直接点击 Play 即可完整测试 L3 三条出口、摄像头、扒窃与角色特性！",
                "太棒了"
            );
        }

        private static void BuildFloor1F(Transform parent, Sprite sprite, out Transform spawnPoint, out Transform stairLanding, out GameObject stairTrigger)
        {
            // Floor backdrop & Room zones
            CreateRect("1F_Backdrop", parent, new Vector2(11f, 10f), new Vector2(22f, 20f), new Color(0.22f, 0.23f, 0.26f), sprite, -10, false);
            CreateRoomZone("Room_ParentsBedroom", parent, new Vector2(5f, 16f), new Vector2(9.6f, 7.6f), new Color(0.32f, 0.27f, 0.30f), sprite, "父母主卧\nParents' Bedroom");
            CreateRoomZone("Room_AliceBedroom", parent, new Vector2(17f, 16f), new Vector2(9.6f, 7.6f), new Color(0.34f, 0.28f, 0.34f), sprite, "妹妹卧室\nAlice's Bedroom");
            CreateRoomZone("Room_Study", parent, new Vector2(17f, 8.5f), new Vector2(9.6f, 6.6f), new Color(0.26f, 0.30f, 0.28f), sprite, "书房\nStudy Room");
            CreateRoomZone("Room_PlayerBedroom", parent, new Vector2(17f, 2.5f), new Vector2(9.6f, 4.6f), new Color(0.24f, 0.29f, 0.36f), sprite, "主角卧室\nPlayer's Bedroom");
            CreateRoomZone("Room_1F_Hallway", parent, new Vector2(11f, 10f), new Vector2(2.4f, 19.6f), new Color(0.26f, 0.26f, 0.28f), sprite, "二楼走廊");
            CreateRoomZone("Room_1F_BathAndStairs", parent, new Vector2(5f, 6f), new Vector2(9.6f, 11.6f), new Color(0.25f, 0.28f, 0.30f), sprite, "卫生间 & 楼梯口");

            // Outer Perimeter Walls
            CreateWall("1F_Wall_Top", parent, new Vector2(11f, 20f), new Vector2(22.5f, 0.5f), sprite);
            CreateWall("1F_Wall_Bottom", parent, new Vector2(11f, 0f), new Vector2(22.5f, 0.5f), sprite);
            CreateWall("1F_Wall_Left", parent, new Vector2(0f, 10f), new Vector2(0.5f, 20.5f), sprite);
            CreateWall("1F_Wall_Right", parent, new Vector2(22f, 10f), new Vector2(0.5f, 20.5f), sprite);

            // Interior Partition Walls (leaving doorway gaps to hallway)
            CreateWall("1F_Wall_ParentsBottom", parent, new Vector2(5f, 12f), new Vector2(10f, 0.35f), sprite);
            CreateWall("1F_Wall_ParentsRightTop", parent, new Vector2(10f, 18.2f), new Vector2(0.35f, 3.6f), sprite);
            CreateWall("1F_Wall_ParentsRightBot", parent, new Vector2(10f, 13.2f), new Vector2(0.35f, 2.4f), sprite);

            CreateWall("1F_Wall_AliceBottom", parent, new Vector2(17f, 12f), new Vector2(10f, 0.35f), sprite);
            CreateWall("1F_Wall_AliceLeftTop", parent, new Vector2(12f, 18.2f), new Vector2(0.35f, 3.6f), sprite);
            CreateWall("1F_Wall_AliceLeftBot", parent, new Vector2(12f, 13.2f), new Vector2(0.35f, 2.4f), sprite);

            CreateWall("1F_Wall_StudyBottom", parent, new Vector2(17f, 5f), new Vector2(10f, 0.35f), sprite);
            CreateWall("1F_Wall_StudyLeftTop", parent, new Vector2(12f, 10.5f), new Vector2(0.35f, 3.0f), sprite);
            CreateWall("1F_Wall_StudyLeftBot", parent, new Vector2(12f, 6.2f), new Vector2(0.35f, 2.4f), sprite);

            CreateWall("1F_Wall_PlayerLeftBot", parent, new Vector2(12f, 1.2f), new Vector2(0.35f, 2.4f), sprite);

            // Player Spawn Point (S)
            GameObject spawnObj = new GameObject("Spawn_PlayerBedroom");
            spawnObj.transform.SetParent(parent);
            spawnObj.transform.position = new Vector3(15.5f, 2.5f, 0f);
            spawnPoint = spawnObj.transform;

            // Player Bedroom: SafeBox + Optional BasicLockpick + Sock
            GameObject safeBox = CreateInteractableBox("SafeBox_Bedroom", parent, new Vector2(20f, 1.5f), new Vector2(1.1f, 0.9f), new Color(0.25f, 0.55f, 0.9f), sprite, "安全箱\nSafeBox");
            safeBox.AddComponent<L3_SafeBoxInteractable>();

            CreatePickup("Pickup_Sock_Bedroom", parent, new Vector2(19.5f, 3.8f), L3_ItemId.Sock, "Laundry Basket", new Color(0.85f, 0.85f, 0.95f), sprite);
            CreatePickup("Pickup_BasicLockpick_Desk", parent, new Vector2(14f, 1.4f), L3_ItemId.BasicLockpick, "Desk", new Color(0.8f, 0.75f, 0.45f), sprite);

            // Parents' Bedroom: Key #1, Safe (Key #2), Confiscated Safe, Bed HidingSpot
            CreatePickup("Pickup_Key1_ParentsLocker", parent, new Vector2(7.5f, 18.5f), L3_ItemId.Key1, "Parents' Nightstand", new Color(1f, 0.85f, 0.2f), sprite);

            GameObject mainSafe = CreateInteractableBox("Safe_ParentsBedroom_Key2", parent, new Vector2(1.5f, 14.5f), new Vector2(1.1f, 1.1f), new Color(0.45f, 0.45f, 0.55f), sprite, "保险柜\n(钥匙#2)");
            mainSafe.AddComponent<L3_SafeCodePuzzle>();

            GameObject confSafe = CreateInteractableBox("ConfiscatedSafe_ParentsBedroom", parent, new Vector2(1.5f, 17.5f), new Vector2(1.0f, 1.0f), new Color(0.7f, 0.35f, 0.35f), sprite, "没收保险柜\n(可选)");
            var confComp = confSafe.AddComponent<L3_SafeCodePuzzle>();
            confComp.ConfigureAsConfiscatedSafe(true);

            CreateHidingSpot("Hide_ParentsBed", parent, new Vector2(4.5f, 17.2f), "Parents' Bed", sprite);

            // Study Room: Safe Clue (#14), Screwdriver (#6), HidingSpot
            CreatePickup("Pickup_SafeClue_StudyDesk", parent, new Vector2(16.5f, 9.2f), L3_ItemId.SafeClue, "Study Desk", new Color(0.95f, 0.9f, 0.6f), sprite);
            CreatePickup("Pickup_Screwdriver_Study", parent, new Vector2(19.5f, 9.8f), L3_ItemId.Screwdriver, "Study Drawer", new Color(0.75f, 0.8f, 0.85f), sprite);
            CreateHidingSpot("Hide_StudyWardrobe", parent, new Vector2(20.2f, 6.6f), "Study Wardrobe", sprite);

            // Alice's Bedroom + Alice NPC wandering 1F
            CreateHidingSpot("Hide_AliceBed", parent, new Vector2(19.5f, 15.2f), "Alice's Bed", sprite);
            Transform[] aliceWaypoints =
            {
                CreateWaypoint("WP_Alice_1", parent, new Vector2(15.5f, 16f)),
                CreateWaypoint("WP_Alice_2", parent, new Vector2(11f, 15.5f)),
                CreateWaypoint("WP_Alice_3", parent, new Vector2(11f, 9f)),
                CreateWaypoint("WP_Alice_4", parent, new Vector2(15f, 8.5f))
            };
            GameObject aliceObj = CreateInteractableBox("NPC_Alice", parent, new Vector2(15.5f, 16f), new Vector2(0.8f, 0.8f), new Color(0.95f, 0.45f, 0.75f), sprite, "Alice\n(告状妹妹)");
            var aliceComp = aliceObj.AddComponent<L3_AliceBribeInteractable>();
            aliceComp.ConfigureWaypoints(aliceWaypoints);

            // Security Camera #1 (1F Hallway)
            GameObject cam1 = CreateInteractableBox("Camera_1_1F_Hallway", parent, new Vector2(10.8f, 18.8f), new Vector2(0.65f, 0.65f), new Color(0.95f, 0.95f, 0.3f), sprite, "摄像头#1");
            cam1.AddComponent<L3_SecurityCamera>().Configure("Hallway Camera", -90f, 35f, 0.9f, 6.0f, 20f);

            // Stairs To GF
            stairTrigger = CreateInteractableBox("Stairs_1F_To_GF", parent, new Vector2(7.5f, 3.2f), new Vector2(2.2f, 1.5f), new Color(0.55f, 0.42f, 0.25f), sprite, "楼梯\nTo GF");
            GameObject landingObj = new GameObject("StairLanding_1F");
            landingObj.transform.SetParent(parent);
            landingObj.transform.position = new Vector3(9.5f, 3.2f, 0f);
            stairLanding = landingObj.transform;
        }

        private static void BuildFloorGF(Transform parent, Sprite sprite, out Transform stairLanding, out GameObject stairTrigger)
        {
            const float ox = 34f; // GF horizontal offset so 1F and GF sit cleanly side-by-side

            // Floor backdrop & Room zones
            CreateRect("GF_Backdrop", parent, new Vector2(ox + 12f, 11f), new Vector2(24f, 22f), new Color(0.20f, 0.22f, 0.24f), sprite, -10, false);
            CreateRoomZone("Room_Entrance", parent, new Vector2(ox + 9f, 19.5f), new Vector2(6f, 4.5f), new Color(0.30f, 0.28f, 0.24f), sprite, "玄关\nEntrance");
            CreateRoomZone("Room_LivingRoom", parent, new Vector2(ox + 17.5f, 17f), new Vector2(10.5f, 9.5f), new Color(0.28f, 0.26f, 0.32f), sprite, "客厅\nLiving Room (TV)");
            CreateRoomZone("Room_Kitchen", parent, new Vector2(ox + 4.5f, 11.5f), new Vector2(8.5f, 9f), new Color(0.30f, 0.32f, 0.26f), sprite, "厨房\nKitchen");
            CreateRoomZone("Room_Dining", parent, new Vector2(ox + 13.5f, 9.5f), new Vector2(8.5f, 7.5f), new Color(0.28f, 0.28f, 0.26f), sprite, "餐厅\nDining");
            CreateRoomZone("Room_Garage", parent, new Vector2(ox + 6f, 3.2f), new Vector2(11.5f, 6f), new Color(0.25f, 0.25f, 0.27f), sprite, "车库\nGarage");
            CreateRoomZone("Room_Yard", parent, new Vector2(ox + 19.5f, 5.5f), new Vector2(8.5f, 10.5f), new Color(0.20f, 0.34f, 0.22f), sprite, "后院\nYard");

            // Outer Perimeter Walls
            CreateWall("GF_Wall_TopLeft", parent, new Vector2(ox + 3.5f, 22f), new Vector2(7.5f, 0.5f), sprite);
            CreateWall("GF_Wall_TopRight", parent, new Vector2(ox + 17.5f, 22f), new Vector2(13.5f, 0.5f), sprite);
            CreateWall("GF_Wall_Bottom", parent, new Vector2(ox + 12f, 0f), new Vector2(24.5f, 0.5f), sprite);
            CreateWall("GF_Wall_LeftTop", parent, new Vector2(ox, 13.5f), new Vector2(0.5f, 17.5f), sprite);
            CreateWall("GF_Wall_RightTop", parent, new Vector2(ox + 24f, 16.5f), new Vector2(0.5f, 11.5f), sprite);
            CreateWall("GF_Wall_RightBot", parent, new Vector2(ox + 24f, 3.5f), new Vector2(0.5f, 7.5f), sprite);

            // Interior Dividers (with open doorways)
            CreateWall("GF_Wall_GarageTop", parent, new Vector2(ox + 4.5f, 6.5f), new Vector2(9f, 0.35f), sprite);
            CreateWall("GF_Wall_GarageRight", parent, new Vector2(ox + 12f, 2.5f), new Vector2(0.35f, 5f), sprite);
            CreateWall("GF_Wall_YardDividerTop", parent, new Vector2(ox + 15.5f, 10.8f), new Vector2(0.35f, 3.2f), sprite);
            CreateWall("GF_Wall_YardDividerBot", parent, new Vector2(ox + 15.5f, 2.5f), new Vector2(0.35f, 5f), sprite);

            // EXIT 1: Double-Lock Front Door
            GameObject frontDoor = CreateInteractableBox("Exit1_FrontDoor", parent, new Vector2(ox + 9f, 21.8f), new Vector2(3.2f, 0.8f), new Color(0.9f, 0.25f, 0.25f), sprite, "出口1：双锁大门\nL3_FrontDoor");
            frontDoor.AddComponent<L3_FrontDoorExit>();

            // EXIT 2: Garage Gate
            GameObject garageGate = CreateInteractableBox("Exit2_GarageGate", parent, new Vector2(ox + 0.3f, 3.2f), new Vector2(0.8f, 3.8f), new Color(0.25f, 0.55f, 0.95f), sprite, "出口2：车库门\nL3_GarageGate");
            garageGate.AddComponent<L3_GarageGateExit>();

            // EXIT 3: Reinforced Yard Door
            GameObject yardDoor = CreateInteractableBox("Exit3_YardDoor", parent, new Vector2(ox + 23.6f, 8.8f), new Vector2(0.8f, 2.6f), new Color(0.3f, 0.85f, 0.4f), sprite, "出口3：加固后院门\nL3_YardDoor");
            yardDoor.AddComponent<L3_YardDoorExit>();

            // Nailed Ground-Floor Windows (L3 Countermeasure!)
            GameObject win1 = CreateInteractableBox("NailedWindow_LivingRoom", parent, new Vector2(ox + 23.5f, 18.5f), new Vector2(0.6f, 2.2f), new Color(0.55f, 0.35f, 0.2f), sprite, "钉死窗户");
            win1.AddComponent<L3_NailedWindowFeedback>();
            GameObject win2 = CreateInteractableBox("NailedWindow_Kitchen", parent, new Vector2(ox + 0.5f, 14f), new Vector2(0.6f, 2.2f), new Color(0.55f, 0.35f, 0.2f), sprite, "钉死窗户");
            win2.AddComponent<L3_NailedWindowFeedback>();

            // Kitchen: Fridge (Cake #15) + Locked Cabinet (Basic Lock -> Premium Sausage #18)
            CreatePickup("Pickup_Cake_Fridge", parent, new Vector2(ox + 2.2f, 9.2f), L3_ItemId.Cake, "Fridge", new Color(1f, 0.7f, 0.8f), sprite);

            GameObject kitchenCabinet = CreateInteractableBox("Kitchen_LockedCabinet_Basic", parent, new Vector2(ox + 5.2f, 8.8f), new Vector2(1.4f, 1.0f), new Color(0.75f, 0.55f, 0.3f), sprite, "厨房上锁储物柜\n(基础锁:高级香肠)");
            kitchenCabinet.AddComponent<L3_KitchenCabinet>();

            // Garage: Crowbar (#7) + HidingSpot
            CreatePickup("Pickup_Crowbar_Garage", parent, new Vector2(ox + 9.2f, 4.5f), L3_ItemId.Crowbar, "Tool Rack", new Color(0.7f, 0.75f, 0.85f), sprite);
            CreateHidingSpot("Hide_GarageShelf", parent, new Vector2(ox + 10.6f, 1.8f), "Garage Shelf", sprite);
            CreateHidingSpot("Hide_LivingRoomShelf", parent, new Vector2(ox + 13.8f, 17.5f), "Living Room Cabinet", sprite);
            CreateHidingSpot("Hide_KitchenShelf", parent, new Vector2(ox + 3.8f, 14.5f), "Kitchen Shelf", sprite);

            // Mom (Patrols Entrance/Dining <-> Kitchen Stove Cooking Window -> MomBackupKey #13)
            Transform momCookSpot = CreateWaypoint("Spot_Mom_Cooking", parent, new Vector2(ox + 2.2f, 12.2f));
            Transform[] momWPs =
            {
                CreateWaypoint("WP_Mom_1", parent, new Vector2(ox + 9f, 18.5f)),
                CreateWaypoint("WP_Mom_2", parent, new Vector2(ox + 9f, 12.5f)),
                CreateWaypoint("WP_Mom_3", parent, new Vector2(ox + 13.5f, 12.5f))
            };
            GameObject momObj = CreateInteractableBox("NPC_Mom", parent, new Vector2(ox + 9f, 18.5f), new Vector2(0.9f, 0.9f), new Color(0.85f, 0.25f, 0.35f), sprite, "Mom\n(厨房扒窃窗口)");
            momObj.AddComponent<L3_PickpocketWindowScheduler>().Configure(L3_ParentRole.Mom, L3_ItemId.MomBackupKey, momWPs, momCookSpot, Vector2.left);

            // Dad (Patrols Living Room <-> TV Sofa Dozing Window -> GarageRemote #17)
            Transform dadDozeSpot = CreateWaypoint("Spot_Dad_TVSofa", parent, new Vector2(ox + 18.5f, 17.5f));
            Transform[] dadWPs =
            {
                CreateWaypoint("WP_Dad_1", parent, new Vector2(ox + 15.5f, 19.5f)),
                CreateWaypoint("WP_Dad_2", parent, new Vector2(ox + 21.5f, 19.5f)),
                CreateWaypoint("WP_Dad_3", parent, new Vector2(ox + 21.5f, 14.5f)),
                CreateWaypoint("WP_Dad_4", parent, new Vector2(ox + 15.5f, 14.5f))
            };
            GameObject dadObj = CreateInteractableBox("NPC_Dad", parent, new Vector2(ox + 18.5f, 19.5f), new Vector2(0.95f, 0.95f), new Color(0.75f, 0.35f, 0.2f), sprite, "Dad\n(客厅扒窃窗口)");
            dadObj.AddComponent<L3_PickpocketWindowScheduler>().Configure(L3_ParentRole.Dad, L3_ItemId.GarageRemote, dadWPs, dadDozeSpot, Vector2.right);

            // Doge (Yard near doghouse -> Premium Sausage #18)
            GameObject dogeObj = CreateInteractableBox("NPC_Doge", parent, new Vector2(ox + 19.5f, 4.2f), new Vector2(0.85f, 0.85f), new Color(0.85f, 0.65f, 0.25f), sprite, "Doge\n(高级香肠)");
            dogeObj.AddComponent<L3_DogeBribeInteractable>();

            // Security Cameras #2 (GF Entrance) & #3 (GF Yard)
            GameObject cam2 = CreateInteractableBox("Camera_2_GF_Entrance", parent, new Vector2(ox + 11.5f, 21.0f), new Vector2(0.65f, 0.65f), new Color(0.95f, 0.95f, 0.3f), sprite, "摄像头#2");
            cam2.AddComponent<L3_SecurityCamera>().Configure("Entrance Camera", -120f, 40f, 0.85f, 6.2f, 22f);

            GameObject cam3 = CreateInteractableBox("Camera_3_GF_Yard", parent, new Vector2(ox + 22.8f, 5.2f), new Vector2(0.65f, 0.65f), new Color(0.95f, 0.95f, 0.3f), sprite, "摄像头#3");
            cam3.AddComponent<L3_SecurityCamera>().Configure("Yard Camera", 145f, 35f, 1.05f, 6.0f, 20f);

            // Stairs From 1F
            stairTrigger = CreateInteractableBox("Stairs_GF_To_1F", parent, new Vector2(ox + 9.5f, 9.2f), new Vector2(2.2f, 1.5f), new Color(0.55f, 0.42f, 0.25f), sprite, "楼梯\nFrom 1F");
            GameObject landingObj = new GameObject("StairLanding_GF");
            landingObj.transform.SetParent(parent);
            landingObj.transform.position = new Vector3(ox + 11.5f, 9.2f, 0f);
            stairLanding = landingObj.transform;
        }

        #region Helper Builders

        private static GameObject CreateRect(string name, Transform parent, Vector2 pos, Vector2 size, Color color, Sprite sprite, int sortingOrder, bool addCollider, bool isTrigger = false)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;

            if (addCollider)
            {
                var col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = isTrigger;
            }
            return go;
        }

        private static void CreateRoomZone(string name, Transform parent, Vector2 pos, Vector2 size, Color color, Sprite sprite, string label)
        {
            CreateRect(name, parent, pos, size, color, sprite, -5, false);
            GameObject lblHolder = new GameObject($"{name}_Label");
            lblHolder.transform.SetParent(parent);
            lblHolder.transform.position = new Vector3(pos.x, pos.y, 0f);
            AddWorldLabel(lblHolder.transform, label, Vector3.zero, new Color(1f, 1f, 1f, 0.45f), 22);
        }

        private static void CreateWall(string name, Transform parent, Vector2 pos, Vector2 size, Sprite sprite)
        {
            GameObject wall = CreateRect(name, parent, pos, size, new Color(0.12f, 0.13f, 0.16f), sprite, 1, true, false);
            int obsLayer = LayerMask.NameToLayer(L3_Constants.ObstacleLayerName);
            if (obsLayer >= 0) wall.layer = obsLayer;
        }

        private static GameObject CreateInteractableBox(string name, Transform parent, Vector2 pos, Vector2 size, Color color, Sprite sprite, string label)
        {
            GameObject go = CreateRect(name, parent, pos, size, color, sprite, 3, true, true);
            GameObject lblHolder = new GameObject($"{name}_Label");
            lblHolder.transform.SetParent(go.transform);
            lblHolder.transform.localPosition = Vector3.zero;
            lblHolder.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, size.x), 1f / Mathf.Max(0.01f, size.y), 1f);
            AddWorldLabel(lblHolder.transform, label, Vector3.up * (size.y * 0.65f + 0.25f), Color.white, 18);
            return go;
        }

        private static void CreatePickup(string name, Transform parent, Vector2 pos, L3_ItemId itemId, string locationHint, Color color, Sprite sprite)
        {
            string label = L3_Constants.GetItemDisplayName(itemId);
            GameObject go = CreateInteractableBox(name, parent, pos, new Vector2(0.6f, 0.6f), color, sprite, label);
            var pickup = go.AddComponent<L3_ItemPickup>();
            pickup.Configure(itemId, locationHint);
        }

        private static void CreateHidingSpot(string name, Transform parent, Vector2 pos, string displayName, Sprite sprite)
        {
            GameObject go = CreateInteractableBox(name, parent, pos, new Vector2(1.1f, 0.9f), new Color(0.22f, 0.45f, 0.68f), sprite, $"H:{displayName}");
            go.AddComponent<L3_HidingSpot>().Configure(displayName);
        }

        private static Transform CreateWaypoint(string name, Transform parent, Vector2 pos)
        {
            GameObject wp = new GameObject(name);
            wp.transform.SetParent(parent);
            wp.transform.position = new Vector3(pos.x, pos.y, 0f);
            return wp.transform;
        }

        private static void AddWorldLabel(Transform parent, string text, Vector3 localOffset, Color color, int fontSize = 18)
        {
            GameObject obj = new GameObject("Text");
            obj.transform.SetParent(parent);
            obj.transform.localPosition = localOffset;
            obj.transform.localScale = Vector3.one * 0.14f;

            var tm = obj.AddComponent<TextMesh>();
            tm.text = text;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = fontSize;
            tm.characterSize = 0.85f;
            tm.color = color;

            var mr = obj.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 20;
        }

        private static Sprite EnsureWhiteboxSprite()
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteboxSpritePath);
            if (existing != null) return existing;

            string dir = Path.GetDirectoryName(WhiteboxSpritePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            Texture2D tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[16 * 16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.Apply();

            File.WriteAllBytes(WhiteboxSpritePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(WhiteboxSpritePath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(WhiteboxSpritePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 16f;
                importer.filterMode = FilterMode.Point;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(WhiteboxSpritePath);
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

        #endregion
    }
}
#endif
