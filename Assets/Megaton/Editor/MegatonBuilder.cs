using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace Megaton.EditorTools
{
    /// <summary>
    /// 프로젝트 자동 설정과 빌드. 메뉴(Megaton/…) 또는 batchmode -executeMethod 로 실행.
    /// </summary>
    public static class MegatonBuilder
    {
        public const string ScenePath = "Assets/Megaton/Scenes/Megaton.unity";
        const string MatDir = "Assets/Megaton/Resources/MegatonMats";
        public const string BuildPath = "Builds/Megaton/MEGATON.exe";

        [MenuItem("Megaton/1. 프로젝트 설정 (XR, 머티리얼, 씬)")]
        public static void SetupAll()
        {
            SetupXR();
            CreateMaterials();
            MegatonAssetRegistry.Build();
            SetupRendering();
            SetupPlayer();
            CreateScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Megaton] 프로젝트 설정 완료");
        }

        [MenuItem("Megaton/2. Windows 빌드")]
        public static void BuildWindows()
        {
            SetupAll();
            Directory.CreateDirectory(Path.GetDirectoryName(BuildPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            Debug.Log($"[Megaton] 빌드 결과: {s.result}, 크기 {s.totalSize / (1024 * 1024)}MB, 오류 {s.totalErrors}, 경고 {s.totalWarnings}, 시간 {s.totalTime}");
            if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }

        // ---------------- XR ----------------
        public static void SetupXR()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget per) || per == null)
            {
                var guids = AssetDatabase.FindAssets("t:XRGeneralSettingsPerBuildTarget");
                if (guids.Length > 0) per = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(AssetDatabase.GUIDToAssetPath(guids[0]));
                if (per == null)
                {
                    Directory.CreateDirectory("Assets/XR");
                    per = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(per, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                    AssetDatabase.SaveAssets();
                }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, per, true);
            }

            if (!per.HasManagerSettingsForBuildTarget(BuildTargetGroup.Standalone))
                per.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Standalone);
            var gs = per.SettingsForBuildTarget(BuildTargetGroup.Standalone);
            gs.InitManagerOnStart = true;
            var mgr = gs.Manager;
            if (!mgr.activeLoaders.Any(l => l is OpenXRLoader))
                XRPackageMetadataStore.AssignLoader(mgr, typeof(OpenXRLoader).FullName, BuildTargetGroup.Standalone);
            EditorUtility.SetDirty(gs);
            EditorUtility.SetDirty(mgr);
            EditorUtility.SetDirty(per);

            FeatureHelpers.RefreshFeatures(BuildTargetGroup.Standalone);
            var oxr = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
            if (oxr == null) { Debug.LogError("[Megaton] OpenXR 설정을 찾지 못했습니다"); return; }
            oxr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            EnableFeature<UnityEngine.XR.Hands.OpenXR.HandTracking>(oxr);
            EnableFeature<HandInteractionProfile>(oxr);
            EnableFeature<OculusTouchControllerProfile>(oxr);
            EnableFeature<ValveIndexControllerProfile>(oxr);
            EditorUtility.SetDirty(oxr);
            Debug.Log("[Megaton] OpenXR 로더 + 손 추적 기능 활성화");
        }

        static void EnableFeature<T>(OpenXRSettings oxr) where T : UnityEngine.XR.OpenXR.Features.OpenXRFeature
        {
            var f = oxr.GetFeature<T>();
            if (f == null) { Debug.LogWarning("[Megaton] OpenXR 기능 없음: " + typeof(T).Name); return; }
            f.enabled = true;
            EditorUtility.SetDirty(f);
        }

        // ---------------- 머티리얼 ----------------
        public static void CreateMaterials()
        {
            Directory.CreateDirectory(MatDir);
            Make("M_Lit", "Universal Render Pipeline/Lit", m => { });
            Make("M_LitEmissive", "Universal Render Pipeline/Lit", m =>
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.white);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            });
            Make("M_Unlit", "Universal Render Pipeline/Unlit", m => { });
            Make("M_Additive", "Universal Render Pipeline/Particles/Unlit", m => Mats.MakeTransparent(m, true));
            Make("M_Transparent", "Universal Render Pipeline/Unlit", m => Mats.MakeTransparent(m, false));
        }

        static void Make(string name, string shader, System.Action<Material> setup)
        {
            string path = MatDir + "/" + name + ".mat";
            var sh = Shader.Find(shader);
            if (!sh) { Debug.LogError("[Megaton] 셰이더 없음: " + shader); return; }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = sh;
            setup(m);
            EditorUtility.SetDirty(m);
        }

        // ---------------- 렌더링 ----------------
        static void SetupRendering()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (!a || !path.Contains("PC_")) continue;
                a.msaaSampleCount = 4;
                a.renderScale = 1f;
                a.supportsHDR = true;
                a.shadowDistance = 40f;
                EditorUtility.SetDirty(a);
            }
        }

        // ---------------- 플레이어 설정 ----------------
        static void SetupPlayer()
        {
            PlayerSettings.productName = "MEGATON";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.visibleInBackground = true;
        }

        // ---------------- 씬 ----------------
        public static void CreateScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // 빌드 시 안개 셰이더 변형이 제거되지 않도록 씬에 안개 설정 저장
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.fogColor = new Color(0.07f, 0.05f, 0.14f);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            var go = new GameObject("Megaton");
            go.AddComponent<Bootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
