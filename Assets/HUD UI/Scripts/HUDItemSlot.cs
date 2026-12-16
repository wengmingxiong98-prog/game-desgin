using UnityEngine;
using UnityEngine.UI;
namespace HouseArrest.HUDUI
{
    public sealed class HUDItemSlot : MonoBehaviour
    {
        public Button button;
        public RawImage background, itemIcon;
        public Text quantity;
        public Texture normalTexture, selectedTexture;
        public void Display(HUDItemData item,bool selected)
        {
            if(background!=null)background.texture=selected?selectedTexture:normalTexture;
            bool occupied=item!=null && item.IsOccupied;
            if(itemIcon!=null){itemIcon.texture=occupied?item.itemIcon:null;itemIcon.enabled=occupied && item.itemIcon!=null;}
            if(quantity!=null)quantity.text=occupied && item.quantity>1?item.quantity.ToString():"";
        }
    }
}
