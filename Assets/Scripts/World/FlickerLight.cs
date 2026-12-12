using UnityEngine;

namespace LostKingdom
{
    /// <summary>Organic flicker for fire, torches and braziers.</summary>
    [RequireComponent(typeof(Light))]
    public sealed class FlickerLight : MonoBehaviour
    {
        public float amount = .25f, speed = 7f;
        Light l; float baseIntensity, seed;
        void Awake() { l = GetComponent<Light>(); baseIntensity = l.intensity; seed = Random.value * 100; }
        void Update() { float n = Mathf.PerlinNoise(seed, Time.time * speed) - .5f; l.intensity = baseIntensity * (1 + n * 2 * amount); }
    }
}
