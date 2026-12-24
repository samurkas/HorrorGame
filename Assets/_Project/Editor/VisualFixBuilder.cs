using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Visual polish that does not need a house rebuild: the plaster of the walls (one 4 m tile made by
/// Tools/build_wall_texture.py, with a fine grain layer for close up) and a large, soft detail map on the ceiling.
/// </summary>
public static class VisualFixBuilder
{
    private const string TexPath = "Assets/_Project/Textures/Detail_Soft.png";
    private const string Wall = "Assets/_Project/Textures/Wall/Kardere_Wall_";
    private const float WallTileMetres = 4f;
    private const float GrainMetres = 1.15f;   // no whole fraction of the big tile, so the two never line up

    [MenuItem("Zemheri/Build/Visual Fixes (wall detail)")]
    public static void Build()
    {
        EnsureTexture();
        Texture2D detail = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
        PlasterWall();
        foreach (string matName in new[] { "Blockout_Ceiling" })
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/" + matName + ".mat");
            if (m == null) continue;
            m.EnableKeyword("_DETAIL_MULX2");
            m.SetTexture("_DetailAlbedoMap", detail);
            m.SetTextureScale("_DetailAlbedoMap", new Vector2(0.37f, 0.37f));
            m.SetTextureOffset("_DetailAlbedoMap", new Vector2(0.13f, 0.29f));
            m.SetFloat("_DetailAlbedoMapScale", 1f);
            EditorUtility.SetDirty(m);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Wall detail map applied.");
    }

    private static void PlasterWall()
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Blockout_Wall.mat");
        Texture2D diff = WallTexture("diff.jpg", TextureImporterType.Default, true);
        Texture2D nor = WallTexture("nor.jpg", TextureImporterType.NormalMap, false);
        Texture2D mask = WallTexture("mask.png", TextureImporterType.Default, false);
        Texture2D fine = WallTexture("fine.png", TextureImporterType.Default, false);   // linear: the shader doubles 0.5 back to 1
        Texture2D fineNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/plaster_grey_04/plaster_grey_04_nor_2k.jpg");
        if (m == null || diff == null || nor == null || mask == null || fine == null) return;

        // The meshes carry UVs in units of the old 2 m tile.
        float unit = HouseBlockoutBuilder.TileFor(m.name);
        m.SetTexture("_BaseMap", diff);
        m.SetTextureScale("_BaseMap", Vector2.one * (unit / WallTileMetres));
        m.SetTexture("_BumpMap", nor);
        m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_MetallicGlossMap", mask);
        m.EnableKeyword("_METALLICSPECGLOSSMAP");
        m.SetFloat("_Smoothness", 1f);
        m.SetFloat("_Metallic", 0f);
        m.SetTexture("_DetailAlbedoMap", fine);
        m.SetTexture("_DetailNormalMap", fineNormal);
        m.SetTextureScale("_DetailAlbedoMap", Vector2.one * (unit / GrainMetres));
        m.SetTextureOffset("_DetailAlbedoMap", new Vector2(0.13f, 0.29f));
        m.SetFloat("_DetailAlbedoMapScale", 1f);
        m.SetFloat("_DetailNormalMapScale", 0.7f);
        m.EnableKeyword("_DETAIL_MULX2");
        EditorUtility.SetDirty(m);
    }

    private static Texture2D WallTexture(string file, TextureImporterType type, bool srgb)
    {
        TextureImporter ti = AssetImporter.GetAtPath(Wall + file) as TextureImporter;
        if (ti == null) { Debug.LogError("[Zemheri] Wall texture missing: " + Wall + file); return null; }
        if (ti.textureType != type || ti.sRGBTexture != srgb || ti.anisoLevel != 8)
        {
            ti.textureType = type;
            ti.sRGBTexture = srgb;
            ti.anisoLevel = 8;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(Wall + file);
    }

    // Soft grey cloud noise centred on 0.5 so the x2 multiply keeps the average brightness.
    private static void EnsureTexture()
    {
        if (File.Exists(TexPath)) return;
        const int n = 512;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGB24, true, true);
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)n, v = y / (float)n, a = 0f, amp = 0.5f, f = 3f;
                for (int o = 0; o < 4; o++)
                {
                    // tileable: sample noise on a torus
                    a += amp * (Mathf.PerlinNoise(Mathf.Cos(u * 6.2832f) * f + 20f, Mathf.Sin(u * 6.2832f) * f + Mathf.Cos(v * 6.2832f) * f + 5f)
                              * 0.5f + Mathf.PerlinNoise(Mathf.Sin(v * 6.2832f) * f + 40f, Mathf.Cos(v * 6.2832f) * f + Mathf.Sin(u * 6.2832f) * f) * 0.5f - 0.5f);
                    amp *= 0.5f; f *= 2f;
                }
                float g = Mathf.Clamp01(0.5f + a * 0.9f);
                px[y * n + x] = new Color(g, g, g, 1f);
            }
        t.SetPixels(px); t.Apply();
        File.WriteAllBytes(TexPath, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(TexPath);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(TexPath);
        ti.sRGBTexture = true; ti.wrapMode = TextureWrapMode.Repeat; ti.mipmapEnabled = true;
        ti.SaveAndReimport();
    }
}
