using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// How the first memory looks: a blizzard night in January 2010 seen from a child's height. A height-field of
/// snow with a trodden path, the front of the house with the only warm light in the world, the old man in the
/// doorway, snow-laden firs and a painted wood behind them. Positions the director and the audit rely on
/// (door hinge, door distance, blockers, footstep collider, lights) are the same as in the grey box.
/// Meshes, materials and textures are saved with the prefix "Memory_".
/// </summary>
public static partial class FinaleBuilder
{
    private const string MeshDir = "Assets/_Project/Models/Generated/";
    private const string TextureDir = "Assets/_Project/Textures/";
    private const string MaterialDir = "Assets/_Project/Materials/";
    private const string PolyHaven = "Assets/ThirdParty/PolyHaven/";

    // The snow height field.
    private const float SnowMinX = -15f, SnowMinZ = -10f, SnowWidth = 30f, SnowLength = 46f;
    private const int SnowCellsX = 120, SnowCellsZ = 180;

    // The house front.
    private const float FrontZ = 27.5f;          // outer face of the plaster wall
    private const float WindowLeft = -2.6f, WindowRight = -1.8f, WindowBottom = 1.15f, WindowTop = 1.85f;
    private const float EaveZ = 27.1f, EaveY = 2.72f, RoofPitch = 24.9f;

    private static readonly Color WarmLight = new Color(1f, 0.6f, 0.26f);

    // ------------------------------------------------------------------ ground, firs, backdrop

    private static void BuildGround(Transform set)
    {
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models/Generated");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Textures");

