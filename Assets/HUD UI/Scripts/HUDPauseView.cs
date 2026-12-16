using UnityEngine;
using UnityEngine.UI;

namespace HouseArrest.HUDUI
{
    public sealed class HUDPauseView : MonoBehaviour
    {
        public Text characterName, archetype, trait, level, remainingTime, chances;
        public RawImage portrait, traitIcon;
        public RawImage[] hearts;
        public Button resume, restart, selectLevel, settings, mainMenu;
    }
}
