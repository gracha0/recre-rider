using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RecreRider.EditorTools
{
    class ImportRules : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Art/Textures")) return; var i = (TextureImporter)assetImporter; string n = Path.GetFileNameWithoutExtension(assetPath);
            i.textureType = n.EndsWith("_n") ? TextureImporterType.NormalMap : TextureImporterType.Default; i.sRGBTexture = n.EndsWith("_c"); i.maxTextureSize = 1024; i.anisoLevel = 6; i.mipmapEnabled = true; if (n == "feuilles_c") { i.alphaIsTransparency = true; i.mipMapsPreserveCoverage = true; i.alphaTestReferenceValue = .4f; }
        }
        void OnPreprocessModel()
        {
            if (!assetPath.Contains("Resources/Models")) return; var i = (ModelImporter)assetImporter; i.bakeAxisConversion = true; i.importAnimation = false; i.importCameras = i.importLights = false; i.isReadable = false; i.meshCompression = ModelImporterMeshCompression.Low; i.importNormals = ModelImporterNormals.Import; i.importTangents = ModelImporterTangents.CalculateMikk;
            i.animationType = assetPath.Contains("Enfant_") ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None; i.optimizeGameObjects = false; i.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }
        void OnPreprocessAudio() { var i = (AudioImporter)assetImporter; var s = i.defaultSampleSettings; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .6f; s.loadType = AudioClipLoadType.CompressedInMemory; i.defaultSampleSettings = s; }
    }

    public static class Setup
    {
        [System.Serializable] class Spec { public string name, tex; public float[] color; public float tile, rough, metal, coat, emit, alpha, bump; public bool cut, normal; }
        [System.Serializable] class Specs { public Spec[] materials; }
        const string ScenePath = "Assets/Scenes/Jeu.unity";

        [MenuItem("Récré Rider/Préparer le projet")]
        public static void Run() { Directory.CreateDirectory("Assets/Resources/Materials"); Directory.CreateDirectory("Assets/Scenes"); Directory.CreateDirectory("Assets/Settings"); AssetDatabase.Refresh(); Pipeline(); Materials(); Remap(); Scene(); AssetDatabase.SaveAssets(); }

        static void Pipeline()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear; const string p = "Assets/Settings/URP.asset"; var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(p);
            if (!a)
            {
                var r = ScriptableObject.CreateInstance<UniversalRendererData>(); r.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset"); AssetDatabase.CreateAsset(r, "Assets/Settings/URP_Renderer.asset"); a = UniversalRenderPipelineAsset.Create(r); AssetDatabase.CreateAsset(a, p);
            }
            a.supportsHDR = true; a.msaaSampleCount = 4; a.shadowDistance = 60; a.shadowCascadeCount = 2; a.maxAdditionalLightsCount = 6; a.renderScale = 1;
            var so = new SerializedObject(a); void Set(string n, int v) { var q = so.FindProperty(n); if (q != null) q.intValue = v; } Set("m_MainLightShadowmapResolution", 2048); var soft = so.FindProperty("m_SoftShadowsSupported"); if (soft != null) soft.boolValue = true; Set("m_AdditionalLightsRenderingMode", 1); so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(a);
            GraphicsSettings.defaultRenderPipeline = a; int cur = QualitySettings.GetQualityLevel(); for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = a; } QualitySettings.SetQualityLevel(cur, false);
        }
        static Texture2D Tex(string f) { foreach (var e in new[] { ".png", ".jpg" }) { var t = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/" + f + e); if (t) return t; } return null; }
        static Material Get(string n, string shader) { string p = "Assets/Resources/Materials/" + n + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); var s = Shader.Find(shader); if (!s) throw new System.Exception("Shader absent : " + shader); if (!m) { m = new Material(s); AssetDatabase.CreateAsset(m, p); } else m.shader = s; return m; }
        static void Materials()
        {
            foreach (var s in JsonUtility.FromJson<Specs>(File.ReadAllText("Assets/Art/materials.json")).materials)
            {
                bool coat = s.coat > 0; var m = Get(s.name, coat ? "Universal Render Pipeline/Complex Lit" : "Universal Render Pipeline/Lit"); m.enableInstancing = true; m.SetColor("_BaseColor", new Color(s.color[0], s.color[1], s.color[2], 1).gamma); m.SetFloat("_Metallic", s.metal); m.SetFloat("_Smoothness", 1 - (s.rough < 0 ? .85f : s.rough));
                if (s.tex != "")
                {
                    m.SetTexture("_BaseMap", Tex(s.tex + "_c")); m.SetTextureScale("_BaseMap", Vector2.one * s.tile);
                    if (s.normal) { m.SetTexture("_BumpMap", Tex(s.tex + "_n")); m.SetFloat("_BumpScale", s.bump); m.EnableKeyword("_NORMALMAP"); if (s.rough < 0) { m.SetTexture("_MetallicGlossMap", Tex(s.tex + "_m")); m.SetFloat("_Smoothness", 1); m.EnableKeyword("_METALLICSPECGLOSSMAP"); } }
                }
                if (coat) { m.SetFloat("_ClearCoat", 1); m.SetFloat("_ClearCoatMask", s.coat); m.SetFloat("_ClearCoatSmoothness", .94f); m.EnableKeyword("_CLEARCOAT"); }
                if (s.cut) { m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .4f); m.SetFloat("_Cull", 0); m.EnableKeyword("_ALPHATEST_ON"); m.doubleSidedGI = true; m.renderQueue = (int)RenderQueue.AlphaTest; }
                if (s.emit > 0) { m.SetColor("_EmissionColor", new Color(s.color[0], s.color[1], s.color[2]) * s.emit * 1.5f); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
                EditorUtility.SetDirty(m);
            }
            var sky = Get("Ciel", "Skybox/Procedural"); sky.SetFloat("_SunSize", .035f); sky.SetFloat("_SunDisk", 2); sky.EnableKeyword("_SUNDISK_HIGH_QUALITY"); sky.SetColor("_GroundColor", new Color(.42f, .40f, .36f)); Get("Particule", "Universal Render Pipeline/Particles/Unlit"); AssetDatabase.SaveAssets();
        }
        /// <summary>Branche les matériaux URP sur ceux, de même nom, des fichiers FBX.</summary>
        static void Remap()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Resources/Models" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g); var i = (ModelImporter)AssetImporter.GetAtPath(p); bool change = false;
                foreach (var old in AssetDatabase.LoadAllAssetsAtPath(p).OfType<Material>()) { var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/" + old.name + ".mat"); if (!m) throw new System.Exception($"Matériau {old.name} absent pour {p}"); i.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), old.name), m); change = true; }
                if (change) i.SaveAndReimport();
            }
        }
        static void Scene()
        {
            var sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var c = new GameObject("Caméra") { tag = "MainCamera" }.AddComponent<Camera>(); c.gameObject.AddComponent<AudioListener>(); c.nearClipPlane = .12f; c.farClipPlane = 420; c.allowHDR = true; var d = c.GetUniversalAdditionalCameraData(); d.renderPostProcessing = true; d.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            const string pp = "Assets/Settings/Image.asset"; AssetDatabase.DeleteAsset(pp); var v = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(v, pp); T Add<T>() where T : VolumeComponent { var x = v.Add<T>(true); AssetDatabase.AddObjectToAsset(x, v); return x; }
            Add<Tonemapping>().mode.value = TonemappingMode.ACES; var b = Add<Bloom>(); b.intensity.value = .35f; b.threshold.value = 1.05f; b.scatter.value = .6f; var ca = Add<ColorAdjustments>(); ca.postExposure.value = .25f; ca.contrast.value = 8; ca.saturation.value = 6; Add<Vignette>().intensity.value = .22f;
            var mb = Add<MotionBlur>(); mb.intensity.value = .18f; mb.quality.value = MotionBlurQuality.Low;
            var vo = new GameObject("Image").AddComponent<Volume>(); vo.isGlobal = true; vo.sharedProfile = v; new GameObject("Jeu").AddComponent<Game>(); EditorSceneManager.SaveScene(sc, ScenePath); EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }

    public static class Builder
    {
        static void Common()
        {
            Setup.Run(); PlayerSettings.companyName = "gracha0"; PlayerSettings.productName = "Récré Rider"; PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation; PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]); var ih = ps.FindProperty("activeInputHandler"); if (ih != null) { ih.intValue = 0; ps.ApplyModifiedPropertiesWithoutUndo(); }
        }
        static void Go(BuildTarget t, string path) { var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/Jeu.unity" }, target = t, locationPathName = path }); if (r.summary.result != BuildResult.Succeeded) throw new System.Exception("Échec de la fabrication : " + r.summary.totalErrors + " erreurs"); }
        [MenuItem("Récré Rider/Fabriquer la version web")]
        public static void Web() { Common(); PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip; PlayerSettings.WebGL.decompressionFallback = true; PlayerSettings.WebGL.initialMemorySize = 64; Go(BuildTarget.WebGL, "build/WebGL"); }
        [MenuItem("Récré Rider/Fabriquer le projet Xcode (iPhone)")]
        public static void IPhone() { Common(); PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.gracha0.recrerider"); PlayerSettings.iOS.targetOSVersionString = "15.0"; Go(BuildTarget.iOS, "build/iOS"); }
    }
}
