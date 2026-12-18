using System;
using System.IO;
using Homm3.Rendering;
using Homm3.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Homm3.Editor
{
    public static class Homm3BuildPipeline
    {
        private const string MainScenePath = "Assets/Scenes/Main.unity";
        private const string MinimalRpAssetPath = "Assets/Settings/DaoistMinimalRP.asset";
        private const long WebGlInitialBudgetBytes = 4L * 1024L * 1024L;

        [MenuItem("Homm3/0. Ensure Minimal Render Pipeline")]
        public static void EnsureMinimalRenderPipeline()
        {
            Directory.CreateDirectory("Assets/Settings");
            var rp = AssetDatabase.LoadAssetAtPath<DaoistMinimalRenderPipelineAsset>(MinimalRpAssetPath);
            if (rp == null)
            {
                rp = ScriptableObject.CreateInstance<DaoistMinimalRenderPipelineAsset>();
                AssetDatabase.CreateAsset(rp, MinimalRpAssetPath);
            }
            GraphicsSettings.defaultRenderPipeline = rp;
            int prevQuality = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = rp;
            }
            QualitySettings.SetQualityLevel(prevQuality, false);
            AssetDatabase.SaveAssets();
            Debug.Log("[Homm3Build] Assigned DaoistMinimalRenderPipelineAsset to GraphicsSettings & QualitySettings.");
        }

        [MenuItem("Homm3/1. Setup Main Scene")]
        public static void SetupMainScene()
        {
            EnsureMinimalRenderPipeline();
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Ensure Camera has Daoist warm sky daylight clear color and no heavy built-in skybox/HDR/MSAA bloat
            RenderSettings.skybox = null;
            if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = new Color(0.84f, 0.92f, 0.90f, 1f);
                Camera.main.allowHDR = false;
                Camera.main.allowMSAA = false;
            }

            // Ensure UGUI EventSystem is mounted in scene for PC/Mobile/WebGL/Console input
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();

            var boot = new GameObject("Homm3Bootstrap");
            boot.AddComponent<Homm3LobbyAndBattleUI>();

            EditorSceneManager.SaveScene(scene, MainScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[Homm3Build] Saved Main.unity and registered in EditorBuildSettings.");
        }

        [MenuItem("Homm3/2. Apply WebGL Release Settings (<= 4 MiB)")]
        public static void ApplyWebGlReleaseSettings()
        {
            var target = NamedBuildTarget.WebGL;
            PlayerSettings.companyName = "DaoistGameStudio";
            PlayerSettings.productName = "XianJingYingXiongZhi";
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetApiCompatibilityLevel(target, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            PlayerSettings.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            PlayerSettings.stripUnusedMeshComponents = true;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            UnityEditor.WebGL.UserBuildSettings.codeOptimization =
                UnityEditor.WebGL.WasmCodeOptimization.DiskSizeLTO;

            AssetDatabase.SaveAssets();
            Debug.Log("[Homm3Build] Applied WebGL release settings (Brotli + High stripping + OptimizeSize + DiskSizeLTO + MinimalSRP).");
        }

        [MenuItem("Homm3/3. Build WebGL Production")]
        public static void BuildWebGl()
        {
            SetupMainScene();
            ApplyWebGlReleaseSettings();

            string outDir = "Builds/WebGL";
            var options = new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"WebGL build failed: {summary.result} ({summary.totalErrors} errors)");
            }

            // Enable preserveDrawingBuffer so Share Card canvas capture & automated visual QA work cleanly.
            string indexPath = Path.Combine(outDir, "index.html");
            if (File.Exists(indexPath))
            {
                string html = File.ReadAllText(indexPath);
                if (!html.Contains("preserveDrawingBuffer"))
                {
                    html = html.Replace("showBanner: unityShowBanner,", "showBanner: unityShowBanner,\n        webglContextAttributes: { preserveDrawingBuffer: true },");
                    File.WriteAllText(indexPath, html);
                }
            }

            string buildSubDir = Path.Combine(outDir, "Build");
            long totalBytes = 0;
            long shellInitialBytes = 0;
            long wasmBytes = 0;
            if (Directory.Exists(buildSubDir))
            {
                foreach (var file in Directory.GetFiles(buildSubDir))
                {
                    var fi = new FileInfo(file);
                    totalBytes += fi.Length;
                    if (fi.Name.EndsWith(".wasm.br", StringComparison.OrdinalIgnoreCase) || fi.Name.EndsWith(".wasm", StringComparison.OrdinalIgnoreCase))
                        wasmBytes += fi.Length;
                    else
                        shellInitialBytes += fi.Length;
                    Debug.Log($"[Homm3Build] WebGL Build artifact: {fi.Name} = {fi.Length / 1024.0:0.0} KiB");
                }
            }
            double totalMib = totalBytes / (1024.0 * 1024.0);
            double shellMib = shellInitialBytes / (1024.0 * 1024.0);
            double wasmMib = wasmBytes / (1024.0 * 1024.0);
            Debug.Log($"[Homm3Build] MiniGame initial package (data+framework+loader) = {shellMib:0.00} MiB (limit <= 4.00 MiB) | WASM subpackage = {wasmMib:0.00} MiB (limit <= 4.00 MiB) | Combined Build/ = {totalMib:0.00} MiB");
            if (shellInitialBytes > WebGlInitialBudgetBytes)
            {
                throw new Exception($"MiniGame initial package ({shellMib:0.00} MiB) exceeds 4.00 MiB hard limit!");
            }
            if (wasmBytes > WebGlInitialBudgetBytes)
            {
                throw new Exception($"WASM code subpackage ({wasmMib:0.00} MiB) exceeds 4.00 MiB budget!");
            }
        }
    }
}
