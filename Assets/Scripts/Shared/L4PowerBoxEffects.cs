using UnityEngine;

// Attached only to the Broken variant. Its lifetime follows the prop state.
[DisallowMultipleComponent]
public sealed class L4PowerBoxEffects : MonoBehaviour
{
    [SerializeField] ParticleSystem arc, sparks, smoke;
    ParticleSystem arcInstance, sparkInstance, smokeInstance;

    void OnEnable()
    {
        StartEffect(ref arcInstance, arc, 0f, false, 2);
        StartEffect(ref sparkInstance, sparks, -.06f, false, 12);
        StartEffect(ref smokeInstance, smoke, .18f, true, 2);
    }

    void StartEffect(ref ParticleSystem effect, ParticleSystem prefab, float height, bool loop, int burst)
    {
        if (!effect)
        {
            effect = Instantiate(prefab, transform, false);
            effect.transform.localPosition = new Vector3(0, height, 0);
        }
        effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = effect.main;
        main.loop = loop;
        main.playOnAwake = false;
        effect.Play();
        effect.Emit(burst);
    }

    void OnDisable()
    {
        Clear(arcInstance);
        Clear(sparkInstance);
        Clear(smokeInstance);
    }

    static void Clear(ParticleSystem effect)
    {
        if (effect) effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
