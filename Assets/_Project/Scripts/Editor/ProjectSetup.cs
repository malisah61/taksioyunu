using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Taksi.EditorTools
{
    /// <summary>
    /// Ana sahneyi, oyuncu ayarlarını, doku içe aktarma ayarlarını ve her zaman dahil edilecek shader'ları hazırlar.
    /// Depoda elle düzenlenmiş sahne/ayar dosyası gerekmez (CI ilk açılışta da çalışır).
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/_Project/Scenes/Main.unity";
        public const string AppId = "com.malisah61.taksiustasi";
        private const string ColormapPath = "Assets/_Project/Resources/Taksi/Textures/kenney_colormap.png";
        private static readonly string[] Shaders = { "Taksi/Lit", "Taksi/Additive", "Taksi/Unlit", "Taksi/Person", "Taksi/Glass", "Taksi/PostFx", "Standard" };

        static ProjectSetup()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(ScenePath) || EditorBuildSettings.scenes.All(s => s.path != ScenePath)) EnsureAll();
            };
        }

        [MenuItem("Taksi/Projeyi Hazırla (sahne + ayarlar)")]
        public static void EnsureAll()
        {
            ConfigureTextures();
            EnsureScene();
            ApplyPlayerSettings();
            EnsureAlwaysIncludedShaders();
            AssetDatabase.SaveAssets();
            Debug.Log("[Taksi] Proje hazır: " + ScenePath);
        }

        public static void ConfigureTextures()
        {
            var ti = AssetImporter.GetAtPath(ColormapPath) as TextureImporter;
            if (ti == null) return;
            bool dirty = ti.mipmapEnabled || ti.textureCompression != TextureImporterCompression.Uncompressed || ti.wrapMode != TextureWrapMode.Clamp;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.sRGBTexture = true;
            if (dirty) ti.SaveAndReimport();
        }

        public static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                // Sis + gökyüzü ayarı sahneye yazılır: build sis shader varyantlarını ve gökyüzü malzemesini tutar.
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogStartDistance = 140f;
                RenderSettings.fogEndDistance = 330f;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                var sky = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
                if (sky != null) RenderSettings.skybox = sky;
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
            }
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        public static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "malisah61";
            PlayerSettings.productName = "Taksi Ustası";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, AppId);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion == "0.1" || PlayerSettings.bundleVersion == "1.0")
                PlayerSettings.bundleVersion = "0.1.0";
            EnsureLegacyInputHandler();
        }

        /// <summary>Oyun klasik Input Manager kullanır (ek paket yok). "Sadece yeni Input System" seçiliyse düzelt.</summary>
        private static void EnsureLegacyInputHandler()
        {
            var ps = Resources.FindObjectsOfTypeAll<PlayerSettings>().FirstOrDefault();
            if (ps == null) return;
            var so = new SerializedObject(ps);
            var prop = so.FindProperty("activeInputHandler");
            if (prop == null || prop.intValue == 0 || prop.intValue == 2) return;
            prop.intValue = 0;
            so.ApplyModifiedProperties();
            Debug.LogWarning("[Taksi] Aktif input ayarı Input Manager'a çekildi.");
        }

        /// <summary>Malzemeler çalışma anında üretildiği için shader'lar build'den atılmasın.</summary>
        public static void EnsureAlwaysIncludedShaders()
        {
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
            if (gs == null) return;
            var so = new SerializedObject(gs);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null) return;
            foreach (var name in Shaders)
            {
                var shader = Shader.Find(name);
                if (shader == null) continue;
                bool found = false;
                for (int i = 0; i < arr.arraySize; i++)
                    if (arr.GetArrayElementAtIndex(i).objectReferenceValue == shader) { found = true; break; }
                if (found) continue;
                arr.InsertArrayElementAtIndex(arr.arraySize);
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = shader;
            }
            so.ApplyModifiedProperties();
        }
    }
}
