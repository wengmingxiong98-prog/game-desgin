using UnityEngine.Playables;
using UnityEngine.Animations;
using System;
using UnityEngine;
using UnityEngine.U2D.Animation;

// L4 only. Place the matching action prefab directly under the player's visual.
[RequireComponent(typeof(SpriteRenderer))]
public sealed class L4ActionView : MonoBehaviour
{
    public enum Motion { Throw, BushEnter, BushExit, CrateEnter, CrateExit }
    [Serializable] public class Look
    {
        public SpriteLibraryAsset library;
        public AnimationClip[] clips;
        public Vector2 palm;
    }
    public Look[] looks;
    public event Action<Vector3> Released;
    public bool Busy => clip != null;
    public bool Hidden { get; private set; }
    public Motion Current { get; private set; }
    SpriteLibrary library;
    SpriteRenderer body, overlay, shadow;
    AnimationClip clip;
    PlayableGraph graph;
    AnimationClipPlayable sample;
    Look look;
    float elapsed;
    bool emitted, saved, bodyOff, shadowOff;
    Color shadowColor;
    Vector3 origin;

    void Awake()
    {
        overlay = GetComponent<SpriteRenderer>();
        overlay.enabled = false;
        origin = transform.localPosition;
        if (!transform.parent) return;
        body = transform.parent.GetComponent<SpriteRenderer>();
        library = GetComponentInParent<SpriteLibrary>();
        if (!library) return;
        var s = library.transform.Find("Shadow");
        if (s) shadow = s.GetComponent<SpriteRenderer>();
    }

    // Only begin entry once gameplay has approved hiding.
    public bool Play(Motion next)
    {
        if (!isActiveAndEnabled || !body || !library || Busy || (uint)next > 4) return false;
        bool exit = next == Motion.BushExit || next == Motion.CrateExit;
        if (Hidden != exit) return false;
        if (exit && (next == Motion.BushExit) != (Current == Motion.BushEnter)) return false;
        var match = Array.Find(looks, x => x.library == library.spriteLibraryAsset);
        if (match == null || !match.clips[(int)next]) return false;
        if (!saved)
        {
            bodyOff = body.forceRenderingOff;
            if (shadow) { shadowOff = shadow.forceRenderingOff; shadowColor = shadow.color; }
            saved = true;
        }
        look = match;
        clip = look.clips[(int)next];
        Current = next;
        elapsed = 0;
        emitted = false;
        Hidden = false;
        body.forceRenderingOff = true;
        overlay.enabled = true;
        overlay.sharedMaterial = body.sharedMaterial;
        overlay.sortingLayerID = body.sortingLayerID;
        overlay.sortingOrder = body.sortingOrder;
        if (shadow) shadow.forceRenderingOff = shadowOff;
        var animator = GetComponent<Animator>();
        if (!animator) animator = gameObject.AddComponent<Animator>();
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        graph = PlayableGraph.Create("L4 Action");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        var output = AnimationPlayableOutput.Create(graph, "Action", animator);
        sample = AnimationClipPlayable.Create(graph, clip);
        output.SetSourcePlayable(sample);
        graph.Play();
        Draw();
        return true;
    }

    void Draw()
    {
        overlay.color = Color.white;
        sample.SetTime(elapsed);
        graph.Evaluate(0);
        overlay.flipX = body.flipX;
        var tint = body.color;
        float fade = overlay.color.a;
        tint.a *= fade;
        overlay.color = tint;
        if (shadow) { var c = shadowColor; c.a *= fade; shadow.color = c; }
    }

    void LateUpdate() => Advance(Time.deltaTime);
    private void Advance(float dt)
    {
        if (!Busy || dt <= 0) return;
        elapsed = Mathf.Min(clip.length, elapsed + dt);
        if (Current == Motion.Throw && !emitted && elapsed >= 5f/12f)
        {
            emitted = true;
            var hand = look.palm;
            if (body.flipX) hand.x = -hand.x;
            Draw();
            Released?.Invoke(transform.TransformPoint(hand));
            if (!Busy) return;
        }
        Draw();
        if (elapsed < clip.length) return;
        if (Current == Motion.BushEnter || Current == Motion.CrateEnter)
        {
            Hidden = true;
            if (graph.IsValid()) graph.Destroy();
            clip = null;
            overlay.enabled = false;
            if (shadow) shadow.forceRenderingOff = true;
        }
        else ResetView();
    }

    public bool CancelThrow()
    {
        if (!Busy || Current != Motion.Throw || emitted) return false;
        ResetView();
        return true;
    }
    public void ResetView()
    {
        if (!saved) return;
        if (graph.IsValid()) graph.Destroy();
        saved = Hidden = false;
        clip = null;
        if (overlay) { overlay.enabled = false; overlay.color = Color.white; overlay.sprite = null; }
        transform.localPosition = origin;
        if (body) body.forceRenderingOff = bodyOff;
        if (shadow) { shadow.forceRenderingOff = shadowOff; shadow.color = shadowColor; }
    }
    void OnDisable() => ResetView();
}
