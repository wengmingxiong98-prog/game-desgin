using UnityEngine;
using UnityEngine.EventSystems;

namespace HouseArrest.MenuUI
{
    /// <summary>Keyboard/gamepad focus and pointer clicks share the same selection state.</summary>
    public sealed class MenuButtonSelection : MonoBehaviour, ISelectHandler
    {
        [SerializeField] private MainMenuController menu;
        [SerializeField] private int index;

        public void Configure(MainMenuController controller, int entryIndex)
        {
            menu = controller;
            index = entryIndex;
        }

        public void OnSelect(BaseEventData eventData) => menu.Select(index);
    }
}
