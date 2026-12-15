using System.Collections.Generic;
using UnityEngine;
public enum L2BedroomItem {None,Hanger,Lockpick,Screwdriver,Bedsheet,Rope,Snack,YardKey}
public static class L2BedroomItemNames {public static string DisplayName(L2BedroomItem t){switch(t){case L2BedroomItem.Hanger:return "衣架";case L2BedroomItem.Lockpick:return "撬锁套装";case L2BedroomItem.Screwdriver:return "螺丝刀";case L2BedroomItem.Bedsheet:return "床单";case L2BedroomItem.Rope:return "床单绳";case L2BedroomItem.Snack:return "零食";case L2BedroomItem.YardKey:return "后院钥匙";default:return "空";}}}
public sealed class L2BedroomInventory:MonoBehaviour{
 public const int SlotCount=4; L2FrontDoorRoute route;void Awake(){route=GetComponent<L2FrontDoorRoute>();}public int Capacity=>SlotCount;public int UsedSlots=>route.BackpackItems().Count;public bool IsFull=>UsedSlots>=Capacity;
 public L2BedroomItem GetSlot(int i){var list=route.BackpackItems();return i>=0&&i<list.Count?list[i]:L2BedroomItem.None;}
 public bool TryAddItem(L2BedroomItem type)=>route.TryStoreBackpackItem(type);
 public bool TryRemoveAt(int index,out L2BedroomItem removed){removed=GetSlot(index);return removed!=L2BedroomItem.None&&route.RemoveBackpackItem(removed);}
}
