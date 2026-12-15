using UnityEngine;using UnityEngine.InputSystem;
[DefaultExecutionOrder(-50)]public sealed class L2WardrobeSearchContainer:MonoBehaviour{
 public const int SlotCount=4;[SerializeField]L2BedroomItem[] slots={L2BedroomItem.Hanger,L2BedroomItem.Hanger,L2BedroomItem.Hanger,L2BedroomItem.Hanger};public string ContainerName=>"衣柜";public int Capacity=>4;public int UsedSlots{get{int n=0;foreach(var t in slots)if(t!=L2BedroomItem.None)n++;return n;}}public bool IsFull=>UsedSlots>=Capacity;
 public L2BedroomItem GetSlot(int i)=>i>=0&&i<slots.Length?slots[i]:L2BedroomItem.None;
 public bool TryAddItem(L2BedroomItem t){if(t==L2BedroomItem.None)return false;for(int i=0;i<slots.Length;i++)if(slots[i]==L2BedroomItem.None){slots[i]=t;return true;}return false;}
 public bool TryRemoveAt(int i,out L2BedroomItem t){t=GetSlot(i);if(t==L2BedroomItem.None)return false;slots[i]=L2BedroomItem.None;return true;}
 void Update(){if(L2WardrobeLootUI.IsOpen||Keyboard.current==null||!Keyboard.current.eKey.wasPressedThisFrame)return;var player=FindFirstObjectByType<AlexMovement>();if(player==null||player.IsHiding)return;var point=transform.Find("InteractPoint");if(Vector2.Distance(player.transform.position,point!=null?point.position:transform.position)>2.2f)return;L2WardrobeLootUI.Instance.Open(player,player.GetComponent<L2BedroomInventory>(),this);}
 void OnGUI(){if(L2WardrobeLootUI.IsOpen)return;var player=FindFirstObjectByType<AlexMovement>();if(player==null||Vector2.Distance(player.transform.position,transform.position)>3)return;var cam=Camera.main;if(cam==null)return;var p=cam.WorldToScreenPoint(transform.position);if(p.z>0)GUI.Box(new Rect(p.x-100,Screen.height-p.y+20,200,26),"E 搜索衣柜  /  F 躲藏");}
}
