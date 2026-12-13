using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only tool that (re)builds the gray-box village house geometry, doors, materials and demo
/// data assets in the open scene. Kept in the repo so the blockout is reproducible.
/// Menu: Zemheri / Build / House Blockout (geometry + doors).
/// </summary>
public static class HouseBlockoutBuilder
{
    private const string MatDir = "Assets/_Project/Materials/";
    private const string NoteDir = "Assets/_Project/ScriptableObjects/Notes/";
    private const string ItemDir = "Assets/_Project/ScriptableObjects/Items/";

    private const float WallHeight = 2.6f;
    private const float WallThickness = 0.2f;
    private const float DoorWidth = 1.0f;
    private const float DoorHeight = 2.1f;

    [MenuItem("Zemheri/Build/House Blockout")]
    public static void Build()
    {
        HouseScaler.Unflatten();
        EnsureFolder("Assets/_Project/Materials");
        EnsureFolder("Assets/_Project/ScriptableObjects");
        EnsureFolder("Assets/_Project/ScriptableObjects/Notes");
        EnsureFolder("Assets/_Project/ScriptableObjects/Items");

        Material wallM = MatTex("Blockout_Wall", "worn_plaster_wall", 2f, new Color(0.8f, 0.78f, 0.74f), 0.1f);
        Material floorM = MatTex("Blockout_Floor", "old_wooden_floor_02", 2f, new Color(0.7f, 0.68f, 0.65f), 0.2f);
        Material ceilM = MatTex("Blockout_Ceiling", "weathered_planks", 2f, new Color(0.55f, 0.52f, 0.5f), 0.1f);
        Material doorM = MatTex("Blockout_Door", "dark_wood", 1f, new Color(0.85f, 0.8f, 0.75f), 0.15f);
        MatTex("Blockout_Furniture", "wood_table_worn", 1f, new Color(0.8f, 0.76f, 0.7f), 0.15f);
        Mat("Blockout_Stove", new Color(0.1f, 0.1f, 0.11f), 0.3f);
        Mat("Blockout_Paper", new Color(0.8f, 0.75f, 0.6f), 0.05f);
        Mat("Blockout_Key", new Color(0.8f, 0.65f, 0.2f), 0.6f);
        Mat("Blockout_Comb", new Color(0.45f, 0.45f, 0.5f), 0.5f);

        MakeNote("Note_Journal_01", "#note.journal01.title", "#note.journal01.body");
        MakeNote("Note_TornPage_01", "#note.torn01.title", "#note.torn01.body");
        ItemData keyItem = MakeItem("Item_PantryKey", "#item.pantry_key", "#item.pantry_key.desc");
        MakeItem("Item_WoolComb", "#item.comb", "#item.comb.desc");
        AssetDatabase.SaveAssets();

        DestroyIfExists("Blockout");
        DestroyIfExists("Doors");
        GameObject blockout = new GameObject("Blockout");
        GameObject doorsRoot = new GameObject("Doors");

        // Exterior walls
        Wall(blockout, true, 0f, 0f, 12f, new[] { 3f, 11f }, wallM);
        Wall(blockout, true, 11f, 0f, 12f, new float[0], wallM);
        Wall(blockout, false, 0f, 0f, 11f, new[] { 6f }, wallM);                // west wall: yard door at the corridor end
        Wall(blockout, false, 12f, 0f, 11f, new float[0], wallM);
        // Interior walls
        Wall(blockout, false, 6f, 0f, 5f, new[] { 2.5f }, wallM);              // living | kitchen
        Wall(blockout, true, 5f, 0f, 12f, new[] { 3f, 9f }, wallM);            // rooms | corridor
        Wall(blockout, true, 7f, 0f, 12f, new[] { 2.5f, 6.75f, 10.25f }, wallM);
        Wall(blockout, false, 5f, 7f, 11f, new float[0], wallM);               // bedroom | pantry
        Wall(blockout, false, 8.5f, 7f, 11f, new float[0], wallM);             // pantry | grandfather's room

        Box("Floor", new Vector3(6f, -0.1f, 5.5f), new Vector3(12.4f, 0.2f, 11.4f), floorM, blockout.transform).isStatic = true;
        Box("Ceiling", new Vector3(6f, 2.7f, 5.5f), new Vector3(12.4f, 0.2f, 11.4f), ceilM, blockout.transform).isStatic = true;

        MakeDoor(doorsRoot, doorM, "Door_Front", 0f, 3f, true, null, "#ui.locked");
        MakeDoor(doorsRoot, doorM, "Door_Bedroom", 7f, 2.5f, false, null, "#ui.locked");
        MakeDoor(doorsRoot, doorM, "Door_Pantry", 7f, 6.75f, true, keyItem, "#ui.locked_key");
        MakeDoor(doorsRoot, doorM, "Door_Grandfather", 7f, 10.25f, false, null, "#ui.locked");
        MakeDoor(doorsRoot, doorM, "Door_Barn", 0f, 11f, false, null, "#ui.locked");
        MakeDoorZ(doorsRoot, doorM, "Door_Yard", 0f, 6f);

        HouseScaler.Flatten(false);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[Zemheri] House blockout built.");
    }

