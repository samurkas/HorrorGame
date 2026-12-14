using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Baked lighting pass: marks the static house shell, gives it lightmap UVs, bakes the steady lights
/// (window glow, porch, barn), places light probes so moving things (monster, hands) pick up the house colours,
/// and bakes. Lights that flicker or are driven by code (stove, kitchen, lamps, flashlight) stay realtime.
/// </summary>
public static class LightingBuilder
{
    private static readonly string[] StaticRoots = { "Blockout", "Exterior", "Annex", "Roof" };
    private static readonly string[] BakedLights = { "PorchLight", "Barn_Lamp" };
    private static readonly string[] ShadowHeroLights = { "StoveLight", "Flashlight", "Spot Light" };

    [MenuItem("Zemheri/Build/Baked Lighting + Light Probes")]
    #pragma warning disable CS0618
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }
        GameObject houseRoot = GameObject.Find("HouseRoot");
        if (houseRoot == null) return;

        // 1. static shell (GI + Occlusion Culling flags)
        int marked = 0, uvFixed = 0;
        foreach (string rootName in StaticRoots)
        {
            Transform root = houseRoot.transform.Find(rootName);
            if (root == null) continue;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponentInParent<Door>() != null || r.GetComponent<ParticleSystem>() != null) continue;
                bool isTree = r.name.StartsWith("Spruce");
                StaticEditorFlags f = GameObjectUtility.GetStaticEditorFlags(r.gameObject)
                    | StaticEditorFlags.ContributeGI
                    | StaticEditorFlags.OccludeeStatic
                    | StaticEditorFlags.BatchingStatic;
                if (!isTree && (rootName == "Blockout" || rootName == "Annex" || rootName == "Roof"))
                    f |= StaticEditorFlags.OccluderStatic;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, f);
                marked++;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.uv2.Length == 0 && AssetDatabase.GetAssetPath(mf.sharedMesh).StartsWith("Assets/"))
                {
                    string p = AssetDatabase.GetAssetPath(mf.sharedMesh);
                    if (p.EndsWith(".asset")) { Unwrapping.GenerateSecondaryUVSet(mf.sharedMesh); EditorUtility.SetDirty(mf.sharedMesh); uvFixed++; }
                }
                // Interior shell: baked ambient would be occluded by the closed house and turn it black, so it keeps
                // realtime lights + probes; only the outside (snow, trees, roof) uses lightmaps.
                r.receiveGI = rootName == "Blockout" ? ReceiveGI.LightProbes : ReceiveGI.Lightmaps;
            }
        }

        // 2. steady lights -> baked, hero lights (stove + flashlight) keep realtime shadows, fill lights drop shadows
        int baked = 0, shadowStripped = 0;
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
        {
            bool steady = System.Array.IndexOf(BakedLights, l.name) >= 0;
            l.lightmapBakeType = steady ? LightmapBakeType.Baked : LightmapBakeType.Realtime;
            if (steady) baked++;

            bool isHero = l.type == LightType.Directional
                || l.GetComponentInParent<Stove>() != null
                || l.GetComponentInParent<Flashlight>() != null
                || System.Array.IndexOf(ShadowHeroLights, l.name) >= 0;
            if (!steady && !isHero && l.shadows != LightShadows.None)
            {
                l.shadows = LightShadows.None;
                shadowStripped++;
            }
        }

        // 3. light probes through the rooms
        Transform old = houseRoot.transform.Find("LightProbes");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject probes = new GameObject("LightProbes");
        probes.transform.SetParent(houseRoot.transform, false);
        LightProbeGroup group = probes.AddComponent<LightProbeGroup>();
        List<Vector3> pts = new List<Vector3>();
        for (float x = 1f; x <= 11.5f; x += 2.5f)
            for (float z = 1f; z <= 10.5f; z += 2.5f)
                foreach (float y in new[] { 0.5f, 1.6f }) pts.Add(new Vector3(x, y, z));
        for (float x = -3f; x <= 15f; x += 6f)               // outside the walls
            foreach (float z in new[] { -3f, 13f }) pts.Add(new Vector3(x, 1.2f, z));
        group.probePositions = pts.ToArray();

        // 4. low-cost lighting settings
        LightingSettings ls = AssetDatabase.LoadAssetAtPath<LightingSettings>("Assets/_Project/Settings/ZemheriLighting.lighting");
        if (ls == null)
        {
            ls = new LightingSettings { name = "ZemheriLighting" };
            AssetDatabase.CreateAsset(ls, "Assets/_Project/Settings/ZemheriLighting.lighting");
        }
        ls.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
        ls.bakedGI = true; ls.realtimeGI = false;
        ls.lightmapResolution = 12f; ls.lightmapMaxSize = 1024;
        ls.directSampleCount = 32; ls.indirectSampleCount = 64; ls.environmentSampleCount = 64;
        ls.ao = false; ls.lightmapCompression = LightmapCompression.NormalQuality;
        ls.filteringMode = LightingSettings.FilterMode.Auto;
        Lightmapping.lightingSettings = ls;
        EditorUtility.SetDirty(ls);

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Lighting prepared: " + marked + " static renderers, " + uvFixed + " meshes unwrapped, " + baked + " baked lights, " + shadowStripped + " fill-light shadows stripped, " + pts.Count + " probes. Baking...");
        Lightmapping.BakeAsync();
    }

    [MenuItem("Zemheri/Build/Bake Occlusion Culling")]
    public static void BakeOcclusion()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }
        StaticOcclusionCulling.smallestOccluder = 2.0f;
        StaticOcclusionCulling.smallestHole = 0.25f;
        StaticOcclusionCulling.backfaceThreshold = 100f;
        StaticOcclusionCulling.Compute();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Occlusion Culling baked.");
    }
}
