using System.Collections;
using UnityEngine;
using UnityEngine.UI;
namespace HouseArrest.HUDUI
{
    public sealed class HUDNotification : MonoBehaviour
    {
        public CanvasGroup group;
        public Text message;
        public RawImage icon;
        [Min(.05f)] public float fadeDuration=.2f;
        private Coroutine routine;
        private string current;
        public void ShowNotification(string text,float duration=3,Texture image=null)
        {
            if(string.IsNullOrWhiteSpace(text)){HideNotification();return;}
            if(Application.isPlaying && routine!=null && current==text)return;
            if(routine!=null)StopCoroutine(routine);
            current=text;message.text=text;
            if(icon!=null){icon.texture=image;icon.enabled=image!=null;}
            group.alpha=Application.isPlaying?0:1;
            if(Application.isPlaying)routine=StartCoroutine(Animate(Mathf.Max(.2f,duration)));
        }
        public void SetPreview(bool visible,string text) { if(routine!=null){StopCoroutine(routine);routine=null;}current=text;message.text=text ?? "";group.alpha=visible?1:0; }
        public void HideNotification(){if(routine!=null)StopCoroutine(routine);routine=null;current=null;if(group!=null)group.alpha=0;}
        public void ClearNotifications()=>HideNotification();
        private IEnumerator Animate(float duration)
        {
            float t=0;while(t<fadeDuration){t+=Time.unscaledDeltaTime;group.alpha=Mathf.Clamp01(t/fadeDuration);yield return null;}
            yield return new WaitForSecondsRealtime(duration);
            t=0;while(t<fadeDuration){t+=Time.unscaledDeltaTime;group.alpha=1-Mathf.Clamp01(t/fadeDuration);yield return null;}
            group.alpha=0;routine=null;current=null;
        }
        private void OnDisable(){if(routine!=null)StopCoroutine(routine);routine=null;}
    }
}
