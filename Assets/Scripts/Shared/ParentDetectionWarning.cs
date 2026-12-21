using System.Collections.Generic;
using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal sealed class ParentDetectionWarning : MonoBehaviour
{
    private static ParentDetectionWarning instance;
    private readonly HashSet<MonoBehaviour> observers = new();
    private RawImage vignette;
    private AudioSource warning;
    private bool visible;
    private float startedAt;

    internal static void Report(MonoBehaviour parent, bool seesPlayer)
    {
        if (!Application.isPlaying) return;
        if (instance == null)
        {
            if (!seesPlayer) return;
            var root = new GameObject("Parent Detection Warning", typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(root, parent.gameObject.scene);
            instance = root.AddComponent<ParentDetectionWarning>();
        }

        if (seesPlayer) instance.observers.Add(parent);
        else instance.observers.Remove(parent);
    }

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;

        var image = new GameObject("Red Warning Edges", typeof(RectTransform), typeof(RawImage));
        image.transform.SetParent(transform, false);
        vignette = image.GetComponent<RawImage>();
        vignette.texture = Resources.Load<Texture2D>("GameplaySfx/parent_warning_vignette");
        vignette.raycastTarget = false;
        vignette.rectTransform.anchorMin = Vector2.zero;
        vignette.rectTransform.anchorMax = Vector2.one;
        vignette.rectTransform.offsetMin = vignette.rectTransform.offsetMax = Vector2.zero;
        vignette.enabled = false;

        warning = gameObject.AddComponent<AudioSource>();
        warning.playOnAwake = false;
        warning.spatialBlend = 0f;
        warning.loop = true;
        warning.clip = Resources.Load<AudioClip>("GameplaySfx/parent_warning");
    }

    private void LateUpdate()
    {
        observers.RemoveWhere(parent => parent == null || !parent.isActiveAndEnabled);
        bool detected = observers.Count > 0;
        if (detected != visible)
        {
            visible = detected;
            vignette.enabled = detected && vignette.texture != null;
            if (!detected) warning.Stop();
            else startedAt = Time.unscaledTime;
        }
        if (!visible) return;

        warning.volume = SettingsScreen.SfxVolume;
        if (!warning.isPlaying && warning.clip != null) warning.Play();
        float phase = (Time.unscaledTime - startedAt) * (2f * Mathf.PI * 2f);
        vignette.color = new Color(1f, 1f, 1f, .48f + .24f * Mathf.Cos(phase));
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}