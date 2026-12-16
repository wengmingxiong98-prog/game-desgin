using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HouseArrest.MenuUI
{
    [RequireComponent(typeof(RawImage), typeof(Button))]
    public sealed class ConfirmButtonVisual : MonoBehaviour, IPointerDownHandler, IPointerExitHandler
    {
        [SerializeField] private Texture normalTexture;
        [SerializeField] private Texture selectedTexture;
        [SerializeField] private bool useFullTexture;
        private RawImage background;
        private bool committed;

        public void Configure(Texture normal, Texture selected, bool fullTexture = false)
        {
            normalTexture = normal; selectedTexture = selected;
            useFullTexture = fullTexture;
            committed = false;
            Apply(false);
        }

        private void OnEnable() { committed = false; Apply(false); }

        public void Commit() { committed = true; Apply(true); }

        public void OnPointerDown(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left && GetComponent<Button>().IsInteractable()) Apply(true);
        }

        public void OnPointerExit(PointerEventData data) { if (!committed) Apply(false); }

        private void Apply(bool selected)
        {
            var texture = selected ? selectedTexture : normalTexture;
            if (texture == null) return;
            if (background == null) background = GetComponent<RawImage>();
            background.texture = texture;
            background.uvRect = useFullTexture ? new Rect(0,0,1,1) : selected
                ? new Rect(76f/2172,120f/724,2020f/2172,486f/724)
                : new Rect(76f/2172,128f/724,2020f/2172,468f/724);
        }
    }
}
