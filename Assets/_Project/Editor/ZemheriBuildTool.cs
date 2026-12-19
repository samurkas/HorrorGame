using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zemheri.Editor
{
    public static class ZemheriBuildTool
    {
        private const string OutputPath = "Builds/Windows/Zemheri.exe";
        private const string MainScenePath = "Assets/_Project/Scenes/House_Blockout.unity";

        [MenuItem("Zemheri/Rebuild All Scenes (No Exe)")]
        public static void RebuildAllScenesOnly()
        {
            Debug.Log("[ZemheriBuildTool] === REBUILD ALL SCENES + LOCALIZATION + PBR ===");
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            LocalizationBuilder.Build();
            Phase4Builder.BuildMainMenu();
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            HouseBlockoutBuilder.Build();
            PlayerAndPropsBuilder.Build();
            GoreDecorBuilder.BuildStandalone();
            RoofBuilder.Build();
            RoomReverbBuilder.Build();
            AudioFixBuilder.Build();
            VisualFixBuilder.Build();
            PbrMaterialFixer.Run();

            // Fix legacy Dust_Cellar double-scaled local offset if present in HouseRoot
            GameObject houseRoot = GameObject.Find("HouseRoot");
            if (houseRoot != null)
            {
                Transform cellarDust = houseRoot.transform.Find("IndoorDustFX/Dust_Cellar");
                if (cellarDust != null) cellarDust.localPosition = new Vector3(9.0f, -1.45f, -2.5f);
            }

            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            SceneHealthCheck.Run();
        }

        [MenuItem("Zemheri/Rebuild All + Build Windows (.exe)")]
        public static void RebuildAllAndBuildWindows64()
        {
            Debug.Log("[ZemheriBuildTool] === FULL REBUILD + BAKE + WINDOWS64 BUILD ===");
            RebuildAllScenesOnly();

            // 3. Bake Occlusion Culling & Baked Lighting + Light/Reflection Probes synchronously
            LightingBuilder.BakeOcclusion();
            LightingBuilder.Build();
            Lightmapping.Cancel();
            Debug.Log("[ZemheriBuildTool] Running synchronous Lightmapping.Bake()...");
            Lightmapping.Bake();

            // 4. Verify scene integrity & save scene
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            SceneHealthCheck.Run();

            // 5. Build StandaloneWindows64 player (.exe + Addressables)
            BuildWindows64();
        }

        [MenuItem("Zemheri/Build Windows (.exe)")]
        public static void BuildWindows64()
        {
            // Force Direct3D 11 only on Windows Standalone to avoid compiling duplicate DX11 + DX12 shader trees.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(
                BuildTarget.StandaloneWindows64,
                new[] { GraphicsDeviceType.Direct3D11 });

            // Ensure Unity Localization Addressables tables are built and packaged with the player.
            var aaSettings = AddressableAssetSettingsDefaultObject.Settings;
            if (aaSettings != null)
            {
                aaSettings.BuildAddressablesWithPlayerBuild =
                    AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
                EditorUtility.SetDirty(aaSettings);
            }

            AssetDatabase.SaveAssets();

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                Debug.LogError("[ZemheriBuildTool] No enabled scenes in EditorBuildSettings!");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            string outDir = Path.GetDirectoryName(OutputPath);
            if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir))
                Directory.CreateDirectory(outDir);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4
            };

            Debug.Log($"[ZemheriBuildTool] Starting Windows64 build -> {OutputPath} ({scenes.Length} scenes, DX11 only, LZ4)");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            Debug.Log(
                $"[ZemheriBuildTool] Result: {summary.result} | Size: {summary.totalSize / (1024f * 1024f):F1} MB | " +
                $"Time: {summary.totalTime.TotalSeconds:F1}s | Errors: {summary.totalErrors} | Warnings: {summary.totalWarnings}");

            if (summary.result != BuildResult.Succeeded)
            {
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }
    }
}
