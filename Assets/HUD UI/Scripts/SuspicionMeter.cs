using System.Collections;
using UnityEngine;
using UnityEngine.UI;
namespace HouseArrest.HUDUI
{
    [ExecuteAlways]
    public sealed class SuspicionMeter : MonoBehaviour
    {
        [Header("Inspector preview - disable when bound to gameplay")]
        public bool usePreviewData;
        public bool previewVisible=true;
        [Range(0,1)] public float previewSuspicion;
        public bool previewWarning;
        [Header("View")]
        public Image fill;
        public CanvasGroup group;
        public RawImage frame;
        [SerializeField, Min(1), Tooltip("Width of the editable plain fill when no fill sprite is assigned.")]
        private float plainFillWidth=268;
        [Tooltip("Optional actual player anchor. Not required for preview.")]
        public Transform followTarget;
        public Vector3 worldOffset;
        private float suspicion;
        private Coroutine warning;
        private bool pending=true;
        private bool externallyVisible=true, cutsceneHidden;
        private void OnValidate()=>pending=true;
        private void OnEnable()=>pending=true;
        private void Update()
        {
            if(pending){pending=false;if(usePreviewData){UpdateSuspicionMeter(previewSuspicion);SetVisible(previewVisible);if(previewWarning && Application.isPlaying)PlaySuspicionWarning();}}
        }
        private void LateUpdate(){if(Application.isPlaying && followTarget!=null)transform.position=followTarget.position+worldOffset;}
        public void UpdateSuspicionMeter(float value)
        {
            suspicion=float.IsNaN(value)?0:Mathf.Clamp01(value);
            if(fill!=null)
            {
                fill.fillAmount=suspicion;
                if(fill.sprite==null)fill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,plainFillWidth*suspicion);
                fill.color=suspicion<.5f?Color.Lerp(Color.white,new Color(1,.75f,.15f),suspicion*2):Color.Lerp(new Color(1,.75f,.15f),new Color(1,.15f,.15f),(suspicion-.5f)*2);
            }
        }
        public void SetVisible(bool visible){externallyVisible=visible;ApplyVisibility();}
        public void SetCutsceneHidden(bool hidden){cutsceneHidden=hidden;ApplyVisibility();}
        private void ApplyVisibility(){if(group!=null)group.alpha=externallyVisible && !cutsceneHidden?1:0;}
        public void ShowSuspicionMeter()=>SetVisible(true);
        public void HideSuspicionMeter()=>SetVisible(false);
        public void PlaySuspicionWarning(){if(!Application.isPlaying || fill==null)return;if(warning!=null)StopCoroutine(warning);warning=StartCoroutine(Flash());}
        private IEnumerator Flash(){for(int i=0;i<3;i++){fill.color=Color.red;yield return new WaitForSecondsRealtime(.12f);UpdateSuspicionMeter(suspicion);yield return new WaitForSecondsRealtime(.12f);}warning=null;}
    }
}
