using System.Collections.Generic;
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
            var i = (TextureImporter)assetImporter; string n = Path.GetFileNameWithoutExtension(assetPath); if (assetPath.Contains("Textures/FilmGrain") || assetPath.Contains("Textures/SMAA")) { i.maxTextureSize = 32; return; } // jamais affichées, mais Unity les embarque
            if (!assetPath.Contains("Art/Textures")) return; bool kid = n.StartsWith("peau") || n.StartsWith("tissu") || n.StartsWith("denim") || n.StartsWith("oeil"), fine = kid || n.EndsWith("_c") || n == "asphalte_n";
            i.textureType = n.EndsWith("_n") ? TextureImporterType.NormalMap : TextureImporterType.Default; i.sRGBTexture = n.EndsWith("_c"); i.maxTextureSize = fine ? 1024 : 512; i.textureCompression = kid ? TextureImporterCompression.Compressed : TextureImporterCompression.CompressedLQ; i.anisoLevel = n.StartsWith("asphalte") || n.StartsWith("dalles") ? 3 : 1; i.mipmapEnabled = true; if (n == "eclat_c") { i.alphaIsTransparency = true; i.wrapMode = TextureWrapMode.Clamp; } if (n == "feuilles_c") { i.alphaIsTransparency = true; i.mipMapsPreserveCoverage = true; i.alphaTestReferenceValue = .4f; }
        }
        void OnPreprocessModel()
        {
            if (!assetPath.Contains("Resources/Models") && !assetPath.Contains("Art/Enfants")) return; var i = (ModelImporter)assetImporter; i.bakeAxisConversion = true; i.importAnimation = false; i.importCameras = i.importLights = false; i.isReadable = assetPath.Contains("Enfant_"); i.meshCompression = ModelImporterMeshCompression.Low; i.importNormals = ModelImporterNormals.Import; i.importTangents = ModelImporterTangents.CalculateMikk;
            i.animationType = assetPath.Contains("Enfant_") ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None; i.optimizeGameObjects = false; bool tree = Tree(assetPath); i.generateMeshLods = !tree; /* la simplification automatique arrache les feuilles */ if (tree) i.isReadable = true; i.maximumMeshLod = -1; i.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }
        static bool Tree(string p) => p.Contains("Platane") || p.Contains("Tilleul");
        public override uint GetVersion() => 5;
        /// <summary>Range les feuilles de l'extérieur vers l'intérieur : celles de devant cachent les autres, qui ne coûtent alors presque rien.</summary>
        void OnPostprocessModel(GameObject g)
        {
            if (!Tree(assetPath)) return;
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>())
            {
                var m = r.GetComponent<MeshFilter>().sharedMesh; var v = m.vertices;
                for (int k = 0; k < m.subMeshCount; k++)
                {
                    if (!r.sharedMaterials[k].name.StartsWith("Feuilles")) continue; var t = m.GetTriangles(k); var c = Vector3.zero; foreach (int i in t) c += v[i] / t.Length;
                    m.SetTriangles(Enumerable.Range(0, t.Length / 3).OrderByDescending(i => ((v[t[i * 3]] + v[t[i * 3 + 1]] + v[t[i * 3 + 2]]) / 3 - c).sqrMagnitude).SelectMany(i => new[] { t[i * 3], t[i * 3 + 1], t[i * 3 + 2] }).ToArray(), k);
                }
            }
        }
        void OnPreprocessAudio() { var i = (AudioImporter)assetImporter; var s = i.defaultSampleSettings; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .6f; s.loadType = AudioClipLoadType.CompressedInMemory; i.defaultSampleSettings = s; }
    }

    public static class Setup
    {
        [System.Serializable] class Spec { public string name, tex; public float[] color; public float tile, rough, metal, coat, emit, alpha, bump; public bool cut, normal; }
        [System.Serializable] class Specs { public Spec[] materials; }
        const string ScenePath = "Assets/Scenes/Jeu.unity";

        [MenuItem("Récré Rider/Préparer le projet")]
        public static void Run() { Directory.CreateDirectory("Assets/Resources/Materials"); Directory.CreateDirectory("Assets/Scenes"); Directory.CreateDirectory("Assets/Settings"); AssetDatabase.Refresh(); Pipeline(); Materials(); Remap(); Children(); Scene(); AssetDatabase.SaveAssets(); }

        static void Pipeline()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear; const string p = "Assets/Settings/URP.asset"; var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(p);
            if (!a)
            {
                var r = ScriptableObject.CreateInstance<UniversalRendererData>(); r.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset"); AssetDatabase.CreateAsset(r, "Assets/Settings/URP_Renderer.asset"); a = UniversalRenderPipelineAsset.Create(r); AssetDatabase.CreateAsset(a, p);
            }
            a.supportsHDR = true; a.msaaSampleCount = 1; a.shadowDistance = 45; a.shadowCascadeCount = 1; a.maxAdditionalLightsCount = 6; a.renderScale = 1;
            var so = new SerializedObject(a); void Set(string n, int v) { var q = so.FindProperty(n); if (q != null) q.intValue = v; } Set("m_MainLightShadowmapResolution", 2048); var soft = so.FindProperty("m_SoftShadowsSupported"); if (soft != null) soft.boolValue = false; /* sur le web, les ombres douces lisent 30 fois la texture par pixel */ Set("m_AdditionalLightsRenderingMode", 1); so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(a);
            GraphicsSettings.defaultRenderPipeline = a; int cur = QualitySettings.GetQualityLevel(); for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = a; } QualitySettings.SetQualityLevel(cur, false);
        }
        static Texture2D Tex(string f) { foreach (var e in new[] { ".png", ".jpg" }) { var t = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/" + f + e); if (t) return t; } return null; }
        static Material Get(string n, string shader) { string p = "Assets/Resources/Materials/" + n + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); var s = Shader.Find(shader); if (!s) throw new System.Exception("Shader absent : " + shader); if (!m) { m = new Material(s); AssetDatabase.CreateAsset(m, p); } else m.shader = s; return m; }
        // décor mat : un éclairage simple suffit et coûte bien moins par pixel
        static readonly HashSet<string> Matte = new HashSet<string> { "feuilles", "haie", "herbe", "briques", "enduit", "tuiles", "ecorce", "bois" };
        static void Materials()
        {
            foreach (var s in JsonUtility.FromJson<Specs>(File.ReadAllText("Assets/Art/materials.json")).materials)
            {
                bool coat = s.coat > 0, matte = Matte.Contains(s.tex); var m = Get(s.name, coat ? "Universal Render Pipeline/Complex Lit" : s.cut ? "Recre Rider/Feuillage" : matte ? "Universal Render Pipeline/Simple Lit" : "Universal Render Pipeline/Lit"); if (matte) { m.SetFloat("_SpecularHighlights", 0); m.DisableKeyword("_SPECULAR_COLOR"); m.DisableKeyword("_SPECGLOSSMAP"); } m.enableInstancing = true; m.SetColor("_BaseColor", new Color(s.color[0], s.color[1], s.color[2], 1).gamma); m.SetFloat("_Metallic", s.metal); m.SetFloat("_Smoothness", 1 - (s.rough < 0 ? .85f : s.rough));
                if (s.tex != "")
                {
                    m.SetTexture("_BaseMap", Tex(s.tex + "_c")); m.SetTextureScale("_BaseMap", Vector2.one * s.tile);
                    if (s.normal) { m.SetTexture("_BumpMap", Tex(s.tex + "_n")); m.SetFloat("_BumpScale", s.bump); m.EnableKeyword("_NORMALMAP"); if (s.rough < 0 && !matte) { m.SetTexture("_MetallicGlossMap", Tex(s.tex + "_m")); m.SetFloat("_Smoothness", 1); m.EnableKeyword("_METALLICSPECGLOSSMAP"); } }
                }
                if (coat) { m.SetFloat("_ClearCoat", 1); m.SetFloat("_ClearCoatMask", s.coat); m.SetFloat("_ClearCoatSmoothness", .94f); m.EnableKeyword("_CLEARCOAT"); }
                if (s.cut) { m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .4f); m.SetFloat("_Cull", 0); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.doubleSidedGI = true; m.renderQueue = (int)RenderQueue.AlphaTest; }
                if (s.emit > 0) { m.SetColor("_EmissionColor", new Color(s.color[0], s.color[1], s.color[2]) * s.emit * 1.5f); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
                EditorUtility.SetDirty(m);
            }
            var sky = Get("Ciel", "Skybox/Procedural"); sky.SetFloat("_SunSize", .035f); sky.SetFloat("_SunDisk", 2); sky.EnableKeyword("_SUNDISK_HIGH_QUALITY"); sky.SetColor("_GroundColor", new Color(.42f, .40f, .36f)); Particle(); AssetDatabase.SaveAssets();
        }
        /// <summary>Éclats ronds aux bords doux.</summary>
        static void Particle()
        {
            const string p = "Assets/Art/Textures/eclat_c.png";
            if (!File.Exists(p)) { var t = new Texture2D(64, 64, TextureFormat.RGBA32, false); for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) t.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0, 1, Mathf.Clamp01((1 - new Vector2(x - 31.5f, y - 31.5f).magnitude / 31f) * 1.6f)))); File.WriteAllBytes(p, t.EncodeToPNG()); AssetDatabase.ImportAsset(p); }
            var m = Get("Particule", "Universal Render Pipeline/Particles/Unlit"); m.SetTexture("_BaseMap", Tex("eclat_c")); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0); m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent; EditorUtility.SetDirty(m);
        }
        /// <summary>Branche les matériaux URP sur ceux, de même nom, des fichiers FBX.</summary>
        static void Remap()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Resources/Models", "Assets/Art/Enfants" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g); var i = (ModelImporter)AssetImporter.GetAtPath(p); bool change = false;
                foreach (var old in AssetDatabase.LoadAllAssetsAtPath(p).OfType<Material>()) { var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/" + old.name + ".mat"); if (!m) throw new System.Exception($"Matériau {old.name} absent pour {p}"); i.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), old.name), m); change = true; }
                if (change) i.SaveAndReimport();
            }
        }
        /// <summary>Dans le navigateur, le mouvement des os se calcule sur le processeur, point par point : le jeu utilise des enfants allégés, assez fins pour être vus de près.</summary>
        static void Children()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Art/Enfants" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g), n = Path.GetFileNameWithoutExtension(p), mp = "Assets/Art/Enfants/" + n + "_leger.asset"; var o = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(p)); o.name = n;
                var k = o.GetComponentInChildren<SkinnedMeshRenderer>(); var full = k.sharedMesh; var light = Lighten(full, 18000); MeshUtility.SetMeshCompression(light, ModelImporterMeshCompression.Low); var old = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
                if (old) { EditorUtility.CopySerialized(light, old); light = old; } else AssetDatabase.CreateAsset(light, mp);
                k.sharedMesh = light; PrefabUtility.SaveAsPrefabAsset(o, "Assets/Resources/Models/" + n + ".prefab"); Debug.Log($"Allégé {n} : {full.vertexCount} -> {light.vertexCount} points"); Object.DestroyImmediate(o);
            }
        }
        static Mesh Lighten(Mesh m, int maxTris)
        {
            int subs = m.subMeshCount, level = 0; long Tris(int l) { long t = 0; for (int k = 0; k < subs; k++) t += m.GetIndexCount(k, l) / 3; return t; } while (level < m.lodCount - 1 && Tris(level) > maxTris) level++; var map = new Dictionary<int, int>(); var keep = new List<int>(); var tris = new int[subs][];
            for (int k = 0; k < subs; k++) { var t = m.GetIndices(k, level, true); for (int i = 0; i < t.Length; i++) { if (!map.TryGetValue(t[i], out int n)) { map[t[i]] = n = keep.Count; keep.Add(t[i]); } t[i] = n; } tris[k] = t; }
            T[] Pick<T>(T[] a) => a.Length == 0 ? a : keep.Select(i => a[i]).ToArray();
            var r = new Mesh { name = m.name + "_leger" }; r.vertices = Pick(m.vertices); r.normals = Pick(m.normals); r.tangents = Pick(m.tangents); r.uv = Pick(m.uv); r.boneWeights = Pick(m.boneWeights); r.bindposes = m.bindposes; r.subMeshCount = subs; for (int k = 0; k < subs; k++) r.SetTriangles(tris[k], k, false); r.bounds = m.bounds; return r;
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
            Setup.Run(); PlayerSettings.companyName = "gracha0"; PlayerSettings.productName = "Récré Rider"; PlayerSettings.bundleVersion = "0.3.0"; PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation; PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]); var ih = ps.FindProperty("activeInputHandler"); if (ih != null) { ih.intValue = 0; ps.ApplyModifiedPropertiesWithoutUndo(); }
        }
        static void Go(BuildTarget t, string path, string[] defines, int images = 0) { var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { subtarget = images, extraScriptingDefines = defines, scenes = new[] { "Assets/Scenes/Jeu.unity" }, target = t, locationPathName = path }); if (r.summary.result != BuildResult.Succeeded) throw new System.Exception("Échec de la fabrication : " + r.summary.totalErrors + " erreurs"); }
        /// <summary>Même jeu avec le banc de mesure (Banc.cs), dans un dossier à part.</summary>
        public static void WebBanc() => Web("build/WebGLBanc", "RECRE_BANC");
        [MenuItem("Récré Rider/Fabriquer la version web")]
        public static void Web() => Web("build/WebGL");
        static void Web(string path, params string[] defines)
        {
            Common(); PlayerSettings.WebGL.template = "PROJECT:Recre"; PlayerSettings.SplashScreen.show = PlayerSettings.SplashScreen.showUnityLogo = false; PlayerSettings.WebGL.nameFilesAsHashes = false;
            // code le plus court possible (réglage du module Web, absent si le module n'est pas installé)
            var o = System.Type.GetType("UnityEditor.WebGL.UserBuildSettings, UnityEditor.WebGL.Extensions")?.GetProperty("codeOptimization"); o?.SetValue(null, System.Enum.Parse(o.PropertyType, System.Environment.GetEnvironmentVariable("RECRE_CODE") ?? "DiskSizeLTO")); Debug.Log("Code web : " + o?.GetValue(null));
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip; PlayerSettings.WebGL.decompressionFallback = true; PlayerSettings.WebGL.initialMemorySize = 64; 
            // deux jeux d'images : ASTC pour les téléphones, DXT pour les ordinateurs ; la page choisit et n'en télécharge qu'un
            string name = Path.GetFileName(path), astc = "build/astc/" + name; EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.ASTC; Go(BuildTarget.WebGL, astc, defines, (int)WebGLTextureSubtarget.ASTC); EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.DXT; Go(BuildTarget.WebGL, path, defines, (int)WebGLTextureSubtarget.DXT);
            byte[] A(string d, string e) => File.ReadAllBytes($"{d}/Build/{name}.{e}.unityweb"); if (!A(astc, "wasm").SequenceEqual(A(path, "wasm"))) Debug.LogWarning("RECRE : le code diffère entre les deux fabrications"); File.Copy($"{astc}/Build/{name}.data.unityweb", $"{path}/Build/{name}-astc.data.unityweb", true);
        }
        [MenuItem("Récré Rider/Fabriquer le projet Xcode (iPhone)")]
        public static void IPhone() { Common(); PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.gracha0.recrerider"); PlayerSettings.iOS.targetOSVersionString = "15.0"; Go(BuildTarget.iOS, "build/iOS", null); }
    }
}
