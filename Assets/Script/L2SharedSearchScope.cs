using UnityEngine;
[DefaultExecutionOrder(-300)]
public sealed class L2SharedSearchScope : MonoBehaviour {
 void Awake() { SearchUIState.InteractionBlocked=false; SearchUIState.InteractionScope=Allows; }
 bool Allows(Component target) => L2Floors.CountsOn(target,L2Floors.Current);
 void OnDestroy() { if(SearchUIState.InteractionScope == Allows) SearchUIState.InteractionScope=null; SearchUIState.InteractionBlocked=false; }
}
