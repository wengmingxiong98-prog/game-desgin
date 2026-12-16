using UnityEngine;
using UnityEngine.EventSystems;

namespace HouseArrest.MenuUI
{
    public sealed class CharacterCardSelection : MonoBehaviour, ISelectHandler
    {
        [SerializeField] private CharacterSelectionController controller;
        [SerializeField] private int index;
        public void Configure(CharacterSelectionController owner, int cardIndex) { controller = owner; index = cardIndex; }
        public void OnSelect(BaseEventData data) => controller.SelectCharacter(index, false);
    }
}
