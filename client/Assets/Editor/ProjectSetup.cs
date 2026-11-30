using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;

namespace CastleWars.Client.EditorTools
{
    /// <summary>
    /// One idempotent entry point that turns a fresh checkout into a configured project:
    /// URP with soft shadows and SSAO, the post-processing profile, the shared materials,
    /// terrain layers, the sky, TextMeshPro fonts and the Android player settings.
    /// Run from the menu or with -executeMethod CastleWars.Client.EditorTools.ProjectSetup.Configure.
    /// </summary>
    public static class ProjectSetup
    {
        private const string Settings = "Assets/Settings";
        private const string Materials = "Assets/Resources/Materials";
        private const string Fonts = "Assets/Resources/Fonts";

        [MenuItem("Castle Wars/Setup/1 Import TextMeshPro essentials")]
        public static void ImportTmp()
        {
            if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"))
            {
                Debug.Log("[Setup] TMP essentials already present.");
                return;
            }
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
            var path = Path.Combine(info.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
            AssetDatabase.ImportPackage(path, false);
            AssetDatabase.Refresh();
            Debug.Log("[Setup] Imported TMP essentials from " + path);
        }

        [MenuItem("Castle Wars/Setup/2 Configure project")]
        public static void Configure()
        {
            Folder(Settings);
            Folder(Materials);
            Folder(Fonts);
            var pipeline = Pipeline();
            BuildMaterials();
            TerrainLayers();
            VolumeProfileAsset();
            FontAssets();
            Player(pipeline);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Setup] Castle Wars project configured.");
        }

        private static UniversalRenderPipelineAsset Pipeline()
        {
            var rendererPath = Settings + "/CastleWarsRenderer.asset";
            var pipelinePath = Settings + "/CastleWarsUrp.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            }

            if (!renderer.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().Any())
            {
                var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "SSAO";
                AssetDatabase.AddObjectToAsset(ssao, renderer);
                renderer.rendererFeatures.Add(ssao);
                var map = typeof(ScriptableRendererData).GetField("m_RendererFeatureMap", BindingFlags.NonPublic | BindingFlags.Instance);
                if (map != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out string _, out long id))
                {
                    var list = (System.Collections.Generic.List<long>)map.GetValue(renderer);
                    list.Add(id);
                }
            }
            foreach (var ssao in renderer.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>())
            {
                var so = new SerializedObject(ssao);
                Set(so, "m_Settings.Intensity", 1.6f);
                Set(so, "m_Settings.Radius", 0.45f);
                Set(so, "m_Settings.DirectLightingStrength", 0.2f);
                Set(so, "m_Settings.Falloff", 60f);
                Set(so, "m_Settings.Downsample", true);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(ssao);
            }
            EditorUtility.SetDirty(renderer);

            var p = new SerializedObject(pipeline);
            Set(p, "m_SupportsHDR", true);
            Set(p, "m_MSAA", 2);
            Set(p, "m_RenderScale", 1f);
            Set(p, "m_MainLightRenderingMode", 1);
            Set(p, "m_MainLightShadowsSupported", true);
            Set(p, "m_MainLightShadowmapResolution", 2048);
            Set(p, "m_ShadowDistance", 90f);
            Set(p, "m_ShadowCascadeCount", 2);
            Set(p, "m_SoftShadowsSupported", true);
            Set(p, "m_SoftShadowQuality", 2);
            Set(p, "m_AdditionalLightsRenderingMode", 1);
            Set(p, "m_AdditionalLightsPerObjectLimit", 4);
            Set(p, "m_SupportsCameraDepthTexture", true);
            Set(p, "m_SupportsCameraOpaqueTexture", false);
            Set(p, "m_ColorGradingMode", 1);
            Set(p, "m_ColorGradingLutSize", 32);
            p.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(current, false);
            return pipeline;
        }

        private static void BuildMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var atlas = Tex("Assets/Resources/Art/Textures/hexagons_medieval.png");
            Lit("LitBase", lit, null, Color.white, 0.2f);
            Lit("KayKitAtlas", lit, atlas, Color.white, 0.18f);
            Lit("KayKitAtlasGhost", lit, atlas, new Color(0.75f, 1f, 0.75f, 0.55f), 0.2f, transparent: true);
            Lit("Knight", lit, Tex("Assets/Resources/Art/Textures/knight_texture.png"), Color.white, 0.3f);
            Lit("Barbarian", lit, Tex("Assets/Resources/Art/Textures/barbarian_texture.png"), Color.white, 0.25f);
            Lit("Rogue", lit, Tex("Assets/Resources/Art/Textures/rogue_texture.png"), Color.white, 0.25f);
            Lit("Mage", lit, Tex("Assets/Resources/Art/Textures/mage_texture.png"), Color.white, 0.25f);
            var water = Lit("Water", lit, null, new Color(0.16f, 0.46f, 0.58f, 0.82f), 0.93f, transparent: true);
            water.SetFloat("_Metallic", 0.05f);
            Lit("PlotGold", lit, null, new Color(1f, 0.82f, 0.35f, 0.45f), 0.3f, transparent: true);
            Lit("PlotRed", lit, null, new Color(1f, 0.3f, 0.25f, 0.45f), 0.3f, transparent: true);
            Lit("Banner", lit, null, new Color(0.62f, 0.12f, 0.10f), 0.15f);

