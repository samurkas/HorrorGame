using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Gives the plastered walls their damage. One picture for every wall showed the same nine patches in every room, so
/// Tools/build_wall_texture.py paints the same plaster six times: once whole and five times with different patches.
/// This builder hands the pictures out: a piece of wall only gets one whose patches do not run into the end of the piece
/// (there the neighbour would cut them off in a straight line), and never the one of the piece next to it.
/// Run it after the windows are cut and after the look, whose wall colour it copies. Safe to run repeatedly.
/// </summary>
public static class WallDamageBuilder
{
    private const string MaterialDir = "Assets/_Project/Materials/";
    private const string Patches = VisualFixBuilder.Wall + "patches.txt";
    private const string BaseName = "Blockout_Wall";
    private const int Pictures = 6;
    private const float Tile = VisualFixBuilder.WallTileMetres;
    private const float WholeWall = 2.4f;     // plan metres; pieces over doors and round windows stay whole
    private const float Margin = 0.03f;

    private struct Patch { public int Picture; public Rect Box; }

    [MenuItem("Zemheri/Build/Wall Damage")]
    public static void Build()
    {
        Material plain = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + BaseName + ".mat");
        if (plain == null || !File.Exists(Patches)) { Debug.LogError("[Zemheri] Wall damage: plaster missing, run Tools/build_wall_texture.py"); return; }

        List<Patch> patches = ReadPatches();
        Material[] materials = new Material[Pictures];
        materials[0] = plain;
        for (int i = 1; i < Pictures; i++) materials[i] = Copy(plain, i);
        AssetDatabase.SaveAssets();

        List<MeshRenderer> walls = new List<MeshRenderer>();
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            Material m = r.sharedMaterial;
            if (m == null || !m.name.StartsWith(BaseName) || r.GetComponent<MeshFilter>()?.sharedMesh == null) continue;
            if (!r.GetComponent<MeshFilter>().sharedMesh.name.StartsWith("Wall_")) continue;
            walls.Add(r);
        }
        walls.Sort((a, b) => string.CompareOrdinal(Key(a), Key(b)));

        int[] uses = new int[Pictures];
        Dictionary<string, int> last = new Dictionary<string, int>();
        foreach (MeshRenderer wall in walls)
        {
            int picture = Choose(wall, patches, uses, last);
            uses[picture]++;
            wall.sharedMaterial = materials[picture];
            EditorUtility.SetDirty(wall);
        }
        if (walls.Count > 0) EditorSceneManager.MarkSceneDirty(walls[0].gameObject.scene);
        Debug.Log("[Zemheri] Wall damage: " + walls.Count + " pieces, pictures used " + string.Join("/", uses));
    }

    private static int Choose(MeshRenderer wall, List<Patch> patches, int[] uses, Dictionary<string, int> last)
    {
        Vector3 at = wall.transform.localPosition;
        Vector3 size = wall.GetComponent<MeshFilter>().sharedMesh.bounds.size;
        if (size.y < WholeWall) return 0;

        int thin = size.x < size.z ? 0 : 2, along = 2 - thin;
        string line = thin + ":" + at[thin].ToString("0.0", CultureInfo.InvariantCulture);
        int neighbour = last.TryGetValue(line, out int n) ? n : -1;

        int best = 0;
        float bestScore = float.NegativeInfinity;
        for (int picture = 1; picture < Pictures; picture++)
        {
            int seen = 0;
            bool cut = false;
            for (int side = 0; side < 2 && !cut; side++)
            {
                float start = HouseBlockoutBuilder.WallStart(at[thin], side == 1);
                float from = at[along] - size[along] * 0.5f + start, to = from + size[along];
                foreach (Patch p in patches)
                {
                    if (p.Picture != picture) continue;
                    for (float shift = Mathf.Floor(from / Tile) * Tile; shift < to + Tile; shift += Tile)
                    {
                        float a = p.Box.xMin + shift - Margin, b = p.Box.xMax + shift + Margin;
                        if (b <= from || a >= to) continue;
                        if (a < from || b > to) { cut = true; break; }
                        seen++;
                    }
                    if (cut) break;
                }
            }
            if (cut || seen == 0) continue;
            // Even use first, and never the picture of the piece before it on the same line.
            float score = -uses[picture] - (picture == neighbour ? 10f : 0f);
            if (score > bestScore) { bestScore = score; best = picture; }
        }
        last[line] = best;
        return best;
    }

    private static Material Copy(Material plain, int picture)
    {
        string path = MaterialDir + BaseName + "_" + picture + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(plain);
            AssetDatabase.CreateAsset(m, path);
        }
        else m.CopyPropertiesFromMaterial(plain);
        m.SetTexture("_BaseMap", VisualFixBuilder.WallTexture(picture + "_diff.jpg", TextureImporterType.Default, true));
        m.SetTexture("_BumpMap", VisualFixBuilder.WallTexture(picture + "_nor.jpg", TextureImporterType.NormalMap, false));
        m.SetTexture("_MetallicGlossMap", VisualFixBuilder.WallTexture(picture + "_mask.png", TextureImporterType.Default, false));
        EditorUtility.SetDirty(m);
        return m;
    }

    private static List<Patch> ReadPatches()
    {
        List<Patch> list = new List<Patch>();
        foreach (string row in File.ReadAllLines(Patches))
        {
            string[] v = row.Split(' ');
            if (v.Length != 5) continue;
            float F(int i) => float.Parse(v[i], CultureInfo.InvariantCulture);
            list.Add(new Patch { Picture = int.Parse(v[0]), Box = Rect.MinMaxRect(F(1), F(2), F(3), F(4)) });
        }
        return list;
    }

    private static string Key(MeshRenderer r)
    {
        Vector3 p = r.transform.localPosition;
        return string.Format(CultureInfo.InvariantCulture, "{0:000.00}{1:000.00}{2:000.00}{3}", p.x + 100f, p.z + 100f, p.y + 100f, r.name);
    }
}
