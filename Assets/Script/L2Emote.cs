using UnityEngine;

// Speech-bubble icon over a character's head (Kenney Emotes Pack, CC0).
public sealed class L2Emote : MonoBehaviour
{
    public Sprite question, alert, sleep, heart, bark;
    public float height = 1.4f;
    SpriteRenderer icon;
    float hideAt = float.MaxValue;

    void Awake()
    {
        var go = new GameObject("Emote");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.up * height;
        icon = go.AddComponent<SpriteRenderer>();
        icon.sortingLayerName = L2Floors.CharacterLayer;
        icon.sortingOrder = 32000;   // above the characters
        icon.enabled = false;
    }

    public void Show(Sprite sprite, float seconds = 0)
    {
        if (icon == null) return;
        icon.sprite = sprite;
        icon.enabled = sprite != null;
        hideAt = seconds > 0 ? Time.time + seconds : float.MaxValue;
        if (sprite != null)
        {
            float size = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            icon.transform.localScale = Vector3.one * (size > 0 ? .7f / size / Mathf.Max(.01f, transform.lossyScale.x) : 1);
        }
    }

    public void Hide() => Show(null);

    void Update()
    {
        if (icon != null && icon.enabled && Time.time >= hideAt) icon.enabled = false;
    }
}
