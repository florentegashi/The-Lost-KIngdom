using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LostKingdom
{
    /// <summary>Transitions the Mystic Forest from its cursed palette to warm daylight.</summary>
    public sealed class ForestAtmosphereManager : MonoBehaviour
    {
        [Header("Scene lighting")]
        public Volume globalVolume;
        public Light keyLight;
        public Light rimLight;
        [Header("Transition")]
        [Min(.1f)] public float transitionDuration = 7f;
        public Color cursedFog = new Color32(0x16, 0x22, 0x20, 255);
        public Color restoredFog = new Color32(0xFF, 0xE0, 0x9E, 255);
        [Range(0, .1f)] public float cursedDensity = .025f;
        [Range(0, .1f)] public float restoredDensity = .008f;
        [Min(0)] public float restoredLightIntensity = 1.6f;
        [Header("Optional scene dressing")]
        public ParticleSystem spiritWisps;
        public Renderer[] bioluminescentFoliage;
        public Color foliageEmission = new Color(.12f, .65f, .32f);

        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        Coroutine transition;
        Color initialFog, initialLightColor;
        Color initialRimColor;
        float initialDensity, initialLightIntensity, initialRimIntensity;
        bool captured;

        void Awake()
        {
            CaptureInitialState();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = cursedFog;
            RenderSettings.fogDensity = cursedDensity;
        }

        void CaptureInitialState()
        {
            if (captured) return;
            initialFog = RenderSettings.fogColor;
            initialDensity = RenderSettings.fogDensity;
            if (keyLight) { initialLightColor = keyLight.color; initialLightIntensity = keyLight.intensity; }
            if (rimLight) { initialRimColor = rimLight.color; initialRimIntensity = rimLight.intensity; }
            captured = true;
        }

        /// <summary>Call when Crystal 1 is collected. Safe to call more than once.</summary>
        public void RestoreForest()
        {
            CaptureInitialState();
            if (transition != null) StopCoroutine(transition);
            transition = StartCoroutine(RestoreRoutine());
        }

        IEnumerator RestoreRoutine()
        {
            Color fromFog = RenderSettings.fogColor;
            float fromDensity = RenderSettings.fogDensity;
            Color fromLight = keyLight ? keyLight.color : Color.white;
            float fromIntensity = keyLight ? keyLight.intensity : 1f;
            Color fromRim = rimLight ? rimLight.color : Color.white;
            float fromRimIntensity = rimLight ? rimLight.intensity : 0f;
            float elapsed = 0f;
            while (elapsed < transitionDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / transitionDuration));
                RenderSettings.fogColor = Color.Lerp(fromFog, restoredFog, t);
                RenderSettings.fogDensity = Mathf.Lerp(fromDensity, restoredDensity, t);
                RenderSettings.ambientLight = Color.Lerp(new Color(.16f, .2f, .19f), new Color(.58f, .53f, .37f), t);
                if (keyLight)
                {
                    keyLight.color = Color.Lerp(fromLight, restoredFog, t);
                    keyLight.intensity = Mathf.Lerp(fromIntensity, restoredLightIntensity, t);
                }
                if (rimLight)
                {
                    rimLight.color = Color.Lerp(fromRim, new Color(1f, .76f, .42f), t);
                    rimLight.intensity = Mathf.Lerp(fromRimIntensity, .45f, t);
                }
                SetFoliageEmission(t);
                yield return null;
            }
            RenderSettings.fogColor = restoredFog;
            RenderSettings.fogDensity = restoredDensity;
            SetFoliageEmission(1f);
            if (spiritWisps)
            {
                spiritWisps.gameObject.SetActive(true);
                spiritWisps.Play();
            }
            transition = null;
        }

        void SetFoliageEmission(float strength)
        {
            if (bioluminescentFoliage == null) return;
            foreach (Renderer renderer in bioluminescentFoliage)
            {
                if (!renderer) continue;
                foreach (Material material in renderer.materials)
                {
                    if (!material.HasProperty(EmissionColor)) continue;
                    if (strength > 0) material.EnableKeyword("_EMISSION");
                    material.SetColor(EmissionColor, foliageEmission * strength);
                }
            }
        }

        void OnDestroy()
        {
            if (!Application.isPlaying || bioluminescentFoliage == null) return;
            foreach (Renderer renderer in bioluminescentFoliage)
                if (renderer) foreach (Material material in renderer.materials) Destroy(material);
        }
    }
}
