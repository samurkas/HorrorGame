using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// Editor-only helpers for the player's own hands: import settings and a cleaned copy of the hand mesh, the knitted
/// wool cuffs, the baked skin textures, the knit textures and the folds of the coat sleeve.
/// Everything is deterministic. A baked file is kept while its recipe number (and its source mesh) stays the same;
/// the stamp that says so is stored in the userData of the file's importer.
/// </summary>
public static class HandDetailBuilder
{
    // Raise a number to bake the files it covers again.
    private const int MeshRecipe = 1;
    private const int CuffRecipe = 1;
    private const int SkinRecipe = 1;
    private const int WoolRecipe = 1;
    private const int FoldRecipe = 1;

    private const string TexDir = "Assets/_Project/Textures/Hands";
    private const string MeshDir = "Assets/_Project/Models/Generated";
    private const string GlbDir = "Assets/ThirdParty/WebXRHand/";   // read only: joints and rest pose for the skin bake

    // ---------- Hand mesh ----------
    private const float NormalSmoothingAngle = 120f;
    private const float SeamSmoothingAngle = 100f;

    // ---------- Cuff (metres; distances along the arm count from the sleeve's mouth loop, positive = towards the elbow) ----------
    private const int RibCount = 26;
    private const int SegmentsPerRib = 6;
    private const float RibWidth = 0.0077f;          // only sets the uv scale: two ribs cover one knit tile
    private const float RibHeight = 0.0012f;
    private const float CuffClearance = 0.0016f;     // gap between the sleeve and the bottom of a rib groove
    private const float CuffFront = -0.0065f;        // about 0.6 cm beyond the sleeve's mouth
    private const float CuffEnd = 0.051f;            // about 5 cm back over the sleeve
    private const int EdgeStrips = 6;                // strips of the rolled edge, drawn with the darker material

    // ---------- Textures ----------
    private const int SkinSize = 1024;
    private const int SkinPadding = 8;
    private const int WoolSize = 512;
    private const float WoolTile = RibWidth * 2f;    // metres covered by one knit tile
    private static readonly Color32 WoolColour = new Color32(118, 106, 92, 255);
    private const float WoolReliefMeters = 0.00045f;
    private const int FoldSize = 512;

    // =====================================================================================================
    // Import settings and cleaned hand mesh
    // =====================================================================================================

    /// <summary>Readable mesh, computed smooth normals and MikkTSpace tangents. Reimports only when something differs.</summary>
    public static void PrepareModel(string fbxPath)
    {
        ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null) return;

