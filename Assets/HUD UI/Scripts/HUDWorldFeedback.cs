using System.Collections;
using UnityEngine;
using UnityEngine.UI;
namespace HouseArrest.HUDUI
{
    /// <summary>Optional visual endpoints only. Actual gameplay supplies coverage, radius and duration.</summary>
    public sealed class HUDWorldFeedback : MonoBehaviour
    {
        [Tooltip("Optional existing world-space UI view attached to the real watcher/camera.")]
        public RawImage visionCone;
        [Tooltip("Optional existing world-space UI noise ring.")]
        public RawImage noiseRing;
        [Tooltip("Optional real coverage image provided by SecurityCamera. No safe area is invented here.")]
        public RawImage cameraCoverage;
        private Coroutine noiseAnimation;
        public void UpdateVisionCone(Vector3 position,Quaternion facing,Vector2 actualSize,bool visible)
        {
            if(visionCone==null)return;visionCone.enabled=visible;visionCone.transform.SetPositionAndRotation(position,facing);visionCone.rectTransform.sizeDelta=actualSize;
        }
        public void ShowNoiseCircle(Vector3 position,float actualRadius,float displayDuration)
        {
            if(noiseRing==null || !Application.isPlaying || displayDuration<=0)return;
            if(noiseAnimation!=null)StopCoroutine(noiseAnimation);
            noiseRing.transform.position=position;noiseAnimation=StartCoroutine(AnimateNoise(Mathf.Max(0,actualRadius)*2,displayDuration));
        }
        private IEnumerator AnimateNoise(float diameter,float duration)
        {
            noiseRing.enabled=true;float t=0;Color baseColor=noiseRing.color;
            while(t<duration){t+=Time.deltaTime;float progress=Mathf.Clamp01(t/duration);noiseRing.rectTransform.sizeDelta=Vector2.one*diameter*progress;var c=baseColor;c.a=baseColor.a*(1-progress);noiseRing.color=c;yield return null;}
            noiseRing.enabled=false;noiseRing.color=baseColor;noiseAnimation=null;
        }
        public void UpdateCameraCoverage(Texture actualCoverage,Vector3 position,Vector2 actualSize,bool visible)
        {
            if(cameraCoverage==null)return;cameraCoverage.texture=actualCoverage;cameraCoverage.enabled=visible && actualCoverage!=null;cameraCoverage.transform.position=position;cameraCoverage.rectTransform.sizeDelta=actualSize;
        }
        public void HideWorldFeedback(){if(visionCone!=null)visionCone.enabled=false;if(noiseRing!=null)noiseRing.enabled=false;if(cameraCoverage!=null)cameraCoverage.enabled=false;}
    }
}
