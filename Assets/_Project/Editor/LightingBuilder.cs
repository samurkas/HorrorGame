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
    private static readonly string[] StaticRoots = { "Blockout", "Exterior", "Annex", "Roof", "Attic" };
    private static readonly string[] BakedLights = { "PorchLight", "WindowGlow" };
    private static readonly string[] ShadowHeroLights = { "StoveLight", "Ocak_Light", "Flashlight", "Spot Light", "MoonLight" };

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
                // All static architectural geometry (interior + exterior) receives lightmaps with baked AO.
                r.receiveGI = ReceiveGI.Lightmaps;
                r.scaleInLightmap = rootName == "Exterior" || rootName == "Roof" ? 0.35f : 1f;   // seen from afar, in the dark
            }
        }

        // 2. steady lights -> baked, directional moonlight -> mixed, hero lights keep realtime shadows
        int baked = 0, shadowStripped = 0;
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
        {
            if (l.type == LightType.Directional)
            {
                l.lightmapBakeType = LightmapBakeType.Mixed;
                continue;
            }
            bool steady = System.Array.IndexOf(BakedLights, l.name) >= 0 || l.name.StartsWith("Baked_");
            l.lightmapBakeType = steady ? LightmapBakeType.Baked : LightmapBakeType.Realtime;
            if (steady) baked++;

            bool isHero = l.GetComponentInParent<Stove>() != null
                || l.GetComponentInParent<Flashlight>() != null
                || l.name == "Moon_Patch"
                || System.Array.IndexOf(ShadowHeroLights, l.name) >= 0;
            if (!steady && !isHero && l.shadows != LightShadows.None)
            {
                l.shadows = LightShadows.None;
                shadowStripped++;
            }
            else if (l.GetComponentInParent<Stove>() != null || l.name == "Ocak_Light")
            {
                var urp = l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>()
                    ?? l.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                HouseBlockoutBuilder.SetProp(urp, "m_AdditionalLightsShadowResolutionTier", 0);
            }
            else if (l.GetComponentInParent<Flashlight>() != null)
            {
                var urp = l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>()
                    ?? l.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                HouseBlockoutBuilder.SetProp(urp, "m_AdditionalLightsShadowResolutionTier", 1);
            }
        }

        // 3. light probes covering main rooms, doorways, barn, cellar, and exterior yard (HouseRoot local coords, scale 1.25)
        Transform old = houseRoot.transform.Find("LightProbes");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject probes = new GameObject("LightProbes");
        probes.transform.SetParent(houseRoot.transform, false);
        LightProbeGroup group = probes.AddComponent<LightProbeGroup>();
        List<Vector3> pts = new List<Vector3>();
        // Main house interior (X: 0..12, Z: 0..11 in local space)
        for (float x = 1.0f; x <= 11.5f; x += 2.5f)
            for (float z = 1.0f; z <= 10.5f; z += 2.5f)
                foreach (float y in new[] { 0.55f, 1.75f }) pts.Add(new Vector3(x, y, z));
        // Barn (local X: 6.6..11.2, Z: -4.6..-0.6, Y: 0.6 & 1.8)
        for (float x = 6.8f; x <= 11.2f; x += 2.2f)
            for (float z = -4.4f; z <= -0.8f; z += 1.8f)
                foreach (float y in new[] { 0.6f, 1.8f }) pts.Add(new Vector3(x, y, z));
        // Cellar (local X: 6.6..11.2, Z: -4.6..-0.6, Y: -2.2 & -1.1)
        for (float x = 6.8f; x <= 11.2f; x += 2.2f)
            for (float z = -4.4f; z <= -0.8f; z += 1.8f)
                foreach (float y in new[] { -2.2f, -1.1f }) pts.Add(new Vector3(x, y, z));
        // Attic (local X: 2.0..9.2, Z: 4.5..7.2, Y: 3.4 & 4.2)
        for (float x = 2.2f; x <= 9.0f; x += 2.2f)
            for (float z = 4.8f; z <= 7.0f; z += 1.8f)
                foreach (float y in new[] { 3.4f, 4.2f }) pts.Add(new Vector3(x, y, z));
        // Exterior yard & perimeter transitions
        for (float z = -2.5f; z <= 12.5f; z += 3.5f)
            pts.Add(new Vector3(-2.4f, 1.2f, z));
        for (float x = 1.0f; x <= 13.0f; x += 4.0f)
        {
            pts.Add(new Vector3(x, 1.2f, -2.5f));
            pts.Add(new Vector3(x, 1.2f, 12.8f));
        }
        group.probePositions = pts.ToArray();

        // 4. Baked Reflection Probes (box-projected per zone)
        BuildReflectionProbes(houseRoot.transform);

        // 5. Quality lighting settings with Baked AO
        LightingSettings ls = AssetDatabase.LoadAssetAtPath<LightingSettings>("Assets/_Project/Settings/ZemheriLighting.lighting");
        if (ls == null)
        {
            ls = new LightingSettings { name = "ZemheriLighting" };
            AssetDatabase.CreateAsset(ls, "Assets/_Project/Settings/ZemheriLighting.lighting");
        }
        ls.lightmapper = SystemInfo.graphicsMemorySize >= 4096 ? LightingSettings.Lightmapper.ProgressiveGPU : LightingSettings.Lightmapper.ProgressiveCPU;
        ls.bakedGI = true; ls.realtimeGI = false;
        ls.mixedBakeMode = MixedLightingMode.Shadowmask;
        ls.lightmapResolution = 16f; ls.lightmapMaxSize = 1024;
        ls.directSampleCount = 32; ls.indirectSampleCount = 64; ls.environmentSampleCount = 64;
        ls.ao = true; ls.aoMaxDistance = 0.8f; ls.aoExponentIndirect = 1.0f; ls.aoExponentDirect = 0.35f;
        ls.lightmapCompression = LightmapCompression.NormalQuality;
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

    private static void BuildReflectionProbes(Transform houseRoot)
    {
        Transform old = houseRoot.Find("ReflectionProbes");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject container = new GameObject("ReflectionProbes");
        container.transform.SetParent(houseRoot, false);

        CreateProbe(container.transform, "RP_LivingRoom", new Vector3(3.2f, 1.5f, 2.5f), new Vector3(6.8f, 3.2f, 5.4f), 128, 2, true, 0.24f);
        CreateProbe(container.transform, "RP_Kitchen", new Vector3(9.0f, 1.5f, 2.5f), new Vector3(6.2f, 3.2f, 5.4f), 128, 2, true, 0.24f);
        CreateProbe(container.transform, "RP_Corridor_Bedrooms", new Vector3(6.0f, 1.5f, 8.2f), new Vector3(12.2f, 3.2f, 6.4f), 128, 2, true, 0.22f);
        CreateProbe(container.transform, "RP_Barn_Cellar", new Vector3(9.0f, 0.0f, -2.5f), new Vector3(6.8f, 6.2f, 5.6f), 128, 2, true, 0.18f);
        CreateProbe(container.transform, "RP_Yard", new Vector3(-4.5f, 2.4f, 5.0f), new Vector3(24.0f, 10.0f, 26.0f), 256, 1, false, 0.16f);
    }

    private static void CreateProbe(Transform parent, string name, Vector3 localPos, Vector3 size, int resolution, int importance, bool boxProjection, float intensity = 0.24f)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        ReflectionProbe rp = go.AddComponent<ReflectionProbe>();
        rp.mode = UnityEngine.Rendering.ReflectionProbeMode.Baked;
        rp.resolution = resolution;
        rp.size = size;
        rp.boxProjection = boxProjection;
        rp.importance = importance;
        rp.intensity = intensity;
        rp.hdr = true;
        rp.blendDistance = 0.75f;
        rp.nearClipPlane = 0.2f;
        rp.farClipPlane = 40f;
    }
}
