using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The light of the house in one place: how strong each lamp is, the moon in every window (a baked cold panel, a
/// realtime patch on the floor and a visible shaft) and a trace of bounced light in the rooms that have no window.
/// A closed house receives no ambient light from a bake, so without these every unlit wall is pure black.
/// Menu: Zemheri/Build/Look. Safe to repeat: lamp values are absolute, everything else hangs under LookRoot.
/// Run it before "Baked Lighting + Light Probes"; names starting with "Baked_" are baked only.
/// </summary>
public static class LookBuilder
{
    public const string RootName = "LookRoot";
    private const string CookiePath = "Assets/_Project/Textures/Cookie_Window.png";
    private const string ShaftMatPath = "Assets/_Project/Materials/Look_MoonShaft.mat";
    private const string ShaftMeshDir = "Assets/_Project/Models/Generated";

    // Written in sRGB but used in linear space: 0.70 green arrives as 0.45, so a colour that looks amber here lights the room red.
    private static readonly Color Flame = new Color(1f, 0.84f, 0.64f);
    private static readonly Color Moon = new Color(0.62f, 0.75f, 1f);

    private struct Lamp
    {
        public string Name;      // the light's own name, or its parent's for candles (their light is just "Light")
        public float Intensity;
        public float Range;      // world metres
        public Lamp(string name, float intensity, float range) { Name = name; Intensity = intensity; Range = range; }
    }

    private static readonly Lamp[] Lamps =
    {
        new Lamp("Kitchen_Light", 5.5f, 8.5f),
        new Lamp("OilLamp_Light_B", 4.2f, 7.5f),
        new Lamp("GasLamp_Light", 4.4f, 7.5f),
        new Lamp("Pantry_Light", 3.4f, 6f),
        new Lamp("Barn_Lamp", 5.0f, 8.5f),
        new Lamp("CellarLamp", 2.8f, 6.5f),
        new Lamp("Candle_Living", 2.0f, 6.5f),
        new Lamp("Candle_Corridor_W", 2.0f, 6f),
        new Lamp("Candle_Corridor_E", 2.0f, 6f),
        new Lamp("Candle_Phone", 1.1f, 4f),
        new Lamp("Candle_Mirror", 1.8f, 5.5f),
        new Lamp("Candle_6", 2.1f, 6f),
        new Lamp("Attic_Candle", 2.2f, 7f),
        new Lamp("JournalGlow", 0.25f, 1.4f),
        new Lamp("PorchLight", 5.0f, 9f),
    };

    private struct Pane
    {
        public string Id;
        public Vector3 Plan;       // middle of the glass, plan metres
        public Vector3 Inward;
        public float Panel;        // baked panel strength
        public float Beam;         // realtime patch, 0 = none
        public float Slide;        // sideways metres per metre of depth
        public Pane(string id, float x, float z, float inward, float panel, float beam, float slide)
        {
            Id = id; Plan = new Vector3(x, 1.5f, z); Inward = new Vector3(0f, 0f, inward); Panel = panel; Beam = beam; Slide = slide;
        }
    }

    // The south side faces the moon; the north side only gets what the snow throws back.
    private static readonly Pane[] Panes =
    {
        new Pane("Living_W",    1.3f,   0.11f,  1f, 14f, 15f, 0.28f),
        new Pane("Living_E",    4.8f,   0.11f,  1f, 14f, 15f, 0.28f),
        new Pane("Bedroom",     2.5f,  10.89f, -1f, 12f,  9f, 0.16f),
        new Pane("Grandfather", 10.25f, 10.89f, -1f, 12f,  9f, -0.16f),
        new Pane("Kitchen",     9.0f,   0.11f,  1f, 5f, 0f, 0f),   // looks into the barn, not at the sky
    };

    private struct Fill
    {
        public string Id; public Vector3 Plan; public float Intensity; public float Range; public Color Color;
        public Fill(string id, float x, float y, float z, float intensity, float range, Color color)
        {
            Id = id; Plan = new Vector3(x, y, z); Intensity = intensity; Range = range; Color = color;
        }
    }

    private static readonly Color Cold = new Color(0.42f, 0.55f, 0.85f);
    private static readonly Color Damp = new Color(0.40f, 0.56f, 0.62f);

    private static readonly Fill[] Fills =
    {
        new Fill("Corridor_W",  1.6f, 2.1f, 6f,    1.3f, 7f, Cold),
        new Fill("Corridor_E", 10.4f, 2.1f, 6f,    1.3f, 7f, Cold),
        new Fill("Kitchen",     8.2f, 2.1f, 3.4f,  1.3f, 7f, Cold),
        new Fill("Pantry",      6.75f, 2.1f, 9f,   1.3f, 6f, Cold),
        new Fill("Barn_W",      7.4f, 2.0f, -2.5f, 1.3f, 7f, Cold),
        new Fill("Barn_E",     10.6f, 2.0f, -2.5f, 1.3f, 7f, Cold),
        new Fill("Cellar_W",    7.2f, -0.9f, -3.8f, 1.1f, 6f, Damp),
        new Fill("Cellar_E",   10.6f, -0.9f, -1.6f, 1.1f, 6f, Damp),
        new Fill("Attic_W",     3.4f, 3.9f, 6f,    1.3f, 7f, Cold),
        new Fill("Attic_E",     8.0f, 3.9f, 6f,    1.3f, 7f, Cold),
    };

    [MenuItem("Zemheri/Build/Look (lamps, moonlight, shafts)")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Zemheri] Leave Play mode first."); return; }
        if (GameObject.Find("HouseRoot") == null) { Debug.LogWarning("[Zemheri] Open the house scene first."); return; }

        HouseBlockoutBuilder.DestroyIfExists(RootName);
        Transform root = new GameObject(RootName).transform;

        int lamps = SetLamps();
        SetStove();
        SetMoon();
        SetTones();
        GameObject oldShafts = GameObject.Find("WindowShafts");   // flat gradient cards from an earlier version
        if (oldShafts != null) oldShafts.SetActive(false);
        Texture2D cookie = WindowCookie();
        Material shaft = ShaftMaterial();
        foreach (Pane p in Panes) BuildPane(root, p, cookie, shaft);
        foreach (Fill f in Fills) BuildFill(root, f);

        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Look built: " + lamps + "/" + Lamps.Length + " lamps set, " + Panes.Length + " windows, " + Fills.Length + " baked fills. Bake the lighting next.");
    }

    // ------------------------------------------------------------------ lamps

    private static int SetLamps()
    {
        Dictionary<string, Lamp> table = new Dictionary<string, Lamp>();
        foreach (Lamp l in Lamps) table[l.Name] = l;
        HashSet<string> found = new HashSet<string>();
        foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
        {
            string key = light.name == "Light" && light.transform.parent != null ? light.transform.parent.name : light.name;
            if (light.name == "WindowGlow") { light.intensity = 0f; light.enabled = false; continue; }   // the panels replace it
            if (!table.TryGetValue(key, out Lamp lamp)) continue;
            light.intensity = lamp.Intensity;
            light.range = lamp.Range;
            light.color = Flame;
            found.Add(key);
        }
        foreach (Lamp l in Lamps)
            if (!found.Contains(l.Name)) Debug.LogWarning("[Zemheri] Look: lamp not found: " + l.Name);
        return found.Count;
    }

    private static void SetStove()
    {
        Stove stove = Object.FindAnyObjectByType<Stove>(FindObjectsInactive.Include);
        if (stove == null) return;
        SerializedObject so = new SerializedObject(stove);
        so.FindProperty("_maxIntensity").floatValue = 6.5f;
        so.FindProperty("_maxRange").floatValue = 11f;
        so.FindProperty("_emberColor").colorValue = new Color(1f, 0.55f, 0.28f);
        so.FindProperty("_flameColor").colorValue = new Color(1f, 0.76f, 0.50f);
        Light light = so.FindProperty("_light").objectReferenceValue as Light;
        so.ApplyModifiedPropertiesWithoutUndo();
        if (light == null) return;
        light.intensity = 6.5f;
        light.range = 11f;
        light.color = new Color(1f, 0.76f, 0.50f);
    }

    private static void SetMoon()
    {
        GameObject go = GameObject.Find("MoonLight");
        Light moon = go != null ? go.GetComponent<Light>() : null;
        if (moon == null) return;
        moon.color = Moon;
        moon.intensity = 1.1f;
        moon.shadowStrength = 0.92f;
        RenderSettings.ambientSkyColor = new Color(0.10f, 0.13f, 0.20f);
        RenderSettings.ambientEquatorColor = new Color(0.07f, 0.09f, 0.13f);
        RenderSettings.ambientGroundColor = new Color(0.035f, 0.042f, 0.06f);
        RenderSettings.reflectionIntensity = 0.4f;
    }

    // The scanned woods are nearly pure red (blue averages 0.004) and very dark. The tint evens the channels out, which
    // needs values above 1; the shader takes them. Written last, so it wins over the builders that made the materials.
    private static void SetTones()
    {
        Tone("Blockout_Floor", 1.05f, 1.28f, 1.60f);
        Tone("Blockout_Door", 0.90f, 1.35f, 1.60f);
        Tone("Blockout_Furniture", 1.00f, 1.32f, 1.60f);
        Tone("Mystery_Wood", 0.88f, 1.30f, 1.50f);
        Tone("Blockout_Ceiling", 1.08f, 1.08f, 1.10f);
        Tone("Blockout_Wall", 0.80f, 0.80f, 0.83f);

        // Rock035 averages 0.01: no tint brings that back without banding, so the cellar takes the lighter stone wall.
        Material cellar = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Cellar_Stone.mat");
        Material stone = FindMaterial("PH_stone_wall");
        if (cellar == null || stone == null) { Debug.LogWarning("[Zemheri] Look: cellar stone not found."); return; }
        Vector2 tiling = cellar.mainTextureScale;
        cellar.CopyPropertiesFromMaterial(stone);
        cellar.mainTextureScale = tiling;
        cellar.SetColor("_BaseColor", new Color(0.62f, 0.68f, 0.74f));
        EditorUtility.SetDirty(cellar);
    }

    private static void Tone(string material, float r, float g, float b)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/" + material + ".mat");
        if (m == null) { Debug.LogWarning("[Zemheri] Look: material not found: " + material); return; }
        m.SetColor("_BaseColor", new Color(r, g, b));
        EditorUtility.SetDirty(m);
    }

    private static Material FindMaterial(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets(name + " t:Material", new[] { "Assets/_Project/Materials" }))
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m != null && m.name == name) return m;
        }
        return null;
    }

    // ------------------------------------------------------------------ windows

    private static void BuildPane(Transform root, Pane pane, Texture2D cookie, Material shaft)
    {
        Transform t = new GameObject("Moon_" + pane.Id).transform;
        t.SetParent(root, false);
        t.position = HouseMap.ToWorld(pane.Plan) + pane.Inward * 0.06f;
        t.rotation = Quaternion.LookRotation(pane.Inward, Vector3.up);

        Light panel = Child(t, "Baked_Panel", new Vector3(0f, 0f, 0.05f)).gameObject.AddComponent<Light>();
        panel.type = LightType.Rectangle;
        panel.areaSize = new Vector2(1.2f, 1.3f);
        panel.color = Moon;
        panel.intensity = pane.Panel;
        panel.range = 12f;
        panel.lightmapBakeType = LightmapBakeType.Baked;
        panel.shadows = LightShadows.Soft;

        if (pane.Beam <= 0f) return;

        // In the pane's own space +z runs into the room; a room seen from its north window has x mirrored.
        Vector3 slope = new Vector3(pane.Slide, -0.62f, 1f);
        Light beam = Child(t, "Moon_Patch", new Vector3(0f, 0.35f, 0.02f)).gameObject.AddComponent<Light>();
        beam.transform.localRotation = Quaternion.LookRotation(slope.normalized, Vector3.up);
        beam.type = LightType.Spot;
        beam.spotAngle = 58f;
        beam.innerSpotAngle = 50f;
        beam.range = 8f;
        beam.color = Moon;
        beam.intensity = pane.Beam;
        beam.cookie = cookie;
        beam.lightmapBakeType = LightmapBakeType.Realtime;
        beam.shadows = LightShadows.Soft;
        beam.shadowStrength = 0.9f;
        beam.shadowNearPlane = 0.25f;
        UniversalAdditionalLightData urp = beam.gameObject.AddComponent<UniversalAdditionalLightData>();
        HouseBlockoutBuilder.SetProp(urp, "m_AdditionalLightsShadowResolutionTier", 1);

        BuildShaft(t, pane, slope, shaft);
    }

    private static void BuildShaft(Transform pane, Pane data, Vector3 slope, Material shared)
    {
        Vector3 size = new Vector3(1.18f, 1.3f, 3.4f);
        Vector2 slant = new Vector2(slope.x / slope.z, slope.y / slope.z);
        string id = "Shaft_" + (data.Slide < 0f ? "n" : "p") + Mathf.RoundToInt(Mathf.Abs(data.Slide) * 100f);
        string path = ShaftMeshDir + "/" + id + ".asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = id };
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        Vector3[] v = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            float z = (i & 4) != 0 ? size.z : 0f;
            v[i] = new Vector3(((i & 1) != 0 ? 0.5f : -0.5f) * size.x + slant.x * z, ((i & 2) != 0 ? 0.5f : -0.5f) * size.y + slant.y * z, z);
        }
        mesh.vertices = v;
        mesh.triangles = new[]
        {
            0, 2, 1, 1, 2, 3,   4, 5, 6, 5, 7, 6,   // window end, far end
            0, 1, 4, 1, 5, 4,   2, 6, 3, 3, 6, 7,   // bottom, top
            0, 4, 2, 2, 4, 6,   1, 3, 5, 3, 7, 5,   // left, right
        };
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);

        Transform t = Child(pane, "Moon_Shaft", Vector3.zero);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = t.gameObject.AddComponent<MeshRenderer>();
        Material m = ShaftVariant(shared, id, size, slant, data.Beam);
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private static Material ShaftMaterial()
    {
        Shader shader = Shader.Find("Zemheri/LightShaft");
        if (shader == null) { Debug.LogError("[Zemheri] Zemheri/LightShaft shader not found."); return null; }
        Material m = AssetDatabase.LoadAssetAtPath<Material>(ShaftMatPath);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, ShaftMatPath);
        }
        m.shader = shader;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material ShaftVariant(Material shared, string id, Vector3 size, Vector2 slant, float beam)
    {
        if (shared == null) return null;
        string path = "Assets/_Project/Materials/Look_" + id + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shared.shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = shared.shader;
        m.SetColor("_Color", new Color(0.50f, 0.60f, 0.80f) * (beam > 12f ? 0.75f : 0.32f));
        m.SetVector("_Size", new Vector4(size.x, size.y, size.z, 0f));
        m.SetVector("_Slant", new Vector4(slant.x, slant.y, 0f, 0f));
        m.SetFloat("_Density", 0.16f);
        m.SetFloat("_Dust", 0.6f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // Four panes with a soft edge and a little frost in the corners.
    private static Texture2D WindowCookie()
    {
        const int n = 256;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGB24, false);
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                const float half = 0.56f, bar = 0.045f, soft = 0.05f;
                float inside = Smooth(half + soft, half - soft, Mathf.Abs(u)) * Smooth(half + soft, half - soft, Mathf.Abs(v));
                float bars = Smooth(bar - 0.02f, bar + 0.03f, Mathf.Abs(u)) * Smooth(bar - 0.02f, bar + 0.03f, Mathf.Abs(v));
                float frost = Mathf.PerlinNoise(u * 6f + 9f, v * 6f + 4f) * 0.6f + Mathf.PerlinNoise(u * 17f + 2f, v * 17f + 7f) * 0.4f;
                float rim = Mathf.Clamp01(Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) / half);
                float glass = Mathf.Lerp(1f, 0.35f + 0.65f * frost, rim * rim);
                float c = inside * bars * glass;
                tex.SetPixel(x, y, new Color(c, c, c));
            }
        }
        tex.Apply();
        File.WriteAllBytes(CookiePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(CookiePath);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(CookiePath);
        if (importer.wrapMode != TextureWrapMode.Clamp || importer.sRGBTexture || importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(CookiePath);
    }

    private static float Smooth(float from, float to, float x)
    {
        float t = Mathf.Clamp01((x - from) / (to - from));
        return t * t * (3f - 2f * t);
    }

    // ------------------------------------------------------------------ rooms without a window

    private static void BuildFill(Transform root, Fill f)
    {
        Transform t = new GameObject("Baked_Fill_" + f.Id).transform;
        t.SetParent(root, false);
        t.position = HouseMap.ToWorld(f.Plan);
        Light light = t.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = f.Color;
        light.intensity = f.Intensity;
        light.range = f.Range;
        light.lightmapBakeType = LightmapBakeType.Baked;
        light.shadows = LightShadows.Soft;
        light.shapeRadius = 0.6f;
    }

    private static Transform Child(Transform parent, string name, Vector3 localPosition)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPosition;
        return t;
    }
}
