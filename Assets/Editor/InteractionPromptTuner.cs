using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Editor-only visual tuner for every InteractablePromptEffect in the active scene.
/// - Scene view: click/drag prompt anchors, see interaction range, base point, visual bounds and reference midpoint.
/// - Play mode: force-preview the selected prompt (or all prompts) with real sparkle + E text.
/// - Edit / Play: edit offset, screen offset, label offset, size, text, showE, detect range.
/// - Save back to scene overrides and to matching prefab defaults.
/// </summary>
public sealed class InteractionPromptTuner : EditorWindow
{
    private const string MenuPath = "Tools/House Arrest/Interaction Prompt Tuner";
    private const string PendingSessionKey = "HouseArrest.InteractionPromptTuner.Pending";
    private const string PrefabMapSessionKey = "HouseArrest.InteractionPromptTuner.PrefabMap";

    [Serializable]
    public class PromptTunerSnapshot
    {
        public string scenePath;
        public string objectPath;
        public Vector3 glowOffset;
        public Vector2 screenOffset;
        public Vector2 promptLabelOffset;
        public float sparkleSize;
        public float detectRange;
        public bool showE;
        public string promptText;
        public string prefabPath;
        public string prefabRelPath;
    }

    [Serializable]
    public class PromptTunerPending
    {
        public string scenePath;
        public bool saveScene;
        public List<PromptTunerSnapshot> sceneEntries = new List<PromptTunerSnapshot>();
        public List<PromptTunerSnapshot> prefabEntries = new List<PromptTunerSnapshot>();
    }

    [Serializable]
    public class PrefabSourceEntry
    {
        public string objectPath;
        public string prefabPath;
        public string relPath;
    }

    [Serializable]
    public class PrefabSourceList
    {
        public List<PrefabSourceEntry> items = new List<PrefabSourceEntry>();
    }

    private readonly List<InteractablePromptEffect> prompts = new List<InteractablePromptEffect>();
    private static readonly Dictionary<string, PrefabSourceEntry> prefabMap = new Dictionary<string, PrefabSourceEntry>();

    private InteractablePromptEffect selected;
    private SerializedObject selectedSo;
    private Vector2 listScroll;
    private Vector2 detailScroll;
    private bool previewAll;
    private bool showOverlay = true;
    private bool showRanges = true;
    private bool showVisualRef = true;
    private string message = string.Empty;
    private double nextPlayRepaint;

    private GUIStyle labelStyle;

    [MenuItem(MenuPath)]
    public static void Open()
    {
        var window = GetWindow<InteractionPromptTuner>("Prompt Tuner");
        window.minSize = new Vector2(380f, 560f);
        window.Show();
    }

    private void OnEnable()
    {
        SceneView.duringSceneGui += OnSceneGUI;
        EditorApplication.hierarchyChanged += HandleHierarchyChanged;
        EditorApplication.playModeStateChanged += HandlePlayModeChanged;
        EditorApplication.update += HandleEditorUpdate;
        Selection.selectionChanged += HandleSelectionChanged;
        RefreshList();
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        EditorApplication.hierarchyChanged -= HandleHierarchyChanged;
        EditorApplication.playModeStateChanged -= HandlePlayModeChanged;
        EditorApplication.update -= HandleEditorUpdate;
        Selection.selectionChanged -= HandleSelectionChanged;
        InteractablePromptEffect.ClearEditorPreview();
    }

    private void HandleHierarchyChanged()
    {
        RefreshList();
    }

    private void HandleSelectionChanged()
    {
        if (EditorApplication.isPlaying) return;
        var go = Selection.activeGameObject;
        if (go == null) return;
        var pe = go.GetComponentInParent<InteractablePromptEffect>();
        if (pe == null) return;
        if (!prompts.Contains(pe)) RefreshList();
        if (selected != pe)
        {
            selected = pe;
            ApplyPreviewState();
            Repaint();
        }
    }

    private void HandleEditorUpdate()
    {
        if (!EditorApplication.isPlaying) return;
        if (EditorApplication.timeSinceStartup >= nextPlayRepaint)
        {
            nextPlayRepaint = EditorApplication.timeSinceStartup + 0.2;
            InteractablePromptEffect.EditorPreviewAll = previewAll;
            InteractablePromptEffect.EditorPreviewTarget = selected;
            Repaint();
        }
    }

