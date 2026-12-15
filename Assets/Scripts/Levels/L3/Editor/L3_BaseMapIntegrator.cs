// SWE 305 House Arrest - Level 3
// Unity Editor utility: Menu -> HouseArrest / L3 / Create L3 Scene from Base.unity
// Copies Assets/Scenes/Base.unity -> Assets/Scenes/L3_Countermeasures.unity WITHOUT modifying Base.unity
// or any shared prefabs/scripts, then wires the real 4 character SpriteLibraries, CinemachineCamera,
// and all L3 exits, cameras, pickpocket windows, Alice, Doge, Safe, Kitchen Cabinet, and Stairs.

#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.U2D.Animation;

namespace HouseArrest.L3.Editor
{
    public static class L3_BaseMapIntegrator
    {
        private const string BaseScenePath = "Assets/Scenes/Base.unity";
        private const string TargetScenePath = "Assets/Scenes/L3_Countermeasures.unity";
        private const string ConfigAssetPath = "Assets/Scripts/Levels/L3/L3_DefaultConfig.asset";
        private const string MarkerSpritePath = "Assets/Scripts/Levels/L3/L3_WhiteboxSquare.png";

        private const string PlayerAlexPrefabPath = "Assets/Characters/Player_Alex.prefab";
        private const string AlexLibPath = "Assets/Characters/Alex_SpriteLibrary.spriteLib";
        private const string LeoLibPath = "Assets/Characters/Leo_SpriteLibrary.spriteLib";
        private const string MiaLibPath = "Assets/Characters/Mia_SpriteLibrary.spriteLib";
        private const string NinaLibPath = "Assets/Characters/Nina_SpriteLibrary.spriteLib";

        // Real art prefabs merged from origin/character
        private const string MomPrefabPath = "Assets/Characters/NPCs/Mom/NPC_Mom.prefab";
        private const string DadPrefabPath = "Assets/Characters/NPCs/Dad/DadGenerated/NPC_Dad.prefab";
        private const string AlicePrefabPath = "Assets/Characters/NPCs/Alice/NPC_Alice.prefab";
        private const string DogePrefabPath = "Assets/Characters/NPCs/Doge/NPC_Doge.prefab";
        private const string CameraPrefabPath = "Assets/Characters/NPCs/SecurityCamera/Interactable_Camera.prefab";
        private const string WardrobePrefabPath = "Assets/Prefabs/Interactables/HidingSpot_Wardrobe.prefab";
        private const string KitchenToolboxPrefabPath = "Assets/Prefabs/Interactables/Interactable_KitchenToolbox.prefab";
        private const string CakePrefabPath = "Assets/Prefabs/Interactables/Pickups/Pickup_Cake.prefab";

        [MenuItem("HouseArrest/L3/Create L3 Scene from Base.unity")]
        public static void CreateL3FromBaseMap()
        {
            if (!File.Exists(BaseScenePath))
            {
                EditorUtility.DisplayDialog("找不到 Base.unity", $"未找到 {BaseScenePath}，请确认已合并 origin/main。", "知道了");
                return;
            }

            if (File.Exists(TargetScenePath))
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "覆盖确认",
                    $"{TargetScenePath} 已存在，是否基于最新的 Base.unity 重新生成？（Base.unity 不会被修改）",
                    "重新生成",
                    "取消"
                );
                if (!overwrite) return;
            }

            // Copy Base.unity as a brand-new asset so Base.unity is NEVER opened or modified
            AssetDatabase.DeleteAsset(TargetScenePath);
            if (!AssetDatabase.CopyAsset(BaseScenePath, TargetScenePath))
            {
                EditorUtility.DisplayDialog("复制失败", $"无法复制 {BaseScenePath} 到 {TargetScenePath}。", "知道了");
                return;
            }
            AssetDatabase.Refresh();

            Scene scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

            Sprite markerSprite = EnsureMarkerSprite();
            L3_LevelConfig config = EnsureDefaultConfig();

