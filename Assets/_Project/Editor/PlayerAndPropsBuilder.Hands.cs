using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// First-person natural anatomical hands (posed MIT WebXR hand base, baked winter skin, knitted wool cuff and coat
/// sleeve; see HandDetailBuilder) and detailed vintage 1980s metal flashlight rig for PlayerAndPropsBuilder.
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
        Material sleeve = BuildSleeveMaterial();
        Material cuffWool = BuildCuffMaterial("Hands_Cuff", Color.white);
        Material cuffEdge = BuildCuffMaterial("Hands_CuffEdge", new Color(0.84f, 0.83f, 0.82f));   // rolled edge, grubbier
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
        BuildNaturalArm(r.transform, sleeve, cuffWool, cuffEdge, true);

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
        BuildNaturalArm(l.transform, sleeve, cuffWool, cuffEdge, false);
    }

    private static void BuildNaturalArm(Transform hand, Material sleeve, Material cuffWool, Material cuffEdge, bool isRight)
    {
        string path = "Assets/_Project/Models/" + (isRight ? "Hand_R" : "Hand_L") + ".fbx";
        HandDetailBuilder.PrepareModel(path);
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

        Mesh mesh = HandDetailBuilder.FitHandMesh(model, isRight);
        Material skin = BuildSkinMaterial(mesh, isRight);   // one bake per hand: the textures follow its mesh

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

        // After the loop above, so that the cuff keeps its own materials.
        HandDetailBuilder.BuildCuff(model, mesh, isRight, cuffWool, cuffEdge);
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

    private static Material BuildSkinMaterial(Mesh mesh, bool isRight)
    {
        // Colour and smoothness (alpha) come from the baked maps, so the tint stays white.
        Material m = HouseBlockoutBuilder.Mat(isRight ? "Hands_Skin_v2" : "Hands_Skin_L", Color.white, 1f);
        HandDetailBuilder.ApplySkin(m, mesh, isRight);
        return m;
    }

    private static Material BuildSleeveMaterial()
    {
        // Worn dark canvas and wool. Sleeve uv: u 0..2 round the arm, v 2.6 per metre along it,
        // so these keep the weave about square; 2 * tiling.x must stay a whole number.
        Vector2 tiling = new Vector2(1.5f, 4.1f);
        Color32 coat = new Color32(74, 68, 60, 255);   // wanted average of texture x colour

        Material m = HouseBlockoutBuilder.Mat("Hands_Sleeve", Color.white, 0.12f);
        Texture2D col = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/AmbientCG/Fabric030/Fabric030_2K-JPG_Color.jpg");
        Texture2D nor = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/AmbientCG/Fabric030/Fabric030_2K-JPG_NormalGL.jpg");
        m.SetColor("_BaseColor", HandDetailBuilder.TintFor(col, coat));
        if (col != null) m.SetTexture("_BaseMap", col);
        m.SetTextureScale("_BaseMap", tiling);   // URP Lit samples the normal map with the same uv
        if (nor != null)
        {
            TextureImporter ti = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(nor)) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
            m.SetTexture("_BumpMap", nor);
            m.SetFloat("_BumpScale", 1.2f);
            m.EnableKeyword("_NORMALMAP");
        }
        m.SetFloat("_Metallic", 0f);
        HandDetailBuilder.ApplyFolds(m, tiling);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material BuildCuffMaterial(string name, Color tint)
    {
        Material m = HouseBlockoutBuilder.Mat(name, tint, 0.07f);
        HandDetailBuilder.ApplyWool(m);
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
