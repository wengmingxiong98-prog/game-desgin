using UnityEngine;
public sealed class L2BedroomItemDatabase:MonoBehaviour{
 public Sprite hangerIcon,kitIcon,screwdriverIcon;public static L2BedroomItemDatabase Instance{get;private set;}void Awake(){Instance=this;}public string GetDisplayName(L2BedroomItem t)=>L2BedroomItemNames.DisplayName(t);public Sprite GetIcon(L2BedroomItem t)=>t==L2BedroomItem.Hanger?hangerIcon:t==L2BedroomItem.Lockpick?kitIcon:t==L2BedroomItem.Screwdriver?screwdriverIcon:null;
}
