using System.Globalization;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Shared material, mesh, ScriptableObject, and SerializedProperty helpers for HouseBlockoutBuilder
/// and other scene builders.
/// </summary>
public static partial class HouseBlockoutBuilder
{
    private const string MatDir = "Assets/_Project/Materials/";
    private const string NoteDir = "Assets/_Project/ScriptableObjects/Notes/";
    private const string ItemDir = "Assets/_Project/ScriptableObjects/Items/";
    private const string GenMeshDir = "Assets/_Project/Models/Generated/";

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
            case "Barn_Boards":
                return 2f;
            default:
                return 1f;
        }
    }

    // Woods scanned as one surface with the grain across the picture: on a box it has to follow the longer side of each face.
    private static bool GrainAlongU(string matName) => matName == "Blockout_Door" || matName == "Blockout_Furniture" || matName == "Mystery_Wood";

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
    public static Mesh BoxMesh(Vector3 size, float tile, bool grain = false)
    {
        string key = string.Format(CultureInfo.InvariantCulture, "Box_{0:0.###}_{1:0.###}_{2:0.###}_t{3:0.###}", size.x, size.y, size.z, tile).Replace('.', 'p') + (grain ? "_g" : string.Empty);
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
            int across = an.x > 0.5f ? 2 : 0, up = an.y > 0.5f ? 2 : 1;
            Vector2 t = grain && size[up] > size[across] ? new Vector2(p[up], p[across]) : new Vector2(p[across], p[up]);
            uv[i] = t / tile;
            v[i] = p;
        }
        return SaveBox(src, key, path, v, uv);
    }

    private static Mesh SaveBox(Mesh src, string key, string path, Vector3[] v, Vector2[] uv)
    {
        Mesh m = new Mesh();
        m.name = key;
        m.vertices = v;
        m.normals = src.normals;
        m.tangents = src.tangents;
        m.uv = uv;
        m.triangles = src.triangles;
        m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    /// <summary>
    /// A piece of plastered wall. Its texture is pinned to the plan of the house instead of to the piece: it runs on over
    /// the pieces round a door or window, stands on the floor, and each face of each wall starts somewhere else in it.
    /// </summary>
    /// <summary>Metres into the plaster picture at which a wall begins, so that no two walls begin alike.</summary>
    public static float WallStart(float plane, bool farSide) => Mathf.Repeat(plane * 1.37f + (farSide ? 1.9f : 0f), 4f);

    private static Mesh WallMesh(Vector3 size, Vector3 at, float tile)
    {
        string key = string.Format(CultureInfo.InvariantCulture, "Wall_{0:0.###}_{1:0.###}_{2:0.###}_at_{3:0.###}_{4:0.###}_{5:0.###}",
            size.x, size.y, size.z, at.x, at.y, at.z).Replace('.', 'p').Replace('-', 'm');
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
            v[i] = Vector3.Scale(v[i], size);
            Vector3 p = at + v[i];
            int face = Mathf.Abs(n[i].x) > 0.5f ? 0 : Mathf.Abs(n[i].y) > 0.5f ? 1 : 2;
            float along = face == 0 ? p.z : p.x, up = face == 1 ? p.z : p.y;
            float start = WallStart(at[face], n[i][face] > 0f);
            uv[i] = new Vector2(along + start, up) / tile;
        }
        return SaveBox(src, key, path, v, uv);
    }

    public static GameObject Box(string name, Vector3 pos, Vector3 size, Material mat, Transform parent)
    {
        float tile = mat != null ? TileFor(mat.name) : 1f;
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.GetComponent<MeshFilter>().sharedMesh = mat != null && mat.name == "Blockout_Wall" ? WallMesh(size, pos, tile) : BoxMesh(size, tile, mat != null && GrainAlongU(mat.name));
        BoxCollider bc = g.GetComponent<BoxCollider>();
        bc.size = size;
        bc.center = Vector3.zero;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return g;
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
