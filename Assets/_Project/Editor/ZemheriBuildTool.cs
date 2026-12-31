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
        private const string TestOutputPath = "Builds/Test/Zemheri.exe";
        private const string MainScenePath = "Assets/_Project/Scenes/House_Blockout.unity";

        [MenuItem("Zemheri/Rebuild All Scenes (No Exe)")]
        public static void RebuildAllScenesOnly()
        {
            Debug.Log("[ZemheriBuildTool] === REBUILD ALL SCENES + LOCALIZATION + PBR ===");
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            Step("Localization", LocalizationBuilder.Build);
            BuildHouse();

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

            // After the house: the menu copies its table, mirror and figures.
            Step("Main menu", Phase4Builder.BuildMainMenu);
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            SceneHealthCheck.Run();
        }

        /// <summary>
        /// Everything in the house scene, in the only order that works: the shell, the player (which destroys the
        /// old one), what hangs on both, then the figures, and last whatever looks other objects up.
        /// </summary>
        [MenuItem("Zemheri/Rebuild House Scene Only")]
        public static void BuildHouse()
        {
            Step("House", HouseBlockoutBuilder.Build);
            Step("Player, props, systems", PlayerAndPropsBuilder.Build);
            Step("Gore decor", GoreDecorBuilder.BuildStandalone);
            Step("Hand mirror", HandMirrorBuilder.Build);
            Step("Opening table", OpeningBuilder.Build);
            Step("Roof", RoofBuilder.Build);
            Step("Reverb", RoomReverbBuilder.Build);
            Step("Audio fixes", AudioFixBuilder.Build);
            Step("Wall detail", VisualFixBuilder.Build);
            Step("Monster figures", MonsterBuilder.ReplaceFigures);
            Step("Television", TelevisionBuilder.Build);
            Step("Mirror eye", MirrorEyeBuilder.Build);
            Step("Window openings", WindowBuilder.Build);
            Step("Grave digger", GraveDiggerBuilder.Build);
            Step("Door death", DoorDeathBuilder.Build);
            Step("Journal station", JournalStationBuilder.Build);
            Step("Encounter actors", ActorBuilder.Build);
            Step("Encounters", EncounterBuilder.Build);
            Step("Finale", FinaleBuilder.Build);
            Step("English voices", VoiceBinder.Run);
            Step("Furniture", FurnitureBuilder.Build);   // before the material pass, which packs its wood and rust
            Step("Materials", PbrMaterialFixer.Run);
            Step("Candles", CandleBuilder.Build);
            Step("Props and papers", PropBuilder.Build);
            Step("Hiding places", HidePlaceBuilder.Build);
            Step("Look", LookBuilder.Build);
            Step("Wall damage", WallDamageBuilder.Build);   // after the windows are cut and the walls have their colour
            Step("Set dressing", SetDressingBuilder.Build);   // tests against everything already standing: keep it last of the object builders
            Step("Yard", YardBuilder.Build);   // dresses the old yard; its ground is baked, so bake the lighting afterwards
            Step("Stove and barn", StoveAndBarnBuilder.Build);   // gives the old boxes a face; needs the set dressing's webs and sheets
            Step("Fifteen winters", WintersCorridorBuilder.Build);   // a world of its own; needs the finale, the figures and the materials
            Step("Living house", LivingHouseBuilder.Build);   // points at finished objects and tests against everything standing
            Step("Set pieces", SetPieceBuilder.Build);
            Step("Encounter props", EncounterBuilder.WireProps);   // the coats hang only now
            Step("Rugs underfoot", AudioFixBuilder.WireRugs);
            Step("Emission", EmissionFixer.Run);
        }

        // One broken builder must not leave the rest of the scene unbuilt, and slow ones should be easy to spot.
        private static void Step(string name, Action build)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                build();
                Debug.Log("[Build step] " + name + ": " + watch.Elapsed.TotalSeconds.ToString("0.0") + " s");
            }
            catch (Exception e)
            {
                Debug.LogError("[Build step] " + name + " FAILED: " + e);
            }
        }

        /// <summary>Bakes the light in the background, saves, then photographs every room (see ScreenshotTour).</summary>
        [MenuItem("Zemheri/Debug/Bake Light And Photograph Rooms")]
        public static void BakeAndTour()
        {
            double started = EditorApplication.timeSinceStartup;
            Action done = null;
            done = () =>
            {
                Lightmapping.bakeCompleted -= done;
                EditorSceneManager.SaveOpenScenes();
                Debug.Log("[NIGHT] bake done " + (EditorApplication.timeSinceStartup - started).ToString("0") + " s");
                Debug.Log("[NIGHT] tour " + ScreenshotTour.Run());
            };
            Lightmapping.bakeCompleted += done;
            LightingBuilder.Build();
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
            LightingBuilder.SecureLightmapUvs();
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
        public static void BuildWindows64() => BuildPlayer(OutputPath, BuildOptions.CompressWithLz4);

        /// <summary>
        /// The same game with the play bot left in, to test the player itself and not only the editor. Start it from the
        /// project folder: Builds/Test/Zemheri.exe -playbot Tools/PlayBot/act1.txt. Never give this one to players.
        /// </summary>
        [MenuItem("Zemheri/Debug/Build Windows Test (.exe with the bot)")]
        public static void BuildWindowsTest() => BuildPlayer(TestOutputPath, BuildOptions.CompressWithLz4 | BuildOptions.Development);

        private static void BuildPlayer(string outputPath, BuildOptions buildOptions)
        {
            if (!IconBuilder.IsSet) IconBuilder.Build();
            if ((buildOptions & BuildOptions.Development) == 0) ReleaseCheck.Run();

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

            string outDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir))
                Directory.CreateDirectory(outDir);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = buildOptions
            };

            Debug.Log($"[ZemheriBuildTool] Starting Windows64 build -> {outputPath} ({scenes.Length} scenes, DX11 only, LZ4)");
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
