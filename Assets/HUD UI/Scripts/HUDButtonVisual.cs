using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace HouseArrest.HUDUI
{
    [RequireComponent(typeof(RawImage),typeof(Button))]
    public sealed class HUDButtonVisual : MonoBehaviour,IPointerDownHandler,IPointerUpHandler,IPointerExitHandler,ISubmitHandler
    {
        public Texture normal, pressed;
        public Rect normalUV=new Rect(0,0,1,1), pressedUV=new Rect(0,0,1,1);
        public Color normalColor=new Color(.68f,.78f,.9f,1), pressedColor=Color.white;
        private RawImage image;
        private float releaseAt;
        private void OnEnable()=>Apply(false);
        private void Apply(bool down){if(image==null)image=GetComponent<RawImage>();image.texture=down?pressed:normal;image.uvRect=down?pressedUV:normalUV;image.color=down?pressedColor:normalColor;}
        public void OnPointerDown(PointerEventData e){if(e.button==PointerEventData.InputButton.Left && GetComponent<Button>().IsInteractable())Apply(true);}
        public void OnPointerUp(PointerEventData e)=>Apply(false);
        public void OnPointerExit(PointerEventData e)=>Apply(false);
        public void OnSubmit(BaseEventData e){Apply(true);releaseAt=Time.unscaledTime+.12f;}
        private void Update(){if(releaseAt>0 && Time.unscaledTime>=releaseAt){releaseAt=0;Apply(false);}}
    }
}
