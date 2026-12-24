using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Gives the blockout story props their real shape. Only meshes and materials change: colliders, scripts, names and
/// positions stay as the earlier builders left them, so nothing that finds or uses these objects notices.
/// Papers become curled sheets with drawn textures, tables get a cloth, keys, crowbar and recorder get modelled.
/// Textures come from Tools/gen_paper_textures.py. Menu: Zemheri/Build/Props and Papers. Safe to repeat.
/// </summary>
public static class PropBuilder
{
    private const string MeshDir = "Assets/_Project/Models/Generated/";
    private const string PaperDir = "Assets/_Project/Textures/Papers/";

    [MenuItem("Zemheri/Build/Props and Papers")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Zemheri] Leave Play mode first."); return; }
        int sheets = 0, cards = 0, tapes = 0;
        foreach (NoteInteractable note in Object.FindObjectsByType<NoteInteractable>(FindObjectsInactive.Include))
        {
            MeshFilter filter = note.GetComponent<MeshFilter>();
            BoxCollider box = note.GetComponent<BoxCollider>();
            Renderer renderer = note.GetComponent<Renderer>();
            if (filter == null || box == null || renderer == null || renderer.sharedMaterial == null) continue;
            string name = note.name;
            if (name.StartsWith("PhotoPiece", StringComparison.Ordinal))
            {
                int piece = name[name.Length - 1] - '1';   // 1 the field, 2 the tall brother, 3 the short one, 4 the thing behind the well
                Print(note, filter, renderer, box.size, "Photo_Piece" + (piece + 1), piece);
                sheets++;
            }
            else if (name == "Note_Photo")
            {
                Print(note, filter, renderer, box.size, "Photograph_Framed", 1);
                sheets++;
            }
            else if (name.StartsWith("Tape", StringComparison.Ordinal))
            {
                Dress(filter, renderer, Slab("Cassette", box.size, 0.02f), PaperMaterial("Paper_Cassette", "Cassette", 0.5f));
                tapes++;
            }
            else if (name.StartsWith("Card_", StringComparison.Ordinal))
            {
                string kind = renderer.sharedMaterial.name;
                Material card = renderer.sharedMaterial;
                ApplyTexture(card, kind, 0.2f);
                Dress(filter, renderer, Sheet(box.size, 0.003f, Seed(name) % 3, new Rect(0f, 0f, 1f, 1f)), card);
                cards++;
            }
            else if (renderer.sharedMaterial.name == "Blockout_Paper" || renderer.sharedMaterial.name.StartsWith("Paper_", StringComparison.Ordinal))
            {
                string art = PaperArt(name);
                Dress(filter, renderer, Sheet(box.size, 0.010f, Seed(name) % 3, new Rect(0f, 0f, 1f, 1f)), PaperMaterial("Paper_" + art, art, 0.08f));
                if (art == "Drawing") Picture(note, PrintTexture(art));
                sheets++;
            }
        }

        PhotoBoard();

        int keys = 0;
        foreach (PickupItem pickup in Object.FindObjectsByType<PickupItem>(FindObjectsInactive.Include))
        {
            MeshFilter filter = pickup.GetComponent<MeshFilter>();
            BoxCollider box = pickup.GetComponent<BoxCollider>();
            if (filter == null || box == null) continue;
            if (pickup.name.EndsWith("Key", StringComparison.Ordinal)) { filter.sharedMesh = KeyMesh(box.size); keys++; }
            else if (pickup.name == "Pickup_Crowbar") filter.sharedMesh = CrowbarMesh(box.size);
        }
        Material keyMetal = HouseBlockoutBuilder.LoadMat("Blockout_Key");
        if (keyMetal != null)
        {
            keyMetal.SetColor("_BaseColor", new Color(0.62f, 0.47f, 0.25f));
            keyMetal.SetFloat("_Metallic", 0.85f);
            keyMetal.SetFloat("_Smoothness", 0.52f);
            EditorUtility.SetDirty(keyMetal);
        }