        bool changed = false;
        if (!importer.isReadable) { importer.isReadable = true; changed = true; }
        if (importer.importNormals != ModelImporterNormals.Calculate) { importer.importNormals = ModelImporterNormals.Calculate; changed = true; }
        if (importer.normalCalculationMode != ModelImporterNormalCalculationMode.AreaAndAngleWeighted)
        {
            importer.normalCalculationMode = ModelImporterNormalCalculationMode.AreaAndAngleWeighted;
            changed = true;
        }
        if (Mathf.Abs(importer.normalSmoothingAngle - NormalSmoothingAngle) > 0.5f) { importer.normalSmoothingAngle = NormalSmoothingAngle; changed = true; }
        if (importer.importTangents != ModelImporterTangents.CalculateMikk) { importer.importTangents = ModelImporterTangents.CalculateMikk; changed = true; }
        if (changed) importer.SaveAndReimport();
    }

    /// <summary>
    /// Replaces the model's mesh with a saved copy whose shading is continuous across split vertices and whose sleeve
    /// texture does not run backwards over the strip where its uv wraps. Positions and submesh order are unchanged.
    /// </summary>
    public static Mesh FitHandMesh(GameObject model, bool isRight)
    {
        MeshFilter filter = model.GetComponentInChildren<MeshFilter>(true);
        if (filter == null || filter.sharedMesh == null) return null;

        Mesh source = filter.sharedMesh;
        string name = isRight ? "Hand_R_Fitted" : "Hand_L_Fitted";
        string path = MeshDir + "/" + name + ".asset";
        string stamp = "fit" + MeshRecipe + ":" + MeshHash(source);

        Mesh mesh = IsFresh(path, stamp) ? AssetDatabase.LoadAssetAtPath<Mesh>(path) : null;
        if (mesh == null)
        {
            mesh = Object.Instantiate(source);
            mesh.name = name;
            SmoothSeams(mesh);
            UnwrapSleeve(mesh);
            mesh = SaveMesh(mesh, path, stamp);
        }

        filter.sharedMesh = mesh;
        PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
        return mesh;
    }

    private static void SmoothSeams(Mesh mesh)
    {
        Vector3[] positions = mesh.vertices;
        Vector3[] normals = mesh.normals;
        Vector4[] tangents = mesh.tangents;
        if (normals.Length != positions.Length) return;

        Dictionary<Vector3Int, List<int>> groups = new Dictionary<Vector3Int, List<int>>();
        for (int i = 0; i < positions.Length; i++)
        {
            Vector3Int key = WeldKey(positions[i]);
            if (!groups.TryGetValue(key, out List<int> list)) { list = new List<int>(); groups.Add(key, list); }
            list.Add(i);
        }

        Vector3[] result = (Vector3[])normals.Clone();
        float limit = Mathf.Cos(SeamSmoothingAngle * Mathf.Deg2Rad);
        foreach (List<int> list in groups.Values)
        {
            if (list.Count < 2) continue;
            foreach (int i in list)
            {
                Vector3 sum = Vector3.zero;
                foreach (int j in list)
                    if (Vector3.Dot(normals[i], normals[j]) >= limit) sum += normals[j];
                if (sum.sqrMagnitude > 1e-8f) result[i] = sum.normalized;
            }
        }
        mesh.normals = result;

        if (tangents.Length != positions.Length) return;
        for (int i = 0; i < tangents.Length; i++)
        {
            Vector3 t = tangents[i];
            t -= result[i] * Vector3.Dot(result[i], t);
            if (t.sqrMagnitude < 1e-8f) continue;
            t.Normalize();
            tangents[i] = new Vector4(t.x, t.y, t.z, tangents[i].w);
        }
        mesh.tangents = tangents;
    }

    // The sleeve's u runs 0..2 round the arm; the one strip that jumps from 2 back to 0 gets its own vertices.
    private static void UnwrapSleeve(Mesh mesh)
    {
        if (mesh.subMeshCount < 2) return;
        List<Vector3> positions = new List<Vector3>(mesh.vertices);
        List<Vector3> normals = new List<Vector3>(mesh.normals);
        List<Vector4> tangents = new List<Vector4>(mesh.tangents);
        List<Vector2> uv = new List<Vector2>(mesh.uv);
        List<Color32> colours = new List<Color32>(mesh.colors32);
        int count = positions.Count;
        if (uv.Count != count || normals.Count != count || tangents.Count != count) return;
        bool coloured = colours.Count == count;

        int subMeshes = mesh.subMeshCount;
        int[][] triangles = new int[subMeshes][];
        for (int s = 0; s < subMeshes; s++) triangles[s] = mesh.GetTriangles(s);

        Dictionary<int, int> copies = new Dictionary<int, int>();
        int[] sleeve = triangles[1];
        for (int t = 0; t + 2 < sleeve.Length; t += 3)
        {
            float a = uv[sleeve[t]].x, b = uv[sleeve[t + 1]].x, c = uv[sleeve[t + 2]].x;
            if (Mathf.Max(a, Mathf.Max(b, c)) - Mathf.Min(a, Mathf.Min(b, c)) <= 1f) continue;
            for (int k = 0; k < 3; k++)
            {
                int i = sleeve[t + k];
                if (uv[i].x >= 1f) continue;
                if (!copies.TryGetValue(i, out int copy))
                {
                    copy = positions.Count;
                    positions.Add(positions[i]);
                    normals.Add(normals[i]);
                    tangents.Add(tangents[i]);
                    uv.Add(uv[i] + new Vector2(2f, 0f));
                    if (coloured) colours.Add(colours[i]);
                    copies.Add(i, copy);
                }
                sleeve[t + k] = copy;
            }
        }
        if (copies.Count == 0) return;

        mesh.Clear();
        mesh.SetVertices(positions);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, uv);
        if (coloured) mesh.SetColors(colours);
        mesh.subMeshCount = subMeshes;
        for (int s = 0; s < subMeshes; s++) mesh.SetTriangles(triangles[s], s);
        mesh.RecalculateBounds();
    }

    // =====================================================================================================
    // Knitted cuff
    // =====================================================================================================

    /// <summary>Adds the "Cuff" child to the hand model: a ribbed wool band that follows the sleeve near its mouth.</summary>
    public static void BuildCuff(GameObject model, Mesh hand, bool isRight, Material wool, Material edge)
    {
        if (hand == null || hand.subMeshCount < 2)
        {
            Debug.LogWarning("[Zemheri] No sleeve submesh on the hand model; cuff skipped.");
            return;
        }

        string name = isRight ? "Cuff_R" : "Cuff_L";
        string path = MeshDir + "/" + name + ".asset";
        string stamp = "cuff" + CuffRecipe + ":" + MeshHash(hand);

        Mesh mesh = IsFresh(path, stamp) ? AssetDatabase.LoadAssetAtPath<Mesh>(path) : null;
        if (mesh == null)
        {
            mesh = CuffMesh(hand, name);
            if (mesh == null)
            {
                Debug.LogWarning("[Zemheri] Could not find the sleeve rings; cuff skipped for " + name + ".");
                return;
            }
            mesh = SaveMesh(mesh, path, stamp);
        }

        GameObject cuff = new GameObject("Cuff");
        cuff.transform.SetParent(model.transform, false);
        cuff.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = cuff.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = new[] { wool, edge };
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    private sealed class SleeveRing
    {
        public Vector3 Centre;
        public float Along;                                    // distance along the arm from the mouth loop
        public readonly List<Vector3> Points = new List<Vector3>();
        public float[] Angle, Radius;                          // sorted by angle
    }

    private sealed class Sleeve
    {
        public readonly List<SleeveRing> Rings = new List<SleeveRing>();    // in mesh order from the mouth
        private readonly List<SleeveRing> _axis = new List<SleeveRing>();   // sorted along the arm
        private Vector3 _mainDirection, _side;

        public void Prepare(Vector3 mainDirection)
        {
            _mainDirection = mainDirection;
            _side = Vector3.Cross(Vector3.up, mainDirection);
            if (_side.sqrMagnitude < 1e-4f) _side = Vector3.Cross(Vector3.right, mainDirection);
            _side.Normalize();

            _axis.AddRange(Rings);
            _axis.Sort((a, b) => a.Along.CompareTo(b.Along));

            foreach (SleeveRing ring in Rings)
            {
                Frame(ring.Along, out Vector3 dir, out Vector3 u, out Vector3 v);
                int n = ring.Points.Count;
                ring.Angle = new float[n];
                ring.Radius = new float[n];
                for (int i = 0; i < n; i++)
                {
                    Vector3 rel = ring.Points[i] - ring.Centre;
                    rel -= dir * Vector3.Dot(rel, dir);
                    ring.Angle[i] = Mathf.Atan2(Vector3.Dot(rel, v), Vector3.Dot(rel, u));
                    ring.Radius[i] = rel.magnitude;
                }
                Array.Sort(ring.Angle, ring.Radius);
            }
        }

        public Vector3 Centre(float along)
        {
            SleeveRing first = _axis[0], last = _axis[_axis.Count - 1];
            if (along <= first.Along) return first.Centre + _mainDirection * (along - first.Along);
            for (int i = 1; i < _axis.Count; i++)
            {
                if (along > _axis[i].Along) continue;
                SleeveRing a = _axis[i - 1], b = _axis[i];
                return Vector3.Lerp(a.Centre, b.Centre, (along - a.Along) / Mathf.Max(1e-6f, b.Along - a.Along));
            }
            return last.Centre + _mainDirection * (along - last.Along);
        }

        // Right handed in the sense that Cross(u, v) == dir.
        public void Frame(float along, out Vector3 dir, out Vector3 u, out Vector3 v)
        {
            dir = (Centre(along + 0.02f) - Centre(along - 0.02f)).normalized;
            u = (_side - dir * Vector3.Dot(_side, dir)).normalized;
            v = Vector3.Cross(dir, u);
        }

        // Outermost sleeve surface at this place (the rings fold back at the mouth, so several strips may cover it).
        public float Radius(float along, float angle)
        {
            float best = 0f;
            for (int k = 0; k + 1 < Rings.Count; k++)
            {
                SleeveRing a = Rings[k], b = Rings[k + 1];
                if (along < Mathf.Min(a.Along, b.Along) || along > Mathf.Max(a.Along, b.Along)) continue;
                float span = b.Along - a.Along;
                float t = Mathf.Abs(span) < 1e-6f ? 0.5f : (along - a.Along) / span;
                best = Mathf.Max(best, Mathf.Lerp(RingRadius(a, angle), RingRadius(b, angle), t));
            }
            if (best > 0f) return best;
            return RingRadius(along < _axis[0].Along ? _axis[0] : _axis[_axis.Count - 1], angle);
        }

        private static float RingRadius(SleeveRing ring, float angle)
        {
            int n = ring.Angle.Length;
            angle = Mathf.Repeat(angle + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;
            int next = 0;
            while (next < n && ring.Angle[next] < angle) next++;
            int b = next % n, a = (next + n - 1) % n;
            float span = Mathf.Repeat(ring.Angle[b] - ring.Angle[a], Mathf.PI * 2f);
            if (span < 1e-5f) return ring.Radius[a];
            float t = Mathf.Repeat(angle - ring.Angle[a], Mathf.PI * 2f) / span;
            return Mathf.Lerp(ring.Radius[a], ring.Radius[b], Mathf.Clamp01(t));
        }
    }

    // Walks the sleeve's triangles outwards from the loop at its mouth: every step is the next ring of the tube.
    private static Sleeve ReadSleeve(Mesh hand)
    {
        Vector3[] positions = hand.vertices;
        int[] triangles = hand.GetTriangles(1);

        Dictionary<Vector3Int, int> welded = new Dictionary<Vector3Int, int>();
        List<Vector3> points = new List<Vector3>();
        int[] ids = new int[triangles.Length];
        for (int i = 0; i < triangles.Length; i++)
        {
            Vector3 p = positions[triangles[i]];
            Vector3Int key = WeldKey(p);
            if (!welded.TryGetValue(key, out int id)) { id = points.Count; points.Add(p); welded.Add(key, id); }
            ids[i] = id;
        }

        Dictionary<long, int> edgeUse = new Dictionary<long, int>();
        List<int>[] links = new List<int>[points.Count];
        for (int i = 0; i < links.Length; i++) links[i] = new List<int>();
        for (int t = 0; t + 2 < ids.Length; t += 3)
        {
            for (int k = 0; k < 3; k++)
            {
                int a = ids[t + k], b = ids[t + (k + 1) % 3];
                if (a == b) continue;
                long key = ((long)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
                edgeUse.TryGetValue(key, out int used);
                edgeUse[key] = used + 1;
                if (used == 0) { links[a].Add(b); links[b].Add(a); }
            }
        }

        List<int> open = new List<int>();
        foreach (KeyValuePair<long, int> edge in edgeUse)
        {
            if (edge.Value != 1) continue;
            open.Add((int)(edge.Key >> 32));
            open.Add((int)(edge.Key & 0xffffffffL));
        }
        if (open.Count == 0) return null;

        // The arm runs towards -z, so the open loop with the greatest z is the mouth.
        float front = float.MinValue;
        foreach (int i in open) front = Mathf.Max(front, points[i].z);

        int[] level = new int[points.Count];
        for (int i = 0; i < level.Length; i++) level[i] = -1;
        List<int> wave = new List<int>();
        foreach (int i in open)
            if (level[i] < 0 && points[i].z > front - 0.1f) { level[i] = 0; wave.Add(i); }

        Sleeve sleeve = new Sleeve();
        for (int depth = 0; wave.Count > 0; depth++)
        {
            SleeveRing ring = new SleeveRing();
            Vector3 sum = Vector3.zero;
            List<int> next = new List<int>();
            foreach (int i in wave)
            {
                ring.Points.Add(points[i]);
                sum += points[i];
                foreach (int j in links[i])
                    if (level[j] < 0) { level[j] = depth + 1; next.Add(j); }
            }
            ring.Centre = sum / wave.Count;
            if (wave.Count >= 8) sleeve.Rings.Add(ring);
            wave = next;
        }
        if (sleeve.Rings.Count < 4) return null;

        Vector3 mouth = sleeve.Rings[0].Centre;
        Vector3 direction = sleeve.Rings[sleeve.Rings.Count - 1].Centre - mouth;
        foreach (SleeveRing ring in sleeve.Rings)
            if ((ring.Centre - mouth).magnitude > 0.04f) { direction = ring.Centre - mouth; break; }
        direction.Normalize();
        foreach (SleeveRing ring in sleeve.Rings) ring.Along = Vector3.Dot(ring.Centre - mouth, direction);
        sleeve.Prepare(direction);
        return sleeve;
    }

    // Radius of the skin round the arm axis where it cuts the plane at 'along'; 0 where there is none.
    private static float[] SkinRadius(Mesh hand, Sleeve sleeve, float along, int sectors)
    {
        Vector3[] positions = hand.vertices;
        int[] triangles = hand.GetTriangles(0);
        Vector3 centre = sleeve.Centre(along);
        sleeve.Frame(along, out Vector3 dir, out Vector3 u, out Vector3 v);

        float[] limit = new float[sectors];
        for (int s = 0; s < sectors; s++) limit[s] = sleeve.Radius(along, s * Mathf.PI * 2f / sectors) + 0.008f;

        float[] radius = new float[sectors];
        Vector3[] cut = new Vector3[2];
        for (int t = 0; t + 2 < triangles.Length; t += 3)
        {
            int found = 0;
            for (int k = 0; k < 3 && found < 2; k++)
            {
                Vector3 a = positions[triangles[t + k]], b = positions[triangles[t + (k + 1) % 3]];
                float da = Vector3.Dot(a - centre, dir), db = Vector3.Dot(b - centre, dir);
                if ((da < 0f) == (db < 0f)) continue;
                cut[found++] = Vector3.Lerp(a, b, da / (da - db));
            }
            if (found < 2) continue;
            for (int k = 0; k <= 4; k++)
            {
                Vector3 rel = Vector3.Lerp(cut[0], cut[1], k / 4f) - centre;
                float x = Vector3.Dot(rel, u), y = Vector3.Dot(rel, v);
                float r = Mathf.Sqrt(x * x + y * y);
                int s = Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(y, x), Mathf.PI * 2f) / (Mathf.PI * 2f) * sectors) % sectors;
                if (r <= limit[s]) radius[s] = Mathf.Max(radius[s], r);
            }
        }

        // Fill the sectors that no triangle reached from their neighbours.
        for (int pass = 0; pass < sectors; pass++)
        {
            float[] copy = (float[])radius.Clone();
            bool empty = false;
            for (int s = 0; s < sectors; s++)
            {
                if (copy[s] > 0f) continue;
                radius[s] = Mathf.Max(copy[(s + 1) % sectors], copy[(s + sectors - 1) % sectors]);
                if (radius[s] <= 0f) empty = true;
            }
            if (!empty) break;
        }
        return radius;
    }

    private static Mesh CuffMesh(Mesh hand, string name)
    {
        Sleeve sleeve = ReadSleeve(hand);
        if (sleeve == null) return null;

        const int segments = RibCount * SegmentsPerRib;
        const int columns = segments + 1;

        // Profile from the inner lip (inside the skin), over the rolled edge, back along the arm.
        List<float> along = new List<float>();
        List<float> ribScale = new List<float>();
        void Row(float a, float rib) { along.Add(a); ribScale.Add(rib); }
        Row(CuffFront + 0.0040f, 0f);
        Row(CuffFront + 0.0016f, 0f);
        Row(CuffFront + 0.0006f, 0.2f);
        Row(CuffFront + 0.0001f, 0.45f);
        Row(CuffFront, 0.65f);
        Row(CuffFront + 0.0007f, 0.85f);
        Row(CuffFront + 0.0022f, 1f);
        Row(CuffFront + 0.0045f, 1f);
        const int body = 9;
        for (int i = 0; i < body; i++) Row(Mathf.Lerp(CuffFront + 0.0085f, CuffEnd - 0.002f, i / (body - 1f)), 1f);
        Row(CuffEnd, 0.3f);
        int rows = along.Count;

        const int sectors = 48;
        float[] skin = SkinRadius(hand, sleeve, CuffFront + 0.003f, sectors);

        float[][] outer = new float[rows][];
        float window = 8f * Mathf.Deg2Rad;
        for (int i = 0; i < rows; i++)
        {
            float[] raw = new float[segments];
            for (int j = 0; j < segments; j++)
            {
                float angle = j * Mathf.PI * 2f / segments;
                float r = 0f;
                for (int k = -2; k <= 2; k++) r = Mathf.Max(r, sleeve.Radius(along[i], angle + window * k * 0.5f));
                raw[j] = r;
            }
            outer[i] = new float[segments];
            for (int j = 0; j < segments; j++)
            {
                float sum = 0f;
                for (int k = -3; k <= 3; k++) sum += raw[(j + k + segments) % segments];
                float r = Mathf.Max(sum / 7f, raw[j] - 0.0001f) + CuffClearance;
                float wrist = skin[j * sectors / segments];
                if (along[i] < 0.01f && wrist > 0f) r = Mathf.Max(r, wrist + 0.0018f);
                outer[i][j] = r;
            }
        }

        Vector3[,] grid = new Vector3[rows, segments];
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < segments; j++)
            {
                float angle = j * Mathf.PI * 2f / segments;
                int rib = j / SegmentsPerRib;
                float phase = (j % SegmentsPerRib) / (float)SegmentsPerRib;
                float round = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(phase * Mathf.PI)), 0.6f);
                float ribbing = round * RibHeight * (0.85f + 0.15f * Hash(rib, 3, 71)) * ribScale[i];

                // Uneven outline: the edges wander a little along the arm, the surface swells very slightly.
                float frontWeight = 1f - Mathf.Clamp01((along[i] - CuffFront) / 0.016f);
                float endWeight = Mathf.Clamp01((along[i] - (CuffEnd - 0.016f)) / 0.016f);
                float a = along[i]
                    + (0.0007f * Mathf.Sin(3f * angle + 1.3f) + 0.0004f * Mathf.Sin(7f * angle + 0.4f)) * frontWeight
                    + 0.0009f * Mathf.Sin(2f * angle + 0.7f) * endWeight;
                float wobble = 0.00018f * (0.5f + 0.5f * Mathf.Sin(2f * angle + along[i] * 190f))
                             + 0.00012f * (0.5f + 0.5f * Mathf.Sin(5f * angle - along[i] * 310f));

                float outside = outer[i][j];
                float wrist = skin[j * sectors / segments];
                float lip = Mathf.Min(wrist > 0f ? wrist - 0.0004f : outside - 0.004f, outside - 0.003f);
                float radius;
                switch (i)
                {
                    case 0: radius = lip - 0.0008f; break;
                    case 1: radius = lip; break;
                    case 2: radius = Mathf.Lerp(lip, outside, 0.45f) + ribbing; break;
                    case 3: radius = outside - 0.0022f + ribbing; break;
                    case 4: radius = outside - 0.0011f + ribbing; break;
                    case 5: radius = outside - 0.0002f + ribbing; break;
                    case 6: radius = outside + 0.0003f + ribbing + wobble; break;
                    default: radius = outside + ribbing + wobble; break;
                }
                if (i == rows - 1) radius = outside - 0.0010f + ribbing;

                sleeve.Frame(a, out _, out Vector3 u, out Vector3 v);
                grid[i, j] = sleeve.Centre(a) + (u * Mathf.Cos(angle) + v * Mathf.Sin(angle)) * radius;
            }
        }

        float[] length = new float[rows];
        for (int i = 1; i < rows; i++)
        {
            float sum = 0f;
            for (int j = 0; j < segments; j++) sum += Vector3.Distance(grid[i, j], grid[i - 1, j]);
            length[i] = length[i - 1] + sum / segments;
        }

        Vector3[] vertices = new Vector3[rows * columns];
        Vector3[] normals = new Vector3[rows * columns];
        Vector4[] tangents = new Vector4[rows * columns];
        Vector2[] uv = new Vector2[rows * columns];
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < columns; j++)
            {
                int c = j % segments;
                Vector3 round = grid[i, (c + 1) % segments] - grid[i, (c + segments - 1) % segments];
                Vector3 profile = grid[Mathf.Min(i + 1, rows - 1), c] - grid[Mathf.Max(i - 1, 0), c];
                // Cross(round, profile) points out of the wool, matching the triangle order below.
                Vector3 normal = Vector3.Cross(round, profile).normalized;
                Vector3 tangent = (round - normal * Vector3.Dot(normal, round)).normalized;
                int index = i * columns + j;
                vertices[index] = grid[i, c];
                normals[index] = normal;
                tangents[index] = new Vector4(tangent.x, tangent.y, tangent.z, 1f);   // Cross(n, t) runs along +v
                uv[index] = new Vector2(j * RibCount * RibWidth / segments, length[i]);
            }
        }

        List<int> wool = new List<int>();
        List<int> edge = new List<int>();
        for (int i = 0; i + 1 < rows; i++)
        {
            List<int> list = i < EdgeStrips ? edge : wool;
            for (int j = 0; j < segments; j++)
            {
                int a = i * columns + j, b = a + 1, c = a + columns, d = c + 1;
                list.Add(a); list.Add(b); list.Add(c);
                list.Add(c); list.Add(b); list.Add(d);
            }
        }

        Mesh mesh = new Mesh { name = name };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.tangents = tangents;
        mesh.uv = uv;
        mesh.subMeshCount = 2;
        mesh.SetTriangles(wool, 0);
        mesh.SetTriangles(edge, 1);
        mesh.RecalculateBounds();
        return mesh;
    }

    // =====================================================================================================
    // Knitted wool textures
    // =====================================================================================================

    /// <summary>Gives a cuff material the tileable knit textures (uv of the cuff mesh is in metres).</summary>
    public static void ApplyWool(Material material)
    {
        string albedoPath = TexDir + "/HandCuff_Knit_Albedo.png";
        string normalPath = TexDir + "/HandCuff_Knit_Normal.png";
        string stamp = "wool" + WoolRecipe;
        if (!IsFresh(albedoPath, stamp) || !IsFresh(normalPath, stamp)) BakeWool(albedoPath, normalPath, stamp);

        Vector2 scale = new Vector2(1f / WoolTile, 1f / WoolTile);
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath));
        material.SetTextureScale("_BaseMap", scale);   // URP Lit samples the normal map with the same uv
        material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
        material.SetFloat("_BumpScale", 1f);
        material.EnableKeyword("_NORMALMAP");
        material.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(material);
    }

    private static void BakeWool(string albedoPath, string normalPath, string stamp)
    {
        const int n = WoolSize;
        const float ribPixels = n / 2f;          // one rib of the mesh
        const float grooveHalf = 36f;            // purl groove on each side of the rib border
        const float columnWidth = (ribPixels - grooveHalf * 2f) / 2f;
        const int rowsPerTile = 7;
        const float rowHeight = n / (float)rowsPerTile;
        const float yarn = columnWidth * 0.25f;

        float[] height = new float[n * n];
        float[] shade = new float[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float inRib = Mathf.Repeat(x + 0.5f, ribPixels);
                float py = y + 0.5f;
                float h = 0.08f;
                float tone = 1f;
                if (inRib > grooveHalf && inRib < ribPixels - grooveHalf)
                {
                    // Knit columns: rows of V stitches, each arm a short twisted piece of yarn.
                    float cx = Mathf.Repeat(inRib - grooveHalf, columnWidth);
                    float mirrored = Mathf.Min(cx, columnWidth - cx);
                    int row = Mathf.FloorToInt(py / rowHeight);
                    for (int r = row - 2; r <= row + 1; r++)
                    {
                        Vector2 top = new Vector2(columnWidth * 0.14f, (r + 1.3f) * rowHeight);
                        Vector2 bottom = new Vector2(columnWidth * 0.43f, (r + 0.2f) * rowHeight);
                        Vector2 p = new Vector2(mirrored, py);
                        float d = SegmentDistance(p, top, bottom, out float t);
                        if (d >= yarn) continue;
                        float profile = Mathf.Sqrt(1f - d * d / (yarn * yarn));
                        float ply = Mathf.Sin((t * 2.6f + d / yarn * 0.55f) * Mathf.PI * 2f);
                        h = Mathf.Max(h, profile * (0.90f + 0.10f * ply) * (0.82f + 0.18f * Mathf.Sin(t * Mathf.PI)));
                    }
                }
                else
                {
                    // Groove: the flat bumps of the purl stitches, sitting lower and darker.
                    float fromBorder = Mathf.Min(inRib, ribPixels - inRib) / grooveHalf;
                    float inRow = Mathf.Repeat(py / rowHeight + 0.5f, 1f) * 2f - 1f;
                    float bump = Mathf.Sqrt(Mathf.Max(0f, 1f - inRow * inRow));
                    h = 0.08f + 0.34f * bump * (0.65f + 0.35f * Mathf.Clamp01(fromBorder + 0.3f));
                    tone = 0.86f;
                }
                int index = y * n + x;
                float felt = TileNoise(x / 4f, y / 4f, n / 4, n / 4, 11) - 0.5f;
                height[index] = h + felt * 0.16f;
                shade[index] = (0.62f + 0.42f * h) * tone + felt * 0.10f;
            }
        }

        // Fuzz: loose fibres lying across the stitches, wrapped so that the tile stays seamless.
        for (int f = 0; f < 3200; f++)
        {
            Vector2 p = new Vector2(Hash(f, 1, 5) * n, Hash(f, 2, 5) * n);
            float angle = Hash(f, 3, 5) * Mathf.PI * 2f;
            float curl = (Hash(f, 4, 5) - 0.5f) * 0.22f;
            int steps = 8 + (int)(Hash(f, 5, 5) * 18f);
            float tint = (Hash(f, 6, 5) - 0.42f) * 0.22f;
            for (int s = 0; s < steps; s++)
            {
                int x = ((Mathf.FloorToInt(p.x) % n) + n) % n;
                int y = ((Mathf.FloorToInt(p.y) % n) + n) % n;
                float taper = Mathf.Sin((s + 0.5f) / steps * Mathf.PI);
                shade[y * n + x] += tint * taper;
                height[y * n + x] += 0.10f * taper;
                p += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                angle += curl;
            }
        }

        Vector3[] colour = new Vector3[n * n];
        Vector3 sum = Vector3.zero;
        Vector3 baseColour = new Vector3(WoolColour.r, WoolColour.g, WoolColour.b) / 255f;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                int index = y * n + x;
                float dye = 1f + (TileNoise(x / 128f, y / 128f, 4, 4, 21) - 0.5f) * 0.20f
                               + (TileNoise(x / 32f, y / 32f, 16, 16, 22) - 0.5f) * 0.14f
                               + (Hash(x, y, 23) - 0.5f) * 0.09f;
                float warm = TileNoise(x / 16f, y / 16f, 32, 32, 24) - 0.5f;   // undyed wool: brown and grey fibres
                Vector3 c = baseColour * (shade[index] * dye);
                c.x *= 1f + warm * 0.09f;
                c.z *= 1f - warm * 0.11f;
                colour[index] = c;
                sum += c;
            }
        }

        // Bring the average to the wool colour exactly.
        Vector3 mean = sum / (n * n);
        Vector3 gain = new Vector3(baseColour.x / mean.x, baseColour.y / mean.y, baseColour.z / mean.z);
        Color32[] albedo = new Color32[n * n];
        Color32[] normal = new Color32[n * n];
        float perPixel = WoolReliefMeters / (2f * (WoolTile / n));
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                int index = y * n + x;
                albedo[index] = ToColor32(Vector3.Scale(colour[index], gain), 1f);
                float dx = (height[y * n + (x + 1) % n] - height[y * n + (x + n - 1) % n]) * perPixel;
                float dy = (height[((y + 1) % n) * n + x] - height[((y + n - 1) % n) * n + x]) * perPixel;
                normal[index] = EncodeNormal(new Vector3(-dx, -dy, 1f));
            }
        }

        WriteTexture(albedoPath, albedo, n, false, TextureWrapMode.Repeat, stamp);
        WriteTexture(normalPath, normal, n, true, TextureWrapMode.Repeat, stamp);
    }

    // =====================================================================================================
    // Coat sleeve
    // =====================================================================================================

    /// <summary>
    /// The material colour that makes (texture x colour) average to <paramref name="target"/> (sRGB), measured
    /// from the pixels of the texture file and multiplied in the space the shader multiplies in.
    /// </summary>
    public static Color TintFor(Texture2D texture, Color32 target)
    {
        Color plain = target;
        string path = texture != null ? AssetDatabase.GetAssetPath(texture) : null;
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return plain;

        Texture2D copy = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!copy.LoadImage(File.ReadAllBytes(path))) { Object.DestroyImmediate(copy); return plain; }
        Color32[] pixels = copy.GetPixels32();
        Object.DestroyImmediate(copy);

        bool linear = PlayerSettings.colorSpace == ColorSpace.Linear;
        double[] table = new double[256];
        for (int i = 0; i < 256; i++) table[i] = linear ? Mathf.GammaToLinearSpace(i / 255f) : i / 255f;
        double r = 0, g = 0, b = 0;
        foreach (Color32 p in pixels) { r += table[p.r]; g += table[p.g]; b += table[p.b]; }

        float Channel(byte wanted, double total)
        {
            float value = (float)(table[wanted] / Math.Max(1e-4, total / pixels.Length));
            return Mathf.Min(4f, linear ? Mathf.LinearToGammaSpace(value) : value);
        }
        return new Color(Channel(target.r, r), Channel(target.g, g), Channel(target.b, b), 1f);
    }

    /// <summary>Adds the large folds of the coat near the wrist as a detail normal map.</summary>
    public static void ApplyFolds(Material material, Vector2 baseTiling)
    {
        string path = TexDir + "/HandSleeve_Folds_Normal.png";
        string stamp = "fold" + FoldRecipe;
        if (!IsFresh(path, stamp)) BakeFolds(path, stamp);

        Texture2D folds = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (folds == null) return;
        // Detail uv = base uv * scale + offset. The picture covers u 0..2 and v -0.08..1.2 of the sleeve.
        Vector2 scale = new Vector2(0.5f / baseTiling.x, 1f / (1.28f * baseTiling.y));
        Vector2 offset = new Vector2(0f, 0.08f / 1.28f);
        material.SetTexture("_DetailNormalMap", folds);
        material.SetTextureScale("_DetailAlbedoMap", scale);    // URP Lit takes the detail uv from this one
        material.SetTextureOffset("_DetailAlbedoMap", offset);
        material.SetFloat("_DetailAlbedoMapScale", 1f);
        material.SetFloat("_DetailNormalMapScale", 1f);
        material.EnableKeyword("_DETAIL_MULX2");
    }

    private static void BakeFolds(string path, string stamp)
    {
        const int n = FoldSize;
        float[] height = new float[n * n];
        for (int y = 0; y < n; y++)
        {
            float v = -0.08f + (y + 0.5f) / n * 1.28f;
            float metres = v / 2.6f;                       // the FBX lays v = 2.6 per metre of arm
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n;
                float angle = u * Mathf.PI * 2f;
                float noise = TileNoise(u * 8f, metres * 30f, 8, 64, 31) - 0.5f;
                float phase = metres / 0.033f + 0.34f * Mathf.Sin(angle + 1.1f) + 0.18f * Mathf.Sin(2f * angle + 0.3f) + noise * 0.55f;
                float ridge = 0.5f + 0.5f * Mathf.Cos(phase * Mathf.PI * 2f);
                float near = Smooth(0.012f, 0.05f, metres) * (1f - Smooth(0.11f, 0.24f, metres));
                float strength = 0.45f + 0.9f * TileNoise(u * 5f, metres * 18f, 5, 64, 32);
                float drape = Mathf.Sin((2f * u + metres / 0.11f) * Mathf.PI * 2f);
                height[y * n + x] = ridge * ridge * near * strength * 0.0026f
                                  + drape * 0.0011f * Smooth(0.02f, 0.10f, metres) * (1f - Smooth(0.30f, 0.44f, metres))
                                  + (TileNoise(u * 24f, metres * 80f, 24, 64, 33) - 0.5f) * 0.0009f;
            }
        }

        const float stepU = 0.28f / n;             // circumference of the sleeve per texel
        const float stepV = 1.28f / 2.6f / n;
        Color32[] normal = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (height[y * n + (x + 1) % n] - height[y * n + (x + n - 1) % n]) / (2f * stepU);
                float dy = (height[Mathf.Min(y + 1, n - 1) * n + x] - height[Mathf.Max(y - 1, 0) * n + x]) / (2f * stepV);
                normal[y * n + x] = EncodeNormal(new Vector3(-dx, -dy, 1f));
            }
        }
        WriteTexture(path, normal, n, true, TextureWrapMode.Repeat, stamp);
    }

    // =====================================================================================================
    // Skin
    // =====================================================================================================

    /// <summary>
    /// Albedo (smoothness in alpha) and normal map baked for this hand mesh. The anatomy (joints, back and palm) is
    /// read from the unposed WebXR hand the mesh was made from: both share one uv layout.
    /// </summary>
    public static void ApplySkin(Material material, Mesh mesh, bool isRight)
    {
        if (mesh == null) return;
        string side = isRight ? "R" : "L";
        string albedoPath = TexDir + "/HandSkin_" + side + "_Albedo.png";
        string normalPath = TexDir + "/HandSkin_" + side + "_Normal.png";
        string glb = GlbDir + (isRight ? "right.glb" : "left.glb");
        string stamp = "skin" + SkinRecipe + ":" + MeshHash(mesh) + ":" + (File.Exists(glb) ? new FileInfo(glb).Length : 0L);
        if (!IsFresh(albedoPath, stamp) || !IsFresh(normalPath, stamp)) BakeSkin(mesh, glb, isRight, albedoPath, normalPath, stamp);

        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath));
        material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
        material.SetFloat("_BumpScale", 1f);
        material.EnableKeyword("_NORMALMAP");
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Smoothness", 1f);                    // multiplied by the alpha of the albedo
        material.SetFloat("_SmoothnessTextureChannel", 1f);
        material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        EditorUtility.SetDirty(material);
    }

    private static void BakeSkin(Mesh mesh, string glbPath, bool isRight, string albedoPath, string normalPath, string stamp)
    {
        const int res = SkinSize;
        Vector3[] positions = mesh.vertices;
        Vector3[] normals = mesh.normals;
        Vector4[] tangents = mesh.tangents;
        Vector2[] uv = mesh.uv;
        int[] triangles = mesh.GetTriangles(0);

        Raster(uv, triangles, res, out int[] owner, out Vector2[] bary);

        Anatomy anatomy = null;
        try { anatomy = Anatomy.Load(glbPath, isRight); }
        catch (Exception e) { Debug.LogWarning("[Zemheri] Could not read " + glbPath + ": " + e.Message); }

        // Rest pose position and normal of every texel.
        Vector3[] restPosition = null, restNormal = null;
        bool[] restFilled = null;
        if (anatomy != null)
        {
            float bestError = float.MaxValue;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                RasterRestPose(anatomy, attempt == 0, res, out Vector3[] p, out Vector3[] q, out bool[] filled);
                float error = MappingError(positions, uv, triangles, p, filled, res);
                if (error >= bestError) continue;
                bestError = error; restPosition = p; restNormal = q; restFilled = filled;
            }
            if (bestError > 0.6f)
            {
                Debug.LogWarning("[Zemheri] The uv of " + glbPath + " does not match the hand mesh (error " + bestError.ToString("0.00") + "); skin baked without anatomy.");
                anatomy = null;
            }
        }

        Vector3[] colour = new Vector3[res * res];
        float[] smoothness = new float[res * res];
        float[] height = new float[res * res];
        Parallel.For(0, res, y =>
        {
            for (int x = 0; x < res; x++)
            {
                int index = y * res + x;
                int t = owner[index];
                if (t < 0) continue;
                Anatomy used = anatomy != null && restFilled[index] ? anatomy : null;
                Vector3 p, nrm;
                if (used != null) { p = restPosition[index]; nrm = restNormal[index]; }
                else
                {
                    float b1 = bary[index].x, b2 = bary[index].y;
                    p = positions[triangles[t]] * (1f - b1 - b2) + positions[triangles[t + 1]] * b1 + positions[triangles[t + 2]] * b2;
                    nrm = normals[triangles[t]];
                }
                ShadeSkin(used, p, nrm, out colour[index], out smoothness[index], out height[index]);
            }
        });

        // Height field -> tangent space normals of this mesh, measured on its surface (no seams, any uv distortion).
        Vector3[] relief = new Vector3[res * res];
        Parallel.For(0, res, y =>
        {
            for (int x = 0; x < res; x++)
            {
                int index = y * res + x;
                int t = owner[index];
                if (t < 0) continue;
                relief[index] = new Vector3(0f, 0f, 1f);
                int i0 = triangles[t], i1 = triangles[t + 1], i2 = triangles[t + 2];
                Vector3 e1 = positions[i1] - positions[i0], e2 = positions[i2] - positions[i0];
                Vector2 d1 = uv[i1] - uv[i0], d2 = uv[i2] - uv[i0];
                float det = d1.x * d2.y - d2.x * d1.y;
                if (Mathf.Abs(det) < 1e-12f) continue;
                Vector3 pu = (e1 * d2.y - e2 * d1.y) / det;
                Vector3 pv = (e2 * d1.x - e1 * d2.x) / det;

                int left = x > 0 && owner[index - 1] >= 0 ? index - 1 : index;
                int right = x < res - 1 && owner[index + 1] >= 0 ? index + 1 : index;
                int down = y > 0 && owner[index - res] >= 0 ? index - res : index;
                int up = y < res - 1 && owner[index + res] >= 0 ? index + res : index;
                float hu = right == left ? 0f : (height[right] - height[left]) * res / (right - left);
                float hv = up == down ? 0f : (height[up] - height[down]) * res / ((up - down) / res);

                float ee = Vector3.Dot(pu, pu), ff = Vector3.Dot(pu, pv), gg = Vector3.Dot(pv, pv);
                float gram = ee * gg - ff * ff;
                if (gram < 1e-20f) continue;
                Vector3 gradient = pu * ((gg * hu - ff * hv) / gram) + pv * ((ee * hv - ff * hu) / gram);
                gradient = Vector3.ClampMagnitude(gradient, 1.2f);

                float b1 = bary[index].x, b2 = bary[index].y, b0 = 1f - b1 - b2;
                Vector3 normal = (normals[i0] * b0 + normals[i1] * b1 + normals[i2] * b2).normalized;
                Vector3 tangent = (Vector3)tangents[i0] * b0 + (Vector3)tangents[i1] * b1 + (Vector3)tangents[i2] * b2;
                tangent = (tangent - normal * Vector3.Dot(normal, tangent)).normalized;
                Vector3 bitangent = Vector3.Cross(normal, tangent) * tangents[i0].w;
                relief[index] = new Vector3(-Vector3.Dot(gradient, tangent), -Vector3.Dot(gradient, bitangent), 1f);
            }
        });

        bool[] covered = new bool[res * res];
        Vector3 colourSum = Vector3.zero;
        float smoothSum = 0f;
        int count = 0;
        for (int i = 0; i < covered.Length; i++)
        {
            covered[i] = owner[i] >= 0;
            if (!covered[i]) continue;
            colourSum += colour[i];
            smoothSum += smoothness[i];
            count++;
        }
        if (count == 0) { Debug.LogError("[Zemheri] The hand mesh has no skin uv; skin not baked."); return; }

        // Grow the islands, fill the rest with the average so that small mip levels do not bleed.
        int[] from = Spread(covered, res, SkinPadding);
        Color32 meanColour = ToColor32(colourSum / count, smoothSum / count);
        Color32 flat = EncodeNormal(new Vector3(0f, 0f, 1f));
        Color32[] albedo = new Color32[res * res];
        Color32[] normalMap = new Color32[res * res];
        for (int i = 0; i < albedo.Length; i++)
        {
            int s = from[i];
            albedo[i] = s < 0 ? meanColour : ToColor32(colour[s], smoothness[s]);
            normalMap[i] = s < 0 ? flat : EncodeNormal(relief[s]);
        }

        WriteTexture(albedoPath, albedo, res, false, TextureWrapMode.Clamp, stamp);
        WriteTexture(normalPath, normalMap, res, true, TextureWrapMode.Clamp, stamp);
    }

    private static void RasterRestPose(Anatomy anatomy, bool flipV, int res, out Vector3[] position, out Vector3[] normal, out bool[] filled)
    {
        Vector2[] uv = new Vector2[anatomy.Uv.Length];
        for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(anatomy.Uv[i].x, flipV ? 1f - anatomy.Uv[i].y : anatomy.Uv[i].y);
        Raster(uv, anatomy.Triangles, res, out int[] owner, out Vector2[] bary);

        bool[] covered = new bool[res * res];
        for (int i = 0; i < covered.Length; i++) covered[i] = owner[i] >= 0;
        int[] from = Spread(covered, res, 24);   // the subdivided mesh reaches a little beyond the coarse islands

        position = new Vector3[res * res];
        normal = new Vector3[res * res];
        filled = new bool[res * res];
        for (int i = 0; i < covered.Length; i++)
        {
            int s = from[i];
            if (s < 0) continue;
            int t = owner[s];
            int i0 = anatomy.Triangles[t], i1 = anatomy.Triangles[t + 1], i2 = anatomy.Triangles[t + 2];
            float b1 = bary[s].x, b2 = bary[s].y, b0 = 1f - b1 - b2;
            position[i] = anatomy.Positions[i0] * b0 + anatomy.Positions[i1] * b1 + anatomy.Positions[i2] * b2;
            normal[i] = (anatomy.Normals[i0] * b0 + anatomy.Normals[i1] * b1 + anatomy.Normals[i2] * b2).normalized;
            filled[i] = true;
        }
    }

    // Median relative difference between edge lengths on the mesh and on the rest pose looked up through the uv.
    private static float MappingError(Vector3[] positions, Vector2[] uv, int[] triangles, Vector3[] rest, bool[] filled, int res)
    {
        List<float> errors = new List<float>();
        int step = Mathf.Max(1, triangles.Length / 3 / 800) * 3;
        for (int t = 0; t + 2 < triangles.Length; t += step)
        {
            int a = triangles[t], b = triangles[t + 1];
            float length = Vector3.Distance(positions[a], positions[b]);
            if (length < 1e-5f) continue;
            int ia = TexelAt(uv[a], res), ib = TexelAt(uv[b], res);
            if (!filled[ia] || !filled[ib]) { errors.Add(2f); continue; }
            errors.Add(Mathf.Abs(Vector3.Distance(rest[ia], rest[ib]) - length) / length);
        }
        if (errors.Count == 0) return float.MaxValue;
        errors.Sort();
        return errors[errors.Count / 2];
    }

    private static int TexelAt(Vector2 uv, int res)
        => Mathf.Clamp((int)(uv.y * res), 0, res - 1) * res + Mathf.Clamp((int)(uv.x * res), 0, res - 1);

    // owner = index of the first of the triangle's three indices, -1 where empty; bary = weights of corners 1 and 2.
    private static void Raster(Vector2[] uv, int[] triangles, int res, out int[] owner, out Vector2[] bary)
    {
        owner = new int[res * res];
        bary = new Vector2[res * res];
        for (int i = 0; i < owner.Length; i++) owner[i] = -1;

        Vector2 half = new Vector2(0.5f, 0.5f);
        for (int t = 0; t + 2 < triangles.Length; t += 3)
        {
            Vector2 a = uv[triangles[t]] * res - half;
            Vector2 b = uv[triangles[t + 1]] * res - half;
            Vector2 c = uv[triangles[t + 2]] * res - half;
            Vector2 ab = b - a, ac = c - a;
            float area = ab.x * ac.y - ab.y * ac.x;
            if (Mathf.Abs(area) < 1e-7f) continue;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
            int x1 = Mathf.Min(res - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
            int y1 = Mathf.Min(res - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float px = x - a.x, py = y - a.y;
                    float w1 = (px * ac.y - py * ac.x) / area;
                    float w2 = (ab.x * py - ab.y * px) / area;
                    if (w1 < -1e-4f || w2 < -1e-4f || w1 + w2 > 1.0001f) continue;
                    owner[y * res + x] = t;
                    bary[y * res + x] = new Vector2(w1, w2);
                }
            }
        }
    }

    // For every texel the filled texel it copies from (itself if filled), -1 beyond 'steps' texels.
    private static int[] Spread(bool[] filled, int res, int steps)
    {
        int[] from = new int[filled.Length];
        List<int> wave = new List<int>();
        for (int i = 0; i < filled.Length; i++)
        {
            from[i] = filled[i] ? i : -1;
            if (filled[i]) wave.Add(i);
        }
        List<int> next = new List<int>();
        for (int step = 0; step < steps && wave.Count > 0; step++)
        {
            next.Clear();
            foreach (int i in wave)
            {
                int x = i % res, y = i / res;
                if (x > 0 && from[i - 1] < 0) { from[i - 1] = from[i]; next.Add(i - 1); }
                if (x < res - 1 && from[i + 1] < 0) { from[i + 1] = from[i]; next.Add(i + 1); }
                if (y > 0 && from[i - res] < 0) { from[i - res] = from[i]; next.Add(i - res); }
                if (y < res - 1 && from[i + res] < 0) { from[i + res] = from[i]; next.Add(i + res); }
            }
            List<int> swap = wave; wave = next; next = swap;
        }
        return from;
    }

    // Skin colours (sRGB). Neither pale nor dark; the torch is warm, so they stay on the cool side.
    private static readonly Vector3 SkinBack = Rgb(168, 127, 110);
    private static readonly Vector3 SkinPalm = Rgb(185, 147, 129);
    private static readonly Vector3 SkinCold = Rgb(163, 95, 90);
    private static readonly Vector3 SkinKnuckle = Rgb(153, 94, 84);
    private static readonly Vector3 SkinCrease = Rgb(128, 82, 72);
    private static readonly Vector3 SkinNail = Rgb(177, 120, 113);
    private static readonly Vector3 SkinNailEdge = Rgb(190, 172, 152);
    private static readonly Vector3 SkinLunula = Rgb(194, 154, 144);
    private static readonly Vector3 SkinVein = Rgb(118, 119, 128);
    private static readonly Vector3 SkinDirt = Rgb(74, 55, 41);
    private static readonly Vector3 SkinScar = Rgb(196, 146, 134);

    // p is a point of the rest pose (metres), so every pattern is continuous over the uv seams.
    private static void ShadeSkin(Anatomy anatomy, Vector3 p, Vector3 normal, out Vector3 colour, out float smoothness, out float height)
    {
        float mottle = Fbm(p * 95f);
        float patches = Noise3(p * 48f + new Vector3(7.3f, 1.9f, 4.4f));
        float grain = Noise3(p * 850f);
        float backness = 0.7f, knuckle = 0f, crease = 0f, nail = 0f, scar = 0f, tip = 0f;
        height = 0f;

        int finger = 0, segment = 0;
        float s = 1f, axisDistance = 1f, back = 0f;
        if (anatomy != null)
        {
            anatomy.Nearest(p, out finger, out segment, out s, out axisDistance, out Vector3 dorsal);
            back = Vector3.Dot(normal, dorsal);
            backness = Smooth(-0.35f, 0.35f, back);
        }

        colour = Vector3.Lerp(SkinPalm, SkinBack, backness);
        colour = Vector3.Lerp(colour, SkinCold, Smooth(0.50f, 0.70f, mottle) * 0.34f);   // winter: blotchy
        colour *= 1f + (patches - 0.5f) * 0.11f + (grain - 0.5f) * 0.07f;

        if (anatomy != null)
        {
            Finger f = anatomy.Fingers[finger];
            float a = Vector3.Dot(p - anatomy.Wrist, anatomy.Forward);
            float b = Vector3.Dot(p - anatomy.Wrist, anatomy.Across);
            float wiggle = (Noise3(p * 420f) - 0.5f) * 0.0018f;
            float palmness = 1f - backness;

            // Cold finger tips, and the side of the thumb and forefinger.
            tip = 1f - Smooth(0.006f, 0.034f, s);
            colour = Vector3.Lerp(colour, SkinCold, tip * 0.55f);
            if (finger <= 1)
            {
                float side = (1f - Mathf.Abs(back)) * (1f - Smooth(0.05f, 0.09f, s));
                colour = Vector3.Lerp(colour, SkinCold, side * (finger == 0 ? 0.42f : 0.24f));
            }

            // Knuckles.
            for (int k = 1; k < anatomy.Fingers.Length; k++)
                knuckle = Mathf.Max(knuckle, Gauss(Vector3.Distance(p, anatomy.Fingers[k].Knuckle), 0.0105f) * 0.75f);
            if (axisDistance < 0.018f)
            {
                knuckle = Mathf.Max(knuckle, Gauss(s - f.Mid, 0.0062f) * 0.68f);
                if (f.Far > 0f) knuckle = Mathf.Max(knuckle, Gauss(s - f.Far, 0.0045f) * 0.45f);
            }
            knuckle *= backness;
            colour = Vector3.Lerp(colour, SkinKnuckle, knuckle);

            if (axisDistance < 0.018f)
            {
                // Wrinkles over the back of the joints, sharp flexion creases on the inner side.
                float wrinkles = Folds(s - f.Mid + wiggle, 0.0021f, 3);
                if (f.Far > 0f) wrinkles = Mathf.Max(wrinkles, Folds(s - f.Far + wiggle, 0.0018f, 2) * 0.7f);
                float flexion = Mathf.Max(Gauss(s - f.Mid - 0.0012f + wiggle * 0.5f, 0.0006f), Gauss(s - f.Mid + 0.0012f + wiggle * 0.5f, 0.0005f) * 0.8f);
                if (f.Far > 0f) flexion = Mathf.Max(flexion, Gauss(s - f.Far + wiggle * 0.5f, 0.0006f) * 0.85f);
                float root = finger == 0 ? f.Base : f.Base - 0.017f;   // the crease where a finger leaves the palm
                flexion = Mathf.Max(flexion, Gauss(s - root + wiggle * 0.5f, 0.0008f));
                crease = Mathf.Max(wrinkles * backness * 0.9f, flexion * palmness);
            }

            Vector2 plan = new Vector2(a, b) + new Vector2(Noise3(p * 160f) - 0.5f, Noise3(p * 160f + new Vector3(3.1f, 8.2f, 5.7f)) - 0.5f) * 0.0026f;
            if (palmness > 0.01f && a < anatomy.Length * 1.02f)
            {
                float lines = 0f;
                foreach (Vector2[] line in anatomy.PalmLines) lines = Mathf.Max(lines, Gauss(PolylineDistance(plan, line), 0.0009f));
                if (a < 0.02f)
                {
                    float across = 1f - Smooth(0.028f, 0.040f, Mathf.Abs(b));
                    float wrist = Mathf.Max(Gauss(a - 0.004f + wiggle, 0.0008f), Gauss(a + 0.006f + wiggle, 0.0008f) * 0.7f);
                    lines = Mathf.Max(lines, wrist * across);
                }
                crease = Mathf.Max(crease, lines * palmness);
            }
            colour = Vector3.Lerp(colour, SkinCrease, crease * 0.45f);
            height -= crease * 0.00022f;

            // Faint veins on the back of the hand.
            if (backness > 0.5f && a < anatomy.Length)
            {
                Vector2 wander = new Vector2(a, b) + new Vector2(Noise3(p * 90f) - 0.5f, Noise3(p * 90f + new Vector3(9.4f, 2.2f, 6.1f)) - 0.5f) * 0.005f;
                float d = 1f;
                foreach (Vector2[] vein in anatomy.Veins) d = Mathf.Min(d, PolylineDistance(wander, vein));
                float strength = Gauss(d, 0.0019f) * Smooth(0.5f, 1f, backness) * (0.55f + 0.45f * Noise3(p * 70f));
                colour = Vector3.Lerp(colour, SkinVein, strength * 0.34f);
                height += strength * 0.00026f;
            }

            // Small healed scratches.
            if (backness > 0.5f)
            {
                Vector2 q = new Vector2(a, b) + new Vector2(wiggle, -wiggle) * 0.4f;
                foreach (Vector2[] scratch in anatomy.Scratches)
                {
                    float d = SegmentDistance(q, scratch[0], scratch[1], out float t);
                    scar = Mathf.Max(scar, Gauss(d, 0.00038f) * Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI))));
                }
                scar *= backness;
                colour = Vector3.Lerp(colour, SkinScar, scar * 0.65f);
                height += scar * 0.00007f;
            }

            // Nails: a slightly raised plate with its cuticle groove, pale free edge and dirt under it.
            if (segment == f.Segments - 1)
            {
                const float start = -0.0035f;
                float centre = (start + f.NailEnd) * 0.5f, halfLength = (f.NailEnd - start) * 0.5f;
                float across = Vector3.Dot(p - f.DistalStart, f.NailSide);
                float x = Mathf.Abs(across / f.NailHalf), y = Mathf.Abs((s - centre) / halfLength);
                float e = Mathf.Pow(x * x * x + y * y * y, 1f / 3f);
                float facing = Smooth(0.15f, 0.55f, Vector3.Dot(normal, f.NailUp));
                nail = (1f - Smooth(0.93f, 1.07f, e)) * facing;
                float cuticle = Gauss(e - 1.13f, 0.10f) * facing;

                Vector3 plate = Vector3.Lerp(SkinNail, SkinNailEdge, 1f - Smooth(start + 0.0022f, start + 0.0032f, s));
                float lunulaX = across / (f.NailHalf * 0.65f), lunulaY = (s - (f.NailEnd - 0.0016f)) / 0.0024f;
                plate = Vector3.Lerp(plate, SkinLunula, Mathf.Exp(-(lunulaX * lunulaX + lunulaY * lunulaY)) * 0.6f);
                plate *= 1f + (Noise3(p * 500f) - 0.5f) * 0.05f;
                colour = Vector3.Lerp(colour, plate, nail * 0.9f);
                colour = Vector3.Lerp(colour, SkinCold, cuticle * 0.25f);
                float under = Gauss(s - (start + 0.0027f), 0.00065f) * nail * Smooth(0.30f, 0.65f, Noise3(p * 600f));
                colour = Vector3.Lerp(colour, SkinDirt, Mathf.Clamp01(under * 0.7f + cuticle * Smooth(0.5f, 0.75f, Noise3(p * 380f)) * 0.3f));
                height += nail * (0.00022f + Mathf.Sin(across * Mathf.PI * 2f / 0.0012f) * 0.000012f) - cuticle * 0.00016f;
            }
        }

        // Dirt that stays in the creases, a little on the tips.
        float grime = crease * Smooth(0.42f, 0.68f, Noise3(p * 160f)) * 0.5f + tip * Smooth(0.60f, 0.80f, Noise3(p * 230f)) * 0.22f * (1f - nail);
        colour = Vector3.Lerp(colour, SkinDirt, grime);

        // Pores, fine criss-cross lines and small unevenness.
        float cell = CellDistance(p / 0.0013f);
        float pore = (1f - Smooth(0.12f, 0.48f, cell)) * Mathf.Lerp(0.45f, 1f, backness) * (1f - nail);
        float ridge = 1f - Mathf.Abs(2f * Noise3(p * 1050f) - 1f);
        height -= pore * 0.000060f + ridge * ridge * ridge * ridge * 0.000032f * (1f - nail);
        height += (Noise3(p * 260f) - 0.5f) * 0.00022f * (1f - nail);
        colour *= 1f - pore * 0.055f;

        smoothness = Mathf.Lerp(0.28f, 0.32f, backness) + (Noise3(p * 130f) - 0.5f) * 0.05f;
        smoothness = Mathf.Lerp(smoothness, 0.22f, Mathf.Clamp01(crease + knuckle * 0.3f + grime));
        smoothness = Mathf.Lerp(smoothness, 0.46f, nail);
        smoothness = Mathf.Clamp(smoothness - pore * 0.04f + scar * 0.04f, 0.16f, 0.50f);
    }

    // A few parallel wrinkles round d = 0, weaker towards the outer ones.
    private static float Folds(float d, float spacing, int count)
    {
        if (Mathf.Abs(d) > spacing * (count + 1)) return 0f;
        float best = 0f;
        for (int i = -count; i <= count; i++)
            best = Mathf.Max(best, Gauss(d - i * spacing, 0.00048f) * (1f - Mathf.Abs(i) / (count + 1f)));
        return best;
    }

    // ---------- Rest pose of the source hand (glTF binary) ----------