    // ---------- helpers ----------

    public static void SetArray(UnityEngine.Object target, string prop, UnityEngine.Object[] items)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty sp = so.FindProperty(prop);
        if (sp == null) { Debug.LogError("No property " + prop); return; }
        sp.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) sp.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        so.ApplyModifiedProperties();
    }

    public static void SetProp(UnityEngine.Object target, string prop, object val)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty sp = so.FindProperty(prop);
        if (sp == null) { Debug.LogError("No property " + prop + " on " + target.GetType().Name); return; }
        if (val is string) sp.stringValue = (string)val;
        else if (val is bool) sp.boolValue = (bool)val;
        else if (val is float) sp.floatValue = (float)val;
        else if (val is int) sp.intValue = (int)val;
        else if (val is Vector3) sp.vector3Value = (Vector3)val;
        else if (val == null || val is UnityEngine.Object) sp.objectReferenceValue = (UnityEngine.Object)val;
        so.ApplyModifiedProperties();
    }

    public static Material Mat(string name, Color c, float smooth)
    {
        string path = MatDir + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    public static Material LoadMat(string name) => AssetDatabase.LoadAssetAtPath<Material>(MatDir + name + ".mat");

    public static NoteData MakeNote(string file, string title, string body)
    {
        string path = NoteDir + file + ".asset";
        NoteData n = AssetDatabase.LoadAssetAtPath<NoteData>(path);
        if (n == null) { n = ScriptableObject.CreateInstance<NoteData>(); AssetDatabase.CreateAsset(n, path); }
        SetProp(n, "_title", title);
        SetProp(n, "_body", body);
        return n;
    }

    public static ItemData MakeItem(string file, string display, string desc)
    {
        string path = ItemDir + file + ".asset";
        ItemData it = AssetDatabase.LoadAssetAtPath<ItemData>(path);
        if (it == null) { it = ScriptableObject.CreateInstance<ItemData>(); AssetDatabase.CreateAsset(it, path); }
        SetProp(it, "_id", file);
        SetProp(it, "_displayName", display);
        SetProp(it, "_description", desc);
        return it;
    }

    // Meters covered by one texture tile (walls, floor and ceiling use big tiles; everything else 1 m).
    public static float TileFor(string matName)
    {
        switch (matName)
        {
            case "Blockout_Wall":
            case "Blockout_Floor":
            case "Blockout_Ceiling":
                return 2f;
            default:
                return 1f;
        }
    }

    private const string GenMeshDir = "Assets/_Project/Models/Generated/";

    /// <summary>URP Lit material using a Poly Haven texture set (diffuse + GL normal map).</summary>
    public static Material MatTex(string name, string texId, float tileMeters, Color tint, float smooth)
    {
        string dir = "Assets/ThirdParty/PolyHaven/" + texId + "/";
        Texture2D diff = ImportTexture(dir + texId + "_diff_2k.jpg", false);
        Texture2D nor = ImportTexture(dir + texId + "_nor_2k.jpg", true);
        Material m = Mat(name, tint, smooth);
        m.SetTexture("_BaseMap", diff);
        m.SetTexture("_BumpMap", nor);
        m.SetFloat("_BumpScale", 1f);
        m.EnableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(m);
        return m;
    }

    public static Texture2D ImportTexture(string path, bool normal)
    {
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogError("Texture missing: " + path); return null; }
        bool changed = false;
        TextureImporterType want = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (ti.textureType != want) { ti.textureType = want; changed = true; }
        if (ti.anisoLevel != 8) { ti.anisoLevel = 8; changed = true; }
        if (changed) ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>
    /// Cube of an exact size with UVs measured in meters (so textures keep a constant scale on any
    /// box). Meshes are cached as assets by size/tile so the scene references persistent meshes.
    /// </summary>
    public static Mesh BoxMesh(Vector3 size, float tile)
    {
        string key = string.Format(CultureInfo.InvariantCulture, "Box_{0:0.###}_{1:0.###}_{2:0.###}_t{3:0.###}", size.x, size.y, size.z, tile).Replace('.', 'p');
        EnsureFolder("Assets/_Project/Models");
        EnsureFolder("Assets/_Project/Models/Generated");
        string path = GenMeshDir + key + ".asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        Mesh src = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        Vector3[] v = src.vertices;
        Vector3[] n = src.normals;
        Vector2[] uv = new Vector2[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 p = new Vector3(v[i].x * size.x, v[i].y * size.y, v[i].z * size.z);
            Vector3 an = new Vector3(Mathf.Abs(n[i].x), Mathf.Abs(n[i].y), Mathf.Abs(n[i].z));
            Vector2 t = an.x > 0.5f ? new Vector2(p.z, p.y) : (an.y > 0.5f ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y));
            uv[i] = t / tile;
            v[i] = p;
        }
        Mesh m = new Mesh();
        m.name = key;
        m.vertices = v;
        m.normals = n;
        m.tangents = src.tangents;
        m.uv = uv;
        m.triangles = src.triangles;
        m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    public static GameObject Box(string name, Vector3 pos, Vector3 size, Material mat, Transform parent)
    {
        float tile = mat != null ? TileFor(mat.name) : 1f;
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.GetComponent<MeshFilter>().sharedMesh = BoxMesh(size, tile);
        BoxCollider bc = g.GetComponent<BoxCollider>();
        bc.size = size;
        bc.center = Vector3.zero;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return g;
    }

    public static void Wall(GameObject root, bool alongX, float fixedC, float a, float b, float[] gaps, Material mat)
    {
        List<float> gs = new List<float>(gaps);
        gs.Sort();
        float cur = a;
        int idx = 0;
        foreach (float g in gs)
        {
            Segment(root, alongX, fixedC, cur, g - DoorWidth * 0.5f, mat, ref idx);
            float lh = WallHeight - DoorHeight;
            Vector3 lp = alongX ? new Vector3(g, DoorHeight + lh * 0.5f, fixedC) : new Vector3(fixedC, DoorHeight + lh * 0.5f, g);
            Vector3 ls = alongX ? new Vector3(DoorWidth, lh, WallThickness) : new Vector3(WallThickness, lh, DoorWidth);
            Box("Lintel_" + (idx++), lp, ls, mat, root.transform).isStatic = true;
            cur = g + DoorWidth * 0.5f;
        }
        Segment(root, alongX, fixedC, cur, b, mat, ref idx);
    }

    public static void Segment(GameObject root, bool alongX, float fixedC, float s, float e, Material mat, ref int idx)
    {
        if (e - s < 0.01f) return;
        float mid = (s + e) * 0.5f, len = e - s;
        Vector3 pos = alongX ? new Vector3(mid, WallHeight * 0.5f, fixedC) : new Vector3(fixedC, WallHeight * 0.5f, mid);
        Vector3 size = alongX ? new Vector3(len, WallHeight, WallThickness) : new Vector3(WallThickness, WallHeight, len);
        Box("Wall_" + (alongX ? "X" : "Z") + fixedC + "_" + (idx++), pos, size, mat, root.transform).isStatic = true;
    }

    // Door in a wall running along X: hinge sits half a door width before the gap centre.
    public static void MakeDoor(GameObject root, Material mat, string name, float z, float gapX, bool locked, ItemData key, string lockedPrompt)
    {
        GameObject pivot = new GameObject(name);
        pivot.transform.SetParent(root.transform, false);
        pivot.transform.position = new Vector3(gapX - 0.5f, 0f, z);
        Box("Mesh", new Vector3(0.47f, DoorHeight * 0.5f, 0f), new Vector3(0.94f, DoorHeight, 0.06f), mat, pivot.transform);
        Door d = pivot.AddComponent<Door>();
        SetProp(d, "_locked", locked);
        SetProp(d, "_requiredKey", key);
        SetProp(d, "_lockedPrompt", lockedPrompt);
    }

    // Door in a wall running along Z (hinge sits half a door width before the gap centre, door swings about world Y).
    public static void MakeDoorZ(GameObject root, Material mat, string name, float x, float gapZ)
    {
        GameObject pivot = new GameObject(name);
        pivot.transform.SetParent(root.transform, false);
        pivot.transform.position = new Vector3(x, 0f, gapZ - 0.5f);
        pivot.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
        Box("Mesh", new Vector3(0.47f, DoorHeight * 0.5f, 0f), new Vector3(0.94f, DoorHeight, 0.06f), mat, pivot.transform);
        Door d = pivot.AddComponent<Door>();
        SetProp(d, "_locked", false);
        SetProp(d, "_lockedPrompt", "#ui.locked");
    }

    public static void DestroyIfExists(string name)
    {
        GameObject g = GameObject.Find(name);
        if (g != null) UnityEngine.Object.DestroyImmediate(g);
    }

    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace("\\", "/");
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