        bool table = Tablecloth("Kitchen_Table", 0.05f), desk = Tablecloth("GF_Table", 0.30f);
        bool clock = Clock(), recorder = Recorder();
        PhotoSurface();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Props dressed: " + sheets + " papers, " + cards + " cards, " + tapes + " tapes, " + keys + " keys, cloths " + table + "/" + desk
            + ", clock " + clock + ", recorder " + recorder + ".");
    }

    /// <summary>The page with the five rules, for the main menu's copy of the table.</summary>
    public static void DressRules(GameObject paper)
    {
        BoxCollider box = paper.GetComponent<BoxCollider>();
        MeshFilter filter = paper.GetComponent<MeshFilter>();
        Vector3 size = box != null ? box.size : filter.sharedMesh.bounds.size;
        Dress(filter, paper.GetComponent<Renderer>(), Sheet(size, 0.010f, 1, new Rect(0f, 0f, 1f, 1f)), PaperMaterial("Paper_Note_Rules", "Note_Rules", 0.08f));
    }

    // ------------------------------------------------------------------ the photograph (Tools/build_photograph.py)

    // Where each torn piece lies inside the whole print, as the script prints it: x, y (from below), width, height.
    private static readonly Rect[] PieceRects =
    {
        new Rect(0.0000f, 0.6051f, 0.5373f, 0.3949f),
        new Rect(0.4716f, 0.0000f, 0.5284f, 0.7179f),
        new Rect(0.0000f, 0.0000f, 0.5104f, 0.6359f),
        new Rect(0.5045f, 0.5128f, 0.4955f, 0.4872f),
    };

    /// <summary>The photograph as a material for other builders, so that every print of it is the same picture.</summary>
    internal static Material PrintMaterial(string art)
    {
        PrintTexture(art);
        return PaperMaterial("Paper_" + art, art, 0.45f);
    }

    // A print keeps the proportions of its picture: as wide as the old sheet, the depth follows.
    private static void Print(NoteInteractable note, MeshFilter filter, Renderer renderer, Vector3 size, string art, int variant)
    {
        Texture2D picture = PrintTexture(art);
        if (picture == null) return;
        Vector3 sheet = new Vector3(size.x, size.y, size.x * picture.height / picture.width);
        Dress(filter, renderer, Sheet(sheet, 0.0025f, variant, new Rect(0f, 0f, 1f, 1f)), PrintMaterial(art));
        Picture(note, picture);
    }

    // The reader shows the picture above the text.
    private static void Picture(NoteInteractable note, Texture2D picture)
    {
        NoteData data = new SerializedObject(note).FindProperty("_note").objectReferenceValue as NoteData;
        if (data != null && picture != null) HouseBlockoutBuilder.SetProp(data, "_picture", picture);
    }

    private static Texture2D PrintTexture(string art)
    {
        string path = PaperDir + art + ".png";
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogError("[Zemheri] Picture missing: " + path); return null; }
        if (ti.npotScale != TextureImporterNPOTScale.None || !ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp)
        {
            ti.npotScale = TextureImporterNPOTScale.None;   // the reader takes the proportions from the texture
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void PhotoBoard()
    {
        PhotoBoardUI board = Object.FindAnyObjectByType<PhotoBoardUI>(FindObjectsInactive.Include);
        if (board == null) { Debug.LogWarning("[Zemheri] Props: photo board not found."); return; }
        SerializedObject so = new SerializedObject(board);
        SerializedProperty pieces = so.FindProperty("_pieces"), rects = so.FindProperty("_pieceRects");
        pieces.arraySize = rects.arraySize = PieceRects.Length;
        for (int i = 0; i < PieceRects.Length; i++)
        {
            pieces.GetArrayElementAtIndex(i).objectReferenceValue = PrintTexture("Photo_Piece" + (i + 1));
            rects.GetArrayElementAtIndex(i).rectValue = PieceRects[i];
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static string PaperArt(string name)
    {
        if (name == "Note_Journal") return "Note_Rules";
        if (name == "Drawing") return "Drawing";
        return "Note_" + (Seed(name) % 5 + 1);
    }

    // string.GetHashCode differs between runs; the same paper must get the same page every build.
    private static int Seed(string text)
    {
        int n = 17;
        foreach (char c in text) n = (n * 31 + c) & 0x7fffff;
        return n;
    }

    private static void Dress(MeshFilter filter, Renderer renderer, Mesh mesh, Material material)
    {
        filter.sharedMesh = mesh;
        renderer.sharedMaterial = material;
    }

    // ------------------------------------------------------------------ materials

    private static Material PaperMaterial(string name, string texture, float smoothness)
    {
        Material m = HouseBlockoutBuilder.Mat(name, Color.white, smoothness);
        ApplyTexture(m, texture, smoothness);
        return m;
    }

    private static void ApplyTexture(Material m, string texture, float smoothness)
    {
        Texture2D art = HouseBlockoutBuilder.ImportTexture(PaperDir + texture + ".png", false);
        if (art == null) return;
        m.SetTexture("_BaseMap", art);
        m.SetColor("_BaseColor", new Color(0.84f, 0.81f, 0.78f));
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_AlphaClip", 1f);      // the torn edge
        m.SetFloat("_Cutoff", 0.45f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.SetFloat("_Cull", 0f);           // a curled corner shows its back
        m.doubleSidedGI = true;
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        EditorUtility.SetDirty(m);
    }

    // ------------------------------------------------------------------ meshes

    private static string Key(string kind, Vector3 s) =>
        string.Format(CultureInfo.InvariantCulture, "{0}_{1:0.###}_{2:0.###}_{3:0.###}", kind, s.x, s.y, s.z).Replace('.', 'p');

    private static Mesh Store(string name, List<Vector3> v, List<Vector2> uv, List<int> tris)
    {
        string path = MeshDir + name + ".asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = name };
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        mesh.SetVertices(v);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // A sheet lying in the lower part of the old box: folded once across, corners lifting.
    private static Mesh Sheet(Vector3 size, float lift, int variant, Rect uvRect)
    {
        const int nx = 16, nz = 12;
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tris = new List<int>();
        float[] corners = { variant == 0 ? 1f : 0.35f, variant == 1 ? 1f : 0.25f, variant == 2 ? 1f : 0.45f, 0.6f };
        for (int z = 0; z <= nz; z++)
        {
            for (int x = 0; x <= nx; x++)
            {
                float a = (float)x / nx, b = (float)z / nz;
                float up = 0f;
                for (int c = 0; c < 4; c++)
                {
                    float dx = c % 2 == 0 ? a : 1f - a, dz = c < 2 ? b : 1f - b;
                    float near = Mathf.Clamp01(1f - (dx + dz) / 0.7f);
                    up += near * near * corners[c];
                }
                up += Mathf.Exp(-Mathf.Pow((b - 0.5f) / 0.08f, 2f)) * 0.22f;
                up += Mathf.PerlinNoise(a * 3f + variant * 7f, b * 3f) * 0.12f;
                v.Add(new Vector3((a - 0.5f) * size.x, -size.y * 0.5f + 0.0006f + up * lift, (b - 0.5f) * size.z));
                uv.Add(new Vector2(uvRect.x + a * uvRect.width, uvRect.y + b * uvRect.height));
            }
        }
        Grid(tris, 0, nx, nz);
        string crop = uvRect.width < 1f ? "_q" + (uvRect.x > 0f ? 1 : 0) + (uvRect.y > 0f ? 1 : 0) : string.Empty;
        return Store(Key("Sheet" + variant, size) + crop, v, uv, tris);
    }

    private static void Grid(List<int> tris, int first, int nx, int nz)
    {
        int row = nx + 1;
        for (int z = 0; z < nz; z++)
        {
            for (int x = 0; x < nx; x++)
            {
                int i = first + z * row + x;
                tris.Add(i); tris.Add(i + row); tris.Add(i + 1);
                tris.Add(i + 1); tris.Add(i + row); tris.Add(i + row + 1);
            }
        }
    }

    // A box whose top shows the whole texture; the sides take the colour at the texture's rim.
    private static Mesh Slab(string kind, Vector3 size, float rim)
    {
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tris = new List<int>();
        Vector3 h = size * 0.5f;
        AddBox(v, uv, tris, Vector3.zero, size, Quaternion.identity, new Vector2(rim, rim), true);
        return Store(Key(kind, size), v, uv, tris);
    }

    // sideUv: every side samples this one spot. topFull: the +Y face shows the whole texture.
    private static void AddBox(List<Vector3> v, List<Vector2> uv, List<int> tris, Vector3 at, Vector3 size, Quaternion turn, Vector2 sideUv, bool topFull)
    {
        Vector3[] normals = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
        for (int f = 0; f < 6; f++)
        {
            Vector3 n = normals[f];
            Vector3 upAxis = f < 2 ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(n, upAxis) * -1f;
            if (f == 0) right = Vector3.right;
            int first = v.Count;
            for (int k = 0; k < 4; k++)
            {
                float a = k % 2, b = k / 2;
                Vector3 p = n * 0.5f + right * (a - 0.5f) + upAxis * (b - 0.5f);
                v.Add(at + turn * Vector3.Scale(p, size));
                uv.Add(f == 0 && topFull ? new Vector2(a, b) : sideUv);
            }
            // Winding from the actual normal, whichever way "right" came out.
            Vector3 made = Vector3.Cross(upAxis, right);
            if (Vector3.Dot(made, n) > 0f) tris.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
            else tris.AddRange(new[] { first, first + 1, first + 2, first + 1, first + 3, first + 2 });
        }
    }

    // A tube along a path; radius per point.
    private static void AddTube(List<Vector3> v, List<Vector2> uv, List<int> tris, IList<Vector3> path, IList<float> radius, int sides, bool loop)
    {
        int first = v.Count, n = path.Count;
        Vector3 side = Vector3.up;
        for (int i = 0; i < n; i++)
        {
            Vector3 dir = (loop ? path[(i + 1) % n] - path[(i + n - 1) % n] : path[Mathf.Min(n - 1, i + 1)] - path[Mathf.Max(0, i - 1)]).normalized;
            Vector3 a = Vector3.ProjectOnPlane(side, dir).normalized;
            if (a.sqrMagnitude < 0.5f) a = Vector3.ProjectOnPlane(Vector3.right, dir).normalized;
            Vector3 b = Vector3.Cross(dir, a);
            for (int s = 0; s <= sides; s++)
            {
                float t = s * Mathf.PI * 2f / sides;
                v.Add(path[i] + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * radius[i]);
                uv.Add(new Vector2((float)s / sides, i * 0.2f));
            }
        }
        int row = sides + 1, rings = loop ? n : n - 1;
        for (int i = 0; i < rings; i++)
        {
            int r0 = first + i * row, r1 = first + (i + 1) % n * row;
            for (int s = 0; s < sides; s++)
                tris.AddRange(new[] { r0 + s, r0 + s + 1, r1 + s, r0 + s + 1, r1 + s + 1, r1 + s });
        }
        if (loop) return;
        foreach (int end in new[] { 0, n - 1 })
        {
            int centre = v.Count;
            v.Add(path[end]);
            uv.Add(Vector2.zero);
            int r = first + end * row;
            for (int s = 0; s < sides; s++)
                tris.AddRange(end == 0 ? new[] { centre, r + s + 1, r + s } : new[] { centre, r + s, r + s + 1 });
        }
    }

    // An old hand-forged key along the box's longest side: ring, collar, shaft, two teeth.
    private static Mesh KeyMesh(Vector3 size)
    {
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tris = new List<int>();
        float length = Mathf.Max(size.x, size.z), width = Mathf.Min(size.x, size.z), y = -size.y * 0.5f + width * 0.09f;
        float bow = width * 0.40f, wire = width * 0.075f;
        List<Vector3> ring = new List<Vector3>();
        List<float> ringR = new List<float>();
        for (int i = 0; i < 20; i++)
        {
            float t = i * Mathf.PI * 2f / 20f;
            ring.Add(new Vector3(-length * 0.5f + bow + wire + Mathf.Cos(t) * bow, y, Mathf.Sin(t) * bow * 1.05f));
            ringR.Add(wire);
        }
        AddTube(v, uv, tris, ring, ringR, 8, true);
        float from = -length * 0.5f + 2f * bow + wire, to = length * 0.5f;
        Vector3 at(float x) => new Vector3(x, y, 0f);
        AddTube(v, uv, tris, new[] { at(from), at(from + 0.004f), at(from + 0.005f), at(from + 0.011f), at(from + 0.012f), at(to) },
            new[] { wire, wire, wire * 1.7f, wire * 1.7f, wire, wire * 0.92f }, 10, false);
        float tooth = width * 0.42f;
        AddBox(v, uv, tris, new Vector3(to - length * 0.05f, y, tooth * 0.5f), new Vector3(length * 0.045f, wire * 1.3f, tooth), Quaternion.identity, Vector2.zero, false);
        AddBox(v, uv, tris, new Vector3(to - length * 0.14f, y, tooth * 0.38f), new Vector3(length * 0.05f, wire * 1.3f, tooth * 0.76f), Quaternion.identity, Vector2.zero, false);
        bool turned = size.z > size.x;
        if (turned) for (int i = 0; i < v.Count; i++) v[i] = new Vector3(-v[i].z, v[i].y, v[i].x);
        return Store(Key("OldKey", size), v, uv, tris);
    }

    private static Mesh CrowbarMesh(Vector3 size)
    {
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tris = new List<int>();
        float r = 0.0095f, y = -size.y * 0.5f + r, half = size.z * 0.5f;
        List<Vector3> path = new List<Vector3> { new Vector3(0f, y, -half), new Vector3(0f, y, -half + 0.05f), new Vector3(0f, y, half - 0.07f) };
        List<float> radius = new List<float> { r * 0.45f, r, r };
        for (int i = 1; i <= 8; i++)   // the hook, lying flat on the shelf
        {
            float t = i / 8f * 2.7f;
            path.Add(new Vector3(0.026f * (1f - Mathf.Cos(t)), y, half - 0.07f + 0.034f * Mathf.Sin(t)));
            radius.Add(Mathf.Lerp(r, r * 0.5f, i / 8f));
        }
        AddTube(v, uv, tris, path, radius, 6, false);
        return Store(Key("Crowbar", size), v, uv, tris);
    }

    // ------------------------------------------------------------------ single props

    // The cloth hangs almost to the floor, so the space under the table stays unseen until something pushes out of it.
    private static bool Tablecloth(string name, float hem)
    {
        GameObject table = GameObject.Find(name);
        BoxCollider box = table != null ? table.GetComponent<BoxCollider>() : null;
        if (box == null) { Debug.LogWarning("[Zemheri] Props: " + name + " not found."); return false; }
        Vector3 s = box.size;
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tris = new List<int>();
        float top = s.y * 0.5f, hx = s.x * 0.5f, hz = s.z * 0.5f;
        const float cell = 0.05f;
        int nx = Mathf.Max(4, Mathf.RoundToInt(s.x / cell)), nz = Mathf.Max(4, Mathf.RoundToInt(s.z / cell));
        for (int z = 0; z <= nz; z++)
        {
            for (int x = 0; x <= nx; x++)
            {
                Vector3 p = new Vector3(((float)x / nx - 0.5f) * s.x, top, ((float)z / nz - 0.5f) * s.z);
                v.Add(p);
                uv.Add(new Vector2(p.x, p.z) * 2.3f);
            }
        }
        Grid(tris, 0, nx, nz);

        // The skirt: one closed strip round the table, folds growing toward the hem and deepest at the corners.
        List<Vector3> rim = new List<Vector3>(), outward = new List<Vector3>();
        List<float> cornerness = new List<float>();
        float along = 0f;
        Vector3[] corner = { new Vector3(-hx, 0f, -hz), new Vector3(hx, 0f, -hz), new Vector3(hx, 0f, hz), new Vector3(-hx, 0f, hz) };
        for (int c = 0; c < 4; c++)
        {
            Vector3 a = corner[c], b = corner[(c + 1) % 4], n = Vector3.Cross(Vector3.up, (b - a).normalized) * -1f;
            if (Vector3.Dot(n, a + b) < 0f) n = -n;
            int steps = Mathf.RoundToInt(Vector3.Distance(a, b) / 0.025f);
            for (int i = 0; i < steps; i++)
            {
                float t = (float)i / steps, edge = Mathf.Min(t, 1f - t) * Vector3.Distance(a, b);
                rim.Add(Vector3.Lerp(a, b, t));
                float near = Mathf.Clamp01(1f - edge / 0.10f);
                Vector3 diagonal = t < 0.5f ? a.normalized : b.normalized;
                outward.Add(Vector3.Lerp(n, diagonal, near * 0.7f).normalized);
                cornerness.Add(near);
            }
        }
        const int rows = 14;
        int first = v.Count, ringCount = rim.Count;
        for (int r = 0; r <= rows; r++)
        {
            float down = (float)r / rows;
            along = 0f;
            for (int i = 0; i <= ringCount; i++)
            {
                int k = i % ringCount;
                float fold = Mathf.Sin(along * 34f + Mathf.PerlinNoise(along * 3f, 2f) * 5f) * 0.5f + 0.5f;
                float spread = Mathf.Pow(down, 0.8f) * (0.010f + 0.022f * fold + 0.045f * cornerness[k]) + (r > 0 ? 0.004f : 0f);
                float drop = (s.y - hem) * down + Mathf.PerlinNoise(along * 2.2f, 9f) * 0.03f * down * (hem > 0.1f ? 1f : 0.5f);
                Vector3 p = rim[k] + outward[k] * spread + Vector3.up * (top - drop);
                v.Add(p);
                uv.Add(new Vector2(along, top - drop) * 2.3f);
                along += 0.025f;
            }
        }
        int row = ringCount + 1;
        for (int r = 0; r < rows; r++)
        {
            for (int i = 0; i < ringCount; i++)
            {
                int a = first + r * row + i, b = a + 1, c = a + row, d = c + 1;
                tris.AddRange(new[] { a, b, c, b, d, c });
            }
        }
        Material cloth = HouseBlockoutBuilder.MatTex("Table_Cloth", "fabric_pattern_07", 1f, new Color(0.62f, 0.54f, 0.46f), 0.05f);
        cloth.SetTextureScale("_BaseMap", Vector2.one * 1.8f);   // a kitchen check, not sackcloth
        cloth.SetFloat("_Cull", 0f);
        cloth.doubleSidedGI = true;
        EditorUtility.SetDirty(cloth);
        Dress(table.GetComponent<MeshFilter>(), table.GetComponent<Renderer>(), Store(Key("Cloth_" + name, s), v, uv, tris), cloth);
        return true;
    }

    // The painted dial looks toward -X, into the room. It has stopped at half past eleven, where the dial panel also starts.
    private static bool Clock()
    {
        GameObject clock = GameObject.Find("WallClock");
        Transform face = clock != null ? clock.transform.Find("ClockFace") : null;
        if (face == null) return false;
        const float half = 0.185f, x = -0.0055f;
        List<Vector3> v = new List<Vector3> { new Vector3(x, -half, half), new Vector3(x, -half, -half), new Vector3(x, half, half), new Vector3(x, half, -half) };
        List<Vector2> uv = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        Dress(face.GetComponent<MeshFilter>(), face.GetComponent<Renderer>(), Store("Clock_Dial", v, uv, new List<int> { 0, 2, 1, 1, 2, 3 }),
            PaperMaterial("Paper_ClockDial", "Clock_Dial", 0.35f));
        Hand(clock.transform.Find("ClockHandHour"), 0.088f, 0.011f, 11.5f * 30f, -0.066f);
        Hand(clock.transform.Find("ClockHandMin"), 0.135f, 0.007f, 180f, -0.069f);
        return true;
    }

    private static void Hand(Transform hand, float length, float width, float clockwise, float x)
    {
        if (hand == null) return;
        List<Vector3> v = new List<Vector3>
        {
            new Vector3(0f, -length * 0.18f, width * 0.35f), new Vector3(0f, -length * 0.18f, -width * 0.35f),
            new Vector3(0f, length * 0.62f, width * 0.5f), new Vector3(0f, length * 0.62f, -width * 0.5f), new Vector3(0f, length, 0f),
        };
        List<Vector2> uv = new List<Vector2> { Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero };
        hand.GetComponent<MeshFilter>().sharedMesh = Store(hand.name, v, uv, new List<int> { 0, 2, 1, 1, 2, 3, 2, 4, 3 });
        hand.localPosition = new Vector3(x, 0f, 0f);
        hand.localScale = Vector3.one;
        hand.localRotation = Quaternion.Euler(-clockwise, 0f, 0f);   // seen from -X, clockwise is a negative turn about X
    }

    private static bool Recorder()
    {
        GameObject recorder = GameObject.Find("TapeRecorder");
        BoxCollider box = recorder != null ? recorder.GetComponent<BoxCollider>() : null;
        if (box == null) return false;
        Vector3 s = box.size;
        const float height = 0.062f;
        float bottom = -s.y * 0.5f;
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tris = new List<int>();
        Vector2 dark = new Vector2(0.03f, 0.10f), pale = new Vector2(0.75f, 0.408f), red = new Vector2(0.9225f, 0.371f);
        AddBox(v, uv, tris, new Vector3(0f, bottom + height * 0.5f, 0f), new Vector3(s.x, height, s.z), Quaternion.identity, dark, true);
        for (int i = 0; i < 6; i++)   // the row of keys along the near edge; the record key is red
        {
            float w = s.x * 0.80f / 6f;
            AddBox(v, uv, tris, new Vector3((i - 2.5f) * w, bottom + height + 0.004f, -s.z * 0.5f + 0.020f), new Vector3(w * 0.88f, 0.012f, 0.026f),
                Quaternion.Euler(-8f, 0f, 0f), i == 5 ? red : pale, false);
        }
        List<Vector3> handle = new List<Vector3>
        {
            new Vector3(-s.x * 0.36f, bottom + height * 0.7f, s.z * 0.5f), new Vector3(-s.x * 0.36f, bottom + height * 0.7f, s.z * 0.5f + 0.030f),
            new Vector3(s.x * 0.36f, bottom + height * 0.7f, s.z * 0.5f + 0.030f), new Vector3(s.x * 0.36f, bottom + height * 0.7f, s.z * 0.5f),
        };
        int from = v.Count;
        AddTube(v, uv, tris, handle, new[] { 0.006f, 0.006f, 0.006f, 0.006f }, 8, false);
        for (int i = from; i < uv.Count; i++) uv[i] = dark;
        Dress(recorder.GetComponent<MeshFilter>(), recorder.GetComponent<Renderer>(), Store("TapeRecorder", v, uv, tris), PaperMaterial("Paper_Recorder", "Recorder_Top", 0.42f));
        return true;
    }

    // The empty bed the torn pieces are laid on: dark felt, so it does not give the finished photograph away.
    private static void PhotoSurface()
    {
        GameObject surface = GameObject.Find("PhotoSurface");
        if (surface != null) surface.GetComponent<Renderer>().sharedMaterial = HouseBlockoutBuilder.Mat("Photo_Felt", new Color(0.085f, 0.075f, 0.065f), 0.02f);
    }
}
