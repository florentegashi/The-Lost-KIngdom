using UnityEditor;
using UnityEngine;

namespace LostKingdom.EditorTools
{
    // Applies the import settings recommended by Quaternius (Unity_Setup.png in the
    // Universal Animation Library) to the CC0 character, outfit and animation files.
    public sealed class QuaterniusImportPostprocessor : AssetPostprocessor
    {
        const string Root = "Assets/ExternalAssets/Character/Quaternius/";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root)) return;
            var importer = (ModelImporter)assetImporter;
            importer.bakeAxisConversion = true;
            importer.globalScale = 1f;
            importer.importBlendShapes = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            bool hair = assetPath.Contains("/Hair/");
            importer.animationType = hair ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.optimizeGameObjects = false;
            importer.importAnimation = assetPath.Contains("/Animations/");
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(Root) || !assetPath.Contains("/Animations/")) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            for (int i = 0; i < clips.Length; i++)
            {
                var c = clips[i];
                bool loop = c.name.EndsWith("_Loop") || c.name.Contains("Idle") || c.name.Contains("Walk") || c.name.Contains("Jog") || c.name.Contains("Sprint") || c.name.Contains("Run");
                c.loopTime = loop;
                c.loopPose = loop;
                c.lockRootRotation = true; c.keepOriginalOrientation = true;
                c.lockRootHeightY = true; c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
                clips[i] = c;
            }
            importer.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root) && !assetPath.StartsWith("Assets/ExternalAssets/Textures/PolyHaven/")) return;
            var importer = (TextureImporter)assetImporter;
            string lower = assetPath.ToLowerInvariant();
            if (lower.Contains("normal")) importer.textureType = TextureImporterType.NormalMap;
            if (lower.Contains("_arm") || lower.Contains("orm") || lower.Contains("rough")) importer.sRGBTexture = false;
            importer.maxTextureSize = assetPath.StartsWith(Root) ? 2048 : 1024;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
        }
    }
}