            // Separate the two floors inside L3_Countermeasures.unity ONLY so colliders/cameras do not overlap:
            // In Base.unity, "GF" contains the upstairs bedrooms (PlayerRoom/Study/Alice/MainBedRoom),
            // and "1F" contains the downstairs rooms (Kitchen/MeetingRoom/Garage/yard/Fence).
            GameObject upstairsRoot = GameObject.Find("GF");
            GameObject downstairsRoot = GameObject.Find("1F");
            const float downstairsOffsetX = 65f;
            if (downstairsRoot != null)
            {
                downstairsRoot.transform.position = new Vector3(downstairsOffsetX, 0f, 0f);
            }

            // Remove any leftover L3 nodes if re-running
            DestroyIfExists("--- L3_MANAGERS ---");
            DestroyIfExists("--- L3_GAMEPLAY_OBJECTS ---");
            DestroyIfExists("L3_Player");

            // 1. Create L3 Managers
            GameObject managers = new GameObject("--- L3_MANAGERS ---");
            L3_CoreBridge bridge = managers.AddComponent<L3_CoreBridge>();
            bridge.SetConfig(config);
            L3_KeypadOverlay keypad = managers.AddComponent<L3_KeypadOverlay>();
            L3_LevelController levelController = managers.AddComponent<L3_LevelController>();
            L3_WhiteboxHUD hud = managers.AddComponent<L3_WhiteboxHUD>();
            managers.AddComponent<L3_SceneDoorGuard>();

