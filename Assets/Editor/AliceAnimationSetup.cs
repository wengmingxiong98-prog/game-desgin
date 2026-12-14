using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AliceAnimationSetup
{
    const string Folder = "Assets/Characters/NPCs/Alice/";

    [MenuItem("Tools/NPC/Build Alice")]
    static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        string path = AssetDatabase.GUIDToAssetPath("aa41566a3f9e0334da456d8114155275");
        var frames = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
            .OrderByDescending(sprite => sprite.rect.center.y).ThenBy(sprite => sprite.rect.center.x).ToArray();
        if (frames.Length != 6 || Mathf.Abs(frames[0].rect.center.y - frames[2].rect.center.y) > 1 ||
            Mathf.Abs(frames[3].rect.center.y - frames[5].rect.center.y) > 1)
        {
            EditorUtility.DisplayDialog("Alice", "Expected a sliced 3 by 2 grid.", "OK");
            return;
        }
        var names = new[] { "anim_alice_wander_left.anim", "anim_alice_spot_left.anim",
            "anim_alice_shout_left.anim", "Alice.controller", "NPC_Alice.prefab" };
        if (names.Any(name => AssetDatabase.LoadMainAssetAtPath(Folder + name) != null))
        {
            EditorUtility.DisplayDialog("Alice", "Alice assets already exist.", "OK");
            return;
        }
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.spritePixelsPerUnit != 155f)
        {
            importer.spritePixelsPerUnit = 155f;
            importer.SaveAndReimport();
            frames = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderByDescending(sprite => sprite.rect.center.y).ThenBy(sprite => sprite.rect.center.x).ToArray();
        }
        var controller = AnimatorController.CreateAnimatorControllerAtPath(Folder + names[3]);
        controller.AddParameter("Spot", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Shout", AnimatorControllerParameterType.Trigger);
        var machine = controller.layers[0].stateMachine;
        var wander = machine.AddState("Wander", new Vector3(300, 160));
        var spot = machine.AddState("Spot", new Vector3(540, 80));
        var shout = machine.AddState("Shout", new Vector3(780, 160));
        wander.motion = CreateClip(names[0], frames.Take(4).ToArray(), true, 0f);
        spot.motion = CreateClip(names[1], new[] { frames[4] }, false, 0.6f);
        shout.motion = CreateClip(names[2], new[] { frames[5] }, false, 0.6f);
        machine.defaultState = wander;
        Link(wander, spot, "Spot");
        Link(spot, shout, "Shout");
        Link(spot, wander);
        Link(shout, wander);
        var actor = new GameObject("NPC_Alice");
        GameObject prefab;
        try
        {
            var renderer = actor.AddComponent<SpriteRenderer>();
            renderer.sprite = frames[0];
            var dad = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/NPCs/Dad/DadGenerated/NPC_Dad.prefab");
            if (dad != null) renderer.sharedMaterial = dad.GetComponent<SpriteRenderer>().sharedMaterial;
            actor.AddComponent<Animator>().runtimeAnimatorController = controller;
            prefab = PrefabUtility.SaveAsPrefabAsset(actor, Folder + names[4]);
        }
        finally { Object.DestroyImmediate(actor); }
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        var scene = SceneManager.GetActiveScene();
        if (scene.name == "CharacterTest" && prefab != null && GameObject.Find("NPC_Alice") == null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.transform.position = new Vector3(4f, -3f, 0f);
            Undo.RegisterCreatedObjectUndo(instance, "Place Alice in CharacterTest");
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = instance;
        }
        else Selection.activeObject = prefab;
    }

    static AnimationClip CreateClip(string fileName, Sprite[] sprites, bool loop, float hold)
    {
        var frameRate = loop ? 8f : 10f;
        var clip = new AnimationClip { frameRate = frameRate };
        var keys = sprites.Select((sprite, frame) => new ObjectReferenceKeyframe
        {
            time = frame / frameRate, value = sprite
        }).ToList();
        if (hold > 0) keys.Add(new ObjectReferenceKeyframe { time = hold, value = sprites[0] });
        AnimationUtility.SetObjectReferenceCurve(clip,
            EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys.ToArray());
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, Folder + fileName);
        return clip;
    }

    static void Link(AnimatorState from, AnimatorState to, string trigger = null)
    {
        var transition = from.AddTransition(to);
        transition.hasExitTime = trigger == null;
        transition.exitTime = 1;
        transition.duration = 0;
        if (trigger != null) transition.AddCondition(AnimatorConditionMode.If, 0, trigger);
    }
}
