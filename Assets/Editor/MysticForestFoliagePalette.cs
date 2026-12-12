using System.IO;
using UnityEditor;
using UnityEngine;

namespace LostKingdom.Editor
{
    /// <summary>Applies a consistent evergreen and warm-brown palette to Level 1 tree foliage.</summary>
    public static class MysticForestFoliagePalette
    {
        const string TextureDirectory = "Assets/Art/Trees/Textures";
        const string MaterialDirectory = "Assets/Art/Trees/Materials";
        const string SourceTexture = TextureDirectory + "/Leaf_Albedo.png";
        const string SourceNeedles = TextureDirectory + "/Needle_Albedo.png";
        const string GreenTexture = TextureDirectory + "/Leaf_Albedo_DarkGreen.png";
        const string GreenNeedles = TextureDirectory + "/Needle_Albedo_DarkGreen.png";
        const string BrownTexture = TextureDirectory + "/Leaf_Albedo_Brown.png";

        static readonly string[] Species = {
            "ScotsPine_A", "ScotsPine_B", "NorwaySpruce_A", "NorwaySpruce_B",
            "AncientOak_A", "AncientOak_B", "SilverBirch_A", "TallBeech_A",
            "RedMaple_A", "ForestElm_A", "YoungRowan_A", "YoungAspen_A"
        };

        static readonly Color[] Colors = {
            new(.88f,.93f,.84f), new(.88f,.93f,.84f), new(.88f,.93f,.84f), new(.88f,.93f,.84f),
            new(.88f,.93f,.84f), new(.88f,.93f,.84f), new(.88f,.93f,.84f), new(.88f,.93f,.84f),
            new(.96f,.94f,.86f), new(.88f,.93f,.84f), new(.96f,.94f,.86f), new(.88f,.93f,.84f)
        };

        [MenuItem("LostKingdom/Apply Natural Mystic Forest Leaf Colors")]
        public static void Apply()
        {
            EnsureRecoloredTexture(SourceTexture, GreenTexture, .19f, .76f, .10f);
            EnsureRecoloredTexture(SourceNeedles, GreenNeedles, .17f, .70f, .09f);
            EnsureRecoloredTexture(SourceTexture, BrownTexture, .58f, .40f, .22f);
            var greenTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(GreenTexture);
            var needleTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(GreenNeedles);
            var brownTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(BrownTexture);
            if (!greenTexture || !needleTexture || !brownTexture)
                throw new FileNotFoundException("Could not load the green and brown leaf textures after import.");

            int changed = 0;
            for (int i = 0; i < Species.Length; i++)
            {
                string path = MaterialDirectory + "/" + Species[i] + "_Foliage.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material) { Debug.LogWarning("Foliage material not found: " + path); continue; }

                bool autumn = Species[i] == "RedMaple_A" || Species[i] == "YoungRowan_A";
                bool conifer = Species[i].IndexOf("Pine", System.StringComparison.Ordinal) >= 0 ||
                    Species[i].IndexOf("Spruce", System.StringComparison.Ordinal) >= 0;
                Texture2D texture = autumn ? brownTexture : conifer ? needleTexture : greenTexture;
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Colors[i]);
                if (material.HasProperty("_Color")) material.SetColor("_Color", Colors[i]);
                if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
                material.DisableKeyword("_EMISSION");
                EditorUtility.SetDirty(material);
                changed++;
            }

            AssetDatabase.SaveAssets();
            File.WriteAllText("Logs/MysticForestFoliagePalette.txt",
                $"Foliage materials updated: {changed}/{Species.Length}\nEvergreen species: 10\nWarm brown broadleaf species: RedMaple_A, YoungRowan_A\nTree geometry and placements changed: 0\n");
            Debug.Log($"Mystic Forest foliage palette applied to {changed} tree species.");
        }

        static void EnsureRecoloredTexture(string sourcePath, string outputPath, float red, float green, float blue)
        {
            if (File.Exists(outputPath)) return;
            byte[] sourceBytes = File.ReadAllBytes(sourcePath);
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (!source.LoadImage(sourceBytes)) throw new InvalidDataException("Could not decode " + sourcePath);

            var sourcePixels = source.GetPixels32();
            var brownPixels = new Color32[sourcePixels.Length];
            for (int i = 0; i < sourcePixels.Length; i++)
            {
                Color32 pixel = sourcePixels[i];
                float luminance = (pixel.r * .299f + pixel.g * .587f + pixel.b * .114f) / 255f;
                float shade = Mathf.Clamp(.25f + luminance * .88f, .24f, .78f);
                // Preserve source texture values while forcing the intended natural foliage hue.
                brownPixels[i] = new Color(shade * red, shade * green, shade * blue, pixel.a);
            }

            var recolored = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, true)
            { name = Path.GetFileNameWithoutExtension(outputPath) };
            recolored.SetPixels32(brownPixels);
            recolored.Apply(false, false);
            File.WriteAllBytes(outputPath, recolored.EncodeToPNG());
            Object.DestroyImmediate(source);
            Object.DestroyImmediate(recolored);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var importer = AssetImporter.GetAtPath(outputPath) as TextureImporter;
            if (importer)
            {
                importer.sRGBTexture = true;
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
        }
    }
}
