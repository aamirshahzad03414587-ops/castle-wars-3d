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
        /// <summary>Bump when the rules change so Unity re-imports the art.</summary>
        public override uint GetVersion() => 9;

        private static readonly string[] Looping =
        {
            "Idle", "Walking_A", "Walking_B", "Walking_C", "Running_A", "Running_B", "2H_Melee_Idle",
            "Unarmed_Idle", "Blocking", "1H_Ranged_Aiming", "2H_Ranged_Aiming", "Cheer", "Spellcasting", "Sit_Floor_Idle",
            "Gallop", "Walk", "Idle_2", "Idle_Headlow", "Eating"
        };

        /// <summary>Quaternius models carry flat-colour materials; those are imported as URP materials.</summary>
        private bool Quaternius => assetPath.Contains("/Animals/") || assetPath.EndsWith("/Weapons/Bow.fbx") || assetPath.EndsWith("/Weapons/Spear.fbx")
            || assetPath.EndsWith("/Weapons/Longsword.fbx") || assetPath.Contains("/Humans/") || assetPath.Contains("/Props2/") || assetPath.Contains("/Village/") || assetPath.Contains("/Art/Castle/") || assetPath.Contains("/Art/Estate/");

        /// <summary>Realistic humans (vinish.dev knights, Quaternius outfits) and the Universal Animation Library share Unity's Humanoid retargeting.</summary>
        private bool Humanoid => assetPath.Contains("/Art/Humans/") || assetPath.Contains("/Art/Anim/");

        private static readonly string[] HumanLooping =
        {
            "Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Sprint_Loop", "Sword_Idle", "Idle_Shield_Loop", "Sitting_Idle_Loop",
            "Pistol_Idle_Loop", "Driving_Loop", "Idle_Talking_Loop", "Idle_FoldArms_Loop", "Walk_Carry_Loop", "Walk_Formal_Loop",
            "Spell_Simple_Idle_Loop", "Pistol_Aim_Neutral", "TreeChopping_Loop", "Idle_Torch_Loop", "Dance_Loop", "Crouch_Idle_Loop", "Idle_Lantern_Loop"
        };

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
            // t88u: the state map's biome props are static-batched at runtime, which needs readable meshes
            model.isReadable = assetPath.Contains("/Art/Estate/Map_") || assetPath.Contains("/Art/Weapons/"); // t89u: weapons are read to find the hilt end
            model.meshCompression = ModelImporterMeshCompression.Medium;
            model.importBlendShapes = false;
            // Blender FBX meshes carry the Z-up -> Y-up turn on the root transform; Spawn() overwrites root rotation,
            // so bake it into the vertices for the static village houses and props.
            if (assetPath.Contains("/Art/Village/") || assetPath.Contains("/Art/Props2/") || assetPath.Contains("/Art/Castle/") || assetPath.Contains("/Art/Estate/")) model.bakeAxisConversion = true;
            if (Humanoid)
            {
                bool anim = assetPath.Contains("/Art/Anim/");
                model.materialImportMode = anim ? ModelImporterMaterialImportMode.None : ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                model.importAnimation = anim;
                model.animationType = ModelImporterAnimationType.Human;
                model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                model.animationCompression = ModelImporterAnimationCompression.Optimal;
                model.optimizeGameObjects = false;
                return;
            }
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
            if (assetPath.StartsWith("Assets/Resources/Art/Anim/"))
            {
                var ual = (ModelImporter)assetImporter;
                var all = ual.defaultClipAnimations;
                for (int i = 0; i < all.Length; i++)
                {
                    var n = Bare(all[i].name).Replace("_Armature", "");
                    all[i].name = n;
                    all[i].loopTime = System.Array.IndexOf(HumanLooping, n) >= 0;
                    all[i].lockRootRotation = true;
                    all[i].lockRootHeightY = true;
                    all[i].lockRootPositionXZ = true;
                    all[i].keepOriginalOrientation = true;
                    all[i].keepOriginalPositionY = true;
                    all[i].keepOriginalPositionXZ = true;
                }
                ual.clipAnimations = all;
                return;
            }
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

        public override int GetPostprocessOrder() => 100;

        [System.Serializable] private class HumanMat { public string name; public string @base; public string normal; public float[] tint; public float metallic; public float roughness; }
        [System.Serializable] private class HumanMats { public HumanMat[] items; }
        private static HumanMats _humanMats;
        private const string HumanMatsPath = "Assets/Art/HumanMaterials.json";
        private const string HumanTextures = "Assets/Resources/Art/Humans/Textures/";
        private static HumanMats _villageMats;
        private const string VillageMatsPath = "Assets/Art/VillageMaterials.json";
        private const string VillageTextures = "Assets/Resources/Art/Village/Textures/";
        private static HumanMats _castleMats;
        private const string CastleMatsPath = "Assets/Art/CastleMaterials.json";
        private const string CastleTextures = "Assets/Resources/Art/Castle/Textures/";
        private static HumanMats _estateMats;
        private const string EstateMatsPath = "Assets/Art/EstateMaterials.json";
        private const string EstateTextures = "Assets/Resources/Art/Estate/Textures/";

        /// <summary>
        /// FBX cannot carry the glTF colour factors and texture links of the human models, so the Blender build
        /// (tools/build_humans.py) writes them to Assets/Art/HumanMaterials.json and each material is rebuilt here as URP Lit.
        /// </summary>
        private void OnPreprocessMaterialDescription(UnityEditor.AssetImporters.MaterialDescription description, Material material, AnimationClip[] clips)
        {
            bool village = assetPath.StartsWith("Assets/Resources/Art/Village/");
            bool castle = assetPath.StartsWith("Assets/Resources/Art/Castle/");
            bool estate = assetPath.StartsWith("Assets/Resources/Art/Estate/");
            if (!assetPath.StartsWith("Assets/Resources/Art/Humans/") && !village && !castle && !estate) return;
            string manifest = estate ? EstateMatsPath : castle ? CastleMatsPath : village ? VillageMatsPath : HumanMatsPath;
            string textures = estate ? EstateTextures : castle ? CastleTextures : village ? VillageTextures : HumanTextures;
            context.DependsOnSourceAsset(manifest);
            var mats = estate ? _estateMats : castle ? _castleMats : village ? _villageMats : _humanMats;
            if (mats == null)
            {
                var json = System.IO.File.Exists(manifest) ? System.IO.File.ReadAllText(manifest) : "{\"items\":[]}";
                mats = JsonUtility.FromJson<HumanMats>(json);
                if (estate) _estateMats = mats; else if (castle) _castleMats = mats; else if (village) _villageMats = mats; else _humanMats = mats;
            }
            string name = description.materialName;
            HumanMat spec = null;
            foreach (var item in mats.items) if (item.name == name) spec = item;
            if (spec == null)
            {
                int dot = name.LastIndexOf('.');
                string bare = dot > 0 ? name.Substring(0, dot) : name;
                foreach (var item in mats.items) if (item.name == bare) spec = item;
            }
            if (spec == null) return;
            material.shader = Shader.Find("Universal Render Pipeline/Lit");
            var tint = spec.tint != null && spec.tint.Length >= 3 ? new Color(spec.tint[0], spec.tint[1], spec.tint[2], 1f).gamma : Color.white;
            material.SetColor("_BaseColor", tint);
            if (!string.IsNullOrEmpty(spec.@base))
            {
                var path = textures + spec.@base + ".png";
                context.DependsOnArtifact(path);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex != null) { material.SetTexture("_BaseMap", tex); material.mainTexture = tex; }
            }
            if (!string.IsNullOrEmpty(spec.normal))
            {
                var path = textures + spec.normal + ".png";
                context.DependsOnArtifact(path);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex != null) { material.SetTexture("_BumpMap", tex); material.EnableKeyword("_NORMALMAP"); }
            }
            // steel stays readable under a mobile sky: less than full metal, satin rather than mirror
            material.SetFloat("_Metallic", Mathf.Min(spec.metallic, 1f) * 0.6f);
            material.SetFloat("_Smoothness", Mathf.Min(0.6f, 1f - spec.roughness));
        }

        private void OnPreprocessTexture()
        {
            var texture = (TextureImporter)assetImporter;
            if (assetPath.StartsWith("Assets/Resources/Art/Humans/Textures/") || assetPath.StartsWith("Assets/Resources/Art/Village/Textures/") || assetPath.StartsWith("Assets/Resources/Art/Castle/Textures/") || assetPath.StartsWith("Assets/Resources/Art/Estate/Textures/"))
            {
                var lower = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
                if (lower.Contains("normal")) texture.textureType = TextureImporterType.NormalMap;
                if (lower.Contains("orm") || lower.Contains("roughness")) texture.sRGBTexture = false;
                texture.maxTextureSize = lower.StartsWith("t_") ? 1024 : 512;
                texture.textureCompression = TextureImporterCompression.Compressed;
                texture.mipmapEnabled = true;
            }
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
