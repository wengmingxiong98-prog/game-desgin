using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Level 2: give Mom and Dad the same hierarchy as the player prefab.
//   Player_*:  root [Rigidbody2D, Capsule (L2PlayerPhysics), SortingGroup, GroundYSort] -> visual, Shadow, GroundPoint
//   L2_Mom/Dad: root [AI, Rigidbody2D (kinematic), Capsule = player width on the player's feet line (L2ParentBody), SortingGroup, GroundYSort] -> NPC_Mom/Dad (visual), Shadow, GroundPoint
// Safe to run again: it only adds what is missing and re-applies the sizes.
public static class L2ParentsMatchPlayer
{
    const string PlayerPrefab = "Assets/Characters/Player_Alex.prefab";
    static readonly string[] Parents = { "Assets/Prefabs/L2Routes/L2_Mom.prefab", "Assets/Prefabs/L2Routes/L2_Dad.prefab" };

    [MenuItem("HouseArrest/L2/Parents: Match Player Hierarchy + Collider")]
    public static void Run()
    {
        var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        var playerShadow = player != null ? player.transform.Find("Shadow") : null;
        var playerGround = player != null ? player.transform.Find("GroundPoint") : null;
        var log = new System.Text.StringBuilder();
        foreach (var path in Parents) log.AppendLine(Fix(path, player, playerShadow, playerGround));
        AssetDatabase.SaveAssets();
        Debug.Log("[L2 Parents] " + log);
    }

    static string Fix(string path, GameObject player, Transform playerShadow, Transform playerGround)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var t = root.transform;
            Transform visual = null;
            foreach (Transform c in t) if (c.GetComponent<SpriteRenderer>() != null && c.name != "Shadow") { visual = c; break; }
            if (visual == null) return path + ": no visual child found, skipped";

            // 1. Feet point on the root (like the player), at the old feet position of the visual.
            var oldFeet = visual.Find("GroundPoint");
            Vector3 feet = oldFeet != null ? oldFeet.position : t.position + Vector3.down * 1.28f;
            var ground = t.Find("GroundPoint");
            if (ground == null) { ground = new GameObject("GroundPoint").transform; ground.SetParent(t, false); }
            ground.position = feet;

            // 2. Shadow like the player's (same sprite, colour, world size, height above the feet).
            var shadow = t.Find("Shadow");
            if (shadow == null) { shadow = new GameObject("Shadow").transform; shadow.SetParent(t, false); }
            var sr = shadow.GetComponent<SpriteRenderer>(); if (sr == null) sr = shadow.gameObject.AddComponent<SpriteRenderer>();
            if (playerShadow != null && playerShadow.GetComponent<SpriteRenderer>() is SpriteRenderer ps)
            {
                sr.sprite = ps.sprite; sr.color = ps.color; sr.sortingOrder = -1;
                float lift = playerGround != null ? playerShadow.position.y - playerGround.position.y : .14f;
                float dx = playerShadow.position.x - player.transform.position.x;
                shadow.position = feet + new Vector3(dx, lift, 0f);
                Vector3 ws = playerShadow.lossyScale, rs = t.lossyScale;
                shadow.localScale = new Vector3(ws.x / rs.x, ws.y / rs.y, 1f);
            }

            // 3. Sorting on the root, ordered by the feet (the visual's own group is switched off).
            var vGroup = visual.GetComponent<SortingGroup>(); if (vGroup != null) vGroup.enabled = false;
            var vSort = visual.GetComponent<GroundYSort>(); if (vSort != null) vSort.enabled = false;
            var group = root.GetComponent<SortingGroup>(); if (group == null) group = root.AddComponent<SortingGroup>();
            group.sortingLayerName = "Characters";
            var ysort = root.GetComponent<GroundYSort>(); if (ysort == null) ysort = root.AddComponent<GroundYSort>();
            var so = new SerializedObject(ysort);
            so.FindProperty("groundPoint").objectReferenceValue = ground;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 4. Body + capsule on the root, same world size as the player's Level 2 capsule.
            var body = root.GetComponent<Rigidbody2D>(); if (body == null) body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var cap = root.GetComponent<CapsuleCollider2D>(); if (cap == null) cap = root.AddComponent<CapsuleCollider2D>();
            Vector3 s = t.lossyScale;
            cap.isTrigger = false;
            cap.direction = CapsuleDirection2D.Vertical;
            cap.size = new Vector2(L2ParentBody.Size.x / Mathf.Abs(s.x), L2ParentBody.Size.y / Mathf.Abs(s.y));
            cap.offset = new Vector2(L2ParentBody.Offset.x / Mathf.Abs(s.x), L2ParentBody.Offset.y / Mathf.Abs(s.y));
            var vCap = visual.GetComponent<CapsuleCollider2D>(); if (vCap != null) vCap.enabled = false;

            // 5. Child order: visual, Shadow, GroundPoint (the visual stays first: AI scripts take the first SpriteRenderer).
            visual.SetSiblingIndex(0); shadow.SetSiblingIndex(1); ground.SetSiblingIndex(2);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            return $"{path}: OK (visual={visual.name}, feet y={feet.y - t.position.y:0.00}, capsule {L2ParentBody.Size})";
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
