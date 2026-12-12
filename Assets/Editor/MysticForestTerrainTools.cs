using System.IO;
using UnityEditor;
using UnityEngine;

namespace LostKingdom.Editor
{
    /// <summary>Creates three practical TerrainLayers from imported Poly Haven or asset pack textures.</summary>
    public static class MysticForestTerrainTools
    {
        const string TextureFolder = "Assets/ExternalAssets/Textures";
        const string LayerFolder = "Assets/ExternalAssets/TerrainLayers";

        [MenuItem("LostKingdom/Create Mystic Forest Terrain Layers")]
        public static void CreateTerrainLayers()
        {
            EnsureFolder(LayerFolder);
            CreateLayer("Forest Moss Grass", new[] { "moss", "grass", "forest", "forrest" });
            CreateLayer("Dirt Trail", new[] { "dirt", "soil", "ground" });
            CreateLayer("Wet Rock", new[] { "wet", "rock", "stone" });
            AssetDatabase.SaveAssets();
            Debug.Log("TerrainLayer assets created. Assign them to the active Terrain and paint each texture after import.");
        }

        static void CreateLayer(string name, string[] hints)
        {
            string path = LayerFolder + "/" + name + ".terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (!layer) { layer = new TerrainLayer(); AssetDatabase.CreateAsset(layer, path); }
            layer.diffuseTexture = FindTexture(hints, "albedo", "basecolor", "base color", "diffuse", "diff");
            layer.normalMapTexture = FindTexture(hints, "normal", "normalgl", "nor");
            layer.maskMapTexture = FindTexture(hints, "mask");
            ConfigureImporter(layer.diffuseTexture, TextureImporterType.Default, true);
            ConfigureImporter(layer.normalMapTexture, TextureImporterType.NormalMap, false);
            ConfigureImporter(layer.maskMapTexture, TextureImporterType.Default, false);
            layer.tileSize = new Vector2(8, 8);
            EditorUtility.SetDirty(layer);
        }

        static void ConfigureImporter(Texture2D texture, TextureImporterType type, bool srgb)
        {
            if (!texture) return;
            string path = AssetDatabase.GetAssetPath(texture);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) return;
            bool changed = importer.textureType != type || importer.sRGBTexture != srgb;
            importer.textureType = type;
            importer.sRGBTexture = srgb;
            if (changed) importer.SaveAndReimport();
        }

        static Texture2D FindTexture(string[] materialHints, params string[] mapHints)
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                bool materialMatch = false, mapMatch = false;
                foreach (string hint in materialHints) materialMatch |= file.Contains(hint);
                foreach (string hint in mapHints) mapMatch |= file.Contains(hint);
                if (materialMatch && mapMatch) return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            return null;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }
    }
}
