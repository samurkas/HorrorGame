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

    [MenuItem("Zemheri/Build/Baked Lighting + Light Probes")]
    #pragma warning disable CS0618
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }
        GameObject houseRoot = GameObject.Find("HouseRoot");
        if (houseRoot == null) return;

        // 1. static shell
        int marked = 0, uvFixed = 0;
        foreach (string rootName in StaticRoots)
        {
            Transform root = houseRoot.transform.Find(rootName);
            if (root == null) continue;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponentInParent<Door>() != null || r.GetComponent<ParticleSystem>() != null) continue;
                StaticEditorFlags f = GameObjectUtility.GetStaticEditorFlags(r.gameObject) | StaticEditorFlags.ContributeGI;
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

        // 2. steady lights -> baked, everything else stays realtime
        int baked = 0;
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
        {
            bool steady = System.Array.IndexOf(BakedLights, l.name) >= 0;
            l.lightmapBakeType = steady ? LightmapBakeType.Baked : LightmapBakeType.Realtime;
            if (steady) baked++;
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
        Debug.Log("[Zemheri] Lighting prepared: " + marked + " static renderers, " + uvFixed + " meshes unwrapped, " + baked + " baked lights, " + pts.Count + " probes. Baking...");
        Lightmapping.BakeAsync();
    }
}
