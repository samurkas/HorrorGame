using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The blockout windows are panes on a solid wall, so whatever stands outside them cannot be seen. This cuts a real
/// opening behind every pane (found by position, not by wall name) and gives the panes frost that is thick at the
/// rim and thin in the middle. Works in plan metres under HouseRoot; walls that are already open are left alone.
/// Run it before the grave digger, whose builder bakes the occlusion data.
/// </summary>
public static class WindowBuilder
{
    private const string FrostPath = "Assets/_Project/Textures/Window_Frost_Rim.png";
    private const string GlassPath = "Assets/_Project/Materials/Window_Glass.mat";

    // Opening inside the frame (the pane is 1.0 x 1.1 around y 1.5).
    private const float HalfWidth = 0.47f, Bottom = 0.98f, Top = 2.02f;

    // Middle of the wall behind each pane, plan metres (x, z).
    private static readonly Vector2[] Windows =
    {
        new Vector2(1.3f, 0f), new Vector2(4.8f, 0f), new Vector2(9f, 0f),   // living room twice, kitchen (into the barn)
        new Vector2(2.5f, 11f), new Vector2(10.25f, 11f),                    // bedroom, Grandfather's room
    };

    [MenuItem("Zemheri/Build/Window Openings")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Zemheri] Leave Play mode first."); return; }
        GameObject blockout = GameObject.Find("Blockout");
        if (blockout == null) { Debug.LogWarning("[Zemheri] Build the house first."); return; }

        int opened = 0;
        foreach (Vector2 w in Windows)
            if (Open(blockout.transform, w)) opened++;
        FrostGlass();
        EditorSceneManager.MarkSceneDirty(blockout.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Window openings: " + opened + " cut, " + (Windows.Length - opened) + " were open already.");
    }

    private static bool Open(Transform blockout, Vector2 window)
    {
        foreach (MeshRenderer r in blockout.GetComponentsInChildren<MeshRenderer>(true))
        {
            Transform wall = r.transform;
            if (wall.parent != blockout || !wall.name.StartsWith("Wall_X")) continue;
            Vector3 size = r.GetComponent<MeshFilter>().sharedMesh.bounds.size;   // box meshes are built at plan size
            Vector3 c = wall.localPosition;
            float x0 = c.x - size.x * 0.5f, x1 = c.x + size.x * 0.5f, y0 = c.y - size.y * 0.5f, y1 = c.y + size.y * 0.5f;
            if (Mathf.Abs(c.z - window.y) > 0.05f || y0 > Bottom || y1 < Top) continue;
            if (x0 > window.x - HalfWidth || x1 < window.x + HalfWidth) continue;
            Split(blockout, wall.gameObject, r.sharedMaterial, x0, x1, y0, y1, c.z, size.z, window.x);
            return true;
        }
        return false;
    }

    private static void Split(Transform parent, GameObject wall, Material mat, float x0, float x1, float y0, float y1, float z, float depth, float x)
    {
        float left = x - HalfWidth, right = x + HalfWidth;
        Piece(parent, wall, "_L", mat, x0, left, y0, y1, z, depth);
        Piece(parent, wall, "_R", mat, right, x1, y0, y1, z, depth);
        Piece(parent, wall, "_B", mat, left, right, y0, Bottom, z, depth);
        Piece(parent, wall, "_T", mat, left, right, Top, y1, z, depth);
        Object.DestroyImmediate(wall);
    }

    private static void Piece(Transform parent, GameObject wall, string suffix, Material mat, float x0, float x1, float y0, float y1, float z, float depth)
    {
        if (x1 - x0 < 0.01f || y1 - y0 < 0.01f) return;
        GameObject g = HouseBlockoutBuilder.Box(wall.name + suffix, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, z), new Vector3(x1 - x0, y1 - y0, depth), mat, parent);
        g.layer = wall.layer;
        GameObjectUtility.SetStaticEditorFlags(g, GameObjectUtility.GetStaticEditorFlags(wall));
    }

    // ------------------------------------------------------------------ glass

    private static void FrostGlass()
    {
        Material glass = AssetDatabase.LoadAssetAtPath<Material>(GlassPath);
        if (glass == null) return;
        glass.SetTexture("_BaseMap", FrostTexture());
        glass.mainTextureScale = new Vector2(1f, 1f / 1.1f);   // box meshes count their UVs in metres from the middle
        glass.mainTextureOffset = new Vector2(0.5f, 0.5f);
        glass.SetColor("_BaseColor", new Color(0.62f, 0.70f, 0.82f, 1f));
        // Clean glass: the old plaster maps made the torch a white cloud over half the pane instead of a small glint.
        glass.SetTexture("_MetallicGlossMap", null);
        glass.SetTexture("_BumpMap", null);
        glass.DisableKeyword("_METALLICSPECGLOSSMAP");
        glass.DisableKeyword("_NORMALMAP");
        glass.SetFloat("_Smoothness", 0.95f);
        glass.SetColor("_EmissionColor", new Color(0.012f, 0.020f, 0.036f));   // the night behind the frost
        EditorUtility.SetDirty(glass);
    }

    // Alpha: about 0.08 in the middle, up to 0.9 at the rim, with fern-like noise in between.
    private static Texture2D FrostTexture()
    {
        const int n = 512;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float rim = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) * 0.55f + Mathf.Sqrt(u * u + v * v) * 0.45f;
                if (v < 0f) rim += 0.18f * -v;   // frost grows from the sill
                float noise = Mathf.PerlinNoise(u * 5f + 11f, v * 5f + 3f) * 0.5f + Mathf.PerlinNoise(u * 13f + 7f, v * 13f + 5f) * 0.3f
                    + Mathf.PerlinNoise(u * 41f + 2f, v * 41f + 9f) * 0.2f;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 1.12f, rim + (noise - 0.5f) * 0.55f));
                float shade = 0.72f + 0.28f * noise;
                tex.SetPixel(x, y, new Color(shade * 0.94f, shade * 0.97f, shade, 0.08f + 0.82f * a));
            }
        }
        tex.Apply();
        File.WriteAllBytes(FrostPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(FrostPath);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(FrostPath);
        if (!importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp)
        {
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(FrostPath);
    }
}
