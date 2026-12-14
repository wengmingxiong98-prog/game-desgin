using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class DadReactionSetup
{
    const string Folder = "Assets/Characters/NPCs/Dad/DadGenerated/";

    [MenuItem("Tools/NPC/Build Dad Reactions")]
    static void Build()
    {
        var art = AssetDatabase.GUIDToAssetPath("e870237b343e1714093faee673ef4975");
        var frames = AssetDatabase.LoadAllAssetsAtPath(art).OfType<Sprite>()
            .OrderByDescending(sprite => sprite.rect.center.y)
            .ThenBy(sprite => sprite.rect.center.x).ToArray();
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "Dad.controller");
        if (frames.Length != 6 || controller == null)
        {
            EditorUtility.DisplayDialog("Dad Reactions", "Expected 6 sliced sprites and Dad.controller.", "OK");
            return;
        }
        var machine = controller.layers[0].stateMachine;
        var idle = machine.states.Single(state => state.state.name == "Idle").state;
        string[] names = { "Alert", "Chase", "Catch" };
        string[] parameters = { "Alert", "IsChasing", "Catch" };
        if (machine.states.Any(state => names.Contains(state.state.name))
            || controller.parameters.Any(parameter => parameters.Contains(parameter.name))
            || names.Any(name => AssetDatabase.LoadMainAssetAtPath(ClipPath(name)) != null))
        {
            EditorUtility.DisplayDialog("Dad Reactions", "Reaction assets or parameters already exist. No duplicates were created.", "OK");
            return;
        }

        var alert = AddClip(machine, "Alert", frames.Take(1).ToArray(), false, 4, new Vector3(300, 20));
        var chase = AddClip(machine, "Chase", frames.Skip(1).Take(4).ToArray(), true, 4, new Vector3(540, 20));
        var caught = AddClip(machine, "Catch", frames.Skip(5).ToArray(), false, 5, new Vector3(780, 20));
        controller.AddParameter("Alert", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("IsChasing", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Catch", AnimatorControllerParameterType.Trigger);

        var enter = machine.AddAnyStateTransition(alert);
        enter.canTransitionToSelf = false;
        Configure(enter, false);
        enter.AddCondition(AnimatorConditionMode.If, 0, "Alert");
        Link(alert, chase, true, "IsChasing", true);
        Link(alert, idle, true, "IsChasing", false);
        Link(chase, caught, false, "Catch", true);
        Link(chase, idle, false, "IsChasing", false);
        Configure(caught.AddTransition(idle), true);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Dad Reactions", "Created and saved Alert, Chase, Catch.", "OK");
    }

    static string ClipPath(string state) => Folder + "anim_dad_" + state.ToLowerInvariant() + "_left.anim";

    static AnimatorState AddClip(AnimatorStateMachine machine, string name, Sprite[] sprites,
        bool loop, int holdFrames, Vector3 position)
    {
        const float fps = 10f;
        var keys = sprites.Select((sprite, i) => new ObjectReferenceKeyframe
        {
            time = i / fps, value = sprite
        }).ToList();
        if (sprites.Length == 1) keys.Add(new ObjectReferenceKeyframe
        {
            time = holdFrames / fps,
            value = sprites[sprites.Length - 1]
        });
        var clip = new AnimationClip { frameRate = fps };
        AnimationUtility.SetObjectReferenceCurve(clip,
            EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys.ToArray());
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, ClipPath(name));
        var state = machine.AddState(name, position);
        state.motion = clip;
        return state;
    }

    static void Link(AnimatorState from, AnimatorState to, bool waitUntilEnd, string parameter, bool value)
    {
        var transition = from.AddTransition(to);
        Configure(transition, waitUntilEnd);
        transition.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, parameter);
    }

    static void Configure(AnimatorStateTransition transition, bool waitUntilEnd)
    {
        transition.hasExitTime = waitUntilEnd;
        transition.exitTime = waitUntilEnd ? 1 : 0;
        transition.hasFixedDuration = true;
        transition.duration = 0;
    }
}