    private void HandlePlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            BuildPrefabMap();
            InteractablePromptEffect.ClearEditorPreview();
        }
        else if (state == PlayModeStateChange.EnteredPlayMode)
        {
            selected = null;
            RefreshList();
            ApplyPreviewState();
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            InteractablePromptEffect.ClearEditorPreview();
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.delayCall += () =>
            {
                ApplyPendingIfAny();
                RefreshList();
            };
        }
    }

    private static string PathOf(Transform t)
    {
        string p = t.name;
        Transform q = t.parent;
        while (q != null)
        {
            p = q.name + "/" + p;
            q = q.parent;
        }
        return p;
    }

    private void RefreshList()
    {
        string selectedPath = selected != null ? PathOf(selected.transform) : null;
        prompts.Clear();
        var scene = SceneManager.GetActiveScene();
        if (scene.IsValid() && scene.isLoaded)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var pe in root.GetComponentsInChildren<InteractablePromptEffect>(true))
                    if (pe != null && pe.gameObject.scene == scene)
                        prompts.Add(pe);
        }
        prompts.Sort((a, b) => string.CompareOrdinal(PathOf(a.transform), PathOf(b.transform)));

        selected = null;
        if (!string.IsNullOrEmpty(selectedPath))
            selected = prompts.FirstOrDefault(p => PathOf(p.transform) == selectedPath);
        if (selected == null) selected = prompts.FirstOrDefault();
        selectedSo = null;

        if (!EditorApplication.isPlaying) BuildPrefabMap();
        ApplyPreviewState();
        Repaint();
    }

    private void ApplyPreviewState()
    {
        InteractablePromptEffect.EditorPreviewAll = previewAll;
        InteractablePromptEffect.EditorPreviewTarget = selected;
        SceneView.RepaintAll();
    }

    private void SelectPrompt(InteractablePromptEffect pe)
    {
        if (pe == null) return;
        selected = pe;
        selectedSo = null;
        if (!EditorApplication.isPlaying && Selection.activeGameObject != pe.gameObject)
            Selection.activeGameObject = pe.gameObject;
        ApplyPreviewState();
        Repaint();
    }

    private void OnGUI()
    {
        var scene = SceneManager.GetActiveScene();
        EditorGUILayout.HelpBox(
            (EditorApplication.isPlaying ? "Play 预览中（保存会在退出 Play 后写入）" : "编辑模式：Scene 视图拖拽 / 面板调整") +
            "\n场景：" + scene.path + "    交互提示：" + prompts.Count + " 个",
            MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("刷新列表", GUILayout.Height(24))) RefreshList();
            if (!EditorApplication.isPlaying)
            {
                if (GUILayout.Button("开始 Play 预览", GUILayout.Height(24))) EditorApplication.isPlaying = true;
            }
            else if (GUILayout.Button("停止 Play", GUILayout.Height(24))) EditorApplication.isPlaying = false;
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUI.BeginChangeCheck();
            previewAll = EditorGUILayout.ToggleLeft("预览全部（Play）", previewAll, GUILayout.Width(140));
            showOverlay = EditorGUILayout.ToggleLeft("Scene 叠加", showOverlay, GUILayout.Width(90));
            showRanges = EditorGUILayout.ToggleLeft("范围", showRanges, GUILayout.Width(52));
            showVisualRef = EditorGUILayout.ToggleLeft("可视模型参考", showVisualRef, GUILayout.Width(105));
            if (EditorGUI.EndChangeCheck()) ApplyPreviewState();
        }

        EditorGUILayout.LabelField("当前场景中的交互提示（点击选择）", EditorStyles.boldLabel);
        listScroll = EditorGUILayout.BeginScrollView(listScroll, GUILayout.Height(170));
        if (prompts.Count == 0)
            EditorGUILayout.HelpBox("当前场景没有 InteractablePromptEffect。", MessageType.None);
        foreach (var pe in prompts)
        {
            if (pe == null) continue;
            string path = PathOf(pe.transform);
            bool isSelected = pe == selected;
            Color oldBg = GUI.backgroundColor;
            if (isSelected) GUI.backgroundColor = new Color(1f, 0.78f, 0.32f, 1f);
            string label = path;
            if (!pe.gameObject.activeInHierarchy) label += "   [未激活]";
            if (GUILayout.Button(label, GUILayout.Height(22)))
                SelectPrompt(pe);
            GUI.backgroundColor = oldBg;
        }
        EditorGUILayout.EndScrollView();

        if (selected == null)
        {
            EditorGUILayout.HelpBox("请选择一个交互提示。", MessageType.None);
            return;
        }

        EnsureSelectedSerializedObject();
        if (selectedSo == null)
        {
            EditorGUILayout.HelpBox("选中的对象已失效，请点刷新列表。", MessageType.Warning);
            return;
        }

        Vector3 baseWorld = selected.WorldBasePosition;
        Vector3 focusWorld = selected.WorldFocusPosition;
        EditorGUILayout.LabelField("选中", EditorStyles.boldLabel);
        EditorGUILayout.LabelField(PathOf(selected.transform), EditorStyles.wordWrappedLabel);
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.Vector3Field("基准点 Base", baseWorld);
            EditorGUILayout.Vector3Field("发光点 Focus", focusWorld);
        }
        if (!selected.gameObject.activeInHierarchy)
            EditorGUILayout.HelpBox("当前对象未激活：Play 模式下不会显示，也不参与强制预览。", MessageType.Warning);

        detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
        selectedSo.Update();
        var glowProp = selectedSo.FindProperty("glowOffset");
        var screenProp = selectedSo.FindProperty("screenOffset");
        var labelProp = selectedSo.FindProperty("promptLabelOffset");
        var sparkleProp = selectedSo.FindProperty("sparkleSize");
        var detectProp = selectedSo.FindProperty("detectRange");
        var showEProp = selectedSo.FindProperty("showE");
        var textProp = selectedSo.FindProperty("promptText");

        EditorGUI.BeginChangeCheck();
        if (glowProp != null)
        {
            Vector3 g = glowProp.vector3Value;
            Vector2 g2 = EditorGUILayout.Vector2Field("Glow Offset（发光点偏移）", new Vector2(g.x, g.y));
            g.x = g2.x; g.y = g2.y;
            glowProp.vector3Value = g;
        }
        if (screenProp != null) screenProp.vector2Value = EditorGUILayout.Vector2Field("Screen Offset（像素）", screenProp.vector2Value);
        if (labelProp != null) labelProp.vector2Value = EditorGUILayout.Vector2Field("Prompt Label Offset（像素）", labelProp.vector2Value);
        if (sparkleProp != null) sparkleProp.floatValue = EditorGUILayout.FloatField("Sparkle Size", sparkleProp.floatValue);
        if (detectProp != null) detectProp.floatValue = EditorGUILayout.FloatField("Detect Range", detectProp.floatValue);
        if (showEProp != null) showEProp.boolValue = EditorGUILayout.Toggle("显示 E 提示", showEProp.boolValue);
        if (textProp != null) textProp.stringValue = EditorGUILayout.TextField("Prompt Text", textProp.stringValue);
        if (EditorGUI.EndChangeCheck())
        {
            if (!EditorApplication.isPlaying) Undo.RecordObject(selected, "调整交互提示");
            selectedSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(selected);
            if (!EditorApplication.isPlaying && PrefabUtility.IsPartOfPrefabInstance(selected))
                PrefabUtility.RecordPrefabInstancePropertyModifications(selected);
            message = string.Empty;
        }

        EditorGUILayout.Space(6);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("定位到 Hierarchy"))
            {
                Selection.activeGameObject = selected.gameObject;
                EditorGUIUtility.PingObject(selected.gameObject);
            }
            if (GUILayout.Button("用可视模型中心-左上角中点"))
            {
                if (TryGetVisualBounds(selected, out Bounds vb))
                {
                    Vector3 center = vb.center;
                    Vector3 topLeft = new Vector3(vb.min.x, vb.max.y, vb.center.z);
                    Vector3 mid = (center + topLeft) * 0.5f;
                    SetGlowOffset(selected, mid - selected.WorldBasePosition);
                    message = "Glow = 可视模型中心与左上角中点 - 基准点 = " + (mid - selected.WorldBasePosition);
                }
                else message = "未找到可视模型 Renderer";
            }
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Glow 归零"))
                SetGlowOffset(selected, Vector3.zero);
            if (GUILayout.Button("重置为 Prefab 默认"))
            {
                if (TryGetPrefabSourceEdit(selected, out string prefabPath, out string relPath) &&
                    TryReadPrefabGlow(prefabPath, relPath, out Vector3 defaultGlow))
                    SetGlowOffset(selected, defaultGlow);
                else
                    SetGlowOffset(selected, Vector3.zero);
            }
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("保存", EditorStyles.boldLabel);
        if (!EditorApplication.isPlaying)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("保存到场景")) SaveSceneNow();
                if (GUILayout.Button("同步选中到 Prefab")) SaveSelectedPrefabNow();
                if (GUILayout.Button("全部保存到 Prefab")) SaveAllPrefabsNow();
            }
        }
        else
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("保存到场景（退出 Play 后写入）")) QueuePlaySave(false, false);
                if (GUILayout.Button("同步选中 Prefab（退出 Play 后写入）")) QueuePlaySave(true, false);
                if (GUILayout.Button("全部保存（退出 Play 后写入）")) QueuePlaySave(false, true);
            }
        }
        if (!string.IsNullOrEmpty(message))
            EditorGUILayout.HelpBox(message, MessageType.None);
    }

    private void EnsureSelectedSerializedObject()
    {
        if (selected == null)
        {
            selectedSo = null;
            return;
        }
        if (selectedSo == null || selectedSo.targetObject == null || selectedSo.targetObject != selected)
            selectedSo = new SerializedObject(selected);
    }

    private void SetGlowOffset(InteractablePromptEffect pe, Vector3 glow)
    {
        if (pe == null) return;
        if (!EditorApplication.isPlaying) Undo.RecordObject(pe, "调整交互提示");
        var so = new SerializedObject(pe);
        var p = so.FindProperty("glowOffset");
        if (p == null) return;
        Vector3 old = p.vector3Value;
        p.vector3Value = new Vector3(glow.x, glow.y, old.z);
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(pe);
        if (!EditorApplication.isPlaying && PrefabUtility.IsPartOfPrefabInstance(pe))
            PrefabUtility.RecordPrefabInstancePropertyModifications(pe);
        selectedSo = null;
        ApplyPreviewState();
        Repaint();
    }

    private bool TryGetVisualBounds(InteractablePromptEffect pe, out Bounds bounds)
    {
        bounds = new Bounds();
        bool has = false;
        foreach (var r in pe.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            Bounds b;
            if (r is TilemapRenderer tr && tr.GetComponent<Tilemap>() is Tilemap tm)
                b = PaintedTilemapBounds(tm);
            else
                b = r.bounds;
            if (b.size.x <= 0.0001f && b.size.y <= 0.0001f) continue;
            if (!has) { bounds = b; has = true; }
            else bounds.Encapsulate(b);
        }
        return has;
    }

    private static Bounds PaintedTilemapBounds(Tilemap tm)
    {
        var cb = tm.cellBounds;
        int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
        int count = 0;
        for (int x = cb.xMin; x < cb.xMax; x++)
        {
            for (int y = cb.yMin; y < cb.yMax; y++)
            {
                if (tm.GetTile(new Vector3Int(x, y, 0)) == null) continue;
                count++;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        if (count == 0) return new Bounds(tm.transform.position, Vector3.zero);
        Vector3 a = tm.CellToWorld(new Vector3Int(minX, minY, 0));
        Vector3 b = tm.CellToWorld(new Vector3Int(maxX + 1, maxY + 1, 0));
        Vector3 center = (a + b) * 0.5f;
        return new Bounds(center, new Vector3(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y), 0f));
    }

    private void OnSceneGUI(SceneView view)
    {
        if (!showOverlay) return;

        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(EditorStyles.boldLabel);
            labelStyle.normal.textColor = Color.white;
        }

        foreach (var pe in prompts)
        {
            if (pe == null) continue;
            Vector3 baseWorld = pe.WorldBasePosition;
            Vector3 focusWorld = pe.WorldFocusPosition;
            bool isSelected = pe == selected;

            if (showRanges) DrawInteractionRanges(pe, isSelected);

            Handles.color = isSelected ? new Color(1f, 0.82f, 0.25f, 1f) : new Color(0.2f, 0.85f, 1f, 0.8f);
            Handles.DrawLine(baseWorld, focusWorld);

            float handleSize = HandleUtility.GetHandleSize(focusWorld) * 0.11f;
            Handles.color = isSelected ? new Color(1f, 0.82f, 0.25f, 1f) : new Color(0.2f, 0.85f, 1f, 0.9f);
            Handles.DrawLine(focusWorld + Vector3.left * handleSize, focusWorld + Vector3.right * handleSize);
            Handles.DrawLine(focusWorld + Vector3.down * handleSize, focusWorld + Vector3.up * handleSize);
            Handles.DrawWireDisc(focusWorld, Vector3.forward, handleSize * 0.75f);

            Handles.color = new Color(0.4f, 1f, 0.55f, 0.85f);
            float baseSize = HandleUtility.GetHandleSize(baseWorld) * 0.05f;
            Handles.DrawWireDisc(baseWorld, Vector3.forward, baseSize);

            if (isSelected && showVisualRef && TryGetVisualBounds(pe, out Bounds vb))
            {
                Handles.color = new Color(1f, 1f, 1f, 0.45f);
                Vector3 bl = new Vector3(vb.min.x, vb.min.y, 0f);
                Vector3 tl = new Vector3(vb.min.x, vb.max.y, 0f);
                Vector3 tr = new Vector3(vb.max.x, vb.max.y, 0f);
                Vector3 br = new Vector3(vb.max.x, vb.min.y, 0f);
                Handles.DrawPolyLine(bl, tl, tr, br, bl);
                Vector3 mid = (vb.center + tl) * 0.5f;
                Handles.color = new Color(1f, 0.55f, 0.85f, 1f);
                Handles.DrawWireDisc(mid, Vector3.forward, HandleUtility.GetHandleSize(mid) * 0.07f);
                Handles.DrawLine(mid + Vector3.left * baseSize, mid + Vector3.right * baseSize);
                Handles.DrawLine(mid + Vector3.down * baseSize, mid + Vector3.up * baseSize);
                Handles.Label(mid + Vector3.up * 0.2f, "可视模型中心-左上角中点", labelStyle);
            }

            if (isSelected)
            {
                Handles.color = new Color(1f, 0.82f, 0.25f, 1f);
                EditorGUI.BeginChangeCheck();
                Vector3 moved = Handles.FreeMoveHandle(focusWorld, handleSize, Vector3.zero, Handles.DotHandleCap);
                if (EditorGUI.EndChangeCheck() && moved != focusWorld)
                {
                    moved.z = focusWorld.z;
                    SetGlowOffset(pe, moved - baseWorld);
                }
                Handles.Label(focusWorld + Vector3.up * 0.28f,
                    pe.name + "  glow=(" + (pe.WorldFocusPosition.x - baseWorld.x).ToString("0.###") + ", " +
                    (pe.WorldFocusPosition.y - baseWorld.y).ToString("0.###") + ")", labelStyle);
            }
            else
            {
                Handles.color = new Color(0.2f, 0.85f, 1f, 0.9f);
                if (Handles.Button(focusWorld, Quaternion.identity, handleSize, handleSize, Handles.DotHandleCap))
                {
                    SelectPrompt(pe);
                    GUI.changed = true;
                }
            }
        }
    }

    private void DrawInteractionRanges(InteractablePromptEffect pe, bool isSelected)
    {
        var t = pe.transform;
        Handles.color = isSelected ? new Color(1f, 0.82f, 0.25f, 0.55f) : new Color(0.25f, 0.85f, 1f, 0.28f);
        foreach (var c in t.GetComponents<Collider2D>())
        {
            if (c == null || !c.isTrigger || !c.enabled) continue;
            Matrix4x4 old = Handles.matrix;
            Handles.matrix = t.localToWorldMatrix;
            if (c is BoxCollider2D box)
            {
                Vector2 o = box.offset, h = box.size * 0.5f;
                Vector3 a = new Vector3(o.x - h.x, o.y - h.y, 0f);
                Vector3 b = new Vector3(o.x + h.x, o.y - h.y, 0f);
                Vector3 d = new Vector3(o.x + h.x, o.y + h.y, 0f);
                Vector3 e = new Vector3(o.x - h.x, o.y + h.y, 0f);
                Handles.DrawPolyLine(a, b, d, e, a);
            }
            else if (c is CircleCollider2D circle)
            {
                Handles.DrawWireDisc(new Vector3(circle.offset.x, circle.offset.y, 0f), Vector3.forward, circle.radius);
            }
            Handles.matrix = old;
        }
    }

    // ---------- Prefab helpers ----------

    private static string RelativePath(Transform target, Transform root)
    {
        if (target == null || root == null) return string.Empty;
        if (target == root) return string.Empty;
        var parts = new List<string>();
        Transform cur = target;
        while (cur != null && cur != root)
        {
            parts.Add(cur.name);
            cur = cur.parent;
        }
        parts.Reverse();
        return string.Join("/", parts);
    }

    private static bool TryGetPrefabSourceEdit(InteractablePromptEffect pe, out string prefabPath, out string relPath)
    {
        prefabPath = null;
        relPath = null;
        if (pe == null || EditorApplication.isPlaying) return false;
        var go = pe.gameObject;
        if (!PrefabUtility.IsPartOfPrefabInstance(go)) return false;
        var root = PrefabUtility.GetNearestPrefabInstanceRoot(go);
        if (root == null) return false;
        var sourceRoot = PrefabUtility.GetCorrespondingObjectFromSource(root);
        if (sourceRoot == null) return false;
        prefabPath = AssetDatabase.GetAssetPath(sourceRoot);
        if (string.IsNullOrEmpty(prefabPath) || !prefabPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            return false;
        relPath = RelativePath(pe.transform, root.transform);
        return true;
    }

    private static void BuildPrefabMap()
    {
        if (EditorApplication.isPlaying) return;
        prefabMap.Clear();
        var scene = SceneManager.GetActiveScene();
        if (scene.IsValid() && scene.isLoaded)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var pe in root.GetComponentsInChildren<InteractablePromptEffect>(true))
                {
                    if (pe == null) continue;
                    if (TryGetPrefabSourceEdit(pe, out string prefabPath, out string relPath))
                    {
                        prefabMap[PathOf(pe.transform)] = new PrefabSourceEntry
                        {
                            objectPath = PathOf(pe.transform),
                            prefabPath = prefabPath,
                            relPath = relPath
                        };
                    }
                }
            }
        }
        var list = new PrefabSourceList();
        foreach (var kv in prefabMap) list.items.Add(kv.Value);
        SessionState.SetString(PrefabMapSessionKey, JsonUtility.ToJson(list));
    }

    private static Dictionary<string, PrefabSourceEntry> LoadPrefabMap()
    {
        if (prefabMap.Count > 0) return prefabMap;
        string json = SessionState.GetString(PrefabMapSessionKey, string.Empty);
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                var list = JsonUtility.FromJson<PrefabSourceList>(json);
                if (list != null && list.items != null)
                    foreach (var item in list.items)
                        if (item != null && !string.IsNullOrEmpty(item.objectPath))
                            prefabMap[item.objectPath] = item;
            }
            catch { /* ignore malformed session data */ }
        }
        return prefabMap;
    }

    private static InteractablePromptEffect FindPromptInPrefab(Transform root, string relPath)
    {
        if (root == null) return null;
        Transform t = string.IsNullOrEmpty(relPath) ? root : root.Find(relPath);
        return t != null ? t.GetComponent<InteractablePromptEffect>() : null;
    }

    private static bool TryReadPrefabGlow(string prefabPath, string relPath, out Vector3 glow)
    {
        glow = Vector3.zero;
        if (string.IsNullOrEmpty(prefabPath)) return false;
        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null) return false;
        bool ok = false;
        try
        {
            var pe = FindPromptInPrefab(root.transform, relPath);
            if (pe != null)
            {
                var so = new SerializedObject(pe);
                var p = so.FindProperty("glowOffset");
                if (p != null) { glow = p.vector3Value; ok = true; }
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return ok;
    }

    // ---------- Snapshot / apply ----------

    private static PromptTunerSnapshot CaptureSnapshot(InteractablePromptEffect pe, string scenePath)
    {
        var so = new SerializedObject(pe);
        return new PromptTunerSnapshot
        {
            scenePath = scenePath,
            objectPath = PathOf(pe.transform),
            glowOffset = so.FindProperty("glowOffset") != null ? so.FindProperty("glowOffset").vector3Value : Vector3.zero,
            screenOffset = so.FindProperty("screenOffset") != null ? so.FindProperty("screenOffset").vector2Value : Vector2.zero,
            promptLabelOffset = so.FindProperty("promptLabelOffset") != null ? so.FindProperty("promptLabelOffset").vector2Value : Vector2.zero,
            sparkleSize = so.FindProperty("sparkleSize") != null ? so.FindProperty("sparkleSize").floatValue : 34f,
            detectRange = so.FindProperty("detectRange") != null ? so.FindProperty("detectRange").floatValue : 1.8f,
            showE = so.FindProperty("showE") != null && so.FindProperty("showE").boolValue,
            promptText = so.FindProperty("promptText") != null ? so.FindProperty("promptText").stringValue : "E"
        };
    }

    private static PromptTunerSnapshot CloneSnapshot(PromptTunerSnapshot s)
    {
        return new PromptTunerSnapshot
        {
            scenePath = s.scenePath,
            objectPath = s.objectPath,
            glowOffset = s.glowOffset,
            screenOffset = s.screenOffset,
            promptLabelOffset = s.promptLabelOffset,
            sparkleSize = s.sparkleSize,
            detectRange = s.detectRange,
            showE = s.showE,
            promptText = s.promptText,
            prefabPath = s.prefabPath,
            prefabRelPath = s.prefabRelPath
        };
    }

    private static void ApplySnapshotToComponent(InteractablePromptEffect target, PromptTunerSnapshot s, bool recordUndo)
    {
        if (target == null || s == null) return;
        if (recordUndo && !EditorApplication.isPlaying)
            Undo.RecordObject(target, "Apply Interaction Prompt Tuner");
        var so = new SerializedObject(target);
        var p = so.FindProperty("glowOffset"); if (p != null) p.vector3Value = s.glowOffset;
        p = so.FindProperty("screenOffset"); if (p != null) p.vector2Value = s.screenOffset;
        p = so.FindProperty("promptLabelOffset"); if (p != null) p.vector2Value = s.promptLabelOffset;
        p = so.FindProperty("sparkleSize"); if (p != null) p.floatValue = s.sparkleSize;
        p = so.FindProperty("detectRange"); if (p != null) p.floatValue = s.detectRange;
        p = so.FindProperty("showE"); if (p != null) p.boolValue = s.showE;
        p = so.FindProperty("promptText"); if (p != null) p.stringValue = s.promptText;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(target);
        if (!EditorApplication.isPlaying && PrefabUtility.IsPartOfPrefabInstance(target))
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
    }

    private static bool ApplyPrefabSnapshots(List<PromptTunerSnapshot> snaps)
    {
        if (snaps == null || snaps.Count == 0) return false;
        var groups = new Dictionary<string, List<PromptTunerSnapshot>>();
        foreach (var s in snaps)
        {
            if (s == null || string.IsNullOrEmpty(s.prefabPath)) continue;
            if (!groups.TryGetValue(s.prefabPath, out var list))
            {
                list = new List<PromptTunerSnapshot>();
                groups[s.prefabPath] = list;
            }
            list.Add(s);
        }
        bool any = false;
        foreach (var kv in groups)
        {
            string path = kv.Key;
            if (!System.IO.File.Exists(path)) continue;
            var root = PrefabUtility.LoadPrefabContents(path);
            if (root == null) continue;
            try
            {
                bool changed = false;
                foreach (var snap in kv.Value)
                {
                    var pe = FindPromptInPrefab(root.transform, snap.prefabRelPath);
                    if (pe == null) continue;
                    ApplySnapshotToComponent(pe, snap, false);
                    changed = true;
                }
                if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    any = true;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        if (any) AssetDatabase.SaveAssets();
        return any;
    }

    // ---------- Save operations ----------

    private void SaveSceneNow()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) { message = "没有可保存的场景"; return; }
        foreach (var pe in prompts)
        {
            if (pe == null) continue;
            EditorUtility.SetDirty(pe);
            if (PrefabUtility.IsPartOfPrefabInstance(pe))
                PrefabUtility.RecordPrefabInstancePropertyModifications(pe);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene);
        message = ok ? "已保存场景：" + scene.path : "保存场景失败";
    }

    private void SaveSelectedPrefabNow()
    {
        if (selected == null) { message = "没有选中对象"; return; }
        if (!TryGetPrefabSourceEdit(selected, out string prefabPath, out string relPath))
        {
            message = "选中对象不是 Prefab 实例，无法同步 Prefab。";
            return;
        }
        var snap = CaptureSnapshot(selected, SceneManager.GetActiveScene().path);
        snap.prefabPath = prefabPath;
        snap.prefabRelPath = relPath;
        bool ok = ApplyPrefabSnapshots(new List<PromptTunerSnapshot> { snap });
        message = ok ? "已同步到 Prefab：" + prefabPath : "同步 Prefab 失败";
        RefreshList();
    }

    private void SaveAllPrefabsNow()
    {
        if (EditorApplication.isPlaying) return;
        BuildPrefabMap();
        var snaps = new List<PromptTunerSnapshot>();
        foreach (var pe in prompts)
        {
            if (pe == null) continue;
            string path = PathOf(pe.transform);
            if (!prefabMap.TryGetValue(path, out var src)) continue;
            var snap = CaptureSnapshot(pe, SceneManager.GetActiveScene().path);
            snap.prefabPath = src.prefabPath;
            snap.prefabRelPath = src.relPath;
            snaps.Add(snap);
        }
        if (snaps.Count == 0) { message = "当前场景没有关联 Prefab 的交互提示。"; return; }
        bool ok = ApplyPrefabSnapshots(snaps);
        message = ok ? "已同步 " + snaps.Count + " 个提示到对应 Prefab。" : "同步 Prefab 失败";
        RefreshList();
    }

    private void QueuePlaySave(bool syncSelectedPrefab, bool syncAllPrefabs)
    {
        message = string.Empty;
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) { message = "没有可保存的场景"; return; }
        var pending = new PromptTunerPending { scenePath = scene.path, saveScene = true };
        var map = LoadPrefabMap();
        int prefabCount = 0;
        foreach (var pe in prompts)
        {
            if (pe == null) continue;
            var snap = CaptureSnapshot(pe, scene.path);
            pending.sceneEntries.Add(snap);
            bool wantPrefab = syncAllPrefabs || (syncSelectedPrefab && pe == selected);
            if (!wantPrefab) continue;
            if (map.TryGetValue(snap.objectPath, out var src))
            {
                var pSnap = CloneSnapshot(snap);
                pSnap.prefabPath = src.prefabPath;
                pSnap.prefabRelPath = src.relPath;
                pending.prefabEntries.Add(pSnap);
                prefabCount++;
            }
            else if (syncSelectedPrefab && pe == selected)
            {
                message = "选中对象不是 Prefab 实例，已仅记录场景保存。";
            }
        }
        SessionState.SetString(PendingSessionKey, JsonUtility.ToJson(pending));
        if (string.IsNullOrEmpty(message))
            message = "已记录 " + pending.sceneEntries.Count + " 个提示" + (prefabCount > 0 ? "（含 " + prefabCount + " 个 Prefab）" : "") + "，退出 Play 后自动写入。";
    }

    private void ApplyPendingIfAny()
    {
        string json = SessionState.GetString(PendingSessionKey, string.Empty);
        if (string.IsNullOrEmpty(json)) return;
        SessionState.EraseString(PendingSessionKey);
        PromptTunerPending pending = null;
        try { pending = JsonUtility.FromJson<PromptTunerPending>(json); }
        catch { pending = null; }
        if (pending == null) return;

        bool applied = false;
        var scene = SceneManager.GetSceneByPath(pending.scenePath);
        if (scene.IsValid() && scene.isLoaded)
        {
            var byPath = new Dictionary<string, InteractablePromptEffect>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var pe in root.GetComponentsInChildren<InteractablePromptEffect>(true))
                    if (pe != null) byPath[PathOf(pe.transform)] = pe;

            foreach (var snap in pending.sceneEntries)
            {
                if (snap == null) continue;
                if (byPath.TryGetValue(snap.objectPath, out var pe))
                {
                    ApplySnapshotToComponent(pe, snap, true);
                    applied = true;
                }
            }
            if (pending.saveScene)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }
        if (pending.prefabEntries != null && pending.prefabEntries.Count > 0)
            applied |= ApplyPrefabSnapshots(pending.prefabEntries);

        message = applied ? "已应用 Play 模式期间保存的修改。" : "Play 模式保存的修改未能找到对应对象：" + pending.scenePath;
        RefreshList();
    }
}
