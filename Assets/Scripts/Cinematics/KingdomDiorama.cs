using UnityEngine;
using UnityEngine.Rendering;

namespace LostKingdom
{
    /// <summary>
    /// Scene references for the main-menu kingdom vista, plus the blend between its
    /// "golden age" look and its cursed night look. Populated by the menu scene builder.
    /// </summary>
    public sealed class KingdomDiorama : MonoBehaviour
    {
        [Header("Lighting")]
        public Light sun;
        public Light moon;
        public Volume goldenVolume, cursedVolume;
        public Color goldenFog = new Color(.68f, .72f, .76f), cursedFog = new Color(.1f, .12f, .19f);
        public float goldenFogDensity = .0012f, cursedFogDensity = .0024f;
        public Color goldenAmbient = new Color(.56f, .57f, .58f), cursedAmbient = new Color(.17f, .2f, .3f);
        public Material skybox;

        [Header("Story objects")]
        public Transform castle, castleCrystalAnchor;
        public Transform[] crystals = new Transform[3];
        public Light[] crystalLights = new Light[3];
        public Transform[] landmarks = new Transform[3];
        public GameObject[] landmarkBeacons = new GameObject[3];
        public ParticleSystem curseStorm;
        public ParticleSystem[] crystalTrails = new ParticleSystem[3];
        public GameObject[] castleWindowLights;
        public Transform adventurer;
        public Animator adventurerAnimator;
        public Transform adventurerPathEnd;

        [Header("Camera anchors")]
        public Transform menuCamera, menuLookAt;

        public float Golden { get; private set; } = -1;
        Vector3[] crystalHome;

        void Awake()
        {
            // Work on a copy so blending the sky at runtime never edits the material asset.
            if (skybox) { skybox = new Material(skybox); RenderSettings.skybox = skybox; }
            crystalHome = new Vector3[crystals.Length];
            for (int i = 0; i < crystals.Length; i++) if (crystals[i]) crystalHome[i] = crystals[i].position;
        }

        /// <summary>0 = cursed night, 1 = golden age.</summary>
        public void SetGolden(float t)
        {
            Golden = t;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(cursedFog, goldenFog, t);
            RenderSettings.fogDensity = Mathf.Lerp(cursedFogDensity, goldenFogDensity, t);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(cursedAmbient, goldenAmbient, t);
            if (sun) { sun.intensity = Mathf.Lerp(0, 2.1f, t); sun.enabled = t > .01f; }
            if (moon) { moon.intensity = Mathf.Lerp(1.1f, 0f, t); moon.enabled = t < .99f; }
            if (goldenVolume) goldenVolume.weight = t;
            if (cursedVolume) cursedVolume.weight = 1 - t;
            if (skybox)
            {
                if (skybox.HasProperty("_Tint")) skybox.SetColor("_Tint", Color.Lerp(new Color(.18f, .2f, .28f), new Color(.75f, .68f, .58f), t));
                if (skybox.HasProperty("_Exposure")) skybox.SetFloat("_Exposure", Mathf.Lerp(.35f, 1.1f, t));
                if (skybox.HasProperty("_SkyTint")) skybox.SetColor("_SkyTint", Color.Lerp(new Color(.12f, .14f, .25f), new Color(.6f, .55f, .5f), t));
                if (skybox.HasProperty("_GroundColor")) skybox.SetColor("_GroundColor", Color.Lerp(new Color(.04f, .045f, .05f), new Color(.38f, .33f, .27f), t));
                if (skybox.HasProperty("_AtmosphereThickness")) skybox.SetFloat("_AtmosphereThickness", Mathf.Lerp(.45f, 1.05f, t));
            }
            if (castleWindowLights != null) foreach (var w in castleWindowLights) if (w) w.SetActive(t > .5f);
        }

        public void SetCrystalsVisible(bool visible, float glow = 1)
        {
            for (int i = 0; i < crystals.Length; i++)
            {
                if (crystals[i]) crystals[i].gameObject.SetActive(visible);
                if (crystalLights[i]) crystalLights[i].intensity = 6 * glow;
            }
        }

        public void ResetCrystals()
        {
            for (int i = 0; i < crystals.Length; i++) if (crystals[i]) crystals[i].position = crystalHome[i];
        }

        public Vector3 CrystalHome(int i) => crystalHome != null && i < crystalHome.Length ? crystalHome[i] : castleCrystalAnchor.position;

        public void SetBeacon(int i, bool on) { if (i < landmarkBeacons.Length && landmarkBeacons[i]) landmarkBeacons[i].SetActive(on); }

        void Update()
        {
            float time = Time.unscaledTime;
            for (int i = 0; i < crystals.Length; i++)
                if (crystals[i] && crystals[i].gameObject.activeInHierarchy)
                    crystals[i].Rotate(0, 40 * Time.unscaledDeltaTime, 0, Space.World);
            if (crystalLights != null)
                for (int i = 0; i < crystalLights.Length; i++)
                    if (crystalLights[i]) crystalLights[i].range = 14 + Mathf.Sin(time * 2 + i) * 2;
        }
    }
}
