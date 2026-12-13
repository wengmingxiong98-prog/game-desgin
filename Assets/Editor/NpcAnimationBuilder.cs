using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using System.Linq;
using System.IO;

public static class NpcAnimationBuilder
{
    static Sprite[] Frames() => Selection.objects.OfType<Sprite>()
        .OrderByDescending(s => s.rect.center.y)
        .ThenBy(s => s.rect.center.x).ToArray();

    static AnimationClip Clip(string path, Sprite[] frames, int fps, bool loop)
    {
        var clip = new AnimationClip { frameRate = fps };
        var keys = frames.Select((sprite,i) => new ObjectReferenceKeyframe {
            time = (float)i / fps, value = sprite
        }).ToArray();
        AnimationUtility.SetObjectReferenceCurve(clip,
            EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, AssetDatabase.GenerateUniqueAssetPath(path));
        return clip;
    }

    static void Link(AnimatorState from, AnimatorState to, AnimatorConditionMode mode)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false;
        t.duration = 0;
        t.AddCondition(mode, 0.1f, "Speed");
    }

    [MenuItem("Tools/NPC/Build Dad - 5 Sprites")]
    static void Dad()
    {
        var f = Frames();
        if (f.Length != 5 || f.Select(s => AssetDatabase.GetAssetPath(s)).Distinct().Count() != 1)
        {
            EditorUtility.DisplayDialog("Dad", "请选择同一张等格切片图中的 5 张小图（站立和四张走路）。", "确定");
            return;
        }
        var dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(f[0])).Replace('\\','/');
        if (dir != "Assets" && !dir.StartsWith("Assets/")) return;
        var folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(dir,"DadGenerated"));
        if (string.IsNullOrEmpty(folder)) return;
        var idle = Clip(folder+"/anim_dad_idle_left.anim", f.Take(1).ToArray(), 6, false);
        var walk = Clip(folder+"/anim_dad_patrol_left.anim", f.Skip(1).ToArray(), 6, true);
        var c = AnimatorController.CreateAnimatorControllerAtPath(folder+"/Dad.controller");
        c.AddParameter("Speed", AnimatorControllerParameterType.Float);
        var sm = c.layers[0].stateMachine;
        var a = sm.AddState("Idle", new Vector3(300,100,0));
        var b = sm.AddState("Patrol", new Vector3(600,100,0));
        a.motion = idle;
        b.motion = walk;
        sm.defaultState = a;
        Link(a,b,AnimatorConditionMode.Greater);
        Link(b,a,AnimatorConditionMode.Less);
        var go = new GameObject("NPC_Dad");
        try {
            go.AddComponent<SpriteRenderer>().sprite = f[0];
            go.AddComponent<Animator>().runtimeAnimatorController = c;
            AssetDatabase.SaveAssets();
            Selection.activeObject = PrefabUtility.SaveAsPrefabAsset(go,folder+"/NPC_Dad.prefab");
        } finally { Object.DestroyImmediate(go); }
    }

    [MenuItem("Tools/NPC/Create Loop Clip")]
    static void Loop() => Make(true);
    [MenuItem("Tools/NPC/Create One Shot Clip")]
    static void Once() => Make(false);
    static void Make(bool loop)
    {
        var f = Frames();
        if (f.Length == 0 || f.Select(s => AssetDatabase.GetAssetPath(s)).Distinct().Count() != 1)
        {
            EditorUtility.DisplayDialog("NPC","请从同一张等格图中选中动作小图。","确定");
            return;
        }
        var path = EditorUtility.SaveFilePanelInProject("Save NPC Clip","anim_npc_action","anim","选择保存位置");
        if (string.IsNullOrEmpty(path)) return;
        Selection.activeObject = Clip(path,f,8,loop);
        AssetDatabase.SaveAssets();
    }
}