        BuildSnowfield(set);
        BuildWalkCollider(set);
        BuildBlockers(set);
        BuildFirs(set);
        BuildBackdrop(set);
    }

    private static void BuildSnowfield(Transform set)
    {
        Material snow = Textured("Memory_Snow", "snow_02", new Color(0.50f, 0.52f, 0.55f), 0.16f);
        snow.SetFloat("_BumpScale", 0.7f);

        var mesh = new MemoryMesh();
        for (int j = 0; j <= SnowCellsZ; j++)
            for (int i = 0; i <= SnowCellsX; i++)
            {
                float x = SnowMinX + i * SnowWidth / SnowCellsX;
                float z = SnowMinZ + j * SnowLength / SnowCellsZ;
                mesh.Add(new Vector3(x, SnowHeight(x, z), z), new Vector2(x, z) * 0.5f);
            }

        int row = SnowCellsX + 1;
        for (int j = 0; j < SnowCellsZ; j++)
            for (int i = 0; i < SnowCellsX; i++)
            {
                int a = j * row + i, b = a + 1, c = a + row, d = c + 1;
                mesh.Triangle(0, a, c, b);
                mesh.Triangle(0, b, c, d);
            }
        Node("FB_Snow_Surface", set, mesh.Save("Memory_Snowfield"), snow);
    }

    private static float PathCentre(float z) => Mathf.Sin(z * 0.33f) * 0.12f * Mathf.Clamp01((24f - z) / 6f);

    internal static float Ease(float from, float to, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

    // Soft fresh snow, a trodden path to the door and deep drifts beyond where the player can walk.
    private static float SnowHeight(float x, float z)
    {
        float ax = Mathf.Abs(x);
        float broad = Mathf.PerlinNoise(x * 0.33f + 11f, z * 0.33f + 7f);
        float fine = Mathf.PerlinNoise(x * 2.1f + 3f, z * 2.1f + 5f);
        float y = 0.03f + broad * 0.06f + (fine - 0.5f) * 0.016f;

        float side = Mathf.PerlinNoise(x < 0f ? 2.5f : 8.5f, z * 0.16f + 1f);
        float crest = x < 0f ? 5.2f : 5.7f;
        float top = x < 0f ? Mathf.Lerp(0.55f, 0.75f, side) : Mathf.Lerp(0.6f, 1.05f, side);
        y += Ease(3.4f, crest, ax) * top * (1f - 0.6f * Ease(crest, crest + 2f, ax));
        y += Ease(9f, 14f, ax) * broad * 0.6f;

        if (z < FrontZ - 0.2f)
        {
            float off = Mathf.Abs(x - PathCentre(z)) + (fine - 0.5f) * 0.18f;
            float trodden = -0.016f + (Mathf.PerlinNoise(x * 5f + 1f, z * 3.6f) - 0.5f) * 0.03f;
            y = Mathf.Lerp(y, trodden, 1f - Ease(0.45f, 0.72f, off));
        }

        y = Mathf.Lerp(y, -0.012f, (1f - Ease(1f, 1.8f, ax)) * Ease(25.6f, 26.6f, z));   // swept round the step
        if (z > FrontZ - 0.02f && ax < 4.05f) y = -0.08f;                                // under the house
        return y;
    }

    // The height of the built triangles (not of the noise between their corners), for things lying on the snow.
    private static float SnowSurface(float x, float z)
    {
        float cx = SnowWidth / SnowCellsX, cz = SnowLength / SnowCellsZ;
        float u = (x - SnowMinX) / cx, v = (z - SnowMinZ) / cz;
        int i = Mathf.Clamp(Mathf.FloorToInt(u), 0, SnowCellsX - 1), j = Mathf.Clamp(Mathf.FloorToInt(v), 0, SnowCellsZ - 1);
        float fx = u - i, fz = v - j;
        float x0 = SnowMinX + i * cx, z0 = SnowMinZ + j * cz;
        float b = SnowHeight(x0 + cx, z0), c = SnowHeight(x0, z0 + cz);
        if (fx + fz <= 1f)
        {
            float a = SnowHeight(x0, z0);
            return a + (b - a) * fx + (c - a) * fz;
        }
        float d = SnowHeight(x0 + cx, z0 + cz);
        return d + (c - d) * (1f - fx) + (b - d) * (1f - fz);
    }

    // The flat box of the grey box stays, unseen: what the player walks on. "Snow" in its name picks the footsteps.
    private static void BuildWalkCollider(Transform set)
    {
        GameObject ground = HouseBlockoutBuilder.Box("FB_Snow_Ground", new Vector3(0f, -0.25f, 12f), new Vector3(30f, 0.5f, 44f), null, set);
        Object.DestroyImmediate(ground.GetComponent<MeshRenderer>());
        Object.DestroyImmediate(ground.GetComponent<MeshFilter>());
    }

    private static void BuildBlockers(Transform set)
    {
        Blocker(set, "FB_Wall_Left", new Vector3(-4.5f, 1.5f, 12f), new Vector3(0.3f, 3f, 34f));
        Blocker(set, "FB_Wall_Right", new Vector3(4.5f, 1.5f, 12f), new Vector3(0.3f, 3f, 34f));
        Blocker(set, "FB_Wall_Back", new Vector3(0f, 1.5f, -4f), new Vector3(9.3f, 3f, 0.3f));
        Blocker(set, "FB_Wall_Doorway", new Vector3(0f, 1.5f, 27.05f), new Vector3(1.4f, 3f, 0.2f));
        // Close the gaps beside the house front.
        Blocker(set, "FB_Wall_FrontLeft", new Vector3(-2.6f, 1.5f, 27.05f), new Vector3(3.8f, 3f, 0.2f));
        Blocker(set, "FB_Wall_FrontRight", new Vector3(2.6f, 1.5f, 27.05f), new Vector3(3.8f, 3f, 0.2f));
    }

    // Procedural firs: the Poly Haven fir and pine files are 50 to 450 MB each, far over this set's budget.
    private static void BuildFirs(Transform set)
    {
        Material[] materials = FirMaterials();
        Material bark = materials[0], needles = materials[1], snow = materials[2];

        Mesh nearA = FirMesh("Memory_Fir_NearA", 3, 28, 8, 3);
        Mesh nearB = FirMesh("Memory_Fir_NearB", 17, 24, 8, 3);
        Mesh far = FirMesh("Memory_Fir_Far", 29, 15, 7, 2);

        // x, z, height. The left side stays open near x -6 to -9: that is where the tall one walks.
        Vector3[] near =
        {
            new Vector3(7.2f, 4f, 5.2f), new Vector3(8.1f, 11.5f, 6.4f), new Vector3(6.7f, 19.5f, 4.4f),
            new Vector3(7.7f, 27.5f, 6.8f), new Vector3(-10f, 9f, 6f), new Vector3(-10.3f, 22.5f, 7f),
        };
        Vector3[] distant =
        {
            new Vector3(-12.4f, -1f, 8f), new Vector3(-13f, 15f, 9f), new Vector3(-10.8f, 31f, 8.5f),
            new Vector3(11.8f, 1f, 8.5f), new Vector3(12.8f, 18f, 9.5f), new Vector3(-5.6f, 33.5f, 8f),
            new Vector3(5.6f, 34.5f, 9f), new Vector3(-6f, -8.4f, 6f), new Vector3(5.4f, -8f, 5.5f),
        };

        Transform firs = Group("FB_Firs", set, Vector3.zero);
        for (int i = 0; i < near.Length; i++) PlantFir(firs, i % 2 == 0 ? nearA : nearB, near[i], i, bark, needles, snow);
        for (int i = 0; i < distant.Length; i++) PlantFir(firs, far, distant[i], i + near.Length, bark, needles, snow);
    }

    private static void PlantFir(Transform parent, Mesh mesh, Vector3 spot, int index, params Material[] materials)
    {
        float x = spot.x, z = spot.y, height = spot.z;
        GameObject fir = Node("FB_Fir", parent, mesh, materials);
        fir.transform.localPosition = new Vector3(x, SnowSurface(x, z) - 0.15f, z);
        fir.transform.localRotation = Quaternion.Euler(0f, index * 137.5f, 0f);
        fir.transform.localScale = Vector3.one * (height / 6f);
    }

    // In the order of a fir's submeshes.
    internal static Material[] FirMaterials() => new[]
    {
        Textured("Memory_Bark", "bark_brown_02", new Color(0.42f, 0.36f, 0.32f), 0.04f),
        Cutout("Memory_FirNeedles", NeedleTexture(), Color.white),
        Cutout("Memory_FirSnow", FirSnowTexture(), Color.white),
    };

    // Six metres tall at scale 1. Submeshes: bark, needles, the snow lying on them.
    internal static Mesh FirMesh(string name, int seed, int whorls, int branches, int segments)
    {
        var random = new System.Random(seed);
        var mesh = new MemoryMesh();

        var trunk = new List<Vector3[]>
        {
            Ring(new Vector3(0f, -0.2f, 0f), 0.15f, 0.15f, 7), Ring(new Vector3(0f, 3f, 0f), 0.08f, 0.08f, 7),
            Ring(new Vector3(0f, 6f, 0f), 0.01f, 0.01f, 7),
        };
        mesh.Loft(trunk, 0);

        for (int w = 0; w < whorls; w++)
        {
            float t = w / (float)(whorls - 1);
            float y = Mathf.Lerp(0.6f, 5.8f, t);
            float reach = 1.7f * Mathf.Pow(1f - t * 0.9f, 0.9f);
            for (int b = 0; b < branches; b++)
            {
                float angle = (b + Range(random, -0.35f, 0.35f)) / branches * Mathf.PI * 2f + w * 0.83f;
                Vector3 root = new Vector3(0f, y + Range(random, -0.09f, 0.09f), 0f);
                float length = reach * Range(random, 0.72f, 1.18f);
                Frond(mesh, 1, root, angle, length, segments, 0f, 1f, 0.27f, 0f);
                Frond(mesh, 2, root, angle, length, segments, 0.14f, 0.9f, 0.22f, 0.035f);
            }
        }

        // The leader at the tip.
        for (int k = 0; k < 3; k++)
        {
            Vector3 side = Quaternion.Euler(0f, k * 60f, 0f) * Vector3.right * 0.17f;
            Vector3 low = new Vector3(0f, 5.55f, 0f), high = new Vector3(0f, 6.35f, 0f);
            mesh.Quad(1, low - side, low + side, high + side, high - side, Vector3.Cross(side, Vector3.up),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f));
        }
        return mesh.Save(name);
    }

    // A drooping branch: a strip with a raised middle, its outline cut by the texture.
    private static void Frond(MemoryMesh mesh, int sub, Vector3 root, float angle, float length, int segments,
        float from, float to, float halfWidth, float lift)
    {
        Vector3 out_ = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        Vector3 side = new Vector3(-out_.z, 0f, out_.x);
        Vector3 normal = sub == 2 ? (Vector3.up + out_ * 0.25f).normalized : (Vector3.up * 0.75f + out_ * 0.6f).normalized;
        float half = length * halfWidth;
        int first = mesh.Count;

        for (int k = 0; k <= segments; k++)
        {
            float v = k / (float)segments;
            float s = Mathf.Lerp(from, to, v);
            float droop = -0.42f * Mathf.Sin(s * Mathf.PI * 0.65f) + 0.16f * s * s * s;
            Vector3 p = root + out_ * (length * s) + Vector3.up * (length * droop + lift);
            Vector3 fall = Vector3.down * (half * 0.42f);
            mesh.Add(p - side * half + fall, new Vector2(0f, s), normal);
            mesh.Add(p, new Vector2(0.5f, s), normal);
            mesh.Add(p + side * half + fall, new Vector2(1f, s), normal);
        }
        for (int k = 0; k < segments; k++)
            for (int column = 0; column < 2; column++)
            {
                int a = first + k * 3 + column, b = a + 1, c = a + 3, d = c + 1;
                mesh.Triangle(sub, a, c, b);
                mesh.Triangle(sub, b, c, d);
            }
    }

    // A dark wood in snowfall all round, fading into the fog colour. Drawn without fog: the fade is painted in.
    private static void BuildBackdrop(Transform set)
    {
        Texture2D picture = BackdropTexture();
        if (picture == null) return;

        Material material = Asset("Memory_Backdrop", "Sprites/Default");
        material.mainTexture = picture;
        material.SetColor("_Color", Color.white);
        material.renderQueue = 2900;   // before every other see-through thing, so flakes are drawn over it
        EditorUtility.SetDirty(material);

        const int segments = 64;
        const float radius = 29.5f, centreZ = 13f;
        float[] heights = { -6f, 14f, 40f };
        float[] rows = { 0f, 1f, 1f };
        var mesh = new MemoryMesh();
        for (int r = 0; r < heights.Length; r++)
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                mesh.Add(new Vector3(Mathf.Sin(a) * radius, heights[r], centreZ + Mathf.Cos(a) * radius),
                    new Vector2(Mathf.PingPong(i / 8f, 1f), rows[r]));   // mirrored repeats have no seam
            }
        for (int r = 0; r < heights.Length - 1; r++)
            for (int i = 0; i < segments; i++)
            {
                int a = r * (segments + 1) + i, b = a + 1, c = a + segments + 1, d = c + 1;
                mesh.Triangle(0, a, c, b);
                mesh.Triangle(0, b, c, d);
            }
        Mesh ring = mesh.Save("Memory_Backdrop");
        var white = new Color[mesh.Count];                  // the sprite shader multiplies by the vertex colour
        for (int i = 0; i < white.Length; i++) white[i] = Color.white;
        ring.colors = white;
        Node("FB_Backdrop", set, ring, material);
    }

    // ------------------------------------------------------------------ the house

    private static void BuildDoorway(Transform set, List<Light> lights, out Transform hinge, out GameObject cracks)
    {
        BuildWalls(set);
        BuildStoneBase(set);
        BuildTimbers(set);
        BuildRoof(set);
        BuildIcicles(set);
        BuildThreshold(set);
        BuildFirewood(set);
        BuildWindow(set);
        hinge = BuildDoor(set);
        cracks = BuildDoorCracks(set);
        BuildInterior(set);
        BuildPorchLantern(set);

        lights.Add(PointLight("FB_Light_Inside", set, new Vector3(-0.55f, 1.95f, 29.3f), WarmLight, 2.6f, 5f));
        lights.Add(PointLight("FB_Light_Porch", set, new Vector3(0.98f, 1.92f, 27f), WarmLight, 0.9f, 5f));
    }

    private static void BuildWalls(Transform set)
    {
        Material plaster = Textured("Memory_Plaster", "worn_plaster_wall", new Color(0.62f, 0.56f, 0.49f), 0.05f);
        var mesh = new MemoryMesh();
        const float z0 = FrontZ, z1 = FrontZ + 0.2f;
        mesh.Span(0, -4f, WindowLeft, 0.7f, 2.88f, z0, z1);
        mesh.Span(0, WindowRight, -0.66f, 0.7f, 2.88f, z0, z1);
        mesh.Span(0, WindowLeft, WindowRight, 0.7f, WindowBottom, z0, z1);
        mesh.Span(0, WindowLeft, WindowRight, WindowTop, 2.88f, z0, z1);
        mesh.Span(0, 0.66f, 4f, 0.7f, 2.88f, z0, z1);
        mesh.Span(0, -0.66f, 0.66f, 2.3f, 2.88f, z0, z1);
        // Gable ends running back into the snowfall.
        mesh.Span(0, -4f, -3.82f, 0f, 2.9f, z1, 30.6f);
        mesh.Span(0, 3.82f, 4f, 0f, 2.9f, z1, 30.6f);
        Node("FB_House_Walls", set, mesh.Save("Memory_Walls"), plaster);
    }

    // Two courses of rough stones, each one its own lump.
    private static void BuildStoneBase(Transform set)
    {
        Material stone = Textured("Memory_Stone", "stone_wall", new Color(0.6f, 0.6f, 0.65f), 0.12f);
        var random = new System.Random(41);
        var mesh = new MemoryMesh();
        foreach (float side in new[] { -1f, 1f })
        {
            for (int course = 0; course < 2; course++)
                StoneCourse(mesh, random, 0.73f, 3.98f, 4.02f, side, 0.175f + course * 0.35f, FrontZ + 0.05f, 0.17f, 0.1f, 0.135f, 0.014f);
            // Mortar in the shadow behind them.
            mesh.Span(0, side < 0f ? -4f : 0.72f, side < 0f ? -0.72f : 4f, 0f, 0.69f, FrontZ + 0.06f, FrontZ + 0.2f);
        }
        Node("FB_House_Stone", set, mesh.BoxMap().Save("Memory_Stones"), stone);
    }

    // Rough stones in a row along x (mirrored by "side"), started until "until", the last one ending at "end" at the latest.
    internal static void StoneCourse(MemoryMesh mesh, System.Random random, float from, float until, float end, float side,
        float y, float z, float halfHeight, float minDepth, float maxDepth, float rough, int rows = 8, int sides = 14)
    {
        float at = from;
        while (at < until)
        {
            float width = Mathf.Min(Range(random, 0.3f, 0.58f), end - at);
            Vector3 centre = new Vector3(side * (at + width * 0.5f), y, z);
            Vector3 half = new Vector3(width * 0.5f - 0.006f, halfHeight, Range(random, minDepth, maxDepth));
            mesh.Lump(0, centre, half, 0.4f, rough, random, rows, sides);
            at += width;
        }
    }

    private static void BuildTimbers(Transform set)
    {
        Material timber = Textured("Memory_Timber", "dark_wood", new Color(0.52f, 0.42f, 0.34f), 0.14f);
        var mesh = new MemoryMesh();
        foreach (float x in new[] { -3.93f, 3.93f })
            mesh.Span(0, x - 0.09f, x + 0.09f, 0f, 2.88f, FrontZ - 0.07f, FrontZ + 0.15f);
        foreach (float x in new[] { -0.66f, 0.66f })
            mesh.Span(0, x - 0.07f, x + 0.07f, 0f, 2.38f, FrontZ - 0.08f, FrontZ + 0.2f);
        mesh.Span(0, -0.82f, 0.82f, 2.295f, 2.46f, FrontZ - 0.1f, FrontZ + 0.2f);           // door lintel
        mesh.Span(0, -4f, -0.73f, 0.695f, 0.775f, FrontZ - 0.035f, FrontZ + 0.05f);         // sole plate on the stone
        mesh.Span(0, 0.73f, 4f, 0.695f, 0.775f, FrontZ - 0.035f, FrontZ + 0.05f);
        mesh.Span(0, -4.02f, 4.02f, 2.54f, 2.69f, FrontZ - 0.05f, FrontZ + 0.04f);          // wall plate
        for (float x = -3.7f; x <= 3.71f; x += 0.74f)
            mesh.Box(0, new Vector3(x, 2.7f, 27.34f), new Vector3(0.09f, 0.1f, 0.46f), Quaternion.Euler(-RoofPitch, 0f, 0f), new Vector2(x, 0f));
        // The roof boards, front and back slope.
        mesh.Box(0, new Vector3(0f, 3.19f, 28.2f), new Vector3(8.5f, 0.09f, 2.45f), Quaternion.Euler(-RoofPitch, 0f, 0f), Vector2.zero);
        mesh.Box(0, new Vector3(0f, 3.3f, 30.2f), new Vector3(8.5f, 0.09f, 1.98f), Quaternion.Euler(24f, 0f, 0f), Vector2.zero);
        Node("FB_House_Timber", set, mesh.Save("Memory_Timbers"), timber);
    }

    private static Material SnowCapMaterial() => Textured("Memory_SnowCap", "snow_02", new Color(0.60f, 0.63f, 0.67f), 0.2f);

    private static void BuildRoof(Transform set)
    {
        var mesh = new MemoryMesh();
        EaveLip(mesh);
        RoofSheet(mesh, new Vector2(EaveZ + 0.55f, EaveY + 0.25f), new Vector2(29.32f, 3.76f), 8);
        RoofSheet(mesh, new Vector2(29.32f, 3.76f), new Vector2(31.15f, 2.95f), 5);
        Node("FB_Roof_Snow", set, mesh.Save("Memory_RoofSnow"), SnowCapMaterial());
    }

    // The thick rounded lip of snow curling over the eave, swept along x.
    private static void EaveLip(MemoryMesh mesh)
    {
        Vector2[] profile =   // z and y from the edge of the roof boards
        {
            new Vector2(0.62f, 0.41f), new Vector2(0.36f, 0.31f), new Vector2(0.14f, 0.23f), new Vector2(-0.04f, 0.17f),
            new Vector2(-0.12f, 0.085f), new Vector2(-0.115f, 0.01f), new Vector2(-0.065f, -0.045f), new Vector2(0.015f, -0.035f),
            new Vector2(0.07f, 0.005f), new Vector2(0.3f, 0.11f), new Vector2(0.62f, 0.26f),
        };
        const int steps = 90;
        var rings = new List<Vector3[]>();
        for (int i = 0; i <= steps; i++)
        {
            float x = Mathf.Lerp(-4.3f, 4.3f, i / (float)steps);
            float fat = 0.72f + 0.6f * Mathf.PerlinNoise(x * 1.3f + 4f, 0.5f) + 0.15f * Mathf.PerlinNoise(x * 5f, 9f);
            if (i == 0 || i == steps) fat *= 0.35f;
            float hang = Mathf.PerlinNoise(x * 0.9f + 20f, 2f) * 0.05f;
            var ring = new Vector3[profile.Length];
            for (int k = 0; k < profile.Length; k++)
            {
                float out_ = Mathf.Clamp01((0.3f - profile[k].x) / 0.3f);   // only the overhang swells and sags
                float z = EaveZ + profile[k].x * (profile[k].x < 0f ? fat : 1f);
                float y = EaveY + Mathf.Lerp(profile[k].y, profile[k].y * fat - hang, out_);
                ring[k] = new Vector3(x, y, z);
            }
            rings.Add(ring);
        }
        mesh.Loft(rings, 0, 0, true, true);
    }

    private static void RoofSheet(MemoryMesh mesh, Vector2 low, Vector2 high, int along)   // (z, y) pairs
    {
        const int across = 40;
        var p = new Vector3[across + 1, along + 1];
        for (int i = 0; i <= across; i++)
            for (int j = 0; j <= along; j++)
            {
                float x = Mathf.Lerp(-4.3f, 4.3f, i / (float)across);
                Vector2 at = Vector2.Lerp(low, high, j / (float)along);
                float thick = i == 0 || i == across ? 0.01f : 0.09f + 0.1f * Mathf.PerlinNoise(x * 1.1f + at.x, at.x * 1.7f);
                p[i, j] = new Vector3(x, at.y + thick, at.x);
            }
        mesh.Grid(0, p, Vector3.up, 0.5f);
    }

    private static void BuildIcicles(Transform set)
    {
        Material ice = Asset("Memory_Ice", "Universal Render Pipeline/Lit");
        ice.SetColor("_BaseColor", new Color(0.62f, 0.76f, 0.94f, 0.62f));
        ice.SetFloat("_Smoothness", 0.92f);
        Blend(ice, false);

        var mesh = new MemoryMesh();
        float y = EaveY - 0.035f, z = EaveZ - 0.04f;
        Icicles(mesh, new Vector3(-3.9f, y, z), new Vector3(3.9f, y, z), Vector3.forward, 22, new System.Random(7));
        Node("FB_Icicles", set, mesh.Save("Memory_Icicles"), ice);
    }

    // Hanging from the line "from" - "to"; "jitter" is the direction they stray in (across the eave).
    internal static void Icicles(MemoryMesh mesh, Vector3 from, Vector3 to, Vector3 jitter, int count, System.Random random)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 top = Vector3.Lerp(from, to, (i + Range(random, 0.1f, 0.9f)) / count);
            float length = Range(random, 0.06f, 0.2f) + (i % 5 == 2 ? Range(random, 0.1f, 0.24f) : 0f);
            float radius = 0.008f + length * 0.045f;
            top += jitter * Range(random, -0.02f, 0.02f);
            var rings = new List<Vector3[]>
            {
                Ring(top, radius, radius, 7),
                Ring(top + new Vector3(0.002f, -length * 0.35f, 0f), radius * 0.62f, radius * 0.62f, 7),
                Ring(top + new Vector3(-0.002f, -length * 0.7f, 0f), radius * 0.34f, radius * 0.34f, 7),
                Ring(top + new Vector3(0f, -length, 0f), 0.001f, 0.001f, 7),
            };
            mesh.Loft(rings, 0);
        }
    }

    // Two low stone steps, swept on the side the door opens from and still white on the other.
    private static void BuildThreshold(Transform set)
    {
        Material stone = Textured("Memory_Step", "stone_wall", new Color(0.5f, 0.5f, 0.54f), 0.18f);
        var random = new System.Random(13);
        var mesh = new MemoryMesh();
        for (int i = 0; i < 3; i++)
            mesh.Lump(0, new Vector3(-0.63f + i * 0.63f, -0.03f, 27.17f), new Vector3(0.31f, 0.065f, 0.13f), 0.25f, 0.006f, random);
        for (int i = 0; i < 2; i++)
            mesh.Lump(0, new Vector3(-0.39f + i * 0.78f, -0.005f, 27.4f), new Vector3(0.385f, 0.075f, 0.125f), 0.25f, 0.005f, random);
        mesh.Span(0, -0.6f, 0.6f, -0.02f, 0.015f, FrontZ, FrontZ + 0.24f);   // the sill under the door
        Node("FB_Threshold", set, mesh.Save("Memory_Threshold"), stone);

        var snow = new MemoryMesh();
        SnowRidge(snow, new Vector3(-0.95f, 0.033f, 27.17f), 0.6f, 0.11f, 0.045f, 2f);
        SnowRidge(snow, new Vector3(-0.78f, 0.068f, 27.41f), 0.34f, 0.1f, 0.04f, 5f);
        Node("FB_Threshold_Snow", set, snow.Save("Memory_ThresholdSnow"), SnowCapMaterial());
    }

    // A low heap of snow with a flat underside, running along +x from "start".
    internal static void SnowRidge(MemoryMesh mesh, Vector3 start, float length, float halfDepth, float height, float seed,
        float step = 0.07f, int arc = 8)
    {
        int steps = Mathf.Max(4, Mathf.CeilToInt(length / step));
        var rings = new List<Vector3[]>();
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps, x = start.x + length * t;
            float ends = Mathf.Clamp01(Mathf.Min(t, 1f - t) * 7f) * 0.85f + 0.15f;
            float lumpy = 0.7f + 0.65f * Mathf.PerlinNoise(x * 4f + seed, seed);
            var ring = new Vector3[arc + 1];
            for (int k = 0; k <= arc; k++)
            {
                float a = k * Mathf.PI / arc;
                ring[k] = new Vector3(x, start.y + Mathf.Sin(a) * height * lumpy * ends, start.z + Mathf.Cos(a) * halfDepth * ends);
            }
            rings.Add(ring);
        }
        mesh.Loft(rings, 0, 0, true, true);
    }

    // Split wood stacked under the eaves, right of the door, with its own cap of snow.
    private static void BuildFirewood(Transform set)
    {
        Material bark = Textured("Memory_Bark", "bark_brown_02", new Color(0.42f, 0.36f, 0.32f), 0.04f);
        Material cut = Plain("Memory_CutWood", new Color(0.46f, 0.33f, 0.2f), 0.08f);

        var random = new System.Random(23);
        var mesh = new MemoryMesh();
        const float left = 1.55f, right = 3.55f, pitch = 0.135f;
        for (int row = 0; row < 7; row++)
        {
            int count = Mathf.FloorToInt((right - left) / pitch) - (row % 2);
            for (int i = 0; i < count; i++)
            {
                float radius = Range(random, 0.052f, 0.072f);
                Vector3 centre = new Vector3(left + (i + 0.5f + (row % 2) * 0.5f) * pitch, 0.07f + row * 0.115f, 27.29f + Range(random, -0.02f, 0.02f));
                float turn = Range(random, 0f, 6f);
                SplitLog(mesh, centre, radius, turn, 0.15f);
            }
        }
        foreach (float x in new[] { left - 0.06f, right + 0.06f })
            mesh.Span(0, x - 0.035f, x + 0.035f, 0f, 0.92f, 27.2f, 27.3f);
        Node("FB_Firewood", set, mesh.Save("Memory_Firewood"), bark, cut);

        var snow = new MemoryMesh();
        SnowRidge(snow, new Vector3(left - 0.08f, 0.81f, 27.28f), right - left + 0.16f, 0.19f, 0.11f, 9f);
        Node("FB_Firewood_Snow", set, snow.Save("Memory_FirewoodSnow"), SnowCapMaterial());
    }

    // A log lying along z. Submeshes: bark, the two cut ends.
    internal static void SplitLog(MemoryMesh mesh, Vector3 centre, float radius, float turn, float halfLength)
    {
        var rings = new List<Vector3[]>();
        foreach (float end in new[] { -halfLength, halfLength })
        {
            var ring = new Vector3[9];
            for (int k = 0; k < ring.Length; k++)
            {
                float a = turn + k * Mathf.PI * 2f / ring.Length;
                ring[k] = centre + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, end);
            }
            rings.Add(ring);
        }
        mesh.Loft(rings, 0, 1, true, true);
    }

    // ------------------------------------------------------------------ window

    private static void BuildWindow(Transform set)
    {
        Material timber = Textured("Memory_Timber", "dark_wood", new Color(0.52f, 0.42f, 0.34f), 0.14f);
        float middle = (WindowLeft + WindowRight) * 0.5f, height = (WindowBottom + WindowTop) * 0.5f;

        var frame = new MemoryMesh();
        frame.Span(0, WindowLeft - 0.06f, WindowRight + 0.06f, WindowTop - 0.015f, WindowTop + 0.06f, FrontZ - 0.05f, FrontZ + 0.08f);
        frame.Span(0, WindowLeft - 0.055f, WindowLeft + 0.015f, WindowBottom, WindowTop, FrontZ - 0.04f, FrontZ + 0.08f);
        frame.Span(0, WindowRight - 0.015f, WindowRight + 0.055f, WindowBottom, WindowTop, FrontZ - 0.04f, FrontZ + 0.08f);
        frame.Span(0, middle - 0.016f, middle + 0.016f, WindowBottom, WindowTop, FrontZ + 0.04f, FrontZ + 0.07f);
        frame.Span(0, WindowLeft, WindowRight, height + 0.06f, height + 0.085f, FrontZ + 0.042f, FrontZ + 0.068f);
        frame.Span(0, WindowLeft - 0.11f, WindowRight + 0.11f, WindowBottom - 0.05f, WindowBottom + 0.008f, FrontZ - 0.12f, FrontZ + 0.08f);   // sill
        Node("FB_Window_Frame", set, frame.Save("Memory_WindowFrame"), timber);

        var snow = new MemoryMesh();
        SnowRidge(snow, new Vector3(WindowLeft - 0.1f, WindowBottom + 0.006f, FrontZ - 0.065f), WindowRight - WindowLeft + 0.2f, 0.06f, 0.055f, 3f);
        Node("FB_Window_Snow", set, snow.Save("Memory_SillSnow"), SnowCapMaterial());

        BuildCurtain(set);

        // The room beyond: one warm wall, brighter low down where its lamp would stand.
        Material glow = Unlit("Memory_WindowWarm", new Color(1.05f, 0.76f, 0.5f));
        glow.SetTexture("_BaseMap", WindowTexture());
        var wall = new MemoryMesh();
        wall.Facing(0, new Vector3(-2.74f, 1.6f, FrontZ + 0.46f), 1.92f, 1.7f);   // stops inside the room's side wall
        Node("FB_Window_Glow", set, wall.Save("Memory_WindowGlow"), glow);
    }

    // Half drawn: full at the rail, gathered by its cord, loose again below.
    private static void BuildCurtain(Transform set)
    {
        Material cloth = Plain("Memory_Curtain", new Color(0.36f, 0.09f, 0.06f), 0.04f);
        cloth.SetFloat("_Cull", 0f);
        cloth.doubleSidedGI = true;
        EmissionFixer.Enable(cloth);                                     // lamplight through the cloth
        cloth.SetColor("_EmissionColor", new Color(0.2f, 0.045f, 0.025f));

        const int across = 18, down = 14;
        var p = new Vector3[across + 1, down + 1];
        for (int i = 0; i <= across; i++)
            for (int j = 0; j <= down; j++)
            {
                float u = i / (float)across, t = j / (float)down;
                float tie = Mathf.Exp(-Mathf.Pow((t - 0.66f) / 0.17f, 2f));
                float width = 0.46f - 0.27f * tie;
                float fold = Mathf.Sin(u * Mathf.PI * 7f) * (0.026f - 0.012f * tie);
                p[i, j] = new Vector3(WindowLeft - 0.03f + u * width, Mathf.Lerp(WindowTop + 0.02f, WindowBottom - 0.02f, t),
                    FrontZ + 0.13f + fold);
            }
        var mesh = new MemoryMesh();
        mesh.Grid(0, p, Vector3.back, 1f);
        Node("FB_Curtain", set, mesh.Save("Memory_Curtain"), cloth);
    }

    // ------------------------------------------------------------------ door

    private static Transform BuildDoor(Transform set)
    {
        Material dark = Plain("Memory_DoorGap", new Color(0.06f, 0.035f, 0.02f), 0.05f);
        Material planks = Textured("Memory_DoorPlank", "weathered_planks", new Color(0.55f, 0.38f, 0.25f), 0.14f);
        Material iron = IronMaterial();

        Transform hinge = Group("FB_Door_Hinge", set, new Vector3(-0.58f, 0f, 27.68f));
        HouseBlockoutBuilder.Box("FB_Door_Leaf", new Vector3(0.58f, 1.14f, 0f), new Vector3(1.16f, 2.28f, 0.08f), dark, hinge);

        var boards = new MemoryMesh();
        for (int i = 0; i < 5; i++)
            boards.Box(0, new Vector3(0.118f + i * 0.231f, 1.14f, -0.048f), new Vector3(0.224f, 2.265f, 0.018f), Quaternion.identity, new Vector2(i * 0.37f, i * 0.21f));
        Node("FB_Door_Planks", hinge, boards.Save("Memory_DoorPlanks"), planks);

        var metal = new MemoryMesh();
        var random = new System.Random(5);
        foreach (float y in new[] { 0.46f, 1.78f })
        {
            metal.Span(0, 0.01f, 0.98f, y - 0.033f, y + 0.033f, -0.068f, -0.056f);
            for (int i = 0; i < 5; i++)
                metal.Lump(0, new Vector3(0.08f + i * 0.21f, y, -0.068f), new Vector3(0.016f, 0.016f, 0.011f), 1f, 0f, random);
        }
        metal.Lump(0, new Vector3(1.02f, 1.14f, -0.062f), new Vector3(0.035f, 0.035f, 0.012f), 0.6f, 0f, random);
        metal.Torus(0, new Vector3(1.02f, 1.075f, -0.08f), Vector3.right, Vector3.up, 0.062f, 0.009f, 20, 7);
        Node("FB_Door_Iron", hinge, metal.Save("Memory_DoorIron"), iron);
        return hinge;
    }

    // Light leaking round the closed door; hidden when it opens.
    private static GameObject BuildDoorCracks(Transform set)
    {
        Material strip = Glow("Memory_DoorLeak", LeakTexture(), new Color(2.6f, 1.5f, 0.55f));
        Material faint = Glow("Memory_DoorLeakFaint", LeakTexture(), new Color(1.1f, 0.62f, 0.24f));
        Material spill = Glow("Memory_DoorSpill", SpillTexture(), new Color(0.85f, 0.46f, 0.16f));
        const float z = 27.618f;
        Transform leak = Group("FB_Door_Cracks", set, Vector3.zero);

        var latch = new MemoryMesh();
        latch.Facing(0, new Vector3(0.568f, 1.17f, z), 0.085f, 2.22f);
        latch.Facing(0, new Vector3(0f, 0.082f, 27.515f), 1.12f, 0.075f, true);
        Node("FB_Crack_Latch", leak, latch.Save("Memory_LeakLatch"), strip);

        var rest = new MemoryMesh();
        rest.Facing(0, new Vector3(-0.572f, 1.17f, z), 0.055f, 2.2f);
        rest.Facing(0, new Vector3(0f, 2.275f, z), 1.14f, 0.055f, true);
        Node("FB_Crack_Faint", leak, rest.Save("Memory_LeakRest"), faint);   // hinge side and top

        // What falls from under the door onto the steps.
        var floor = new MemoryMesh();
        floor.Flat(0, -0.62f, 0.62f, 0.073f, 27.28f, FrontZ + 0.03f);
        floor.Flat(0, -0.72f, 0.72f, 0.039f, 27.05f, 27.275f);
        Node("FB_Crack_Spill", leak, floor.Save("Memory_LeakSpill"), spill);
        return leak.gameObject;
    }

    // ------------------------------------------------------------------ the room behind the door

    private static void BuildInterior(Transform set)
    {
        BuildRoom(set);
        BuildShelf(set);
        BuildPegs(set);
        BuildStove(set);
    }

    private static void BuildRoom(Transform set)
    {
        Material floor = Textured("Memory_Floor", "old_wooden_floor_02", new Color(0.72f, 0.58f, 0.44f), 0.2f);
        Material plaster = Textured("Memory_PlasterInside", "worn_plaster_wall", new Color(0.86f, 0.72f, 0.55f), 0.05f);
        Material timber = Textured("Memory_Timber", "dark_wood", new Color(0.52f, 0.42f, 0.34f), 0.14f);
        const float z0 = FrontZ + 0.2f, z1 = 29.8f;

        var boards = new MemoryMesh();
        boards.Span(0, -1.75f, 1.75f, -0.04f, 0.012f, z0, z1);
        Node("FB_Floor", set, boards.Save("Memory_Floor"), floor);

        var walls = new MemoryMesh();
        walls.Span(0, -1.9f, 1.9f, 0f, 2.6f, z1, z1 + 0.15f);
        walls.Span(0, -1.9f, -1.75f, 0f, 2.6f, z0, z1);
        walls.Span(0, 1.75f, 1.9f, 0f, 2.6f, z0, z1);
        Node("FB_Room_Walls", set, walls.Save("Memory_RoomWalls"), plaster);

        var beams = new MemoryMesh();
        beams.Span(0, -1.75f, 1.75f, 2.55f, 2.63f, z0, z1);
        for (float z = 28.1f; z < z1; z += 0.55f) beams.Span(0, -1.75f, 1.75f, 2.45f, 2.56f, z, z + 0.11f);
        beams.Span(0, -1.75f, 1.75f, 0f, 0.09f, z1 - 0.025f, z1);
        Node("FB_Room_Timber", set, beams.Save("Memory_RoomTimber"), timber);
    }

    // Copper on a shelf, where the warm light can catch it.
    private static void BuildShelf(Transform set)
    {
        Material timber = Textured("Memory_Timber", "dark_wood", new Color(0.52f, 0.42f, 0.34f), 0.14f);
        var mesh = new MemoryMesh();
        mesh.Span(0, -1.05f, -0.3f, 1.4f, 1.44f, 29.58f, 29.8f);
        mesh.Span(0, -0.98f, -0.94f, 1.24f, 1.4f, 29.72f, 29.8f);
        mesh.Span(0, -0.42f, -0.38f, 1.24f, 1.4f, 29.72f, 29.8f);
        Node("FB_Shelf", set, mesh.Save("Memory_Shelf"), timber);

        Transform copper = Group("FB_Shelf_Copper", set, Vector3.zero);
        PlaceBowl(copper, new Vector3(-0.9f, 1.44f, 29.67f), Quaternion.identity, 1.35f);
        PlaceBowl(copper, new Vector3(-0.66f, 1.58f, 29.775f), Quaternion.Euler(-82f, 0f, 0f), 1.75f);
        PlaceBowl(copper, new Vector3(-0.43f, 1.44f, 29.66f), Quaternion.identity, 1.15f);
    }

    private static void PlaceBowl(Transform parent, Vector3 position, Quaternion turn, float scale)
    {
        Transform bowl = TablewareBuilder.Bowl("Bowl", parent).transform;
        bowl.localPosition = position;
        bowl.localRotation = turn;
        bowl.localScale = Vector3.one * scale;
    }

    // Grown-up pegs, and one low down with a red knob and nothing on it.
    private static void BuildPegs(Transform set)
    {
        Material timber = Textured("Memory_Timber", "dark_wood", new Color(0.52f, 0.42f, 0.34f), 0.14f);
        Material red = Plain("Memory_PegRed", new Color(0.55f, 0.05f, 0.035f), 0.35f);
        var random = new System.Random(19);
        var mesh = new MemoryMesh();
        mesh.Span(0, 0.42f, 0.92f, 1.5f, 1.58f, 29.77f, 29.8f);
        foreach (float x in new[] { 0.5f, 0.84f })
            mesh.Span(0, x - 0.016f, x + 0.016f, 1.524f, 1.556f, 29.69f, 29.77f);
        // The child's one hangs under the shelf, on the side the old man does not stand in front of.
        mesh.Span(0, -0.73f, -0.55f, 0.93f, 1.01f, 29.77f, 29.8f);
        mesh.Span(0, -0.654f, -0.626f, 0.956f, 0.984f, 29.69f, 29.77f);
        mesh.Lump(1, new Vector3(-0.64f, 0.972f, 29.685f), new Vector3(0.032f, 0.032f, 0.026f), 1f, 0f, random);
        Node("FB_Pegs", set, mesh.Save("Memory_Pegs"), timber, red);
    }

    // The stove stands to one side; only its mouth and what it throws on the floor are bright.
    private static void BuildStove(Transform set)
    {
        Material iron = IronMaterial();
        Material fire = Unlit("Memory_StoveFire", new Color(3.2f, 1.1f, 0.25f));
        Material halo = Glow("Memory_StoveHalo", RadialTexture(), new Color(0.9f, 0.36f, 0.08f));

        var mesh = new MemoryMesh();
        mesh.Span(0, 0.98f, 1.42f, 0.16f, 0.68f, 29.02f, 29.5f);
        mesh.Span(0, 0.94f, 1.46f, 0.68f, 0.72f, 28.98f, 29.54f);
        foreach (float x in new[] { 1.01f, 1.39f })
            foreach (float z in new[] { 29.05f, 29.47f })
                mesh.Span(0, x - 0.022f, x + 0.022f, 0f, 0.17f, z - 0.022f, z + 0.022f);
        var pipe = new List<Vector3[]> { Ring(new Vector3(1.24f, 0.72f, 29.34f), 0.065f, 0.065f, 12), Ring(new Vector3(1.24f, 2.55f, 29.34f), 0.065f, 0.065f, 12) };
        mesh.Loft(pipe, 0);
        mesh.Quad(1, new Vector3(0.978f, 0.27f, 29.14f), new Vector3(0.978f, 0.27f, 29.36f), new Vector3(0.978f, 0.45f, 29.36f), new Vector3(0.978f, 0.45f, 29.14f),
            Vector3.left, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        Node("FB_Stove", set, mesh.Save("Memory_Stove"), iron, fire);

        var glow = new MemoryMesh();
        glow.Flat(0, 0.2f, 1.5f, 0.02f, 28.55f, 29.75f);
        glow.Facing(0, new Vector3(1.1f, 0.55f, 29.792f), 1.3f, 1.3f);
        Node("FB_Stove_Glow", set, glow.Save("Memory_StoveGlow"), halo);
    }

    // ------------------------------------------------------------------ porch lantern

    private static void BuildPorchLantern(Transform set)
    {
        Vector3 foot = new Vector3(0.98f, 1.6f, FrontZ - 0.14f);
        var bracket = new MemoryMesh();
        bracket.Span(0, foot.x - 0.011f, foot.x + 0.011f, 1.985f, 2.008f, foot.z - 0.015f, FrontZ);
        bracket.Span(0, foot.x - 0.006f, foot.x + 0.006f, 1.945f, 1.99f, foot.z - 0.006f, foot.z + 0.006f);
        bracket.Span(0, foot.x - 0.035f, foot.x + 0.035f, 1.94f, 2.05f, FrontZ - 0.012f, FrontZ);
        Node("FB_Lantern_Bracket", set, bracket.Save("Memory_LanternBracket"), IronMaterial());

        HangModel(set, foot, 0.36f);

        Material flame = Unlit("Memory_Flame", new Color(4f, 2.2f, 0.75f));
        var wick = new MemoryMesh();
        wick.Lump(0, foot + new Vector3(0f, 0.14f, 0f), new Vector3(0.012f, 0.028f, 0.012f), 1f, 0f, new System.Random(1));
        Node("FB_Lantern_Flame", set, wick.Save("Memory_LanternFlame"), flame);

        Material halo = Glow("Memory_LanternHalo", RadialTexture(), new Color(0.55f, 0.29f, 0.09f));
        var glow = new MemoryMesh();
        glow.Facing(0, new Vector3(foot.x, 1.75f, FrontZ - 0.008f), 1.1f, 1.2f);
        Node("FB_Lantern_Halo", set, glow.Save("Memory_LanternHalo"), halo);
    }

    internal static void HangModel(Transform set, Vector3 foot, float height, string name = "FB_Porch_Lantern")
    {
        const string path = PolyHaven + "Lantern_01/Lantern_01_1k.fbx";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("[Zemheri] Missing " + path + "; the porch has a flame but no lantern."); return; }

        Transform holder = Group(name, set, foot);
        GameObject lantern = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
        foreach (Renderer r in lantern.GetComponentsInChildren<Renderer>(true))
        {
            Material[] slots = r.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
            {
                string slot = slots[i] != null ? slots[i].name : "brass";
                string file = ("Lantern_01_" + slot).Replace(' ', '_').Replace('.', '_');
                Material made = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "PolyHaven/" + file + ".mat");
                slots[i] = made != null ? made : IronMaterial();
            }
            r.sharedMaterials = slots;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
        foreach (Collider c in lantern.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        Bounds bounds = BoundsOf(lantern);
        if (bounds.size.y <= 0.0001f) return;
        lantern.transform.localScale *= height / bounds.size.y;
        bounds = BoundsOf(lantern);
        lantern.transform.position += holder.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
    }

    internal static Bounds BoundsOf(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    // ------------------------------------------------------------------ the old man

    // Where the joints of the posed old man are, in his own space (+z faces the player).
    private struct Figure
    {
        public Vector3 Pelvis, Chest, Neck, Head;
        public Vector3 LampShoulder, LampElbow, LampHand, Shoulder, Elbow, Hand;
    }

    private static Figure DefaultFigure() => new Figure
    {
        Pelvis = new Vector3(0f, 0.9f, 0f), Chest = new Vector3(0f, 1.22f, 0.05f), Neck = new Vector3(0f, 1.45f, 0.11f), Head = new Vector3(0f, 1.53f, 0.14f),
        LampShoulder = new Vector3(-0.19f, 1.38f, 0.08f), LampElbow = new Vector3(-0.3f, 1.12f, 0.1f), LampHand = new Vector3(-0.38f, 0.96f, 0.29f),
        Shoulder = new Vector3(0.19f, 1.38f, 0.08f), Elbow = new Vector3(0.23f, 1.11f, 0.09f), Hand = new Vector3(0.25f, 0.86f, 0.12f),
    };

    // The old man of forty winters ago: a bent figure in a long coat and kalpak with a lamp, against the warm room.
    private static GameObject BuildGrandfather(Transform set, List<Light> lights)
    {
        Transform g = Group("FB_Grandfather", set, new Vector3(0.15f, 0f, 28.25f));
        g.localRotation = Quaternion.Euler(0f, 180f, 0f);   // local +Z faces the player

        Figure figure = DefaultFigure();
        if (!BuildOldMan(g, ref figure)) BuildOldManStandIn(g, figure);
        DressOldMan(g, figure);
        Vector3 lamp = BuildHandLamp(g, figure.LampHand);

        lights.Add(PointLight("Lamp_Light", g, lamp + new Vector3(-0.07f, 0.03f, 0.09f), new Color(1f, 0.55f, 0.2f), 0.7f, 2.8f));
        foreach (Collider c in g.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);   // the kalpak is a primitive
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.allowOcclusionWhenDynamic = false;
        }
        return g.gameObject;
    }

    // The grave digger's clothed villager, posed once; no animator, so the pose stays.
    private static bool BuildOldMan(Transform g, ref Figure figure)
    {
        const string model = "Assets/ThirdParty/Quaternius/UniversalBaseCharacters/Superhero_Male_FullBody.fbx";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(model) == null)
        {
            Debug.LogWarning("[Zemheri] Missing " + model + "; the old man of the memory is a plain silhouette.");
            return false;
        }

        Animator animator = GraveDiggerBuilder.BuildVillager(g, null, 0.92f);
        Transform man = animator.transform;
        Object.DestroyImmediate(animator);

        var bones = new Dictionary<string, Transform>(System.StringComparer.OrdinalIgnoreCase);
        foreach (Transform t in man.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
        ShowFace(man);
        WearBeard(man, bones);
        if (!PoseOldMan(g, bones, ref figure))
        {
            Debug.LogWarning("[Zemheri] The villager's bones have other names now; the old man of the memory is a plain silhouette.");
            Object.DestroyImmediate(man.gameObject);
            for (int i = g.childCount - 1; i >= 0; i--) Object.DestroyImmediate(g.GetChild(i).gameObject);
            figure = DefaultFigure();
            return false;
        }
        return true;
    }

    private static bool PoseOldMan(Transform g, Dictionary<string, Transform> bones, ref Figure figure)
    {
        string[] needed = { "pelvis", "spine_01", "spine_02", "neck_01", "Head", "upperarm_l", "lowerarm_l", "hand_l", "upperarm_r", "lowerarm_r", "hand_r" };
        foreach (string n in needed)
            if (!bones.ContainsKey(n)) return false;

        // Bent with age, the head lifted again enough to look down at a child.
        Bend(g, bones["spine_01"], 8f);
        Bend(g, bones["spine_02"], 8f);
        if (bones.TryGetValue("spine_03", out Transform upper)) Bend(g, upper, 7f);
        Bend(g, bones["neck_01"], 9f);
        Bend(g, bones["Head"], -18f);

        string lampSide = g.InverseTransformPoint(bones["upperarm_l"].position).x < 0f ? "_l" : "_r";
        string freeSide = lampSide == "_l" ? "_r" : "_l";
        Transform shoulder = bones["upperarm" + lampSide], elbow = bones["lowerarm" + lampSide], hand = bones["hand" + lampSide];
        Aim(g, shoulder, elbow, new Vector3(-0.36f, -0.93f, 0.05f));
        Aim(g, elbow, hand, new Vector3(-0.28f, -0.56f, 0.77f));
        Transform shoulder2 = bones["upperarm" + freeSide], elbow2 = bones["lowerarm" + freeSide], hand2 = bones["hand" + freeSide];
        Aim(g, shoulder2, elbow2, new Vector3(0.17f, -0.98f, 0.02f));
        Aim(g, elbow2, hand2, new Vector3(0.05f, -0.99f, 0.13f));

        figure.Pelvis = g.InverseTransformPoint(bones["pelvis"].position);
        figure.Chest = g.InverseTransformPoint((upper != null ? upper : bones["spine_02"]).position);
        figure.Neck = g.InverseTransformPoint(bones["neck_01"].position);
        figure.Head = g.InverseTransformPoint(bones["Head"].position);
        figure.LampShoulder = g.InverseTransformPoint(shoulder.position);
        figure.LampElbow = g.InverseTransformPoint(elbow.position);
        figure.LampHand = g.InverseTransformPoint(hand.position);
        figure.Shoulder = g.InverseTransformPoint(shoulder2.position);
        figure.Elbow = g.InverseTransformPoint(elbow2.position);
        figure.Hand = g.InverseTransformPoint(hand2.position);
        return true;
    }

    private static void Bend(Transform g, Transform bone, float degrees) =>
        bone.rotation = Quaternion.AngleAxis(degrees, g.right) * bone.rotation;

    private static void Aim(Transform g, Transform bone, Transform next, Vector3 direction) =>
        bone.rotation = Quaternion.FromToRotation(next.position - bone.position, g.TransformDirection(direction)) * bone.rotation;

    // The grave digger hides his eyes for his glints; an old man needs his own, and white brows.
    private static void ShowFace(Transform man)
    {
        foreach (SkinnedMeshRenderer smr in man.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.name != "Eyes" && smr.name != "Eyebrows") continue;
            smr.enabled = true;
            smr.sharedMaterial = smr.name == "Eyes"
                ? Plain("Memory_Eyes", new Color(0.05f, 0.035f, 0.03f), 0.5f)
                : Plain("Memory_Beard", new Color(0.6f, 0.59f, 0.56f), 0.06f);
        }
    }

    // The pack's beard is skinned to the same skeleton: hang it on this man's bones by name.
    private static void WearBeard(Transform man, Dictionary<string, Transform> bones)
    {
        const string path = "Assets/ThirdParty/Quaternius/UniversalBaseCharacters/Hair_Beard.fbx";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("[Zemheri] Missing " + path + "; the old man has a plain beard."); return; }

        GameObject source = (GameObject)Object.Instantiate(prefab);
        foreach (SkinnedMeshRenderer smr in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Transform[] from = smr.bones;
            var to = new Transform[from.Length];
            bool complete = from.Length > 0;
            for (int i = 0; i < from.Length; i++)
                complete &= from[i] != null && bones.TryGetValue(from[i].name, out to[i]);
            Transform root = null;
            if (smr.rootBone != null) bones.TryGetValue(smr.rootBone.name, out root);
            if (!complete) continue;

            var beard = new GameObject("Beard");
            beard.transform.SetParent(man, false);
            SkinnedMeshRenderer copy = beard.AddComponent<SkinnedMeshRenderer>();
            copy.sharedMesh = smr.sharedMesh;
            copy.bones = to;
            copy.rootBone = root != null ? root : to[0];
            copy.localBounds = smr.localBounds;
            var materials = new Material[smr.sharedMaterials.Length];
            for (int i = 0; i < materials.Length; i++) materials[i] = Plain("Memory_Beard", new Color(0.6f, 0.59f, 0.56f), 0.06f);
            copy.sharedMaterials = materials;
        }
        Object.DestroyImmediate(source);
    }

    // Used only if the villager model is gone: a head, a kalpak, trousers and boots under the same coat.
    private static void BuildOldManStandIn(Transform g, Figure f)
    {
        var random = new System.Random(2);
        var skin = new MemoryMesh();
        skin.Lump(0, f.Head + new Vector3(0f, 0.08f, 0f), new Vector3(0.095f, 0.125f, 0.105f), 1f, 0f, random);
        skin.Lump(0, f.LampHand, Vector3.one * 0.04f, 1f, 0f, random);
        skin.Lump(0, f.Hand, Vector3.one * 0.04f, 1f, 0f, random);
        Node("Head", g, skin.Save("Memory_StandInHead"), Plain("Memory_Skin", new Color(0.42f, 0.3f, 0.23f), 0.15f));

        var dark = new MemoryMesh();
        var kalpak = new List<Vector3[]> { Ring(f.Head + new Vector3(0f, 0.15f, 0f), 0.11f, 0.12f, 16), Ring(f.Head + new Vector3(0f, 0.26f, -0.01f), 0.09f, 0.1f, 16) };
        dark.Loft(kalpak, 0, 0, false, true);
        foreach (float x in new[] { -0.09f, 0.09f })
        {
            dark.Tube(0, new[] { f.Pelvis + new Vector3(x, 0f, 0f), new Vector3(x, 0.06f, f.Pelvis.z) }, new[] { 0.08f, 0.055f }, 8);
            dark.Lump(0, new Vector3(x, 0.045f, f.Pelvis.z + 0.05f), new Vector3(0.06f, 0.05f, 0.12f), 0.7f, 0f, random);
        }
        Node("Legs", g, dark.Save("Memory_StandInLegs"), CoatMaterial());
    }

    private static Material CoatMaterial() => Plain("Memory_Coat", new Color(0.075f, 0.062f, 0.052f), 0.04f);

    // What makes the outline read as an old man: a long loose coat, thick sleeves, a turned-up collar.
    private static void DressOldMan(Transform g, Figure f)
    {
        var mesh = new MemoryMesh();
        float waist = f.Pelvis.y + 0.14f;
        Vector4[] shape =   // y, centre z, half width, half depth
        {
            new Vector4(0.36f, f.Pelvis.z - 0.01f, 0.29f, 0.21f),
            new Vector4(0.62f, f.Pelvis.z, 0.25f, 0.175f),
            new Vector4(f.Pelvis.y, f.Pelvis.z, 0.215f, 0.155f),
            new Vector4(waist, Mathf.Lerp(f.Pelvis.z, f.Chest.z, 0.4f), 0.2f, 0.145f),
            new Vector4(f.Chest.y, f.Chest.z, 0.235f, 0.17f),
            new Vector4(Mathf.Lerp(f.Chest.y, f.Neck.y, 0.6f), Mathf.Lerp(f.Chest.z, f.Neck.z, 0.45f), 0.23f, 0.145f),
            new Vector4(f.Neck.y - 0.01f, f.Neck.z - 0.02f, 0.095f, 0.095f),
        };
        const int sides = 32;
        var rings = new List<Vector3[]>();
        for (int i = 0; i < shape.Length; i++)
        {
            var ring = new Vector3[sides];
            float loose = Mathf.Clamp01((waist - shape[i].x) / 0.5f);
            for (int k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                float fold = 1f + loose * (0.07f * Mathf.Sin(a * 9f + 1f) + 0.04f * Mathf.Sin(a * 4f));
                ring[k] = new Vector3(Mathf.Cos(a) * shape[i].z * fold, shape[i].x, shape[i].y + Mathf.Sin(a) * shape[i].w * fold);
            }
            rings.Add(ring);
        }
        mesh.Loft(rings, 0, 0, true, false);

        mesh.Tube(0, new[] { f.LampShoulder, f.LampElbow, Vector3.Lerp(f.LampElbow, f.LampHand, 0.86f) }, new[] { 0.085f, 0.064f, 0.05f }, 12);
        mesh.Tube(0, new[] { f.Shoulder, f.Elbow, Vector3.Lerp(f.Elbow, f.Hand, 0.86f) }, new[] { 0.085f, 0.064f, 0.05f }, 12);
        mesh.Torus(0, f.Neck + new Vector3(0f, 0.005f, -0.015f), Vector3.right, new Vector3(0f, 0.15f, 1f).normalized, 0.095f, 0.036f, 20, 8);
        mesh.Tube(0, new[] { new Vector3(0.01f, f.Chest.y + 0.07f, f.Chest.z + 0.165f), new Vector3(0f, f.Pelvis.y, f.Pelvis.z + 0.163f), new Vector3(0.015f, 0.38f, f.Pelvis.z + 0.2f) },
            new[] { 0.012f, 0.012f, 0.012f }, 6);   // the overlap of the front
        Node("FB_Grandfather_Coat", g, mesh.Save("Memory_Coat"), CoatMaterial());
    }

    // A small hand lamp under the fist; returns where its flame is.
    private static Vector3 BuildHandLamp(Transform g, Vector3 hand)
    {
        Vector3 flame = hand + new Vector3(-0.015f, -0.19f, 0.02f);
        var metal = new MemoryMesh();
        metal.Loft(new List<Vector3[]> { Ring(flame + Vector3.down * 0.1f, 0.058f, 0.058f, 14), Ring(flame + Vector3.down * 0.065f, 0.045f, 0.045f, 14) }, 0, 0, true, true);
        metal.Loft(new List<Vector3[]> { Ring(flame + Vector3.up * 0.065f, 0.052f, 0.052f, 14), Ring(flame + Vector3.up * 0.1f, 0.02f, 0.02f, 14) }, 0, 0, true, true);
        foreach (float x in new[] { -0.047f, 0.047f })
            metal.Tube(0, new[] { flame + new Vector3(x, -0.066f, 0f), flame + new Vector3(x, 0.066f, 0f) }, new[] { 0.005f, 0.005f }, 6);
        metal.Tube(0, new[] { flame + new Vector3(-0.047f, 0.07f, 0f), flame + new Vector3(-0.02f, 0.16f, 0f), flame + new Vector3(0.015f, 0.19f, 0f), flame + new Vector3(0.047f, 0.07f, 0f) },
            new[] { 0.004f, 0.004f, 0.004f, 0.004f }, 6);
        Node("FB_Hand_Lamp", g, metal.Save("Memory_HandLamp"), IronMaterial());

        var glass = new MemoryMesh();
        glass.Lump(0, flame, new Vector3(0.038f, 0.064f, 0.038f), 0.8f, 0f, new System.Random(3));
        Node("FB_Hand_Lamp_Glass", g, glass.Save("Memory_HandLampGlass"), Unlit("Memory_LampGlass", new Color(3f, 1.7f, 0.55f)));
        return flame;
    }

    // ------------------------------------------------------------------ prints and snowfall

    // Small prints that come out of the doorway and go past the player, the other way.
    private static void BuildFootprints(Transform set)
    {
        Material print = Asset("Memory_Footprint", "Universal Render Pipeline/Lit");
        print.SetTexture("_BaseMap", FootprintTexture());
        print.SetColor("_BaseColor", Color.white);
        print.SetFloat("_Smoothness", 0.05f);
        print.SetFloat("_SpecularHighlights", 0f);
        print.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        Blend(print, false);
        print.renderQueue = 2950;

        var random = new System.Random(31);
        var mesh = new MemoryMesh();
        int i = 0;
        for (float z = 26f; z >= -5f; z -= 0.45f, i++)
        {
            float x = 0.8f + (i % 2 == 0 ? -0.09f : 0.09f);
            Print(mesh, x, z + 0.03f, Range(random, -8f, 8f));
        }
        Node("FB_Footprints", set, mesh.Save("Memory_Footprints"), print);
    }

    // A decal bent over the snow; the toes (top of the picture) point away from the door.
    private static void Print(MemoryMesh mesh, float x, float z, float yaw)
    {
        const int across = 2, along = 4;
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        int first = mesh.Count;
        for (int j = 0; j <= along; j++)
            for (int i = 0; i <= across; i++)
            {
                float u = i / (float)across, v = j / (float)along;
                Vector3 p = new Vector3(x, 0f, z) + turn * new Vector3((u - 0.5f) * 0.13f, 0f, (0.5f - v) * 0.215f);
                p.y = SnowSurface(p.x, p.z) + 0.006f;
                mesh.Add(p, new Vector2(u, v), Vector3.up);
            }
        for (int j = 0; j < along; j++)
            for (int i = 0; i < across; i++)
            {
                int a = first + j * (across + 1) + i, b = a + 1, c = a + across + 1, d = c + 1;
                mesh.Triangle(0, a, b, c);   // j runs toward -z, so this order faces up
                mesh.Triangle(0, b, d, c);
            }
    }

    private static Transform BuildSnow(Transform set)
    {
        Material flake = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "Particle_Soft.mat");
        if (flake == null) Debug.LogWarning("[Zemheri] Particle_Soft.mat missing (run Zemheri/Build/Phase 2 Systems); the memory has no visible snowfall.");

        // The director keeps this one above the player.
        ParticleSystem fine = Flakes("FB_Snowfall", set, new Vector3(0f, 3f, 0f), flake, new Vector2(0.015f, 0.035f),
            new Color(0.85f, 0.9f, 1f, 0.8f), 800f, 4600, new Vector3(14f, 1f, 16f));
        Flakes("FB_Snowfall_Near", fine.transform, new Vector3(0f, -0.9f, 1.4f), flake, new Vector2(0.045f, 0.08f),
            new Color(0.88f, 0.92f, 1f, 0.4f), 90f, 560, new Vector3(6f, 1f, 7f));
        BuildDriftWisps(set, flake);

        LogTriangles(set);
        return fine.transform;
    }

    private static ParticleSystem Flakes(string name, Transform parent, Vector3 position, Material material, Vector2 size,
        Color color, float rate, int max, Vector3 box)
    {
        ParticleSystem ps = Group(name, parent, position).gameObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = 5f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = color;
        main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = rate;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = box;

        // Driven sideways by the storm.
        ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(1.5f, 2.7f);
        velocity.y = new ParticleSystem.MinMaxCurve(-1.7f, -1.0f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.9f, -0.2f);

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return ps;
    }

    // Long low streaks of blown snow crossing the path.
    private static void BuildDriftWisps(Transform set, Material material)
    {
        ParticleSystem ps = Group("FB_Drift_Wisps", set, new Vector3(-1.5f, 0.11f, 12f)).gameObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4.5f);
        main.startSpeed = 0f;
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(0.12f, 0.34f);
        main.startSizeZ = new ParticleSystem.MinMaxCurve(1f, 1f);
        main.startColor = new Color(0.75f, 0.81f, 0.95f, 0.16f);
        main.maxParticles = 120;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 18f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(7f, 0.08f, 30f);

        ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = new ParticleSystem.MinMaxCurve(0.9f, 1.7f);
        velocity.y = new ParticleSystem.MinMaxCurve(-0.005f, 0.012f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
        colour.enabled = true;
        colour.color = fade;

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        renderer.maxParticleSize = 3f;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static void LogTriangles(Transform set)
    {
        long total = 0;
        foreach (MeshFilter f in set.GetComponentsInChildren<MeshFilter>(true)) total += Triangles(f.sharedMesh);
        foreach (SkinnedMeshRenderer s in set.GetComponentsInChildren<SkinnedMeshRenderer>(true)) total += Triangles(s.sharedMesh);
        Debug.Log("[Zemheri] First memory set: " + total + " triangles.");
    }

    internal static long Triangles(Mesh mesh)
    {
        long count = 0;
        if (mesh != null)
            for (int i = 0; i < mesh.subMeshCount; i++) count += mesh.GetIndexCount(i) / 3;
        return count;
    }

    // ------------------------------------------------------------------ materials

    internal static Material Asset(string name, string shader)
    {
        string path = MaterialDir + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.shader.name != shader) m.shader = Shader.Find(shader);
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static Material Plain(string name, Color color, float smoothness) => HouseBlockoutBuilder.Mat(name, color, smoothness);

    internal static Material IronMaterial()
    {
        Material m = Plain("Memory_Iron", new Color(0.09f, 0.085f, 0.085f), 0.42f);
        m.SetFloat("_Metallic", 0.75f);
        return m;
    }

    internal static Material Textured(string name, string texture, Color tint, float smoothness)
    {
        string diffuse = PolyHaven + texture + "/" + texture + "_diff_2k.jpg";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(diffuse) == null)
        {
            Debug.LogWarning("[Zemheri] Texture missing: " + diffuse + "; " + name + " is a flat colour.");
            return Plain(name, tint * 0.45f, smoothness);
        }
        return HouseBlockoutBuilder.MatTex(name, texture, 1f, tint, smoothness);
    }

    // See-through: alpha blended, or added onto what is behind it.
    internal static void Blend(Material m, bool additive)
    {
        BlendMode destination = additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha;
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)destination);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)destination);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_BlendModePreserveSpecular", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetShaderPassEnabled("DepthOnly", false);
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
    }

    internal static Material Glow(string name, Texture2D mask, Color color)
    {
        Material m = Unlit(name, color);
        m.SetTexture("_BaseMap", mask);
        Blend(m, true);
        return m;
    }

    // Foliage: cut out by its picture's alpha, seen from both sides, no glints.
    internal static Material Cutout(string name, Texture2D picture, Color tint)
    {
        Material m = Plain(name, tint, 0.02f);
        m.SetTexture("_BaseMap", picture);
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", 0.45f);
        m.SetFloat("_Cull", 0f);
        m.SetFloat("_SpecularHighlights", 0f);
        m.SetFloat("_EnvironmentReflections", 0f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        m.SetOverrideTag("RenderType", "TransparentCutout");
        m.renderQueue = (int)RenderQueue.AlphaTest;
        m.doubleSidedGI = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ generated textures

    internal static Texture2D Paint(string name, int width, int height, System.Func<float, float, Color> at, bool cutout = false)
    {
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) pixels[y * width + x] = at((x + 0.5f) / width, (y + 0.5f) / height);
        return SaveTexture(name, width, height, pixels, cutout);
    }

    internal static Texture2D SaveTexture(string name, int width, int height, Color[] pixels, bool cutout)
    {
        string path = TextureDir + name + ".png";
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.SetPixels(pixels);
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.alphaIsTransparency = true;
        importer.mipMapsPreserveCoverage = cutout;
        importer.alphaTestReferenceValue = 0.45f;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Texture2D NeedleTexture() => Paint("Memory_FirNeedles", 128, 256, (u, v) =>
    {
        float d = Mathf.Abs(u - 0.5f) * 2f;
        float width = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(v * 0.9f + 0.09f) * Mathf.PI), 0.6f) * (1f - v * 0.3f);
        float edge = width * (0.72f + 0.45f * Mathf.PerlinNoise(v * 19f, u < 0.5f ? 2f : 7f));
        bool needle = Mathf.Repeat(v * 30f - d * 7f, 1f) < 0.62f;
        bool solid = (d < 0.08f && v < 0.96f) || d < edge * 0.42f || (d < edge && needle);
        float shade = Mathf.PerlinNoise(u * 14f, v * 22f);
        Color colour = Color.Lerp(new Color(0.05f, 0.09f, 0.08f), new Color(0.13f, 0.2f, 0.16f), shade);
        colour.a = solid ? 1f : 0f;
        return colour;
    }, true);

    private static Texture2D FirSnowTexture() => Paint("Memory_FirSnow", 128, 256, (u, v) =>
    {
        float d = Mathf.Abs(u - 0.5f) * 2f;
        float width = Mathf.Sin(Mathf.Clamp01(v * 0.9f + 0.05f) * Mathf.PI) * (0.35f + 0.55f * Mathf.PerlinNoise(v * 9f, u < 0.5f ? 4f : 11f));
        float clump = Mathf.PerlinNoise(u * 9f + 3f, v * 17f) - d * 0.2f;
        float shade = 0.84f + 0.16f * Mathf.PerlinNoise(u * 20f, v * 40f);
        return new Color(0.78f * shade, 0.83f * shade, 0.94f * shade, d < width && clump > 0.37f ? 1f : 0f);
    }, true);

    // A dent: the ball of a small foot and its heel, shadowed inside, with a pale rim of pushed-up snow.
    private static Texture2D FootprintTexture() => Paint("Memory_Footprint", 64, 96, (u, v) =>
    {
        float ball = new Vector2((u - 0.5f) / 0.34f, (v - 0.64f) / 0.27f).magnitude;
        float heel = new Vector2((u - 0.5f) / 0.27f, (v - 0.22f) / 0.17f).magnitude;
        float r = Mathf.Min(ball, heel) + (Mathf.PerlinNoise(u * 9f, v * 13f) - 0.5f) * 0.2f;
        float inside = 1f - Ease(0.75f, 1.08f, r);
        float rim = Mathf.Clamp01(1f - Mathf.Abs(r - 1.18f) / 0.22f) * 0.16f;
        Color dent = new Color(0.16f, 0.19f, 0.26f);
        Color colour = Color.Lerp(new Color(0.86f, 0.9f, 1f), dent, inside);
        colour.a = Mathf.Max(inside * 0.78f, rim);
        return colour;
    });

    // Soft across its width, fading a little at both ends.
    private static Texture2D LeakTexture() => Paint("Memory_LeakStrip", 64, 64, (u, v) =>
    {
        float across = Mathf.Exp(-Mathf.Pow((u - 0.5f) / 0.17f, 2f));
        float ends = Mathf.Clamp01(Mathf.Min(v, 1f - v) * 9f);
        return new Color(1f, 1f, 1f, across * ends * (0.75f + 0.25f * Mathf.PerlinNoise(1f, v * 6f)));
    });

    // Brightest along the door (top of the picture), gone at the far edge of the step.
    private static Texture2D SpillTexture() => Paint("Memory_Spill", 64, 64, (u, v) =>
    {
        float across = 1f - Ease(0.25f, 0.5f, Mathf.Abs(u - 0.5f));
        return new Color(1f, 1f, 1f, across * v * v);
    });

    private static Texture2D RadialTexture() => Paint("Memory_Radial", 64, 64, (u, v) =>
    {
        float r = Mathf.Clamp01(new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f);
        return new Color(1f, 1f, 1f, (1f - r) * (1f - r));
    });

    private static Texture2D WindowTexture() => Paint("Memory_WindowGradient", 64, 64, (u, v) =>
    {
        float r = new Vector2((u - 0.6f) * 2.1f, (v - 0.34f) * 2.4f).magnitude;
        float light = Mathf.Exp(-r * r) * (0.93f + 0.07f * Mathf.PerlinNoise(u * 11f, v * 5f));
        Color colour = Color.Lerp(new Color(0.24f, 0.09f, 0.035f), new Color(1f, 0.72f, 0.36f), light);
        colour.a = 1f;
        return colour;
    });

    // The corridor's night picture, darkened, its sky and foreground faded into the memory's fog colour.
    private static Texture2D BackdropTexture()
    {
        const string source = TextureDir + "Winters_NightView.png";
        if (!File.Exists(source))
        {
            Debug.LogWarning("[Zemheri] " + source + " missing; the memory has no painted wood behind it.");
            return null;
        }

        var picture = new Texture2D(2, 2);
        picture.LoadImage(File.ReadAllBytes(source));
        int width = picture.width, height = picture.height;
        Color[] pixels = picture.GetPixels();
        Object.DestroyImmediate(picture);

        Color fog = new Color(0.05f, 0.07f, 0.11f);   // the director's fog colour
        for (int y = 0; y < height; y++)
        {
            float v = y / (float)(height - 1);
            float keep = Ease(0.14f, 0.32f, v) * (1f - Ease(0.6f, 0.96f, v));
            for (int x = 0; x < width; x++)
            {
                Color c = Color.Lerp(fog, pixels[y * width + x] * 0.35f, keep);
                c.a = 1f;
                pixels[y * width + x] = c;
            }
        }
        return SaveTexture("Memory_Backdrop", width, height, pixels, false);
    }

    // ------------------------------------------------------------------ meshes

    internal static float Range(System.Random random, float from, float to) => from + (float)random.NextDouble() * (to - from);

    // A horizontal ellipse.
    internal static Vector3[] Ring(Vector3 centre, float rx, float rz, int sides)
    {
        var ring = new Vector3[sides];
        for (int k = 0; k < sides; k++)
        {
            float a = k * Mathf.PI * 2f / sides;
            ring[k] = centre + new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz);
        }
        return ring;
    }

    // A mesh without a collider.
    internal static GameObject Node(string name, Transform parent, Mesh mesh, params Material[] materials)
    {
        Transform t = Group(name, parent, Vector3.zero);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = t.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return t.gameObject;
    }

    internal sealed class MemoryMesh
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<List<int>> _subs = new List<List<int>>();
        private readonly Dictionary<int, Vector3> _fixedNormals = new Dictionary<int, Vector3>();
        private readonly List<Vector2Int> _seams = new List<Vector2Int>();

        public int Count => _vertices.Count;

        public int Add(Vector3 p, Vector2 uv)
        {
            _vertices.Add(p);
            _uvs.Add(uv);
            return _vertices.Count - 1;
        }

        public int Add(Vector3 p, Vector2 uv, Vector3 normal)
        {
            int i = Add(p, uv);
            _fixedNormals[i] = normal;
            return i;
        }

        public void Triangle(int sub, int a, int b, int c)
        {
            while (_subs.Count <= sub) _subs.Add(new List<int>());
            _subs[sub].Add(a);
            _subs[sub].Add(b);
            _subs[sub].Add(c);
        }

        private float Toward(int a, int b, int c, Vector3 hint) =>
            Vector3.Dot(Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]), hint);

        private void Oriented(int sub, int a, int b, int c, bool flip) => Triangle(sub, a, flip ? c : b, flip ? b : c);

        /// <summary>Corners in order round the face; it is turned to face "outward".</summary>
        public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward,
            Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int i = Add(a, ua);
            Add(b, ub);
            Add(c, uc);
            Add(d, ud);
            bool flip = Toward(i, i + 1, i + 2, outward) < 0f;
            Oriented(sub, i, i + 1, i + 2, flip);
            Oriented(sub, i, i + 2, i + 3, flip);
        }

        /// <summary>An upright picture facing the player (-z); "sideways" turns the picture a quarter.</summary>
        public void Facing(int sub, Vector3 centre, float width, float height, bool sideways = false)
        {
            Vector3 x = Vector3.right * width * 0.5f, y = Vector3.up * height * 0.5f;
            Vector2 u00 = Vector2.zero, u10 = new Vector2(1f, 0f), u11 = Vector2.one, u01 = new Vector2(0f, 1f);
            if (sideways) Quad(sub, centre - x - y, centre + x - y, centre + x + y, centre - x + y, Vector3.back, u00, u01, u11, u10);
            else Quad(sub, centre - x - y, centre + x - y, centre + x + y, centre - x + y, Vector3.back, u00, u10, u11, u01);
        }

        /// <summary>A picture lying face up; its top is toward +z.</summary>
        public void Flat(int sub, float x0, float x1, float y, float z0, float z1) =>
            Quad(sub, new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), Vector3.up,
                Vector2.zero, new Vector2(1f, 0f), Vector2.one, new Vector2(0f, 1f));

        public void Span(int sub, float x0, float x1, float y0, float y1, float z0, float z1) =>
            Box(sub, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0),
                Quaternion.identity, new Vector2(x0, y0));

        /// <summary>A box with its texture one tile to the metre; "grain" (0 x, 1 y, 2 z) is the side the picture's u runs along.</summary>
        public void Box(int sub, Vector3 centre, Vector3 size, Quaternion turn, Vector2 offset, int grain = -1)
        {
            Vector3 half = size * 0.5f;
            for (int axis = 0; axis < 3; axis++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    // The texture's up stays world up on the sides, and runs front to back on top and bottom.
                    int up = axis == 1 ? 2 : 1, right = 3 - axis - up;
                    if (grain >= 0 && axis != grain) { right = grain; up = 3 - axis - grain; }
                    Vector3 n = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                    n[axis] = half[axis] * sign;
                    u[right] = half[right];
                    v[up] = half[up];
                    Vector2 s = new Vector2(size[right], size[up]);
                    Quad(sub, centre + turn * (n - u - v), centre + turn * (n + u - v), centre + turn * (n + u + v), centre + turn * (n - u + v), turn * n,
                        offset, offset + new Vector2(s.x, 0f), offset + s, offset + new Vector2(0f, s.y));
                }
        }

        /// <summary>An open sheet, turned to face "outward" on the whole.</summary>
        public void Grid(int sub, Vector3[,] p, Vector3 outward, float uvPerMetre)
        {
            int nx = p.GetLength(0) - 1, ny = p.GetLength(1) - 1, row = nx + 1, first = Count;
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                    Add(p[i, j], new Vector2(p[i, j].x, p[i, j].y + p[i, j].z) * uvPerMetre);
            float score = 0f;
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = first + j * row + i, b = a + 1, c = a + row, d = c + 1;
                    score += Toward(a, c, b, outward) + Toward(b, c, d, outward);
                }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = first + j * row + i, b = a + 1, c = a + row, d = c + 1;
                    Oriented(sub, a, c, b, score < 0f);
                    Oriented(sub, b, c, d, score < 0f);
                }
        }

        /// <summary>Skins a row of closed cross-sections, facing away from their centres.</summary>
        public void Loft(IList<Vector3[]> rings, int sub, int capSub = -1, bool capStart = false, bool capEnd = false)
        {
            int n = rings[0].Length, row = n + 1, first = Count;
            var centres = new Vector3[rings.Count];
            float along = 0f;
            for (int i = 0; i < rings.Count; i++)
            {
                Vector3 sum = Vector3.zero;
                for (int s = 0; s < n; s++) sum += rings[i][s];
                centres[i] = sum / n;
                if (i > 0) along += Vector3.Distance(centres[i], centres[i - 1]);
                float around = 0f;
                for (int s = 0; s <= n; s++)
                {
                    if (s > 0) around += Vector3.Distance(rings[i][s % n], rings[i][s - 1]);
                    Add(rings[i][s % n], new Vector2(around, along));
                }
                _seams.Add(new Vector2Int(first + i * row, first + i * row + n));
            }

            float score = 0f;
            for (int i = 0; i < rings.Count - 1; i++)
            {
                Vector3 mid = (centres[i] + centres[i + 1]) * 0.5f;
                for (int s = 0; s < n; s++)
                {
                    int a = first + i * row + s, b = a + 1, c = a + row, d = c + 1;
                    score += Toward(a, b, c, (_vertices[a] + _vertices[b] + _vertices[c]) / 3f - mid);
                    score += Toward(b, d, c, (_vertices[b] + _vertices[d] + _vertices[c]) / 3f - mid);
                }
            }
            for (int i = 0; i < rings.Count - 1; i++)
                for (int s = 0; s < n; s++)
                {
                    int a = first + i * row + s, b = a + 1, c = a + row, d = c + 1;
                    Oriented(sub, a, b, c, score < 0f);
                    Oriented(sub, b, d, c, score < 0f);
                }

            int last = rings.Count - 1, cap = capSub < 0 ? sub : capSub;
            if (capStart) Cap(rings[0], centres[0], centres[0] - centres[1], cap);
            if (capEnd) Cap(rings[last], centres[last], centres[last] - centres[last - 1], cap);
        }

        // Its own vertices, so the edge stays hard.
        private void Cap(Vector3[] ring, Vector3 centre, Vector3 outward, int sub)
        {
            int n = ring.Length, middle = Add(centre, new Vector2(0.5f, 0.5f));
            foreach (Vector3 p in ring)
            {
                Vector3 d = p - centre;
                Add(p, new Vector2(0.5f + (d.x + d.z) * 4f, 0.5f + d.y * 4f + d.z * 2f));
            }
            float score = 0f;
            for (int s = 0; s < n; s++) score += Toward(middle, middle + 1 + s, middle + 1 + (s + 1) % n, outward);
            for (int s = 0; s < n; s++) Oriented(sub, middle, middle + 1 + s, middle + 1 + (s + 1) % n, score < 0f);
        }

        /// <summary>A round limb through the points, one radius each.</summary>
        public void Tube(int sub, IList<Vector3> path, IList<float> radius, int sides)
        {
            var rings = new List<Vector3[]>();
            Vector3 side = Vector3.right;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 direction = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 a = Vector3.ProjectOnPlane(side, direction);
                if (a.sqrMagnitude < 0.01f) a = Vector3.ProjectOnPlane(Vector3.forward, direction);
                side = a.normalized;
                Vector3 b = Vector3.Cross(direction, side);
                var ring = new Vector3[sides];
                for (int s = 0; s < sides; s++)
                {
                    float t = s * Mathf.PI * 2f / sides;
                    ring[s] = path[i] + (side * Mathf.Cos(t) + b * Mathf.Sin(t)) * radius[i];
                }
                rings.Add(ring);
            }
            Loft(rings, sub, sub, true, true);
        }

        public void Torus(int sub, Vector3 centre, Vector3 x, Vector3 y, float radius, float thickness, int around, int sides)
        {
            Vector3 axis = Vector3.Cross(x, y).normalized;
            var rings = new List<Vector3[]>();
            for (int i = 0; i <= around; i++)
            {
                float a = (i % around) * Mathf.PI * 2f / around;
                Vector3 out_ = x * Mathf.Cos(a) + y * Mathf.Sin(a);
                var ring = new Vector3[sides];
                for (int s = 0; s < sides; s++)
                {
                    float t = s * Mathf.PI * 2f / sides;
                    ring[s] = centre + out_ * (radius + Mathf.Cos(t) * thickness) + axis * (Mathf.Sin(t) * thickness);
                }
                rings.Add(ring);
            }
            Loft(rings, sub);
        }

        /// <summary>A rounded lump: power 1 is an ellipsoid, toward 0 a box; "rough" jitters its skin in metres.</summary>
        public void Lump(int sub, Vector3 centre, Vector3 half, float power, float rough, System.Random random) =>
            Lump(sub, centre, half, power, rough, random, 8, 14);

        /// <summary>The same with a chosen fineness, for lumps that are many or far away.</summary>
        public void Lump(int sub, Vector3 centre, Vector3 half, float power, float rough, System.Random random, int rows, int sides)
        {
            float P(float v) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), power);
            var rings = new List<Vector3[]>();
            for (int i = 0; i <= rows; i++)
            {
                float lat = Mathf.Lerp(-0.5f, 0.5f, i / (float)rows) * Mathf.PI;
                float wide = i == 0 || i == rows ? 0f : P(Mathf.Cos(lat));
                var ring = new Vector3[sides];
                for (int s = 0; s < sides; s++)
                {
                    float lon = (s + 0.5f) * Mathf.PI * 2f / sides;
                    Vector3 p = new Vector3(wide * P(Mathf.Cos(lon)) * half.x, P(Mathf.Sin(lat)) * half.y, wide * P(Mathf.Sin(lon)) * half.z);
                    if (rough > 0f && wide > 0f)
                        p += new Vector3(Range(random, -rough, rough), Range(random, -rough, rough), Range(random, -rough, rough));
                    ring[s] = centre + p;
                }
                rings.Add(ring);
            }
            Loft(rings, sub);
        }

        /// <summary>Adds a piece built in its own frame, moved and turned (no mirroring: it would turn the faces inside out).</summary>
        public void Append(MemoryMesh piece, Matrix4x4 at)
        {
            int first = Count;
            for (int i = 0; i < piece._vertices.Count; i++) Add(at.MultiplyPoint3x4(piece._vertices[i]), piece._uvs[i]);
            for (int s = 0; s < piece._subs.Count; s++)
                for (int i = 0; i < piece._subs[s].Count; i += 3)
                    Triangle(s, first + piece._subs[s][i], first + piece._subs[s][i + 1], first + piece._subs[s][i + 2]);
            foreach (Vector2Int seam in piece._seams) _seams.Add(new Vector2Int(first + seam.x, first + seam.y));
            foreach (KeyValuePair<int, Vector3> pair in piece._fixedNormals)
                _fixedNormals[first + pair.Key] = at.MultiplyVector(pair.Value).normalized;
        }

        /// <summary>
        /// Lays the picture on from the six sides instead of along the rings. For stones, clods and heaped snow: a lump's
        /// rings close at its top and bottom, where a picture that follows them turns into a target.
        /// </summary>
        public MemoryMesh BoxMap(float tilesPerMetre = 1f)
        {
            var smooth = new Vector3[_vertices.Count];
            foreach (List<int> sub in _subs)
                for (int i = 0; i < sub.Count; i += 3)
                {
                    int a = sub[i], b = sub[i + 1], c = sub[i + 2];
                    Vector3 face = Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]);
                    smooth[a] += face;
                    smooth[b] += face;
                    smooth[c] += face;
                }
            foreach (Vector2Int seam in _seams) smooth[seam.x] = smooth[seam.y] = smooth[seam.x] + smooth[seam.y];
            foreach (KeyValuePair<int, Vector3> pair in _fixedNormals) smooth[pair.Key] = pair.Value;

            var copies = new Dictionary<Vector2Int, int>();   // one vertex for each side it is seen from
            int Copy(int vertex, int axis)
            {
                var key = new Vector2Int(vertex, axis);
                if (copies.TryGetValue(key, out int index)) return index;
                Vector3 p = _vertices[vertex];
                Vector2 uv = axis == 0 ? new Vector2(p.z, p.y) : axis == 1 ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y);
                index = Add(p, uv * tilesPerMetre, smooth[vertex].normalized);
                copies.Add(key, index);
                return index;
            }
            foreach (List<int> sub in _subs)
                for (int i = 0; i < sub.Count; i += 3)
                {
                    Vector3 face = smooth[sub[i]].normalized + smooth[sub[i + 1]].normalized + smooth[sub[i + 2]].normalized;
                    int axis = 1;
                    if (Mathf.Abs(face.x) > Mathf.Abs(face[axis])) axis = 0;
                    if (Mathf.Abs(face.z) > Mathf.Abs(face[axis])) axis = 2;
                    for (int k = 0; k < 3; k++) sub[i + k] = Copy(sub[i + k], axis);
                }
            _seams.Clear();
            DropUnused();
            return this;
        }

        private void DropUnused()
        {
            var moved = new int[_vertices.Count];
            for (int i = 0; i < moved.Length; i++) moved[i] = -1;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var normals = new Dictionary<int, Vector3>();
            foreach (List<int> sub in _subs)
                for (int i = 0; i < sub.Count; i++)
                {
                    int old = sub[i];
                    if (moved[old] < 0)
                    {
                        moved[old] = vertices.Count;
                        vertices.Add(_vertices[old]);
                        uvs.Add(_uvs[old]);
                        if (_fixedNormals.TryGetValue(old, out Vector3 n)) normals.Add(moved[old], n);
                    }
                    sub[i] = moved[old];
                }
            _vertices.Clear();
            _vertices.AddRange(vertices);
            _uvs.Clear();
            _uvs.AddRange(uvs);
            _fixedNormals.Clear();
            foreach (KeyValuePair<int, Vector3> pair in normals) _fixedNormals.Add(pair.Key, pair.Value);
        }

        /// <summary>Writes the mesh asset, reusing the one already there so references survive a rebuild.</summary>
        public Mesh Save(string name)
        {
            string path = MeshDir + name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.indexFormat = _vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uvs);
            mesh.subMeshCount = _subs.Count;
            for (int i = 0; i < _subs.Count; i++) mesh.SetTriangles(_subs[i], i);
            mesh.RecalculateNormals();

            Vector3[] normals = mesh.normals;
            // The two ends of a ring share a position but not a vertex: average them, or a seam shows.
            foreach (Vector2Int seam in _seams)
            {
                Vector3 sum = (normals[seam.x] + normals[seam.y]).normalized;
                normals[seam.x] = normals[seam.y] = sum;
            }
            foreach (KeyValuePair<int, Vector3> pair in _fixedNormals) normals[pair.Key] = pair.Value;
            mesh.normals = normals;

            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
