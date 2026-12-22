using System.Collections.Generic;
using UnityEngine;
public enum L2BedroomItem {None,Hanger,Lockpick,Screwdriver,Bedsheet,Rope,Snack,YardKey}
public static class L2BedroomItemNames {public static string DisplayName(L2BedroomItem t){switch(t){case L2BedroomItem.Hanger:return "Hanger";case L2BedroomItem.Lockpick:return "Lockpick Kit";case L2BedroomItem.Screwdriver:return "Screwdriver";case L2BedroomItem.Bedsheet:return "Bedsheet";case L2BedroomItem.Rope:return "Bedsheet Rope";case L2BedroomItem.Snack:return "Snack";case L2BedroomItem.YardKey:return "Yard Key";default:return "Empty";}}}
public sealed class L2BedroomInventory:MonoBehaviour {
 PlayerBackpack Inventory => GetComponent<PlayerBackpack>();
 public const int SlotCount=4; public int Capacity=>Inventory.Capacity; public int UsedSlots=>Inventory.UsedSlots;public bool IsFull=>Inventory.IsFull;
 public L2BedroomItem GetSlot(int i)=>L2SharedItems.FromShared(Inventory.GetSlot(i));
 public bool TryAddItem(L2BedroomItem t, bool playPickupSound = true)=>Inventory.TryAddItem(L2SharedItems.ToShared(t), playPickupSound);
 public bool TryRemoveAt(int i,out L2BedroomItem removed){bool ok=Inventory.TryRemoveAt(i,out var t);removed=L2SharedItems.FromShared(t);return ok;}
}
