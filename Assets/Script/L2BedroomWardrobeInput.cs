using UnityEngine;
using UnityEngine.InputSystem;
public sealed class L2BedroomWardrobeInput:MonoBehaviour{
 Wardrobe wardrobe;void Awake(){wardrobe=GetComponent<Wardrobe>();}
 void Update(){if(L2WardrobeLootUI.IsOpen||Keyboard.current==null||!Keyboard.current.fKey.wasPressedThisFrame)return;var player=FindFirstObjectByType<AlexMovement>();if(player!=null&&(wardrobe.IsOccupied||L2Floors.CountsOn(this,L2Floors.Current))&&(wardrobe.IsOccupied||Vector2.Distance(player.transform.position,wardrobe.InteractionPosition)<2.2f))wardrobe.TryInteract(player);}
}
