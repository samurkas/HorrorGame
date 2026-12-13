using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Visual polish that does not need a house rebuild: breaks up the visible tiling of the plaster walls
/// with a large, soft detail map (non-integer tiling relative to the base texture).
/// </summary>
public static class VisualFixBuilder
{
    private const string TexPath = "Assets/_Project/Textures/Detail_Soft.png";

    [MenuItem("Zemheri/Build/Visual Fixes (wall detail)")]
    public static void Build()
    {
        EnsureTexture();
        Texture2D detail = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
        foreach (string matName in new[] { "Blockout_Wall", "Blockout_Ceiling" })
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
