using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the hand mirror: the MirrorOnly layer, the shaving-mirror model (held in the left hand and lying face
/// down on the kitchen table), its item data, and the HandMirror component on the player. Re-runnable.
/// Run after "Player, Props and HUD". Menu: Zemheri/Build/Hand Mirror.
/// </summary>
public static class HandMirrorBuilder
{
    private const string RootName = "HandMirrorProps";
    private const string PickupName = "Pickup_HandMirror";
    private const string HeldName = "HandMirror_Held";
    private const string MaterialDir = "Assets/_Project/Materials/";
    private const string MeshDir = "Assets/_Project/Models/Generated/";
    private const string FogTexturePath = "Assets/_Project/Textures/HandMirror_Fog.png";

    // Model dimensions in metres. Glass is 3:4 like the render texture. Local -Z is the glass side, -Y the handle.
    private const float GlassWidth = 0.12f;
    private const float GlassHeight = 0.16f;
    private const float CornerRadius = 0.038f;
    private const float RimWidth = 0.008f;
    private const float RimDepth = 0.012f;
    private const float GripY = -(GlassHeight * 0.5f + RimWidth + 0.055f);   // middle of the handle

    private sealed class Parts
    {
        public Mesh Glass, Rim, Back;
        public Material GlassMat, FogMat, Metal, Handle;
    }

    [MenuItem("Zemheri/Build/Hand Mirror")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Zemheri] Stop Play mode first."); return; }

        GameObject player = GameObject.Find("Player");
        HandsRig hands = player != null ? player.GetComponent<HandsRig>() : null;
        if (hands == null) { Debug.LogWarning("[Zemheri] Build 'Player, Props and HUD' first."); return; }

        int layer = EnsureMirrorLayer();
        if (layer < 0) return;
        HideFromMainCamera(layer);

        Parts parts = BuildParts();
        ItemData item = HouseBlockoutBuilder.MakeItem("Item_HandMirror", "#item.hand_mirror", "#item.hand_mirror.desc");
        AddToCatalog(player.GetComponent<Inventory>(), item);
        BuildPlayerSide(player, hands, parts);

        HouseScaler.Unflatten();
        BuildPickup(item, parts);
        HouseScaler.Flatten(false);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Hand mirror built (layer " + layer + ", pickup on Kitchen_Table).");
    }

    /// <summary>Returns the MirrorOnly layer index, creating it in the Tag Manager if needed; -1 when no slot is free.</summary>
    public static int EnsureMirrorLayer()
    {
        int existing = LayerMask.NameToLayer(HandMirror.LayerName);
        if (existing >= 0) return existing;

        Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets == null || assets.Length == 0) { Debug.LogError("[Zemheri] TagManager not found."); return -1; }
        SerializedObject tags = new SerializedObject(assets[0]);
        SerializedProperty layers = tags.FindProperty("layers");
        for (int i = 8; i < layers.arraySize; i++)
        {
            SerializedProperty slot = layers.GetArrayElementAtIndex(i);
            if (!string.IsNullOrEmpty(slot.stringValue)) continue;
            slot.stringValue = HandMirror.LayerName;
            tags.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return i;
        }
        Debug.LogError("[Zemheri] No free layer for " + HandMirror.LayerName + ".");
        return -1;
    }

    private static void HideFromMainCamera(int layer)
    {
        GameObject camGo = GameObject.Find("Main Camera");
        Camera cam = camGo != null ? camGo.GetComponent<Camera>() : null;
        if (cam == null) { Debug.LogWarning("[Zemheri] No Main Camera to hide the mirror layer from."); return; }
        cam.cullingMask &= ~(1 << layer);
        EditorUtility.SetDirty(cam);
    }

    private static void AddToCatalog(Inventory inventory, ItemData item)
    {
        if (inventory == null) return;
        SerializedObject so = new SerializedObject(inventory);
        SerializedProperty catalog = so.FindProperty("_catalog");
        for (int i = 0; i < catalog.arraySize; i++)
            if (catalog.GetArrayElementAtIndex(i).objectReferenceValue == item) return;
        catalog.arraySize++;
        catalog.GetArrayElementAtIndex(catalog.arraySize - 1).objectReferenceValue = item;
        so.ApplyModifiedProperties();
    }

    // ---------- Player ----------

    private static void BuildPlayerSide(GameObject player, HandsRig hands, Parts parts)
    {
        SerializedObject rig = new SerializedObject(hands);
        Transform handsRoot = rig.FindProperty("_hands").objectReferenceValue as Transform;
        Transform handL = handsRoot != null ? handsRoot.Find("Hand_L") : null;
        if (handL == null) { Debug.LogError("[Zemheri] Player has no Hand_L; rebuild 'Player, Props and HUD'."); return; }

        Transform old = handL.Find(HeldName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject held = BuildModel(HeldName, handL, parts, out Renderer glass);

        // Place the mirror so that, with the hand in its mirror pose, the handle sits in the grip and the glass
        // faces the eye. Everything here is in the space of the hands rig, which is camera space.
        Vector3 grip = rig.FindProperty("_mirrorPosePosition").vector3Value;
        Quaternion handRot = Quaternion.Euler(rig.FindProperty("_mirrorPoseEuler").vector3Value);
        Vector3 gripToCentre = new Vector3(0f, -GripY, 0f);
        Quaternion facing = Quaternion.LookRotation((grip + gripToCentre).normalized, Vector3.up);
        Vector3 centre = grip + facing * gripToCentre;
        Quaternion toHand = Quaternion.Inverse(handRot);
        held.transform.localPosition = toHand * (centre - grip);
        held.transform.localRotation = toHand * facing;
        held.SetActive(false);

        HandMirror mirror = player.GetComponent<HandMirror>();
        if (mirror == null) mirror = player.AddComponent<HandMirror>();
        HouseBlockoutBuilder.SetProp(mirror, "_input", player.GetComponent<PlayerInputReader>());
        HouseBlockoutBuilder.SetProp(mirror, "_controller", player.GetComponent<FirstPersonController>());
        HouseBlockoutBuilder.SetProp(mirror, "_hands", hands);
        HouseBlockoutBuilder.SetProp(mirror, "_flashlight", player.GetComponentInChildren<Flashlight>(true));
        HouseBlockoutBuilder.SetProp(mirror, "_heldModel", held);
        HouseBlockoutBuilder.SetProp(mirror, "_glassRenderer", glass);
    }

    // ---------- Pickup on the kitchen table (unscaled layout) ----------

    private static void BuildPickup(ItemData item, Parts parts)
    {
        GameObject old = GameObject.Find(RootName);
        if (old != null) Object.DestroyImmediate(old);
        Physics.SyncTransforms();

        Vector3 pos = new Vector3(8.68f, 0.8f, 1.9f);
        GameObject table = GameObject.Find("Kitchen_Table");
        Collider top = table != null ? table.GetComponent<Collider>() : null;
        if (top != null) pos = new Vector3(top.bounds.center.x - 0.22f, top.bounds.max.y, top.bounds.center.z - 0.36f);
        else Debug.LogWarning("[Zemheri] Kitchen_Table not found; mirror placed at its default spot.");

        GameObject root = new GameObject(RootName);
        GameObject pickup = new GameObject(PickupName);
        pickup.transform.SetParent(root.transform, false);
        pickup.transform.position = pos;
        pickup.transform.rotation = Quaternion.Euler(0f, 24f, 0f);

        // The house root scales props up; counter it so the mirror is the same size on the table and in the hand.
        float unscale = 1f / HouseScaler.Factor;
        GameObject model = BuildModel("Model", pickup.transform, parts, out _);
        model.transform.localScale = Vector3.one * unscale;
        model.transform.localPosition = new Vector3(0f, RimDepth * 0.5f * unscale + 0.001f, 0f);
        model.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // glass down, handle away

        BoxCollider box = pickup.AddComponent<BoxCollider>();   // a little generous, so it is easy to aim at
        box.center = new Vector3(0f, 0.018f, 0.05f);
        box.size = new Vector3(0.15f, 0.036f, 0.26f);

        PickupItem pi = pickup.AddComponent<PickupItem>();
        HouseBlockoutBuilder.SetProp(pi, "_item", item);
    }

    // ---------- Model ----------

    private static GameObject BuildModel(string name, Transform parent, Parts parts, out Renderer glass)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        Transform t = root.transform;

        glass = MeshPart("Glass", t, parts.Glass, parts.GlassMat, Vector3.zero);
        MeshPart("Fog", t, parts.Glass, parts.FogMat, new Vector3(0f, 0f, -0.0012f));
        MeshPart("Rim", t, parts.Rim, parts.Metal, Vector3.zero);
        MeshPart("Back", t, parts.Back, parts.Metal, Vector3.zero);

        float bottom = -(GlassHeight * 0.5f + RimWidth);
        PlayerAndPropsBuilder.Part(PrimitiveType.Cylinder, "Neck", t, new Vector3(0f, bottom - 0.008f, 0f), Vector3.zero, new Vector3(0.011f, 0.01f, 0.011f), parts.Metal);
        PlayerAndPropsBuilder.Part(PrimitiveType.Cylinder, "Handle", t, new Vector3(0f, GripY, 0f), Vector3.zero, new Vector3(0.019f, 0.04f, 0.015f), parts.Handle);
        PlayerAndPropsBuilder.Part(PrimitiveType.Sphere, "Knob", t, new Vector3(0f, GripY - 0.043f, 0f), Vector3.zero, new Vector3(0.022f, 0.016f, 0.018f), parts.Metal);
        return root;
    }

    private static Renderer MeshPart(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return r;
    }

    private static Parts BuildParts()
    {
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models/Generated");

        Vector2[] inner = Outline(GlassWidth, GlassHeight, CornerRadius);
        Vector2[] outer = Outline(GlassWidth + RimWidth * 2f, GlassHeight + RimWidth * 2f, CornerRadius + RimWidth);

        Material metal = HouseBlockoutBuilder.Mat("HandMirror_Metal", new Color(0.46f, 0.45f, 0.43f), 0.55f);
        metal.SetFloat("_Metallic", 0.82f);
        EditorUtility.SetDirty(metal);

        return new Parts
        {
            Glass = Cap("HandMirror_Glass", inner, 0f, true),
            Rim = Rim("HandMirror_Rim", inner, outer),
            Back = Cap("HandMirror_Back", outer, RimDepth * 0.5f, false),
            Metal = metal,
            Handle = HouseBlockoutBuilder.Mat("HandMirror_Handle", new Color(0.17f, 0.10f, 0.06f), 0.35f),
            GlassMat = BuildGlassMaterial(),
            FogMat = BuildTarnishMaterial(),
        };
    }

    // Rounded rectangle, counter-clockwise as seen from the glass side.
    private static Vector2[] Outline(float width, float height, float radius)
    {
        const int segments = 8;
        Vector2[] points = new Vector2[(segments + 1) * 4];
        float x = width * 0.5f - radius, y = height * 0.5f - radius;
        Vector2[] centres = { new Vector2(x, y), new Vector2(-x, y), new Vector2(-x, -y), new Vector2(x, -y) };
        for (int c = 0; c < 4; c++)
            for (int i = 0; i <= segments; i++)
            {
                float a = (c + i / (float)segments) * Mathf.PI * 0.5f;
                points[c * (segments + 1) + i] = centres[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            }
        return points;
    }

    // Flat face at depth z, facing -Z (front) or +Z. UVs cover the glass rectangle 0..1.
    private static Mesh Cap(string name, Vector2[] outline, float z, bool front)
    {
        int n = outline.Length;
        List<Vector3> v = new List<Vector3> { new Vector3(0f, 0f, z) };
        List<Vector2> uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
        List<int> tris = new List<int>();
        for (int i = 0; i < n; i++)
        {
            v.Add(new Vector3(outline[i].x, outline[i].y, z));
            uv.Add(new Vector2(outline[i].x / GlassWidth + 0.5f, outline[i].y / GlassHeight + 0.5f));
            int a = 1 + i, b = 1 + (i + 1) % n;
            tris.Add(0);
            tris.Add(front ? b : a);
            tris.Add(front ? a : b);
        }
        return SaveMesh(name, v, uv, tris);
    }

    // Front ring, outer wall and the lip around the recessed glass.
    private static Mesh Rim(string name, Vector2[] inner, Vector2[] outer)
    {
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tris = new List<int>();
        float f = -RimDepth * 0.5f, b = RimDepth * 0.5f;

        // Corners go clockwise as seen from the side the face points to.
        void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
        {
            int s = v.Count;
            v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
            uv.Add(Vector2.zero); uv.Add(Vector2.up); uv.Add(Vector2.one); uv.Add(Vector2.right);
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
        }

        Vector3 At(Vector2 p, float z) => new Vector3(p.x, p.y, z);

        for (int i = 0; i < inner.Length; i++)
        {
            int j = (i + 1) % inner.Length;
            Quad(At(inner[i], f), At(inner[j], f), At(outer[j], f), At(outer[i], f));
            Quad(At(outer[i], f), At(outer[j], f), At(outer[j], b), At(outer[i], b));
            Quad(At(inner[i], 0f), At(inner[j], 0f), At(inner[j], f), At(inner[i], f));
        }
        return SaveMesh(name, v, uv, tris);
    }

    private static Mesh SaveMesh(string name, List<Vector3> v, List<Vector2> uv, List<int> tris)
    {
        string path = MeshDir + name + ".asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool create = mesh == null;
        if (create) mesh = new Mesh();
        else mesh.Clear();
        mesh.name = name;
        mesh.SetVertices(v);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        if (create) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // ---------- Materials ----------

    private static Material UnlitMaterial(string name)
    {
        string path = MaterialDir + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, path);
        }
        return m;
    }

    // HandMirror copies this at runtime and puts the live picture into it; the colour is the old glass tint.
    private static Material BuildGlassMaterial()
    {
        Material m = UnlitMaterial("HandMirror_Glass");
        m.SetColor("_BaseColor", new Color(0.82f, 0.85f, 0.88f, 1f));
        EditorUtility.SetDirty(m);
        return m;
    }

    // Dark tarnish along the rim only. The glass itself stays clear: rule five says that a mirror which does not
    // mist over is telling you something, so no permanent haze may sit on this one. (The part and asset keep the
    // name "Fog": MenuDioramaBuilder looks for it.)
    private static Material BuildTarnishMaterial()
    {
        const int w = 192, h = 256;
        const float reach = 0.013f;   // metres the tarnish creeps in from the rim
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color[] px = new Color[w * h];
        Color tarnish = new Color(0.04f, 0.045f, 0.05f);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1), v = y / (float)(h - 1);
                float noise = Mathf.PerlinNoise(u * 7f + 2.7f, v * 9f + 5.3f);
                float fine = Mathf.PerlinNoise(u * 31f + 8.1f, v * 41f + 1.9f);
                // Distance in from the rounded outline of the glass, so the corners tarnish like the sides.
                float qx = Mathf.Abs(u - 0.5f) * GlassWidth - (GlassWidth * 0.5f - CornerRadius);
                float qy = Mathf.Abs(v - 0.5f) * GlassHeight - (GlassHeight * 0.5f - CornerRadius);
                float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                float inside = CornerRadius - Mathf.Sqrt(ox * ox + oy * oy) - Mathf.Min(Mathf.Max(qx, qy), 0f);
                float rot = (1f - Mathf.InverseLerp(0f, reach, inside + (noise - 0.5f) * 0.008f)) * (0.6f + noise * 0.35f);
                // A few specks of lost silvering, only close to the rim.
                float speck = Mathf.InverseLerp(0.66f, 0.8f, fine) * (1f - Mathf.InverseLerp(reach, reach * 1.8f, inside)) * 0.6f;
                Color c = tarnish;
                c.a = Mathf.Clamp01(Mathf.Max(rot, speck));
                px[y * w + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(FogTexturePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(FogTexturePath, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(FogTexturePath) as TextureImporter;
        if (importer != null)
        {
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        Material m = UnlitMaterial("HandMirror_Fog");
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FogTexturePath));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent + 1;
        EditorUtility.SetDirty(m);
        return m;
    }
}
