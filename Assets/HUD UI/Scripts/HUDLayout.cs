using UnityEngine;

namespace HouseArrest.HUDUI
{
    /// <summary>
    /// Inspector-adjustable layout for every HUD element: each entry exposes anchored position
    /// and scale, applied live in Edit/Prefab mode and at runtime (same idea as the layout
    /// fields on SearchContainerUI and InteractablePromptEffect).
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class HUDLayout : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Element
        {
            [Tooltip("元素名称（仅用于识别，可改）")]
            public string label = "";
            [Tooltip("要调节的 HUD 元素 RectTransform")]
            public RectTransform target;
            [Tooltip("位置：anchoredPosition（相对当前锚点/父级，单位与 Canvas 参考分辨率一致）")]
            public Vector2 position;
            [Tooltip("缩放：localScale（x、y 均可用；1 = 原大小）")]
            public Vector2 scale = Vector2.one;
        }

        [Header("Layout — 每个 HUD 元素的位置 (Position) 与缩放 (Scale)")]
        [Tooltip("调整后实时生效（Scene / Prefab 编辑与运行模式均可），修改后记得保存 Prefab/Scene。")]
        [SerializeField] private Element[] elements = new Element[0];

        public Element[] Elements => elements;

        private void OnEnable() { Apply(); }
        private void OnValidate() { Apply(); }
        private void LateUpdate() { Apply(); }

        public void Apply()
        {
            if (elements == null) return;
            for (int i = 0; i < elements.Length; i++)
            {
                var element = elements[i];
                if (element == null || element.target == null) continue;
                if (element.target.anchoredPosition != element.position)
                    element.target.anchoredPosition = element.position;
                Vector3 scale = new Vector3(element.scale.x, element.scale.y, 1f);
                if (element.target.localScale != scale)
                    element.target.localScale = scale;
            }
        }
    }
}