            // Wrap all existing DoorControllers from Base.unity so legacy Input never throws
            var existingDoors = Object.FindObjectsByType<DoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var door in existingDoors)
            {
                if (door == null) continue;
                door.enabled = false;
                if (door.GetComponent<L3_DoorAdapter>() == null)
                {
                    door.gameObject.AddComponent<L3_DoorAdapter>();
                }
            }

            // 2. Create Gameplay Objects container
            GameObject gameplayRoot = new GameObject("--- L3_GAMEPLAY_OBJECTS ---");

            // --- UPSTAIRS ("GF" in Base.unity, centered around x: -22..14, y: -11..19) ---
            Transform spawnPoint = CreatePoint("Spawn_PlayerBedroom", gameplayRoot.transform, new Vector2(7f, -5f));

            // Player Bedroom (GF/PlayerRoom: tiles (0,-10)..(14,0))
            CreateInteractable("SafeBox_Bedroom", gameplayRoot.transform, new Vector2(11f, -7.5f), new Vector2(1.4f, 1.1f), new Color(0.25f, 0.55f, 0.95f, 0.85f), markerSprite, "安全箱\nSafeBox")
                .AddComponent<L3_SafeBoxInteractable>();
            CreateInteractable("CraftingDesk_Bedroom", gameplayRoot.transform, new Vector2(4.5f, -1.8f), new Vector2(1.5f, 1.0f), new Color(0.68f, 0.48f, 0.25f, 0.9f), markerSprite, "书桌制作台\nCrafting")
                .AddComponent<L3_CraftingDesk>();
            CreatePickup("Pickup_Hanger_Bedroom", gameplayRoot.transform, new Vector2(8.5f, -2.2f), L3_ItemId.Hanger, "卧室衣柜", new Color(0.85f, 0.85f, 0.7f), markerSprite);
            CreatePickup("Pickup_Sock_Bedroom", gameplayRoot.transform, new Vector2(4f, -3.5f), L3_ItemId.Sock, "卧室洗衣篮", new Color(0.9f, 0.9f, 1f), markerSprite);
            CreatePickup("Pickup_BasicLockpick_Desk", gameplayRoot.transform, new Vector2(11f, -3.0f), L3_ItemId.BasicLockpick, "主角书桌", new Color(0.9f, 0.8f, 0.4f), markerSprite);

            // Study Room (GF/StudyRoom: walkable x: 3..12, y: 0..6)
            CreatePickup("Pickup_SafeClue_Study", gameplayRoot.transform, new Vector2(8f, 4.5f), L3_ItemId.SafeClue, "书房书桌", new Color(1f, 0.95f, 0.55f), markerSprite);
            CreatePickup("Pickup_Screwdriver_Study", gameplayRoot.transform, new Vector2(11.5f, 5.0f), L3_ItemId.Screwdriver, "书房抽屉", new Color(0.75f, 0.85f, 0.95f), markerSprite);
            CreateArtHidingSpot("Hide_StudyWardrobe", gameplayRoot.transform, new Vector2(11.5f, 1.5f), "书房衣柜", WardrobePrefabPath, markerSprite);

            // Parents' Bedroom (GF/MainBedRoom: walkable x: -21..-8, y: 6..16)
            CreatePickup("Pickup_Key1_ParentsRoom", gameplayRoot.transform, new Vector2(-10f, 15f), L3_ItemId.Key1, "父母主卧床头柜", new Color(1f, 0.85f, 0.15f), markerSprite);
            CreateInteractable("Safe_ParentsBedroom_Key2", gameplayRoot.transform, new Vector2(-19f, 12f), new Vector2(1.4f, 1.4f), new Color(0.5f, 0.5f, 0.6f, 0.9f), markerSprite, "保险柜\n(钥匙#2)")
                .AddComponent<L3_SafeCodePuzzle>();
            var confSafeObj = CreateInteractable("ConfiscatedSafe_ParentsBedroom", gameplayRoot.transform, new Vector2(-19f, 15f), new Vector2(1.3f, 1.3f), new Color(0.8f, 0.35f, 0.35f, 0.85f), markerSprite, "没收保险柜\n(可选)");
            confSafeObj.AddComponent<L3_SafeCodePuzzle>().ConfigureAsConfiscatedSafe(true);
            CreateHidingSpot("Hide_ParentsBed", gameplayRoot.transform, new Vector2(-12f, 11f), "父母大床", markerSprite);

            // Alice's Bedroom + Real NPC_Alice constrained strictly to the upstairs hallway corridor (x: -5..-1, y: -4..16)
            CreateHidingSpot("Hide_AliceBed", gameplayRoot.transform, new Vector2(10f, 15f), "妹妹床下", markerSprite);
            Transform[] aliceWPs =
            {
                CreatePoint("WP_Alice_1", gameplayRoot.transform, new Vector2(-3.0f, 15.0f)),
                CreatePoint("WP_Alice_2", gameplayRoot.transform, new Vector2(-3.0f, 10.0f)),
                CreatePoint("WP_Alice_3", gameplayRoot.transform, new Vector2(-3.0f, 4.0f)),
                CreatePoint("WP_Alice_4", gameplayRoot.transform, new Vector2(-3.0f, -2.5f))
            };
            var aliceObj = CreateArtInteractable("NPC_Alice", gameplayRoot.transform, new Vector2(-3.0f, 14.0f), AlicePrefabPath, new Vector2(1.2f, 1.2f), new Color(0.95f, 0.45f, 0.78f, 0.9f), markerSprite, "Alice");
            var aliceComp = aliceObj.AddComponent<L3_AliceBribeInteractable>();
            aliceComp.ConfigureWaypoints(aliceWPs);
            aliceComp.ConfigureBounds(new Vector2(-5.0f, -4.0f), new Vector2(-1.0f, 15.8f));

            // Camera #1 (Real Interactable_Camera prefab in upstairs hallway)
            var cam1 = CreateArtInteractable("Camera_1_Upstairs", gameplayRoot.transform, new Vector2(-2.5f, 16.0f), CameraPrefabPath, new Vector2(0.9f, 0.9f), new Color(1f, 0.95f, 0.25f, 0.9f), markerSprite, "摄像头#1");
            cam1.AddComponent<L3_SecurityCamera>().Configure("二楼走廊摄像头", -90f, 35f, 0.9f, 8.0f, 22f);

            // Upstairs Stairway Trigger & Landing (bottom of upstairs hallway x: -5..0, y: -10..-6)
            GameObject stairsUpObj = CreateInteractable("Stairs_Upstairs_To_Downstairs", gameplayRoot.transform, new Vector2(-3.0f, -9.0f), new Vector2(2.4f, 1.6f), new Color(0.65f, 0.48f, 0.25f, 0.85f), markerSprite, "楼梯\n下楼去一楼");
            Transform stairsUpLanding = CreatePoint("StairLanding_Upstairs", gameplayRoot.transform, new Vector2(-3.0f, -6.5f));

            // --- DOWNSTAIRS ("1F" in Base.unity, offset by downstairsOffsetX = 65 -> actual ground x: 90..128, y: -19..17) ---

            // Downstairs Stairway Trigger & Landing (lower central corridor x: 90..119, y: -9..-3)
            GameObject stairsDownObj = CreateInteractable("Stairs_Downstairs_To_Upstairs", gameplayRoot.transform, new Vector2(102.0f, -7.5f), new Vector2(2.4f, 1.6f), new Color(0.65f, 0.48f, 0.25f, 0.85f), markerSprite, "楼梯\n上楼回二楼");
            Transform stairsDownLanding = CreatePoint("StairLanding_Downstairs", gameplayRoot.transform, new Vector2(102.0f, -5.0f));

            // Wire Stairs both ways
            Camera mainCam = Camera.main;
            stairsUpObj.AddComponent<L3_StairTransition>().Configure("[E] 下楼梯前往一楼", stairsDownLanding, mainCam);
            stairsDownObj.AddComponent<L3_StairTransition>().Configure("[E] 上楼梯返回二楼", stairsUpLanding, mainCam);

            // EXIT 1: Double-Lock Front Door (top center entrance wall, x: 100..119, y: 16.5)
            CreateInteractable("Exit1_FrontDoor", gameplayRoot.transform, new Vector2(106.0f, 16.5f), new Vector2(3.2f, 1.1f), new Color(0.95f, 0.25f, 0.25f, 0.9f), markerSprite, "出口1：双锁大门\nL3_FrontDoor")
                .AddComponent<L3_FrontDoorExit>();

            // EXIT 2: Garage Gate (inside Garage x: 90..107, y: -19..-11, left exit wall)
            CreateInteractable("Exit2_GarageGate", gameplayRoot.transform, new Vector2(91.0f, -15.0f), new Vector2(1.4f, 3.8f), new Color(0.25f, 0.58f, 0.98f, 0.9f), markerSprite, "出口2：车库门\nL3_GarageGate")
                .AddComponent<L3_GarageGateExit>();

            // EXIT 3: Reinforced Yard Door (inside Yard x: 123..128, y: -18..5, right fence gate)
            CreateInteractable("Exit3_YardDoor", gameplayRoot.transform, new Vector2(127.5f, -5.0f), new Vector2(1.4f, 3.0f), new Color(0.28f, 0.88f, 0.42f, 0.9f), markerSprite, "出口3：加固后院门\nL3_YardDoor")
                .AddComponent<L3_YardDoorExit>();

            // Nailed Downstairs Windows (inside outer walls of Living Room & Kitchen)
            CreateInteractable("NailedWindow_LivingRoom", gameplayRoot.transform, new Vector2(119.0f, 14.0f), new Vector2(1.0f, 2.4f), new Color(0.6f, 0.38f, 0.2f, 0.85f), markerSprite, "钉死窗户")
                .AddComponent<L3_NailedWindowFeedback>();
            CreateInteractable("NailedWindow_Kitchen", gameplayRoot.transform, new Vector2(90.5f, 3.0f), new Vector2(1.0f, 2.4f), new Color(0.6f, 0.38f, 0.2f, 0.85f), markerSprite, "钉死窗户")
                .AddComponent<L3_NailedWindowFeedback>();

            // Kitchen (walkable x: 90..97, y: -1..7): Real Cake prefab + Real KitchenToolbox (Basic Lock -> Premium Sausage #18)
            var cakeObj = CreateArtInteractable("Pickup_Cake_Fridge", gameplayRoot.transform, new Vector2(91.5f, 6.0f), CakePrefabPath, new Vector2(0.85f, 0.85f), new Color(1f, 0.72f, 0.84f), markerSprite, "蛋糕");
            cakeObj.AddComponent<L3_ItemPickup>().Configure(L3_ItemId.Cake, "厨房冰箱");

            var kitchenCab = CreateArtInteractable("Kitchen_LockedCabinet_Basic", gameplayRoot.transform, new Vector2(95.5f, 0.5f), KitchenToolboxPrefabPath, new Vector2(1.8f, 1.3f), new Color(0.82f, 0.6f, 0.3f, 0.9f), markerSprite, "厨房上锁储物柜\n(基础锁)");
            kitchenCab.AddComponent<L3_KitchenCabinet>();

            // Garage (walkable x: 90..107, y: -19..-11): Crowbar (#7) + Hiding Spots
            CreatePickup("Pickup_Crowbar_Garage", gameplayRoot.transform, new Vector2(100.0f, -13.0f), L3_ItemId.Crowbar, "车库工具架", new Color(0.75f, 0.82f, 0.92f), markerSprite);
            CreateArtHidingSpot("Hide_GarageShelf", gameplayRoot.transform, new Vector2(105.5f, -17.5f), "车库衣柜/货架", WardrobePrefabPath, markerSprite);
            CreateArtHidingSpot("Hide_LivingRoomShelf", gameplayRoot.transform, new Vector2(109.0f, 10.5f), "客厅柜子", WardrobePrefabPath, markerSprite);
            CreateHidingSpot("Hide_KitchenShelf", gameplayRoot.transform, new Vector2(91.5f, 0.5f), "厨房货架", markerSprite);

            // Mom (Real NPC_Mom prefab: Patrol Entrance/Dining <-> Kitchen Stove Cooking Window -> MomBackupKey #13)
            Transform momCookSpot = CreatePoint("Spot_Mom_Cooking", gameplayRoot.transform, new Vector2(92.0f, 4.0f));
            Transform[] momWPs =
            {
                CreatePoint("WP_Mom_1", gameplayRoot.transform, new Vector2(105.0f, 14.0f)),
                CreatePoint("WP_Mom_2", gameplayRoot.transform, new Vector2(105.0f, 4.5f)),
                CreatePoint("WP_Mom_3", gameplayRoot.transform, new Vector2(98.5f, 4.5f))
            };
            var momObj = CreateArtInteractable("NPC_Mom", gameplayRoot.transform, new Vector2(105.0f, 14.0f), MomPrefabPath, new Vector2(1.3f, 1.3f), new Color(0.9f, 0.25f, 0.38f, 0.9f), markerSprite, "Mom");
            momObj.AddComponent<L3_PickpocketWindowScheduler>().Configure(L3_ParentRole.Mom, L3_ItemId.MomBackupKey, momWPs, momCookSpot, Vector2.left);

            // Dad (Real NPC_Dad prefab: Patrol Living Room <-> TV Sofa Dozing Window -> GarageRemote #17)
            Transform dadDozeSpot = CreatePoint("Spot_Dad_TVSofa", gameplayRoot.transform, new Vector2(116.5f, 11.0f));
            Transform[] dadWPs =
            {
                CreatePoint("WP_Dad_1", gameplayRoot.transform, new Vector2(112.0f, 14.0f)),
                CreatePoint("WP_Dad_2", gameplayRoot.transform, new Vector2(117.0f, 14.0f)),
                CreatePoint("WP_Dad_3", gameplayRoot.transform, new Vector2(117.0f, 6.0f)),
                CreatePoint("WP_Dad_4", gameplayRoot.transform, new Vector2(112.0f, 6.0f))
            };
            var dadObj = CreateArtInteractable("NPC_Dad", gameplayRoot.transform, new Vector2(114.0f, 14.0f), DadPrefabPath, new Vector2(1.4f, 1.4f), new Color(0.8f, 0.38f, 0.2f, 0.9f), markerSprite, "Dad");
            dadObj.AddComponent<L3_PickpocketWindowScheduler>().Configure(L3_ParentRole.Dad, L3_ItemId.GarageRemote, dadWPs, dadDozeSpot, Vector2.right);

            // Doge (Real NPC_Doge prefab inside Yard x: 112..128, y: -18..-13 -> Premium Sausage #18)
            var dogeObj = CreateArtInteractable("NPC_Doge", gameplayRoot.transform, new Vector2(124.5f, -15.0f), DogePrefabPath, new Vector2(1.2f, 1.2f), new Color(0.9f, 0.7f, 0.25f, 0.9f), markerSprite, "Doge");
            dogeObj.AddComponent<L3_DogeBribeInteractable>();

            // Cameras #2 (Entrance) & #3 (Yard) using Real Interactable_Camera prefab
            var cam2 = CreateArtInteractable("Camera_2_Entrance", gameplayRoot.transform, new Vector2(110.0f, 16.5f), CameraPrefabPath, new Vector2(0.9f, 0.9f), new Color(1f, 0.95f, 0.25f, 0.9f), markerSprite, "摄像头#2");
            cam2.AddComponent<L3_SecurityCamera>().Configure("玄关摄像头", -120f, 40f, 0.85f, 8.5f, 22f);

            var cam3 = CreateArtInteractable("Camera_3_Yard", gameplayRoot.transform, new Vector2(125.0f, 4.0f), CameraPrefabPath, new Vector2(0.9f, 0.9f), new Color(1f, 0.95f, 0.25f, 0.9f), markerSprite, "摄像头#3");
            cam3.AddComponent<L3_SecurityCamera>().Configure("后院摄像头", -90f, 30f, 1.0f, 8.0f, 22f);

            // 3. Reuse existing Player_Alex from Base.unity (prevents duplicate players!)
            //    Only instantiate a new prefab if Base.unity had no AlexMovement character.
            AlexMovement existingMovement = Object.FindFirstObjectByType<AlexMovement>();
            GameObject playerInstance;
            if (existingMovement != null)
            {
                playerInstance = existingMovement.gameObject;
                // Keep spawn point aligned with the real Player_Alex position in PlayerRoom
                spawnPoint.position = playerInstance.transform.position;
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

            playerInstance.tag = L3_Constants.PlayerTag;
            var agent = playerInstance.GetComponent<L3_PlayerAgent>();
            if (agent == null) agent = playerInstance.AddComponent<L3_PlayerAgent>();
            agent.Configure(
                bridge,
                keypad,
                AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(AlexLibPath),
                AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(LeoLibPath),
                AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(MiaLibPath),
                AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(NinaLibPath),
                interactRadius: 2.8f
            );

            // 4. Bind CinemachineCamera tracking target to L3_Player (without hard package dependency)
            BindCinemachineCamera(playerInstance.transform);

            // 5. Wire LevelController & HUD
            levelController.ConfigureReferences(bridge, playerInstance.transform, spawnPoint, mainCam);
            hud.ConfigureForAgent(bridge, levelController, agent);

            EditorSceneManager.SaveScene(scene, TargetScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[HouseArrest.L3] Created {TargetScenePath} from Base.unity! Base.unity and all shared assets were NOT modified.");
            EditorUtility.DisplayDialog(
                "L3 场景接入完成",
                $"已基于 Base.unity 生成独立场景：\n{TargetScenePath}\n\n" +
                "• Base.unity、Player Prefabs、AlexMovement.cs 均未做任何修改\n" +
                "• 已接入真实主角（Play 中可一键切换 Alex/Leo/Mia/Nina 外观与特性）\n" +
                "• 1F(一楼) 已在 L3 场景内右移至 X=65，方便与二楼同屏预览且避免碰撞重叠\n\n" +
                "建议先在 Scene View 微调各个道具/出口/楼梯位置对齐家具，再按 Play 试玩！",
                "完成"
            );
        }

        private static void BindCinemachineCamera(Transform target)
        {
            GameObject cmObj = GameObject.Find("CinemachineCamera");
            if (cmObj == null) return;

            foreach (var comp in cmObj.GetComponents<Component>())
            {
                if (comp == null || comp.GetType().Name != "CinemachineCamera") continue;
                var so = new SerializedObject(comp);
                var prop = so.FindProperty("Target.TrackingTarget");
                if (prop != null)
                {
                    prop.objectReferenceValue = target;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                break;
            }
        }

        private static void DestroyIfExists(string objectName)
        {
            GameObject existing = GameObject.Find(objectName);
            if (existing != null) Object.DestroyImmediate(existing);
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
            sr.sortingOrder = 14;

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;

            GameObject lblHolder = new GameObject("Label");
            lblHolder.transform.SetParent(go.transform);
            lblHolder.transform.localPosition = Vector3.zero;
            lblHolder.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, size.x), 1f / Mathf.Max(0.01f, size.y), 1f);

            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(lblHolder.transform);
            textObj.transform.localPosition = Vector3.up * (size.y * 0.65f + 0.35f);
            textObj.transform.localScale = Vector3.one * 0.16f;

            var tm = textObj.AddComponent<TextMesh>();
            tm.text = label;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 20;
            tm.characterSize = 0.85f;
            tm.color = Color.white;

            var mr = textObj.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 25;

            return go;
        }

        private static GameObject CreateArtInteractable(string name, Transform parent, Vector2 pos, string prefabPath, Vector2 fallbackSize, Color fallbackColor, Sprite fallbackSprite, string label)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                return CreateInteractable(name, parent, pos, fallbackSize, fallbackColor, fallbackSprite, label);
            }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.position = new Vector3(pos.x, pos.y, 0f);

            // Disable GroundYSort (which computes negative sortingOrder for y>0 and hides sprites under Base.unity floors)
            // and disable standalone demo scripts on this L3 scene instance without touching the shared prefab.
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                string typeName = mb.GetType().Name;
                if (typeName == "GroundYSort" || typeName == "SecurityCamera" || typeName == "Wardrobe" || typeName == "KitchenToolbox" || typeName == "PickupItem")
                {
                    mb.enabled = false;
                }
            }

            // Ensure sprites render cleanly above Base.unity floor & low-furniture tilemaps
            foreach (var sg in go.GetComponentsInChildren<UnityEngine.Rendering.SortingGroup>(true))
            {
                if (sg != null) sg.sortingOrder = 14;
            }
            foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr != null) sr.sortingOrder = 14;
            }

            // Ensure a trigger Collider2D exists on the root for L3_PlayerAgent [E] interaction
            var rootCol = go.GetComponent<Collider2D>();
            if (rootCol == null)
            {
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                float invScale = go.transform.localScale.x > 0.01f ? 1f / go.transform.localScale.x : 1f;
                box.size = new Vector2(1.4f * invScale, 1.4f * invScale);
            }
            else
            {
                rootCol.isTrigger = true;
            }

            return go;
        }

        private static void CreateArtHidingSpot(string name, Transform parent, Vector2 pos, string displayName, string prefabPath, Sprite fallbackSprite)
        {
            var go = CreateArtInteractable(name, parent, pos, prefabPath, new Vector2(1.4f, 1.1f), new Color(0.22f, 0.5f, 0.78f, 0.8f), fallbackSprite, $"H:{displayName}");
            go.AddComponent<L3_HidingSpot>().Configure(displayName);
        }

        private static void CreatePickup(string name, Transform parent, Vector2 pos, L3_ItemId itemId, string locationHint, Color color, Sprite sprite)
        {
            var go = CreateInteractable(name, parent, pos, new Vector2(0.85f, 0.85f), color, sprite, L3_Constants.GetItemDisplayName(itemId));
            go.AddComponent<L3_ItemPickup>().Configure(itemId, locationHint);
        }

        private static void CreateHidingSpot(string name, Transform parent, Vector2 pos, string displayName, Sprite sprite)
        {
            var go = CreateInteractable(name, parent, pos, new Vector2(1.4f, 1.1f), new Color(0.22f, 0.5f, 0.78f, 0.8f), sprite, $"H:{displayName}");
            go.AddComponent<L3_HidingSpot>().Configure(displayName);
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
