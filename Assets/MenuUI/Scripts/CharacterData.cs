using UnityEngine;

namespace HouseArrest.MenuUI
{
    [CreateAssetMenu(menuName = "House Arrest/Character Data")]
    public sealed class CharacterData : ScriptableObject
    {
        public string id;
        public string displayName;
        public Texture2D portrait;
        public Sprite sprite;
        public string traitId;
        [Min(1)] public int maxStrikes = 3;
        [Min(1)] public int inventorySlots = 4;
        [Min(0)] public int safeBoxSlots = 2;
        [TextArea(2, 4)] public string traitDescription;
        public string difficultyTag = "Normal";

        [Header("Selection screen presentation")]
        public string archetype;
        public string traitName;
        public string playstyle;
        [Range(1, 5)] public int difficultyStars = 3;
        public Texture2D traitIcon;
        public Texture2D detailPortrait;
        public Rect detailPortraitUV = new Rect(0, 0, 1, 1);
    }
}