#pragma warning disable 0649   // filled by JsonUtility
    [Serializable] private class GltfDocument { public GltfNode[] nodes; public GltfMesh[] meshes; public GltfAccessor[] accessors; public GltfView[] bufferViews; }
    [Serializable] private class GltfNode { public string name; public float[] translation; public float[] rotation; }
    [Serializable] private class GltfMesh { public GltfPrimitive[] primitives; }
    [Serializable] private class GltfPrimitive { public GltfAttributes attributes; public int indices; }
    [Serializable] private class GltfAttributes { public int POSITION; public int NORMAL; public int TEXCOORD_0; }
    [Serializable] private class GltfAccessor { public int bufferView; public int byteOffset; public int componentType; public int count; }
    [Serializable] private class GltfView { public int byteOffset; public int byteStride; }
#pragma warning restore 0649

    private sealed class Finger
    {
        public Vector3[] Joints, Up;
        public float[] FromTip;                  // length of bone between each joint and the tip
        public int Segments;
        public float Base, Mid, Far;             // FromTip of the knuckle, middle and last joint (Far < 0: thumb)
        public Vector3 Knuckle, DistalStart, NailUp, NailSide;
        public float NailEnd, NailHalf;
    }

    private sealed class Anatomy
    {
        public Vector3[] Positions, Normals;
        public Vector2[] Uv;
        public int[] Triangles;
        public readonly Finger[] Fingers = new Finger[5];      // thumb, index, middle, ring, little
        public Vector3 Wrist, Forward, Dorsal, Across;         // Across points to the thumb side
        public float Length;                                   // wrist to the middle knuckle
        public Vector2[][] Veins, PalmLines, Scratches;        // (along, across) on the back or palm

        public static Anatomy Load(string path, bool isRight)
        {
            if (!File.Exists(path)) return null;
            byte[] data = File.ReadAllBytes(path);
            if (data.Length < 28 || BitConverter.ToUInt32(data, 0) != 0x46546C67u) return null;
            int jsonLength = BitConverter.ToInt32(data, 12);
            GltfDocument doc = JsonUtility.FromJson<GltfDocument>(System.Text.Encoding.UTF8.GetString(data, 20, jsonLength));
            int binary = 20 + jsonLength + 8;

            Anatomy anatomy = new Anatomy();
            GltfPrimitive primitive = doc.meshes[0].primitives[0];
            anatomy.Positions = ReadVector3(doc, data, binary, primitive.attributes.POSITION);
            anatomy.Normals = ReadVector3(doc, data, binary, primitive.attributes.NORMAL);

            GltfAccessor uvAccessor = doc.accessors[primitive.attributes.TEXCOORD_0];
            if (uvAccessor.componentType != 5126) return null;
            Start(doc, binary, uvAccessor, 8, out int uvStart, out int uvStride);
            anatomy.Uv = new Vector2[uvAccessor.count];
            for (int i = 0; i < uvAccessor.count; i++)
                anatomy.Uv[i] = new Vector2(BitConverter.ToSingle(data, uvStart + i * uvStride), BitConverter.ToSingle(data, uvStart + i * uvStride + 4));

            GltfAccessor indexAccessor = doc.accessors[primitive.indices];
            int size = indexAccessor.componentType == 5125 ? 4 : indexAccessor.componentType == 5123 ? 2 : 1;
            Start(doc, binary, indexAccessor, size, out int indexStart, out int indexStride);
            anatomy.Triangles = new int[indexAccessor.count];
            for (int i = 0; i < indexAccessor.count; i++)
            {
                int at = indexStart + i * indexStride;
                anatomy.Triangles[i] = size == 4 ? BitConverter.ToInt32(data, at) : size == 2 ? BitConverter.ToUInt16(data, at) : data[at];
            }

            Dictionary<string, GltfNode> nodes = new Dictionary<string, GltfNode>();
            foreach (GltfNode node in doc.nodes)
                if (!string.IsNullOrEmpty(node.name)) nodes[node.name] = node;

            string[] names = { "thumb", "index-finger", "middle-finger", "ring-finger", "pinky-finger" };
            float[] nailHalf = { 0.0076f, 0.0056f, 0.0058f, 0.0054f, 0.0046f };
            for (int f = 0; f < 5; f++)
            {
                string[] joints = f == 0
                    ? new[] { "-metacarpal", "-phalanx-proximal", "-phalanx-distal", "-tip" }
                    : new[] { "-metacarpal", "-phalanx-proximal", "-phalanx-intermediate", "-phalanx-distal", "-tip" };
                Finger finger = new Finger
                {
                    Joints = new Vector3[joints.Length],
                    Up = new Vector3[joints.Length],
                    FromTip = new float[joints.Length],
                    Segments = joints.Length - 1,
                };
                for (int j = 0; j < joints.Length; j++) Joint(nodes[names[f] + joints[j]], out finger.Joints[j], out finger.Up[j]);
                for (int j = joints.Length - 2; j >= 0; j--)
                    finger.FromTip[j] = finger.FromTip[j + 1] + Vector3.Distance(finger.Joints[j], finger.Joints[j + 1]);
                finger.Base = finger.FromTip[1];
                finger.Mid = finger.FromTip[2];
                finger.Far = f == 0 ? -1f : finger.FromTip[3];

                int last = finger.Segments - 1;
                Vector3 direction = (finger.Joints[last + 1] - finger.Joints[last]).normalized;
                finger.DistalStart = finger.Joints[last];
                finger.NailUp = (finger.Up[last] - direction * Vector3.Dot(finger.Up[last], direction)).normalized;
                finger.NailSide = Vector3.Cross(finger.NailUp, direction).normalized;
                finger.NailEnd = f == 0 ? 0.0135f : 0.0105f;
                finger.NailHalf = nailHalf[f];
                anatomy.Fingers[f] = finger;
            }

            // WebXR joints: local +Y points out of the back of the hand.
            Joint(nodes["wrist"], out anatomy.Wrist, out Vector3 wristUp);
            anatomy.Forward = (anatomy.Fingers[2].Joints[1] - anatomy.Wrist).normalized;
            anatomy.Dorsal = (wristUp - anatomy.Forward * Vector3.Dot(wristUp, anatomy.Forward)).normalized;
            anatomy.Across = Vector3.Cross(anatomy.Dorsal, anatomy.Forward).normalized;
            if (Vector3.Dot(anatomy.Fingers[0].Joints[1] - anatomy.Wrist, anatomy.Across) < 0f) anatomy.Across = -anatomy.Across;
            anatomy.Length = Vector3.Dot(anatomy.Fingers[2].Joints[1] - anatomy.Wrist, anatomy.Forward);
            for (int f = 1; f < 5; f++) anatomy.Fingers[f].Knuckle = anatomy.Fingers[f].Joints[1] + anatomy.Dorsal * 0.010f;

            anatomy.Draw(isRight);
            return anatomy;
        }

        // Veins, palm lines and scratches, placed from where this hand's knuckles are.
        private void Draw(bool isRight)
        {
            float l = Length;
            float Side(int f) => Vector3.Dot(Fingers[f].Joints[1] - Wrist, Across);
            float bi = Side(1), bm = Side(2), br = Side(3), bp = Side(4);
            Vector2 P(float along, float across) => new Vector2(along, across);

            Veins = new[]
            {
                new[] { P(l * 0.98f, (bi + bm) * 0.5f), P(l * 0.70f, (bi + bm) * 0.5f - 0.002f), P(l * 0.45f, bm + 0.004f), P(l * 0.17f, bm * 0.5f + 0.004f), P(-0.02f, bm * 0.5f + 0.002f) },
                new[] { P(l * 0.96f, (bm + br) * 0.5f), P(l * 0.68f, (bm + br) * 0.5f - 0.002f), P(l * 0.45f, bm - 0.002f), P(l * 0.28f, bm + 0.002f) },
                new[] { P(l * 0.90f, (br + bp) * 0.5f), P(l * 0.58f, (br + bp) * 0.5f + 0.004f), P(l * 0.25f, br * 0.8f), P(-0.02f, br * 0.6f) },
                new[] { P(l * 0.66f, (bi + bm) * 0.5f - 0.002f), P(l * 0.54f, (bm + br) * 0.5f + 0.002f) },
                new[] { P(l * 0.52f, bi + 0.012f), P(l * 0.22f, bi + 0.004f), P(-0.02f, bi * 0.6f) },
            };
            PalmLines = new[]
            {
                new[] { P(l * 0.80f, bp - 0.008f), P(l * 0.84f, br), P(l * 0.82f, bm), P(l * 0.93f, (bi + bm) * 0.5f) },
                new[] { P(l * 0.74f, bi + 0.010f), P(l * 0.66f, bm), P(l * 0.52f, (br + bp) * 0.5f) },
                new[] { P(l * 0.74f, bi + 0.010f), P(l * 0.56f, (bi + bm) * 0.5f + 0.002f), P(l * 0.32f, bm + 0.006f), P(l * 0.10f, bm + 0.008f) },
            };
            float shift = isRight ? 0f : l * 0.11f;   // the two hands are not scratched alike
            Scratches = new[]
            {
                new[] { P(l * 0.52f + shift, bm + 0.006f), P(l * 0.66f + shift, bm - 0.004f) },
                new[] { P(l * 0.30f + shift, br + 0.002f), P(l * 0.37f + shift, br - 0.010f) },
                new[] { P(l * 0.76f - shift, bi + 0.007f), P(l * 0.83f - shift, bi - 0.001f) },
                new[] { P(l * 0.20f + shift, bm + 0.010f), P(l * 0.23f + shift, bm + 0.021f) },
                new[] { P(l * 1.20f + shift, bi + 0.004f), P(l * 1.24f + shift, bi - 0.005f) },
            };
        }

        /// <summary>Closest bone: finger, bone number, distance from the tip along the bones, and the back direction there.</summary>
        public void Nearest(Vector3 p, out int finger, out int segment, out float fromTip, out float distance, out Vector3 dorsal)
        {
            finger = 0; segment = 0; fromTip = 1f; dorsal = Dorsal;
            float best = float.MaxValue;
            float bestT = 0f;
            for (int f = 0; f < Fingers.Length; f++)
            {
                Finger candidate = Fingers[f];
                for (int i = 0; i < candidate.Segments; i++)
                {
                    Vector3 a = candidate.Joints[i], ab = candidate.Joints[i + 1] - a;
                    float t = Vector3.Dot(p - a, ab) / Mathf.Max(1e-10f, ab.sqrMagnitude);
                    float sqr = (p - a - ab * Mathf.Clamp01(t)).sqrMagnitude;
                    if (sqr >= best) continue;
                    best = sqr; finger = f; segment = i; bestT = t;
                }
            }
            Finger found = Fingers[finger];
            float length = found.FromTip[segment] - found.FromTip[segment + 1];
            // Beyond the tip joint the distance goes negative: the flesh reaches a little past it.
            float along = segment == found.Segments - 1 ? Mathf.Max(0f, bestT) : Mathf.Clamp01(bestT);
            fromTip = found.FromTip[segment] - along * length;
            distance = Mathf.Sqrt(best);
            if (segment > 0 || finger == 0)
                dorsal = Vector3.Lerp(found.Up[segment], found.Up[Mathf.Min(segment + 1, found.Segments - 1)], Mathf.Clamp01(bestT)).normalized;
        }

        private static void Joint(GltfNode node, out Vector3 position, out Vector3 up)
        {
            float[] t = node.translation, r = node.rotation;
            position = t != null && t.Length == 3 ? new Vector3(t[0], t[1], t[2]) : Vector3.zero;
            Quaternion rotation = r != null && r.Length == 4 ? new Quaternion(r[0], r[1], r[2], r[3]) : Quaternion.identity;
            up = rotation * Vector3.up;
        }

        private static void Start(GltfDocument doc, int binary, GltfAccessor accessor, int elementSize, out int start, out int stride)
        {
            GltfView view = doc.bufferViews[accessor.bufferView];
            start = binary + view.byteOffset + accessor.byteOffset;
            stride = view.byteStride > 0 ? view.byteStride : elementSize;
        }

        private static Vector3[] ReadVector3(GltfDocument doc, byte[] data, int binary, int index)
        {
            GltfAccessor accessor = doc.accessors[index];
            if (accessor.componentType != 5126) throw new InvalidDataException("Expected float vectors.");
            Start(doc, binary, accessor, 12, out int start, out int stride);
            Vector3[] result = new Vector3[accessor.count];
            for (int i = 0; i < result.Length; i++)
            {
                int at = start + i * stride;
                result[i] = new Vector3(BitConverter.ToSingle(data, at), BitConverter.ToSingle(data, at + 4), BitConverter.ToSingle(data, at + 8));
            }
            return result;
        }
    }

    // =====================================================================================================
    // Shared helpers
    // =====================================================================================================

    private static Vector3Int WeldKey(Vector3 p)
        => new Vector3Int(Mathf.RoundToInt(p.x * 100000f), Mathf.RoundToInt(p.y * 100000f), Mathf.RoundToInt(p.z * 100000f));

    private static string MeshHash(Mesh mesh)
    {
        Vector3[] positions = mesh.vertices;
        Vector2[] uv = mesh.uv;
        unchecked
        {
            ulong h = 14695981039346656037UL;
            void Add(int value) { h = (h ^ (uint)value) * 1099511628211UL; }
            Add(positions.Length);
            foreach (Vector3 p in positions) { Vector3Int k = WeldKey(p); Add(k.x); Add(k.y); Add(k.z); }
            foreach (Vector2 t in uv) { Add(Mathf.RoundToInt(t.x * 10000f)); Add(Mathf.RoundToInt(t.y * 10000f)); }
            return h.ToString("x16");
        }
    }

    private static bool IsFresh(string path, string stamp)
    {
        if (!File.Exists(path)) return false;
        AssetImporter importer = AssetImporter.GetAtPath(path);
        return importer != null && importer.userData == stamp;
    }

    private static Mesh SaveMesh(Mesh mesh, string path, string stamp)
    {
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models");
        HouseBlockoutBuilder.EnsureFolder(MeshDir);
        Mesh asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (asset == null) AssetDatabase.CreateAsset(mesh, path);
        else
        {
            EditorUtility.CopySerialized(mesh, asset);   // keeps the GUID that scenes point to
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            Object.DestroyImmediate(mesh);
        }
        AssetImporter importer = AssetImporter.GetAtPath(path);
        importer.userData = stamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }

    private static void WriteTexture(string path, Color32[] pixels, int size, bool normal, TextureWrapMode wrap, string stamp)
    {
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Textures");
        HouseBlockoutBuilder.EnsureFolder(TexDir);
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false, normal);
        texture.SetPixels32(pixels);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) { Debug.LogError("[Zemheri] Texture was not imported: " + path); return; }
        importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (!normal)
        {
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
        importer.wrapMode = wrap;
        importer.anisoLevel = 8;
        importer.mipmapEnabled = true;
        importer.maxTextureSize = 1024;
        importer.userData = stamp;
        importer.SaveAndReimport();
    }

    private static Color32 ToColor32(Vector3 c, float alpha)
        => new Color32(ToByte(c.x), ToByte(c.y), ToByte(c.z), ToByte(alpha));

    private static byte ToByte(float v) => (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);

    private static Color32 EncodeNormal(Vector3 n)
    {
        float length = Mathf.Sqrt(n.x * n.x + n.y * n.y + n.z * n.z);
        n = length > 1e-8f ? n / length : new Vector3(0f, 0f, 1f);
        return ToColor32(n * 0.5f + new Vector3(0.5f, 0.5f, 0.5f), 1f);
    }

    private static Vector3 Rgb(int r, int g, int b) => new Vector3(r / 255f, g / 255f, b / 255f);

    private static float Smooth(float from, float to, float x)
    {
        float t = Mathf.Clamp01((x - from) / (to - from));
        return t * t * (3f - 2f * t);
    }

    private static float Gauss(float d, float width)
    {
        float x = d / width;
        return x > 4f || x < -4f ? 0f : Mathf.Exp(-x * x);
    }

    private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b, out float t)
    {
        Vector2 ab = b - a;
        t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-10f, ab.sqrMagnitude));
        return (p - a - ab * t).magnitude;
    }

    private static float PolylineDistance(Vector2 p, Vector2[] line)
    {
        float best = float.MaxValue;
        for (int i = 0; i + 1 < line.Length; i++) best = Mathf.Min(best, SegmentDistance(p, line[i], line[i + 1], out _));
        return best;
    }

    // Own integer-hash noise: the same on every machine and safe inside Parallel.For.
    private static float Hash(int x, int y, int z)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)z * 1440662683u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFFu) / 16777216f;
        }
    }

    private static float Noise3(Vector3 p)
    {
        int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
        float fx = p.x - x, fy = p.y - y, fz = p.z - z;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        fz = fz * fz * (3f - 2f * fz);
        float a = Mathf.Lerp(Hash(x, y, z), Hash(x + 1, y, z), fx);
        float b = Mathf.Lerp(Hash(x, y + 1, z), Hash(x + 1, y + 1, z), fx);
        float c = Mathf.Lerp(Hash(x, y, z + 1), Hash(x + 1, y, z + 1), fx);
        float d = Mathf.Lerp(Hash(x, y + 1, z + 1), Hash(x + 1, y + 1, z + 1), fx);
        return Mathf.Lerp(Mathf.Lerp(a, b, fy), Mathf.Lerp(c, d, fy), fz);
    }

    private static float Fbm(Vector3 p) => Noise3(p) * 0.6f + Noise3(p * 2.13f) * 0.28f + Noise3(p * 4.37f) * 0.12f;

    // Distance to the nearest jittered point of a unit grid (the pores).
    private static float CellDistance(Vector3 p)
    {
        int x = Mathf.FloorToInt(p.x - 0.5f), y = Mathf.FloorToInt(p.y - 0.5f), z = Mathf.FloorToInt(p.z - 0.5f);
        float best = 4f;
        for (int k = 0; k < 8; k++)
        {
            int cx = x + (k & 1), cy = y + ((k >> 1) & 1), cz = z + ((k >> 2) & 1);
            float dx = cx + 0.15f + 0.7f * Hash(cx, cy, cz) - p.x;
            float dy = cy + 0.15f + 0.7f * Hash(cx + 101, cy, cz) - p.y;
            float dz = cz + 0.15f + 0.7f * Hash(cx, cy + 211, cz) - p.z;
            best = Mathf.Min(best, dx * dx + dy * dy + dz * dz);
        }
        return Mathf.Sqrt(best);
    }

    // Value noise that repeats after (periodX, periodY) cells, for the tiling textures.
    private static float TileNoise(float x, float y, int periodX, int periodY, int seed)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        int x0 = ((ix % periodX) + periodX) % periodX, x1 = (x0 + 1) % periodX;
        int y0 = ((iy % periodY) + periodY) % periodY, y1 = (y0 + 1) % periodY;
        return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), fx), Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), fx), fy);
    }
}