            var terrain = Mat("TerrainLit", Shader.Find("Universal Render Pipeline/Terrain/Lit"));
            EditorUtility.SetDirty(terrain);

            var skyTex = AssetDatabase.LoadAssetAtPath<Texture>("Assets/Art/Sky/kloofendal_48d_partly_cloudy_puresky_2k.hdr");
            var sky = Mat("SkyDay", Shader.Find("Skybox/Panoramic"));
            sky.SetTexture("_MainTex", skyTex);
            sky.SetFloat("_Exposure", 1.0f);
            sky.SetFloat("_Rotation", 40f);
            EditorUtility.SetDirty(sky);
        }

        private static void TerrainLayers()
        {
            Layer("Grass", "aerial_grass_rock", new Vector2(14f, 14f), new Color(0.92f, 1.02f, 0.82f));
            Layer("Dirt", "rocky_trail", new Vector2(8f, 8f), new Color(1.0f, 0.93f, 0.82f));
            Layer("Cobble", "cobblestone_floor_08", new Vector2(5f, 5f), new Color(1f, 0.97f, 0.92f));
        }

        private static void Layer(string name, string tex, Vector2 tile, Color tint)
        {
            var path = "Assets/Resources/Art/Terrain/" + name + ".terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }
            layer.diffuseTexture = Tex("Assets/Resources/Art/Terrain/" + tex + "_diff_1k.jpg");
            layer.normalMapTexture = Tex("Assets/Resources/Art/Terrain/" + tex + "_nor_gl_1k.jpg");
            layer.normalScale = 0.8f;
            layer.tileSize = tile;
            layer.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f);
            layer.smoothness = 0.05f;
            layer.metallic = 0f;
            EditorUtility.SetDirty(layer);
        }

        private static void VolumeProfileAsset()
        {
            var path = "Assets/Resources/CastleWarsVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            var tone = Get<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = Get<Bloom>(profile);
            bloom.intensity.Override(0.12f);
            bloom.threshold.Override(1.25f);
            bloom.scatter.Override(0.55f);
            var color = Get<ColorAdjustments>(profile);
            color.postExposure.Override(0.25f);
            color.contrast.Override(10f);
            color.saturation.Override(8f);
            var vignette = Get<Vignette>(profile);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.45f);
            var white = Get<WhiteBalance>(profile);
            white.temperature.Override(6f);
            EditorUtility.SetDirty(profile);
        }

        private static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet<T>(out var component))
            {
                component = profile.Add<T>(true);
                component.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            component.active = true;
            return component;
        }

        private static void FontAssets()
        {
            Font("Assets/Art/Fonts/Cinzel.ttf", Fonts + "/Cinzel SDF.asset");
            Font("Assets/Art/Fonts/FiraSans-SemiBold.ttf", Fonts + "/Fira SDF.asset");
        }

        private static void Font(string ttf, string path)
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path) != null) return;
            var font = AssetDatabase.LoadAssetAtPath<Font>(ttf);
            if (font == null)
            {
                Debug.LogError("[Setup] Missing font " + ttf);
                return;
            }
            var asset = TMP_FontAsset.CreateFontAsset(font, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            asset.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(asset, path);
            var chars = "";
            for (char c = (char)32; c < (char)127; c++) chars += c;
            chars += "·•—–×÷°’“”…★☆▲▼";
            asset.TryAddCharacters(chars, out string missing);
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            foreach (var atlas in asset.atlasTextures)
            {
                atlas.name = asset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(atlas, asset);
            }
            asset.material.name = asset.name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            EditorUtility.SetDirty(asset);
            Debug.Log("[Setup] Font asset " + path + " missing glyphs: " + missing);
        }

        private static void Player(UniversalRenderPipelineAsset pipeline)
        {
            PlayerSettings.companyName = "Daily Trend Co";
            PlayerSettings.productName = "Castle Wars";
            PlayerSettings.bundleVersion = "0.2.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "co.dailytrend.castlewars");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.bundleVersionCode = 2;
            PlayerSettings.Android.optimizedFramePacing = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Icon/castle_icon.png");
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            QualitySettings.vSyncCount = 0;
        }

        private static Material Lit(string name, Shader shader, Texture texture, Color color, float smoothness, bool transparent = false)
        {
            var m = Mat(name, shader);
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_EnvironmentReflections", 1f);
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetShaderPassEnabled("ShadowCaster", false);
            }
            else
            {
                m.SetFloat("_Surface", 0f);
                m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = -1;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Mat(string name, Shader shader)
        {
            var path = Materials + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader) m.shader = shader;
            return m;
        }

        private static Texture2D Tex(string path)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t == null) Debug.LogError("[Setup] Missing texture " + path);
            return t;
        }

        private static void Set(SerializedObject so, string name, object value)
        {
            var prop = so.FindProperty(name);
            if (prop == null)
            {
                Debug.LogWarning("[Setup] No property " + name + " on " + so.targetObject.GetType().Name);
                return;
            }
            switch (value)
            {
                case bool b: prop.boolValue = b; break;
                case int i: if (prop.propertyType == SerializedPropertyType.Enum) prop.enumValueIndex = i; else prop.intValue = i; break;
                case float f: prop.floatValue = f; break;
            }
        }

        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
