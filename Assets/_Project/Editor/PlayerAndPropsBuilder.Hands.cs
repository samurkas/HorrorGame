using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// First-person natural anatomical hands (posed MIT WebXR hand base + sculpted knitted winter wool coat sleeve)
/// and detailed vintage 1980s metal flashlight rig for PlayerAndPropsBuilder.
/// </summary>
public static partial class PlayerAndPropsBuilder
{
    public static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localEulerAngles = euler;
        g.transform.localScale = scale;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Object.DestroyImmediate(g.GetComponent<Collider>());   // hands must never block rays or movement
        return g;
    }

    public static void BuildHands(Transform camRoot, out Transform handsRoot, out Transform lightMount, out Renderer lensRenderer, out GameObject beamObject)
    {
        Material skin = BuildSkinMaterial();
        Material sleeve = BuildSleeveMaterial();
        Material metal = BuildFlashlightMetalMaterial();
        Material brass = BuildBrassMaterial();
        Material chrome = BuildChromeMaterial();
        Material lens = HouseBlockoutBuilder.Mat("Hands_FlashlightLens", new Color(0.95f, 0.90f, 0.76f), 0.92f);
        lens.EnableKeyword("_EMISSION");
        lens.SetColor("_EmissionColor", new Color(0.85f, 0.76f, 0.55f) * 1.6f);
        EditorUtility.SetDirty(lens);

        GameObject root = new GameObject("Hands");
        root.transform.SetParent(camRoot, false);
        handsRoot = root.transform;

        // Right hand: holds the retro metal flashlight naturally at lower-right FOV
        GameObject r = new GameObject("Hand_R");
        r.transform.SetParent(root.transform, false);
        r.transform.localPosition = new Vector3(0.21f, -0.22f, 0.36f);
        r.transform.localEulerAngles = new Vector3(-3f, -6f, 0f);
        BuildNaturalArm(r.transform, skin, sleeve, true);

        lensRenderer = BuildRetroFlashlight(r.transform, metal, brass, chrome, lens);

        // Very subtle warm hand-bounce light so realistic fingers/flashlight stay dimly legible in pitch dark without lighting rooms
        PointLight("HandFill", root.transform, camRoot.position + new Vector3(0.06f, -0.10f, 0.16f), new Color(1f, 0.84f, 0.66f), 0.13f, 0.80f, LightShadows.None);

        GameObject mount = new GameObject("LightMount");
        mount.transform.SetParent(r.transform, false);
        mount.transform.localPosition = new Vector3(0f, 0f, 0.125f);
        lightMount = mount.transform;

        // Subtle dusty volumetric flashlight cone (toggled & flickered by Flashlight._beamObject)
        beamObject = BuildFlashlightBeamCone(mount.transform);

        // Left hand: natural slightly tense posture (only slides up during interactions via HandsRig.ShowFor)
        GameObject l = new GameObject("Hand_L");
        l.transform.SetParent(root.transform, false);
        l.transform.localPosition = new Vector3(-0.23f, -0.24f, 0.34f);
        l.transform.localEulerAngles = new Vector3(-6f, 10f, 0f);
        BuildNaturalArm(l.transform, skin, sleeve, false);
    }

    private static void BuildNaturalArm(Transform hand, Material skin, Material sleeve, bool isRight)
    {
        string path = "Assets/_Project/Models/" + (isRight ? "Hand_R" : "Hand_L") + ".fbx";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("[Zemheri] Missing hand model: " + path);
            return;
        }

        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.name = "HandModel";
        model.transform.SetParent(hand, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] src = r.sharedMaterials;
            Material[] dst = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                string mName = src[i] != null ? src[i].name : "";
                dst[i] = mName.IndexOf("Sleeve", System.StringComparison.OrdinalIgnoreCase) >= 0 ? sleeve : skin;
            }
            r.sharedMaterials = dst;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
        }
    }

    private static Renderer BuildRetroFlashlight(Transform handR, Material metal, Material brass, Material chrome, Material lens)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Flashlight_Retro.fbx");
        if (prefab != null)
        {
            GameObject fl = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            fl.name = "FlashlightModel";
            fl.transform.SetParent(handR, false);
            fl.transform.localPosition = Vector3.zero;
            fl.transform.localRotation = Quaternion.identity;
            fl.transform.localScale = Vector3.one;

            Renderer foundLens = null;
            foreach (Renderer r in fl.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r.name.IndexOf("Lens", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    r.sharedMaterial = lens;
                    foundLens = r;
                    continue;
                }
                Material[] src = r.sharedMaterials;
                Material[] dst = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    string n = src[i] != null ? src[i].name : "";
                    if (n.IndexOf("Brass", System.StringComparison.OrdinalIgnoreCase) >= 0) dst[i] = brass;
                    else if (n.IndexOf("Chrome", System.StringComparison.OrdinalIgnoreCase) >= 0) dst[i] = chrome;
                    else if (n.IndexOf("Lens", System.StringComparison.OrdinalIgnoreCase) >= 0) { dst[i] = lens; foundLens = r; }
                    else dst[i] = metal;
                }
                r.sharedMaterials = dst;
            }
            return foundLens;
        }

        // Fallback if FBX not yet imported
        Part(PrimitiveType.Cylinder, "FlashlightBody", handR, new Vector3(0f, 0f, 0.02f), new Vector3(90f, 0f, 0f), new Vector3(0.038f, 0.09f, 0.038f), metal);
        Part(PrimitiveType.Cylinder, "FlashlightHead", handR, new Vector3(0f, 0f, 0.11f), new Vector3(90f, 0f, 0f), new Vector3(0.062f, 0.018f, 0.062f), brass);
        GameObject lensFallback = Part(PrimitiveType.Cylinder, "FlashlightLens", handR, new Vector3(0f, 0f, 0.125f), new Vector3(90f, 0f, 0f), new Vector3(0.054f, 0.002f, 0.054f), lens);
        return lensFallback.GetComponent<Renderer>();
    }

    private static GameObject BuildFlashlightBeamCone(Transform lightMount)
    {
        Material shaftMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/LightShaft_Flashlight.mat");
        if (shaftMat == null) return null;

        // Keep volumetric cone very subtle so it adds atmospheric dust without washing out dark rooms
        if (shaftMat.HasProperty("_BaseColor"))
            shaftMat.SetColor("_BaseColor", new Color(1f, 0.93f, 0.78f, 0.045f));
        else if (shaftMat.HasProperty("_Color"))
            shaftMat.SetColor("_Color", new Color(1f, 0.93f, 0.78f, 0.045f));
        EditorUtility.SetDirty(shaftMat);

        Mesh coneMesh = EnsureBeamConeMesh();
        GameObject beam = new GameObject("FlashlightBeam");
        beam.transform.SetParent(lightMount, false);
        beam.transform.localPosition = new Vector3(0f, 0f, 0.01f);
        beam.transform.localRotation = Quaternion.identity;
        beam.AddComponent<MeshFilter>().sharedMesh = coneMesh;
        MeshRenderer mr = beam.AddComponent<MeshRenderer>();
        mr.sharedMaterial = shaftMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return beam;
    }

    private static Mesh EnsureBeamConeMesh()
    {
        const string path = "Assets/_Project/Models/Generated/FlashlightBeamCone.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        const int segs = 24;
        const float len = 3.2f;
        const float r0 = 0.032f;
        const float r1 = 0.78f;

        Vector3[] verts = new Vector3[(segs + 1) * 2];
        Vector2[] uvs = new Vector2[(segs + 1) * 2];
        int[] tris = new int[segs * 6];
        for (int i = 0; i <= segs; i++)
        {
            float u = i / (float)segs;
            float a = u * Mathf.PI * 2f;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            verts[i * 2] = new Vector3(c * r0, s * r0, 0f);
            verts[i * 2 + 1] = new Vector3(c * r1, s * r1, len);
            uvs[i * 2] = new Vector2(u, 0f);
            uvs[i * 2 + 1] = new Vector2(u, 1f);
        }
        int ti = 0;
        for (int i = 0; i < segs; i++)
        {
            int b = i * 2;
            tris[ti++] = b; tris[ti++] = b + 1; tris[ti++] = b + 3;
            tris[ti++] = b; tris[ti++] = b + 3; tris[ti++] = b + 2;
        }
        Mesh m = new Mesh { name = "FlashlightBeamCone" };
        m.vertices = verts; m.uv = uvs; m.triangles = tris;
        m.RecalculateNormals(); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    private static Material BuildSkinMaterial()
    {
        EnsureSkinTextures(out Texture2D albedo, out Texture2D normal);
        Material m = HouseBlockoutBuilder.Mat("Hands_Skin_v2", new Color(0.84f, 0.72f, 0.65f), 0.26f);
        if (albedo != null) m.SetTexture("_BaseMap", albedo);
        if (normal != null)
        {
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 0.35f);
            m.EnableKeyword("_NORMALMAP");
        }
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", 0.28f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void EnsureSkinTextures(out Texture2D albedo, out Texture2D normal)
    {
        const string albPath = "Assets/_Project/Textures/Hands_WinterSkin_Albedo.png";
        const string norPath = "Assets/_Project/Textures/Hands_WinterSkin_Normal.png";

        if (!File.Exists(albPath) || !File.Exists(norPath))
        {
            const int n = 256;
            Texture2D aTex = new Texture2D(n, n, TextureFormat.RGB24, true, false);
            Texture2D nTex = new Texture2D(n, n, TextureFormat.RGB24, true, true);
            Color[] aPx = new Color[n * n];
            float[] hField = new float[n * n];

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float pore = Mathf.PerlinNoise(u * 48f + 3.1f, v * 48f + 7.4f);
                    float fine = Mathf.PerlinNoise(u * 18f + 11.2f, v * 18f + 2.3f);
                    float blotch = Mathf.PerlinNoise(u * 6f + 19.7f, v * 6f + 5.1f);
                    float crease = Mathf.Sin(v * 26f + fine * 2.2f) * 0.5f + 0.5f;

                    // Natural cold-chilled winter skin: pale olive-peach with subtle chilly rosy mottling on joints
                    Color baseSkin = new Color(0.76f, 0.59f, 0.50f);
                    Color coldFlush = new Color(0.70f, 0.48f, 0.44f);
                    Color paleTone = new Color(0.81f, 0.67f, 0.58f);
                    Color c = Color.Lerp(baseSkin, coldFlush, Mathf.SmoothStep(0.45f, 0.85f, blotch) * 0.45f);
                    c = Color.Lerp(c, paleTone, (fine - 0.5f) * 0.25f);
                    c *= 0.92f + pore * 0.10f;
                    aPx[y * n + x] = c;
                    hField[y * n + x] = pore * 0.55f + fine * 0.30f + crease * 0.15f;
                }
            }
            aTex.SetPixels(aPx); aTex.Apply();
            File.WriteAllBytes(albPath, aTex.EncodeToPNG());
            Object.DestroyImmediate(aTex);

            Color[] nPx = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int xm = (x - 1 + n) % n, xp = (x + 1) % n;
                    int ym = (y - 1 + n) % n, yp = (y + 1) % n;
                    float dx = (hField[y * n + xp] - hField[y * n + xm]) * 1.4f;
                    float dy = (hField[yp * n + x] - hField[ym * n + x]) * 1.4f;
                    Vector3 nv = new Vector3(-dx, -dy, 1f).normalized;
                    nPx[y * n + x] = new Color(nv.x * 0.5f + 0.5f, nv.y * 0.5f + 0.5f, nv.z * 0.5f + 0.5f, 1f);
                }
            }
            nTex.SetPixels(nPx); nTex.Apply();
            File.WriteAllBytes(norPath, nTex.EncodeToPNG());
            Object.DestroyImmediate(nTex);

            AssetDatabase.ImportAsset(albPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(norPath, ImportAssetOptions.ForceUpdate);
            TextureImporter tiA = AssetImporter.GetAtPath(albPath) as TextureImporter;
            if (tiA != null) { tiA.sRGBTexture = true; tiA.wrapMode = TextureWrapMode.Repeat; tiA.SaveAndReimport(); }
            TextureImporter tiN = AssetImporter.GetAtPath(norPath) as TextureImporter;
            if (tiN != null) { tiN.textureType = TextureImporterType.NormalMap; tiN.wrapMode = TextureWrapMode.Repeat; tiN.SaveAndReimport(); }
        }

        albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albPath);
        normal = AssetDatabase.LoadAssetAtPath<Texture2D>(norPath);
    }

    private static Material BuildSleeveMaterial()
    {
        Material m = HouseBlockoutBuilder.Mat("Hands_Sleeve", new Color(0.24f, 0.22f, 0.20f), 0.08f);
        Texture2D col = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/AmbientCG/Fabric030/Fabric030_2K-JPG_Color.jpg");
        Texture2D nor = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/AmbientCG/Fabric030/Fabric030_2K-JPG_NormalGL.jpg");
        if (col != null) { m.SetTexture("_BaseMap", col); m.SetTextureScale("_BaseMap", new Vector2(2.5f, 2.5f)); }
        if (nor != null)
        {
            TextureImporter ti = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(nor)) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
            m.SetTexture("_BumpMap", nor);
            m.SetTextureScale("_BumpMap", new Vector2(2.5f, 2.5f));
            m.SetFloat("_BumpScale", 1.15f);
            m.EnableKeyword("_NORMALMAP");
        }
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", 0.08f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material BuildFlashlightMetalMaterial()
    {
        Material m = HouseBlockoutBuilder.Mat("Hands_Flashlight", new Color(0.20f, 0.21f, 0.23f), 0.44f);
        Texture2D col = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/AmbientCG/Metal046A/Metal046A_2K-JPG_Color.jpg");
        Texture2D nor = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/AmbientCG/Metal046A/Metal046A_2K-JPG_NormalGL.jpg");
        if (col != null) { m.SetTexture("_BaseMap", col); m.SetTextureScale("_BaseMap", new Vector2(2f, 2f)); }
        if (nor != null)
        {
            TextureImporter ti = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(nor)) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
            m.SetTexture("_BumpMap", nor);
            m.SetFloat("_BumpScale", 0.7f);
            m.EnableKeyword("_NORMALMAP");
        }
        m.SetFloat("_Metallic", 0.78f);
        m.SetFloat("_Smoothness", 0.42f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material BuildBrassMaterial()
    {
        Material m = HouseBlockoutBuilder.Mat("Hands_FlashlightBrass", new Color(0.58f, 0.44f, 0.20f), 0.52f);
        m.SetFloat("_Metallic", 0.86f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material BuildChromeMaterial()
    {
        Material m = HouseBlockoutBuilder.Mat("Hands_FlashlightChrome", new Color(0.86f, 0.88f, 0.90f), 0.88f);
        m.SetFloat("_Metallic", 0.96f);
        EditorUtility.SetDirty(m);
        return m;
    }
}
