using UnityEditor;
using UnityEngine;

namespace CastleWars.Client.EditorTools
{
    /// <summary>
    /// Import rules for the CC0 art under Assets/Resources/Art (see docs/ASSETS.md).
    /// Materials are not imported from the FBX files. ArtLibrary assigns the shared URP materials
    /// built by ProjectSetup, so every model uses the same lit atlas and nothing renders pink.
    /// </summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        private static readonly string[] Looping =
        {
            "Idle", "Walking_A", "Walking_B", "Walking_C", "Running_A", "Running_B", "2H_Melee_Idle",
            "Unarmed_Idle", "Blocking", "1H_Ranged_Aiming", "2H_Ranged_Aiming", "Cheer", "Spellcasting", "Sit_Floor_Idle",
            "Gallop", "Walk", "Idle_2", "Idle_Headlow", "Eating"
        };

        /// <summary>Quaternius models carry flat-colour materials; those are imported as URP materials.</summary>
        private bool Quaternius => assetPath.Contains("/Animals/") || assetPath.EndsWith("/Weapons/Bow.fbx") || assetPath.EndsWith("/Weapons/Spear.fbx");

        private static string Bare(string clip)
        {
            int bar = clip.LastIndexOf('|');
            return bar >= 0 ? clip.Substring(bar + 1) : clip;
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Resources/Art/")) return;
            var model = (ModelImporter)assetImporter;
            model.materialImportMode = Quaternius ? ModelImporterMaterialImportMode.ImportViaMaterialDescription : ModelImporterMaterialImportMode.None;
            if (Quaternius) model.materialLocation = ModelImporterMaterialLocation.InPrefab;
            model.importCameras = false;
            model.importLights = false;
            model.isReadable = false;
            model.meshCompression = ModelImporterMeshCompression.Medium;
            model.importBlendShapes = false;
            bool character = assetPath.Contains("/Characters/") || assetPath.Contains("/Animals/");
            model.importAnimation = character;
            if (character)
            {
                model.animationType = ModelImporterAnimationType.Generic;
                model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                model.animationCompression = ModelImporterAnimationCompression.Optimal;
                model.optimizeGameObjects = false;
            }
            else
            {
                model.animationType = ModelImporterAnimationType.None;
            }
        }

        private void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith("Assets/Resources/Art/Characters/") && !assetPath.StartsWith("Assets/Resources/Art/Animals/")) return;
            var model = (ModelImporter)assetImporter;
            var clips = model.defaultClipAnimations;
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i].name = Bare(clips[i].name);
                clips[i].loopTime = System.Array.IndexOf(Looping, clips[i].name) >= 0;
                clips[i].lockRootPositionXZ = false;
            }
            model.clipAnimations = clips;
        }

        private void OnPreprocessTexture()
        {
            var texture = (TextureImporter)assetImporter;
            if (assetPath.StartsWith("Assets/Resources/Art/Terrain/") && assetPath.Contains("_nor_gl"))
            {
                texture.textureType = TextureImporterType.NormalMap;
            }
            if (assetPath.StartsWith("Assets/Resources/Art/Textures/"))
            {
                // Gradient atlases: keep them crisp, no blur between color swatches.
                texture.filterMode = FilterMode.Bilinear;
                texture.mipmapEnabled = true;
                texture.maxTextureSize = 1024;
                texture.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            if (assetPath.StartsWith("Assets/Art/Sky/"))
            {
                texture.textureShape = TextureImporterShape.Texture2D;
                texture.mipmapEnabled = false;
                texture.wrapModeU = TextureWrapMode.Repeat;
                texture.wrapModeV = TextureWrapMode.Clamp;
                texture.maxTextureSize = 2048;
            }
        }
    }
}
