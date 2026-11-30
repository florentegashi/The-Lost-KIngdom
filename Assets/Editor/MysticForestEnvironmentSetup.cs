using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LostKingdom.Editor
{
    /// <summary>Creates the editable Mystic Forest atmosphere and an external asset drop structure.</summary>
    public static class MysticForestEnvironmentSetup
    {
        const string Root = "Assets/ExternalAssets";
        const string ProfilePath = "Assets/Settings/MysticForestVolumeProfile.asset";
        const string AtmosphereRoot = "Mystic Forest Atmosphere";

        [MenuItem("LostKingdom/Setup Realistic Atmosphere")]
        public static void Setup()
        {
            EnsureFolders();
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
                Debug.LogWarning("The active Graphics pipeline is not URP. Volume effects can still be created, but configure the scene's URP asset for rendering.");

            VolumeProfile profile = LoadOrCreateProfile();
            ConfigureProfile(profile);
            GameObject root = GameObject.Find(AtmosphereRoot);
            if (!root) root = new GameObject(AtmosphereRoot);
            Undo.RegisterFullObjectHierarchyUndo(root, "Setup Mystic Forest atmosphere");

            Volume volume = GetOrAdd<Volume>(root);
            volume.isGlobal = true;
            volume.priority = 10;
            volume.sharedProfile = profile;

            Light key = FindOrCreateKeyLight(root.transform);
            Light rim = FindOrCreateRimLight(root.transform);
            EnsureParticle(root.transform, "Forest spores", ParticleKind.Spores);
            EnsureParticle(root.transform, "Low ground mist", ParticleKind.Mist);
            ParticleSystem wisps = EnsureParticle(root.transform, "Restored spirit wisps", ParticleKind.Wisps);
            wisps.gameObject.SetActive(false);

            var manager = GetOrAdd<ForestAtmosphereManager>(root);
            manager.globalVolume = volume;
            manager.keyLight = key;
            manager.rimLight = rim;
            manager.spiritWisps = wisps;
            manager.cursedFog = Hex("162220");
            manager.restoredFog = Hex("FFE09E");
            manager.cursedDensity = .025f;
            manager.restoredDensity = .008f;
            manager.bioluminescentFoliage = FindFoliageRenderers();

            SetupSsaoFeature();
            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("Mystic Forest atmosphere configured. Assign foliage renderers to ForestAtmosphereManager for optional emission on restoration.");
        }

        [MenuItem("LostKingdom/Prepare External Asset Folders")]
        public static void PrepareFolders()
        {
            EnsureFolders();
            AssetDatabase.Refresh();
            EditorUtility.RevealInFinder(Root);
            Debug.Log("External asset folders created. See Documentation/MysticForestAssets.md for the import guide.");
        }

        static void EnsureFolders()
        {
            foreach (string path in new[] { "Assets/ExternalAssets", "Assets/ExternalAssets/Trees", "Assets/ExternalAssets/Rocks", "Assets/ExternalAssets/Textures", "Assets/ExternalAssets/Character", "Assets/ExternalAssets/Character/Animations", "Assets/ExternalAssets/Character/Materials", "Assets/ExternalAssets/TerrainLayers" })
                if (!AssetDatabase.IsValidFolder(path))
                {
                    string parent = Path.GetDirectoryName(path).Replace('\\', '/');
                    string leaf = Path.GetFileName(path);
                    AssetDatabase.CreateFolder(parent, leaf);
                }
        }

        static VolumeProfile LoadOrCreateProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            return profile;
        }

        static void ConfigureProfile(VolumeProfile profile)
        {
            var tone = profile.TryGet<Tonemapping>(out var foundTone) ? foundTone : profile.Add<Tonemapping>(true);
            tone.active = true;
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.TryGet<Bloom>(out var foundBloom) ? foundBloom : profile.Add<Bloom>(true);
            bloom.active = true; bloom.threshold.Override(.9f); bloom.intensity.Override(1.2f);
            var vignette = profile.TryGet<Vignette>(out var foundVignette) ? foundVignette : profile.Add<Vignette>(true);
            vignette.active = true; vignette.intensity.Override(.28f); vignette.smoothness.Override(.42f);
            EditorUtility.SetDirty(profile);
        }

        static Light FindOrCreateKeyLight(Transform parent)
        {
            Light light = RenderSettings.sun;
            if (!light)
            {
                var go = new GameObject("Mystic Forest Moonlight");
                go.transform.SetParent(parent, false);
                go.transform.rotation = Quaternion.Euler(38, -32, 0);
                light = go.AddComponent<Light>();
            }
            light.type = LightType.Directional;
            light.color = new Color(.57f, .69f, .82f);
            light.intensity = 1.15f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = .82f;
            QualitySettings.shadowResolution = UnityEngine.ShadowResolution.VeryHigh;
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.13f, .2f, .19f);
            RenderSettings.ambientEquatorColor = new Color(.08f, .13f, .12f);
            RenderSettings.ambientGroundColor = new Color(.025f, .035f, .032f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Hex("162220");
            RenderSettings.fogDensity = .025f;
            return light;
        }

        static Light FindOrCreateRimLight(Transform parent)
        {
            Transform existing = parent.Find("Mystic Forest Rim Light");
            GameObject go = existing ? existing.gameObject : new GameObject("Mystic Forest Rim Light");
            // Repair stale scene objects left by earlier setup versions before configuring the light.
            Light light = go.GetComponent<Light>();
            if (!light) light = Undo.AddComponent<Light>(go);
            if (!light)
            {
                if (existing) Undo.DestroyObjectImmediate(go);
                go = new GameObject("Mystic Forest Rim Light");
                light = Undo.AddComponent<Light>(go);
            }
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(150, 145, 0);
            light.type = LightType.Directional;
            light.color = new Color(.31f, .66f, .78f);
            light.intensity = .28f;
            light.shadows = LightShadows.None;
            return light;
        }

        static Renderer[] FindFoliageRenderers()
        {
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (Renderer renderer in UnityEngine.Object.FindObjectsByType<Renderer>())
            {
                string name = renderer.name.ToLowerInvariant();
                if (name.Contains("tree") || name.Contains("leaf") || name.Contains("fern") || name.Contains("foliage") || name.Contains("canopy") || name.Contains("plant") || name.Contains("mushroom"))
                    list.Add(renderer);
            }
            return list.ToArray();
        }

        enum ParticleKind { Spores, Mist, Wisps }
        static ParticleSystem EnsureParticle(Transform parent, string name, ParticleKind kind)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing ? existing.gameObject : new GameObject(name);
            go.transform.SetParent(parent, false);
            ParticleSystem ps = go.GetComponent<ParticleSystem>();
            if (!ps) ps = Undo.AddComponent<ParticleSystem>(go);
            if (!ps)
            {
                if (existing) Undo.DestroyObjectImmediate(go);
                go = new GameObject(name);
                ps = Undo.AddComponent<ParticleSystem>(go);
            }
            var main = ps.main;
            main.loop = true; main.playOnAwake = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = kind == ParticleKind.Mist ? 45 : 180;
            main.startLifetime = kind == ParticleKind.Mist ? new ParticleSystem.MinMaxCurve(9, 16) : new ParticleSystem.MinMaxCurve(5, 11);
            main.startSpeed = kind == ParticleKind.Mist ? new ParticleSystem.MinMaxCurve(.04f, .16f) : new ParticleSystem.MinMaxCurve(.04f, .24f);
            main.startSize = kind == ParticleKind.Mist ? new ParticleSystem.MinMaxCurve(2.2f, 5.5f) : new ParticleSystem.MinMaxCurve(.035f, .095f);
            main.startColor = kind == ParticleKind.Wisps ? new Color(.62f, 1f, .34f, .72f) : kind == ParticleKind.Mist ? new Color(.48f, .7f, .68f, .11f) : new Color(.63f, .92f, .74f, .45f);
            var emission = ps.emission; emission.rateOverTime = kind == ParticleKind.Mist ? 5 : kind == ParticleKind.Wisps ? 7 : 13;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = kind == ParticleKind.Mist ? new Vector3(70, 3, 190) : new Vector3(70, 22, 190);
            var velocity = ps.velocityOverLifetime; velocity.enabled = true;
            velocity.x = new ParticleSystem.MinMaxCurve(-.08f, .08f);
            velocity.y = kind == ParticleKind.Mist ? new ParticleSystem.MinMaxCurve(0, .01f) : new ParticleSystem.MinMaxCurve(.015f, .07f);
            velocity.z = new ParticleSystem.MinMaxCurve(-.07f, .07f);
            var color = ps.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(main.startColor.color, 0), new GradientColorKey(main.startColor.color, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(main.startColor.color.a, .2f), new GradientAlphaKey(main.startColor.color.a, .8f), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            var renderer = ps.GetComponent<ParticleSystemRenderer>(); renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = GetParticleMaterial(kind == ParticleKind.Mist);
            return ps;
        }

        static Material GetParticleMaterial(bool mist)
        {
            const string path = "Assets/Settings/ForestMistParticle.mat";
            string matPath = mist ? path : "Assets/Settings/ForestGlowParticle.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat) return mat;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) return null;
            mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(matPath) };
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0);
            AssetDatabase.CreateAsset(mat, matPath);
            return mat;
        }

        static void SetupSsaoFeature()
        {
            string[] ids = AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets/Settings" });
            if (ids.Length == 0)
            {
                Debug.LogWarning("No UniversalRendererData found. Add Screen Space Ambient Occlusion to the active URP renderer in its Renderer Features list.");
                return;
            }
            foreach (string id in ids)
            {
                var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(id));
                if (!rendererData) continue;
                bool present = false;
                foreach (var feature in rendererData.rendererFeatures) present |= feature is ScreenSpaceAmbientOcclusion;
                if (present) continue;
                var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "Mystic Forest Screen Space Ambient Occlusion";
                AssetDatabase.AddObjectToAsset(ssao, rendererData);
                rendererData.rendererFeatures.Add(ssao);
                var serializedFeature = new SerializedObject(ssao);
                SetFloat(serializedFeature, "m_Settings.Intensity", 2.1f);
                SetFloat(serializedFeature, "m_Settings.Radius", .2f);
                SetFloat(serializedFeature, "m_Settings.DirectLightingStrength", .2f);
                serializedFeature.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rendererData);
            }
        }

        static void SetFloat(SerializedObject serializedObject, string propertyName, float value)
        {
            var property = serializedObject.FindProperty(propertyName);
            if (property != null && property.propertyType == SerializedPropertyType.Float) property.floatValue = value;
        }

        static T GetOrAdd<T>(GameObject go) where T : Component => go.GetComponent<T>() ?? Undo.AddComponent<T>(go);
        static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var color); return color; }
    }
}
