using UnityEngine;using UnityEngine.InputSystem;
[DefaultExecutionOrder(-50)]public sealed class L2WardrobeSearchContainer:MonoBehaviour{
 public const int SlotCount=4;[SerializeField]L2BedroomItem[] slots={L2BedroomItem.Hanger,L2BedroomItem.Hanger,L2BedroomItem.Hanger,L2BedroomItem.Hanger};public string ContainerName=>"衣柜";public int Capacity=>4;public int UsedSlots{get{int n=0;foreach(var t in slots)if(t!=L2BedroomItem.None)n++;return n;}}public bool IsFull=>UsedSlots>=Capacity;
 public L2BedroomItem GetSlot(int i)=>i>=0&&i<slots.Length?slots[i]:L2BedroomItem.None;
 public bool TryAddItem(L2BedroomItem t){if(t==L2BedroomItem.None)return false;for(int i=0;i<slots.Length;i++)if(slots[i]==L2BedroomItem.None){slots[i]=t;return true;}return false;}
 public bool TryRemoveAt(int i,out L2BedroomItem t){t=GetSlot(i);if(t==L2BedroomItem.None)return false;slots[i]=L2BedroomItem.None;return true;}
 void Update()
 {
     // Legacy IMGUI removed: the shared HUD/UI is the only UI.
 }
 void OnGUI()
 {
     // Legacy IMGUI removed: the shared HUD/UI is the only UI.
 }
}
