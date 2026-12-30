using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(L4PropController))]
public sealed class L4PropControllerEditor : Editor
{
    private string[] options;
    private string notice;

    private void OnEnable()
    {
        var prop = (L4PropController)target;
        options = new string[prop.StateCount];
        for (int i = 0; i < options.Length; i++)
            options[i] = ObjectNames.NicifyVariableName(prop.StateAt(i).ToString());
    }

    public override void OnInspectorGUI()
    {
        var prop = (L4PropController)target;
        if (options.Length == 0)
        {
            EditorGUILayout.HelpBox("This component has no prefab states.", MessageType.Warning);
            return;
        }
        int current = -1;
        for (int i = 0; i < options.Length; i++)
            if (prop.StateAt(i) == prop.CurrentState) current = i;

        using (new EditorGUI.DisabledScope(EditorApplication.isPlaying && !Application.IsPlaying(prop.gameObject)))
        {
            EditorGUI.BeginChangeCheck();
            int chosen = EditorGUILayout.Popup("State", current, options);
            if (EditorGUI.EndChangeCheck() && chosen >= 0)
                notice = ChangeState(prop, prop.StateAt(chosen)) ? null :
                    "Cannot switch while occupied or animating.";
        }
        if (notice != null) EditorGUILayout.HelpBox(notice, MessageType.Info);
        EditorGUILayout.LabelField("Input", prop.TryGetComponent<L4CabinetInteraction>(out var cabinet) && cabinet.enabled
            ? "E / Inspector / Script" : "Inspector / Script");
    }

    public override bool RequiresConstantRepaint() => EditorApplication.isPlaying;

    // Record the component, child activation, sprite and door collider together for Undo.
    public static bool ChangeState(L4PropController prop, L4PropState next)
    {
        if (Application.IsPlaying(prop.gameObject)) return prop.TrySetState(next);
        if (EditorApplication.isPlayingOrWillChangePlaymode) return false;
        var root = prop.gameObject;
        Undo.RegisterFullObjectHierarchyUndo(root, "Change L4 prop state");
        if (!prop.TrySetState(next)) return false;
        if (EditorUtility.IsPersistent(root))
        {
            EditorUtility.SetDirty(prop);
            PrefabUtility.SavePrefabAsset(root);
        }
        else if (PrefabUtility.IsPartOfPrefabInstance(root))
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(prop);
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                PrefabUtility.RecordPrefabInstancePropertyModifications(child.gameObject);
            foreach (var sprite in root.GetComponentsInChildren<SpriteRenderer>(true))
                PrefabUtility.RecordPrefabInstancePropertyModifications(sprite);
            foreach (var box in root.GetComponents<BoxCollider2D>())
                PrefabUtility.RecordPrefabInstancePropertyModifications(box);
        }
        SceneView.RepaintAll();
        return true;
    }
}
