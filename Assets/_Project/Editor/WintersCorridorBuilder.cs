using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu: Zemheri/Build/Fifteen Winters (re-runnable). Builds "WintersSet", the corridor walked after the first memory,
/// far from the house, and wires <see cref="WintersCorridor"/> into <see cref="Flashback1985Director"/>. Run it after
/// "Finale" (which creates the director) and "Encounter Actors".
/// Set space: +Z is the way forward, the floor is y = 0, the window wall is on -x. Four winters of 9 m, then the end
/// room with the mirror.
/// </summary>
public static class WintersCorridorBuilder
{
    private const string RootName = "WintersSet";
    private const string Sfx = "Assets/_Project/Audio/SFX/";
    private const string MatDir = "Assets/_Project/Materials/";
    private const string MeshDir = "Assets/_Project/Models/Generated/";
    private const string TextureDir = "Assets/_Project/Textures/";
    private const string FontPath = "Assets/_Project/Fonts/Zemheri_Cormorant_SDF.asset";

    // Far from the house, the memory set (-140, 60, -140) and the television set (-220, -60, -220).
    // x < 0 keeps FootstepSystem from taking the floor for the barn.
    private static readonly Vector3 Origin = new Vector3(-140f, 60f, 140f);

    private const int Winters = 4;
    private const float Bay = 9f;
    private const float HalfWidth = 1.25f;
    private const float Height = 3f;
    private const float EndZ = Winters * Bay;      // the end room starts here
    private const float BackZ = EndZ + 3f;         // and its mirror wall stands here

    private const float OpeningHalf = 0.625f;
    private const float OpeningHeight = 2.35f;
    private const float LeafWidth = 1.25f;
    private const float LeafOpenAngle = -117f;     // folded almost against the window wall

    private const float WallLeft = -1.35f;         // middle of the window wall, where the panes are
    private const float WindowHalf = 0.475f;
    private const float Sill = 0.95f;
    private const float WindowTop = 2.0f;
    // Drifted snow, lower as the child comes nearer: from far away it would otherwise vanish below the sill.
    private static readonly float[] OutsideGround = { 0.46f, 0.36f, 0.22f, 0.22f };

    private static readonly int[] Years = { 2010, 2015, 2020, 2025 };
    private static readonly float[] HeadHeights = { 1.10f, 1.32f, 1.54f, 1.72f };

    private static readonly Color[] LampColors =
    {
        new Color(1f, 0.78f, 0.52f), new Color(1f, 0.85f, 0.66f), new Color(0.95f, 0.90f, 0.82f), new Color(0.78f, 0.86f, 1f)
    };
    private static readonly float[] LampIntensity = { 8.5f, 7.5f, 7.0f, 6.0f };
    private static readonly Color[] Ambient =
    {
        new Color(0.27f, 0.215f, 0.165f), new Color(0.225f, 0.215f, 0.21f), new Color(0.215f, 0.21f, 0.205f), new Color(0.20f, 0.21f, 0.235f)
    };
    private static readonly float[] Fog = { 0.012f, 0.022f, 0.030f, 0.040f };

    // Each winter more worn than the one before.
    private static readonly Color[] WallTint =
    {
        new Color(1f, 0.96f, 0.90f), new Color(0.80f, 0.84f, 0.92f), new Color(0.64f, 0.63f, 0.60f), new Color(0.46f, 0.48f, 0.53f)
    };
    private static readonly float[] WoodTint = { 1f, 0.84f, 0.68f, 0.50f };

    private class Skin
    {
        public Material Wall, Floor, Ceiling, Wood, Panel, RugDark, RugCream, RugRed;
    }

    private class Common
    {
        public Material Glass, Paper, Ink, Post, Pencil, Scratch, Backdrop, Night, Snow, Frost, Stain, Bare, Wet, Void, Niche, Flame, Iron, Brass, Cloth, SnowPatch, Enamel, Shard;
        public Mesh[] Blobs;
    }

    private class Marks
    {
        public readonly Light[] Lamps = new Light[Winters];
        public readonly GameObject[] Flames = new GameObject[Winters];
        public readonly GameObject[] Outsides = new GameObject[Winters];
        public readonly Transform[] Glass = new Transform[Winters];
        public readonly Transform[] LightSpots = new Transform[Winters];
        public readonly Transform[] ChildSpots = new Transform[Winters];
        public readonly Transform[] Hinges = new Transform[Winters - 1];
        public readonly Collider[] LeafBlocks = new Collider[Winters - 1];
        public Collider Threshold, FrozenBlock, MonsterBlock;
        public GameObject Void;
        public Transform FrozenSpot, MonsterSpot, EndChildSpot, BehindGlassSpot, EndLightSpot, MirrorLightSpot;
        public Light WindowLight, EndLight, MonsterLight;
    }

    private static Common _common;
    private static Marks _marks;

    [MenuItem("Zemheri/Build/Fifteen Winters")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[Zemheri] Leave Play mode before running Zemheri/Build/Fifteen Winters.");
            return;
        }

        GameObject horror = GameObject.Find("Horror");
        if (horror == null)
        {
            Debug.LogError("[Zemheri] Fifteen Winters needs the house scene with its Horror object. Open it and run the earlier builders first.");
            return;
        }

        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Materials");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models/Generated");
        RemoveOld();

        _common = CommonMaterials();
        _marks = new Marks();
        Transform set = new GameObject(RootName).transform;
        set.position = Origin;

        Skin[] skins = new Skin[Winters];
        for (int i = 0; i < Winters; i++) skins[i] = SkinFor(i);

        for (int i = 0; i < Winters; i++)
        {
            BuildShell(set, i, skins[i]);
            BuildWindow(set, i, skins[i]);
            BuildOutside(set, i);
            BuildCalendar(set, i);
            BuildLamp(set, i);
        }
        BuildStartWall(set, skins[0]);
        for (int i = 1; i <= Winters; i++) BuildDoorFrame(set, i, skins[i - 1], skins[Mathf.Min(i, Winters - 1)]);
        BuildEndRoom(set, skins[Winters - 1]);

        BuildWinter2010(set);
        BuildWinter2015(set, skins[1]);
        BuildWinter2020(set);
        BuildWinter2025(set, skins[3]);
        BuildMarkers(set);

        foreach (Renderer r in set.GetComponentsInChildren<Renderer>(true))
        {
            r.lightProbeUsage = LightProbeUsage.Off;       // the house's baked probes must not light it
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        set.gameObject.SetActive(false);

        bool wired = Wire(horror, set);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Fifteen Winters built: set at " + Origin + ", " + Winters + " winters of " + Bay + " m and the mirror room, "
            + set.GetComponentsInChildren<Light>(true).Length + " lights, " + (wired ? "wired into the first memory." : "NOT wired into the first memory."));
        _common = null;
        _marks = null;
    }

    // ------------------------------------------------------------------ shell

    private static void BuildShell(Transform set, int winter, Skin skin)
    {
        float z0 = winter * Bay, z1 = z0 + Bay, mid = z0 + Bay * 0.5f;
        float start = winter == 0 ? z0 - 0.2f : z0;   // reaches under the wall behind the player
        Transform bay = Group("Winters_" + Years[winter], set, Vector3.zero);

        Solid("Winters_Floor", bay, new Vector3(0f, -0.1f, (start + z1) * 0.5f), new Vector3(2.9f, 0.2f, z1 - start), skin.Floor);
        Solid("Winters_Ceiling", bay, new Vector3(0f, Height + 0.1f, (start + z1) * 0.5f), new Vector3(2.9f, 0.2f, z1 - start), skin.Ceiling);
        Solid("Winters_Wall_Right", bay, new Vector3(HalfWidth + 0.1f, Height * 0.5f, mid), new Vector3(0.2f, Height, Bay), skin.Wall);

        // The window wall: two full pieces, one under the sill and one over the opening.
        float side = Bay * 0.5f - WindowHalf;
        Solid("Winters_Wall_Left_A", bay, new Vector3(WallLeft, Height * 0.5f, z0 + side * 0.5f), new Vector3(0.2f, Height, side), skin.Wall);
        Solid("Winters_Wall_Left_B", bay, new Vector3(WallLeft, Height * 0.5f, z1 - side * 0.5f), new Vector3(0.2f, Height, side), skin.Wall);
        Solid("Winters_Wall_Under", bay, new Vector3(WallLeft, Sill * 0.5f, mid), new Vector3(0.2f, Sill, WindowHalf * 2f), skin.Wall);
        Solid("Winters_Wall_Over", bay, new Vector3(WallLeft, (WindowTop + Height) * 0.5f, mid), new Vector3(0.2f, Height - WindowTop, WindowHalf * 2f), skin.Wall);

        foreach (float z in new[] { z0 + 1.5f, mid, z0 + 7.5f })
            Deco("Winters_Beam", bay, new Vector3(0f, Height - 0.08f, z), new Vector3(HalfWidth * 2f, 0.16f, 0.18f), skin.Wood);

        BuildRunner(bay, winter, skin);
        BuildPanelling(bay, winter, skin);
    }

    private static void BuildRunner(Transform bay, int winter, Skin skin)
    {
        float z0 = winter * Bay + 0.35f, z1 = winter * Bay + Bay - 0.35f;
        if (winter < Winters - 1) { Rug(bay, skin, z0, z1); return; }
        Rug(bay, skin, z0, winter * Bay + 3.4f);      // torn in the last winter
        Rug(bay, skin, winter * Bay + 5.3f, z1);
    }

    private static void Rug(Transform parent, Skin skin, float from, float to)
    {
        float mid = (from + to) * 0.5f, length = to - from;
        Deco("Winters_Runner", parent, new Vector3(0f, 0.011f, mid), new Vector3(0.9f, 0.02f, length), skin.RugDark);
        Deco("Winters_Runner_Edge", parent, new Vector3(0f, 0.013f, mid), new Vector3(0.7f, 0.02f, length - 0.2f), skin.RugCream);
        Deco("Winters_Runner_Core", parent, new Vector3(0f, 0.015f, mid), new Vector3(0.5f, 0.02f, length - 0.4f), skin.RugRed);
    }

    // Upright planks along the foot of both walls; more of them are gone every winter.
    private static void BuildPanelling(Transform bay, int winter, Skin skin)
    {
        System.Random random = new System.Random(31 + winter);
        double missing = winter == 2 ? 0.05 : winter == 3 ? 0.28 : 0.0;
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * (HalfWidth - 0.012f);
            for (int k = 0; k < 35; k++)
            {
                float z = winter * Bay + 0.22f + k * 0.25f;
                if (random.NextDouble() < missing) continue;
                Deco("Winters_Plank", bay, new Vector3(x, 0.42f, z), new Vector3(0.024f, 0.84f, 0.22f), skin.Panel);
            }
            Deco("Winters_Rail", bay, new Vector3(side * (HalfWidth - 0.02f), 0.865f, winter * Bay + Bay * 0.5f), new Vector3(0.04f, 0.05f, Bay - 0.2f), skin.Wood);
        }
    }

    private static void BuildStartWall(Transform set, Skin skin)
    {
        Solid("Winters_Wall_Start", set, new Vector3(0f, Height * 0.5f, -0.1f), new Vector3(2.9f, Height, 0.2f), skin.Wall);

        // The door the player came through: already shut.
        Deco("Winters_Entrance_Leaf", set, new Vector3(0f, 1.17f, 0.03f), new Vector3(1.24f, 2.33f, 0.06f), skin.Wood);
        Jambs(set, 0.02f, 0.08f, skin);
        Ball(set, "Winters_Entrance_Knob", new Vector3(0.45f, 1.1f, 0.09f), Vector3.one * 0.07f, _common.Brass);
    }

    private static void Jambs(Transform parent, float z, float depth, Skin skin)
    {
        float x = OpeningHalf + 0.05f;
        Deco("Winters_Jamb_L", parent, new Vector3(-x, OpeningHeight * 0.5f, z), new Vector3(0.1f, OpeningHeight, depth), skin.Wood);
        Deco("Winters_Jamb_R", parent, new Vector3(x, OpeningHeight * 0.5f, z), new Vector3(0.1f, OpeningHeight, depth), skin.Wood);
        Deco("Winters_Jamb_Top", parent, new Vector3(0f, OpeningHeight + 0.05f, z), new Vector3(OpeningHalf * 2f + 0.2f, 0.1f, depth), skin.Wood);
    }

    // Frame i stands at i bay lengths. It carries the height marks of every winter before it; frames 1..3 have a leaf.
    private static void BuildDoorFrame(Transform set, int index, Skin before, Skin after)
    {
        float z = index * Bay;
        Transform frame = Group("Winters_Frame_" + index, set, Vector3.zero);
        float side = HalfWidth - OpeningHalf;
        Solid("Winters_Partition_L", frame, new Vector3(-(OpeningHalf + side * 0.5f), Height * 0.5f, z), new Vector3(side, Height, 0.2f), before.Wall);
        Solid("Winters_Partition_R", frame, new Vector3(OpeningHalf + side * 0.5f, Height * 0.5f, z), new Vector3(side, Height, 0.2f), before.Wall);
        Solid("Winters_Partition_Top", frame, new Vector3(0f, (OpeningHeight + Height) * 0.5f, z), new Vector3(OpeningHalf * 2f, Height - OpeningHeight, 0.2f), before.Wall);
        Jambs(frame, z, 0.24f, before);

        // A pale painted strip on the right post, so that pencil shows on it.
        Deco("Winters_Post", frame, new Vector3(0.675f, 1.4f, z - 0.1225f), new Vector3(0.085f, 1.0f, 0.005f), _common.Post);
        for (int i = 0; i < index; i++)
            Flat("Winters_HeightMark", frame, new Vector3(0.672f, HeadHeights[i], z - 0.127f), new Vector3(0.062f, 0.007f, 0.003f), _common.Pencil);

        if (index >= Winters) return;
        BuildLintelYear(frame, index, before);
        Transform hinge = Group("Winters_Hinge", frame, new Vector3(-OpeningHalf, 0f, z + 0.15f));
        GameObject leaf = Solid("Winters_Leaf", hinge, new Vector3(LeafWidth * 0.5f, 1.17f, 0f), new Vector3(LeafWidth - 0.01f, 2.33f, 0.06f), after.Wood);
        foreach (float face in new[] { -0.05f, 0.05f })
            Ball(leaf.transform, "Winters_Knob", new Vector3(0.48f, -0.07f, face), Vector3.one * 0.07f, _common.Brass);
        Collider block = leaf.GetComponent<Collider>();
        block.enabled = false;   // only once it has shut
        hinge.localRotation = Quaternion.Euler(0f, LeafOpenAngle, 0f);
        _marks.Hinges[index - 1] = hinge;
        _marks.LeafBlocks[index - 1] = block;
    }

    // The year waits over every door, in chalk: legible from the far end of the winter before it.
    private static void BuildLintelYear(Transform frame, int index, Skin skin)
    {
        float z = index * Bay, y = (OpeningHeight + 0.1f + Height) * 0.5f;
        Deco("Winters_Lintel", frame, new Vector3(0f, y, z - 0.125f), new Vector3(1.2f, 0.42f, 0.05f), skin.Panel);
        float light = 0.62f - index * 0.07f;
        Year("Lintel_Year", frame, new Vector3(0f, y, z - 0.153f), Quaternion.identity, new Vector2(1.1f, 0.4f), 3.4f,
            new Color(light, light * 0.97f, light * 0.90f, 0.92f), Years[index]);
    }

    private static void Year(string name, Transform parent, Vector3 at, Quaternion turn, Vector2 size, float fontSize, Color color, int year)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        TextMeshPro text = go.AddComponent<TextMeshPro>();   // swaps Transform for RectTransform
        go.transform.localPosition = at;
        go.transform.localRotation = turn;
        text.rectTransform.sizeDelta = size;
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font != null) text.font = font;
        else Debug.LogWarning("[Zemheri] Font missing: " + FontPath);
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.color = color;
        text.text = year.ToString();
    }

    // ------------------------------------------------------------------ windows

    private static void BuildWindow(Transform set, int winter, Skin skin)
    {
        float mid = winter * Bay + Bay * 0.5f;
        bool broken = winter == Winters - 1;
        Transform window = Group("Winters_Window_" + Years[winter], set, new Vector3(WallLeft, 0f, mid));
        float centre = (Sill + WindowTop) * 0.5f, height = WindowTop - Sill, width = WindowHalf * 2f;

        // Casing and sill on the corridor side (the wall's inner face is 0.1 to +x).
        Deco("Casing_Top", window, new Vector3(0.115f, WindowTop + 0.035f, 0f), new Vector3(0.03f, 0.07f, width + 0.14f), skin.Wood);
        Deco("Casing_Near", window, new Vector3(0.115f, centre, -WindowHalf - 0.035f), new Vector3(0.03f, height, 0.07f), skin.Wood);
        Deco("Casing_Far", window, new Vector3(0.115f, centre, WindowHalf + 0.035f), new Vector3(0.03f, height, 0.07f), skin.Wood);
        Deco("Sill", window, new Vector3(0.15f, Sill - 0.02f, 0f), new Vector3(0.14f, 0.045f, width + 0.2f), skin.Wood);

        // Sash in the opening.
        Deco("Sash_Top", window, new Vector3(0f, WindowTop - 0.022f, 0f), new Vector3(0.035f, 0.045f, width), skin.Wood);
        Deco("Sash_Bottom", window, new Vector3(0f, Sill + 0.022f, 0f), new Vector3(0.035f, 0.045f, width), skin.Wood);
        Deco("Sash_Near", window, new Vector3(0f, centre, -WindowHalf + 0.018f), new Vector3(0.035f, height, 0.035f), skin.Wood);
        Deco("Sash_Far", window, new Vector3(0f, centre, WindowHalf - 0.018f), new Vector3(0.035f, height, 0.035f), skin.Wood);

        if (!broken)
        {
            Flat("Winters_Glass", window, new Vector3(0f, centre, 0f), new Vector3(0.006f, height, width), _common.Glass);
            Deco("Muntin_V", window, new Vector3(0f, centre, 0f), new Vector3(0.03f, height, 0.025f), skin.Wood);
            Deco("Muntin_H", window, new Vector3(0f, centre, 0f), new Vector3(0.03f, 0.025f, width), skin.Wood);
        }
        else
        {
            Deco("Muntin_Broken", window, new Vector3(0.01f, 1.78f, 0.04f), new Vector3(0.03f, 0.46f, 0.025f), skin.Wood).transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            Vector2[] shards = { new Vector2(-0.4f, 1.03f), new Vector2(0.39f, 1.04f), new Vector2(-0.42f, 1.92f), new Vector2(0.4f, 1.9f), new Vector2(0.1f, 1.0f) };
            for (int i = 0; i < shards.Length; i++)
                Blob("Winters_Shard", window, new Vector3(0f, shards[i].y, shards[i].x), Vector3.right, new Vector2(0.11f, 0.08f), i, _common.Glass);
        }

        // Nobody climbs or reaches through, broken or not.
        Blocker(window, "Winters_Window_Block", new Vector3(0f, centre, 0f), new Vector3(0.1f, height, width));
        _marks.Glass[winter] = window.Find("Winters_Glass");
        if (_marks.Glass[winter] == null) _marks.Glass[winter] = Group("Winters_Pane", window, new Vector3(0f, centre, 0f));
    }

    // A shallow box of night behind each window: snow, a dark backdrop and, on the frame, the scratch.
    private static void BuildOutside(Transform set, int winter)
    {
        float mid = winter * Bay + Bay * 0.5f;
        Transform outside = Group("Winters_Outside_" + Years[winter], set, Vector3.zero);
        const float near = -1.45f, far = -4.8f;
        float centre = (near + far) * 0.5f, depth = near - far;

        float ground = OutsideGround[winter];
        Deco("Ground", outside, new Vector3(centre, ground - 0.3f, mid), new Vector3(depth, 0.6f, 4f), _common.Snow);
        GameObject view = GameObject.CreatePrimitive(PrimitiveType.Quad);
        view.name = "Backdrop";
        Object.DestroyImmediate(view.GetComponent<Collider>());
        view.transform.SetParent(outside, false);
        view.transform.localPosition = new Vector3(far, 1.15f, mid);
        view.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
        view.transform.localScale = new Vector3(winter % 2 == 0 ? 4.6f : -4.6f, 3.45f, 1f);   // the same wood, seen the other way round
        view.GetComponent<MeshRenderer>().sharedMaterial = _common.Backdrop;
        view.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Flat("Side_Near", outside, new Vector3(centre, 1.6f, mid - 2f), new Vector3(depth, 3.4f, 0.05f), _common.Night);
        Flat("Side_Far", outside, new Vector3(centre, 1.6f, mid + 2f), new Vector3(depth, 3.4f, 0.05f), _common.Night);
        Flat("Sky", outside, new Vector3(centre, 3.3f, mid), new Vector3(depth, 0.05f, 4f), _common.Night);
        Snowfall(outside, new Vector3(centre + 0.3f, 3.1f, mid), new Vector3(depth - 0.8f, 0.1f, 3.6f));

        // One white scratch on the far jamb, out beyond the pane, always at the same height.
        Flat("Winters_Scratch", outside, new Vector3(-1.41f, 1.12f, mid + WindowHalf - 0.003f), new Vector3(0.07f, 0.009f, 0.004f), _common.Scratch);
        _marks.Outsides[winter] = outside.gameObject;
    }

    private static void Snowfall(Transform parent, Vector3 at, Vector3 box)
    {
        Material flake = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "Particle_Soft.mat");
        if (flake == null) { Debug.LogWarning("[Zemheri] Particle_Soft.mat is missing: no snow falls behind the windows."); return; }
        ParticleSystem ps = Group("Snowfall", parent, at).gameObject.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = main.prewarm = main.playOnAwake = true;
        main.duration = 5f;
        main.startLifetime = 5f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.034f);
        main.startColor = new Color(0.62f, 0.70f, 0.82f, 0.75f);
        main.maxParticles = 260;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 46f;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = box;
        ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.10f, 0.02f);
        velocity.y = new ParticleSystem.MinMaxCurve(-0.75f, -0.50f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.22f, 0.04f);
        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = flake;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    // ------------------------------------------------------------------ calendar and lamps

    private static void BuildCalendar(Transform set, int winter)
    {
        float z = winter * Bay + 1.7f;
        float wall = HalfWidth;
        Transform page = Group("Winters_Calendar_" + Years[winter], set, Vector3.zero);
        Flat("Page", page, new Vector3(wall - 0.007f, 1.45f, z), new Vector3(0.012f, 0.38f, 0.3f), _common.Paper);
        Flat("Binding", page, new Vector3(wall - 0.012f, 1.66f, z), new Vector3(0.018f, 0.045f, 0.32f), _common.Iron);
        for (int i = 0; i < 3; i++)
            Flat("Stub", page, new Vector3(wall - 0.015f, 1.632f - i * 0.006f, z - 0.09f + i * 0.085f), new Vector3(0.002f, 0.016f, 0.05f), _common.Paper);

        Year("Year", page, new Vector3(wall - 0.016f, 1.43f, z), Quaternion.Euler(0f, 90f, 0f), new Vector2(0.3f, 0.18f), 1.35f,
            new Color(0.10f, 0.07f, 0.05f, 1f), Years[winter]);
    }

    // A tin shade: up the outside, over the rim and back up the inside.
    private static readonly List<Vector2> ShadeProfile = new List<Vector2>
    {
        new Vector2(0.175f, 0f), new Vector2(0.172f, 0.012f), new Vector2(0.120f, 0.052f), new Vector2(0.060f, 0.088f), new Vector2(0.034f, 0.104f),
        new Vector2(0.032f, 0.150f), new Vector2(0.012f, 0.160f), new Vector2(0f, 0.160f),
    };

    private static void BuildLamp(Transform set, int winter)
    {
        float mid = winter * Bay + Bay * 0.5f;
        Transform lamp = Group("Winters_Fixture_" + Years[winter], set, Vector3.zero);
        Flat("Chain", lamp, new Vector3(0f, 2.73f, mid), new Vector3(0.012f, 0.4f, 0.012f), _common.Iron);
        GameObject shade = Group("Shade", lamp, new Vector3(0f, 2.42f, mid)).gameObject;
        shade.AddComponent<MeshFilter>().sharedMesh = TablewareBuilder.Revolve("Winters_LampShade", ShadeProfile);
        MeshRenderer shadeRenderer = shade.AddComponent<MeshRenderer>();
        shadeRenderer.sharedMaterial = _common.Enamel;
        shadeRenderer.shadowCastingMode = ShadowCastingMode.TwoSided;   // keeps the light off the ceiling
        GameObject flame = Ball(lamp, "Flame", new Vector3(0f, 2.415f, mid), new Vector3(0.055f, 0.075f, 0.055f), _common.Flame);
        flame.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        _marks.Flames[winter] = flame;
        _marks.Lamps[winter] = PointLight("Winters_Lamp_" + Years[winter], lamp, new Vector3(0f, 2.33f, mid), LampColors[winter], LampIntensity[winter], 9f);
    }

    // ------------------------------------------------------------------ the end room

    private static void BuildEndRoom(Transform set, Skin skin)
    {
        Transform room = Group("Winters_EndRoom", set, Vector3.zero);
        float mid = (EndZ + BackZ + 0.2f) * 0.5f, length = BackZ + 0.2f - EndZ;
        Solid("Winters_Floor", room, new Vector3(0f, -0.1f, mid), new Vector3(2.9f, 0.2f, length), skin.Floor);
        Solid("Winters_Ceiling", room, new Vector3(0f, Height + 0.1f, mid), new Vector3(2.9f, 0.2f, length), skin.Ceiling);
        Solid("Winters_Wall_Left", room, new Vector3(WallLeft, Height * 0.5f, mid), new Vector3(0.2f, Height, length), skin.Wall);
        Solid("Winters_Wall_Right", room, new Vector3(-WallLeft, Height * 0.5f, mid), new Vector3(0.2f, Height, length), skin.Wall);
        Deco("Winters_Beam", room, new Vector3(0f, Height - 0.08f, EndZ + 1.5f), new Vector3(HalfWidth * 2f, 0.16f, 0.18f), skin.Wood);
        Rug(room, skin, EndZ + 0.35f, BackZ - 0.4f);

        // Mirror wall with a floor-length opening, x -0.6..0.6, y 0.1..2.15.
        float wall = BackZ + 0.1f;
        Solid("Winters_Mirror_Wall_L", room, new Vector3(-1.025f, 1.5f, wall), new Vector3(0.85f, 3.4f, 0.2f), skin.Wall);
        Solid("Winters_Mirror_Wall_R", room, new Vector3(1.025f, 1.5f, wall), new Vector3(0.85f, 3.4f, 0.2f), skin.Wall);
        Solid("Winters_Mirror_Wall_Top", room, new Vector3(0f, 2.675f, wall), new Vector3(1.2f, 1.05f, 0.2f), skin.Wall);
        Solid("Winters_Mirror_Wall_Foot", room, new Vector3(0f, -0.05f, wall), new Vector3(1.2f, 0.3f, 0.2f), skin.Wall);

        // There is no reflection: a dark room 1.2 m deep behind a pane.
        Deco("Winters_Niche_Back", room, new Vector3(0f, 1.2f, BackZ + 1.3f), new Vector3(2f, 2.6f, 0.1f), _common.Niche);
        Deco("Winters_Niche_L", room, new Vector3(-0.95f, 1.2f, BackZ + 0.75f), new Vector3(0.1f, 2.6f, 1.1f), _common.Niche);
        Deco("Winters_Niche_R", room, new Vector3(0.95f, 1.2f, BackZ + 0.75f), new Vector3(0.1f, 2.6f, 1.1f), _common.Niche);
        Deco("Winters_Niche_Top", room, new Vector3(0f, 2.45f, BackZ + 0.75f), new Vector3(1.9f, 0.1f, 1.1f), _common.Niche);
        Deco("Winters_Niche_Floor", room, new Vector3(0f, -0.1f, BackZ + 0.75f), new Vector3(1.9f, 0.2f, 1.1f), _common.Niche);

        Flat("Winters_Mirror_Glass", room, new Vector3(0f, 1.125f, BackZ + 0.02f), new Vector3(1.2f, 2.05f, 0.006f), _common.Glass);
        Blocker(room, "Winters_Mirror_Block", new Vector3(0f, 1.125f, BackZ + 0.05f), new Vector3(1.3f, 2.2f, 0.1f));

        for (int side = -1; side <= 1; side += 2)
        {
            Deco("Winters_Mirror_Frame_Side", room, new Vector3(side * 0.66f, 1.125f, BackZ - 0.025f), new Vector3(0.12f, 2.29f, 0.07f), skin.Wood);
            Deco("Winters_Mirror_Frame_Trim", room, new Vector3(side * 0.61f, 1.125f, BackZ - 0.045f), new Vector3(0.022f, 2.07f, 0.035f), _common.Brass);
        }
        Deco("Winters_Mirror_Frame_Top", room, new Vector3(0f, 2.21f, BackZ - 0.025f), new Vector3(1.44f, 0.12f, 0.07f), skin.Wood);
        Deco("Winters_Mirror_Frame_Foot", room, new Vector3(0f, 0.055f, BackZ - 0.025f), new Vector3(1.44f, 0.11f, 0.07f), skin.Wood);
        Deco("Winters_Mirror_Crest", room, new Vector3(0f, 2.33f, BackZ - 0.025f), new Vector3(0.5f, 0.12f, 0.05f), skin.Wood);
    }

    // ------------------------------------------------------------------ what each winter keeps

    // Warm and tidy: a table laid for two, and snow from someone's boots that does not melt.
    private static void BuildWinter2010(Transform set)
    {
        Transform props = Group("Winters_Props_2010", set, Vector3.zero);
        Material wood = Load("Blockout_Furniture", new Color(0.3f, 0.2f, 0.12f));
        Vector3 table = new Vector3(0.95f, 0f, 5.6f);
        Deco("Table_Top", props, table + new Vector3(0f, 0.6f, 0f), new Vector3(0.52f, 0.05f, 0.78f), wood);
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                Deco("Table_Leg", props, table + new Vector3(x * 0.21f, 0.29f, z * 0.33f), new Vector3(0.05f, 0.58f, 0.05f), wood);
        Blocker(props, "Table_Block", table + new Vector3(0f, 0.35f, 0f), new Vector3(0.55f, 0.7f, 0.8f));

        foreach (float z in new[] { -0.18f, 0.18f })
        {
            TablewareBuilder.Bowl("Bowl", props).transform.localPosition = table + new Vector3(-0.05f, 0.625f, z);
            TablewareBuilder.Soup("Soup", props).transform.localPosition = table + new Vector3(-0.05f, 0.625f + TablewareBuilder.SoupHeight, z);
        }

        System.Random random = new System.Random(2010);
        for (int i = 0; i < 16; i++)
        {
            float z = 0.35f + (float)random.NextDouble() * 2.9f;
            float x = ((float)random.NextDouble() - 0.5f) * 0.8f;
            float s = 0.05f + (float)random.NextDouble() * 0.09f;
            Blob("Wet", props, new Vector3(x, 0.028f, z), Vector3.up, new Vector2(s * 1.5f, s * 1.2f), i, _common.Wet);
            Ball(props, "Snow_Clump", new Vector3(x, 0.035f, z), new Vector3(s, s * 0.45f, s * 0.8f), _common.Snow);
        }
    }

    // Colder: the mirror has been covered.
    private static void BuildWinter2015(Transform set, Skin skin)
    {
        Transform props = Group("Winters_Props_2015", set, Vector3.zero);
        float z = Bay + 6f, x = HalfWidth;
        Deco("Mirror_Frame", props, new Vector3(x - 0.025f, 1.35f, z), new Vector3(0.05f, 1.3f, 0.74f), skin.Wood);
        Deco("Sheet", props, new Vector3(x - 0.065f, 1.38f, z), new Vector3(0.03f, 1.3f, 0.8f), _common.Cloth);
        Deco("Sheet_Top", props, new Vector3(x - 0.05f, 2.04f, z), new Vector3(0.09f, 0.05f, 0.82f), _common.Cloth);
        float[] drop = { 0.34f, 0.18f, 0.42f, 0.12f, 0.29f };
        for (int i = 0; i < drop.Length; i++)
        {
            GameObject fold = Deco("Sheet_Fold", props, new Vector3(x - 0.085f, 1.25f - drop[i] * 0.5f, z - 0.32f + i * 0.16f), new Vector3(0.025f, 1.0f + drop[i], 0.09f), _common.Cloth);
            fold.transform.localRotation = Quaternion.Euler((i - 2) * 1.6f, 0f, 0f);
        }
        Frost(props, 1, 3, false);
    }

    // Stained, with bare patches. The old man waits in the far corner.
    private static void BuildWinter2020(Transform set)
    {
        Transform props = Group("Winters_Props_2020", set, Vector3.zero);
        float z0 = 2f * Bay;
        System.Random random = new System.Random(2020);
        for (int i = 0; i < 14; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            float z = z0 + 0.6f + (float)random.NextDouble() * 7.8f;
            float y = 1.3f + (float)random.NextDouble() * 1.45f;
            if (side < 0f && Mathf.Abs(z - (z0 + Bay * 0.5f)) < 1.1f) y = 2.55f;   // clear of the window
            Vector2 size = new Vector2(0.12f + (float)random.NextDouble() * 0.28f, 0.1f + (float)random.NextDouble() * 0.3f);
            Blob(i % 4 == 0 ? "Bare_Patch" : "Stain", props, new Vector3(side * (HalfWidth - 0.003f - i * 0.0002f), y, z), Vector3.right * -side, size, i,
                i % 4 == 0 ? _common.Bare : _common.Stain);
        }
        Blob("Floor_Bare", props, new Vector3(-0.55f, 0.03f, z0 + 2.6f), Vector3.up, new Vector2(0.42f, 0.6f), 2, _common.Bare);
        Blob("Floor_Bare", props, new Vector3(0.6f, 0.03f, z0 + 6.4f), Vector3.up, new Vector2(0.38f, 0.5f), 4, _common.Bare);
        Frost(props, 2, 6, false);
    }

    // Nearly derelict: the window is in, snow has followed, and something small walked away from it.
    private static void BuildWinter2025(Transform set, Skin skin)
    {
        Transform props = Group("Winters_Props_2025", set, Vector3.zero);
        float z0 = 3f * Bay, mid = z0 + Bay * 0.5f;
        Frost(props, 3, 12, true);

        Drift(props, new Vector3(-HalfWidth, 0f, mid));
        System.Random random = new System.Random(2025);
        for (int i = 0; i < 9; i++)
        {
            float s = 0.28f + (float)random.NextDouble() * 0.40f;
            Vector3 at = new Vector3(-0.95f + (float)random.NextDouble() * 0.9f, 0.0285f + i * 0.0003f, mid - 1.5f + (float)random.NextDouble() * 3f);
            Blob("Snow_Scatter", props, at, Vector3.up, new Vector2(s, s * 0.75f), i, _common.SnowPatch);
        }
        for (int i = 0; i < 9; i++)
        {
            float s = 0.02f + (float)random.NextDouble() * 0.04f;
            Vector3 at = new Vector3(-1.0f + (float)random.NextDouble() * 0.8f, 0.034f, mid - 0.8f + (float)random.NextDouble() * 1.6f);
            Blob("Glass_Splinter", props, at, Vector3.up, new Vector2(s, s * 0.5f), i, _common.Shard);
        }

        Footprints(props, new[]
        {
            new Vector3(-0.98f, 0f, mid), new Vector3(-0.45f, 0f, mid + 0.9f), new Vector3(0f, 0f, mid + 1.9f),
            new Vector3(0.08f, 0f, EndZ - 0.8f), new Vector3(0f, 0f, EndZ + 1.9f)
        });

        BuildChair(props, new Vector3(0.98f, 0.21f, z0 + 2.2f), skin.Wood);
        Deco("Fallen_Plank", props, new Vector3(0.75f, 0.035f, z0 + 6.3f), new Vector3(0.22f, 0.025f, 0.84f), skin.Panel).transform.localRotation = Quaternion.Euler(0f, 28f, 0f);
        Deco("Fallen_Plank", props, new Vector3(-0.8f, 0.04f, z0 + 7.4f), new Vector3(0.22f, 0.025f, 0.8f), skin.Panel).transform.localRotation = Quaternion.Euler(0f, -41f, 0f);

        for (int i = 0; i < 10; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            float z = side < 0f ? z0 + (i < 5 ? 1.2f : 7.2f) + (float)random.NextDouble() : z0 + 0.6f + (float)random.NextDouble() * 7.8f;
            Vector2 size = new Vector2(0.15f + (float)random.NextDouble() * 0.35f, 0.1f + (float)random.NextDouble() * 0.3f);
            Blob("Bare_Patch", props, new Vector3(side * (HalfWidth - 0.004f - i * 0.0002f), 1.35f + (float)random.NextDouble() * 1.3f, z), Vector3.right * -side, size, i + 3, _common.Bare);
        }
    }

    // Frost creeping over the wall round one window; "floor" lets it reach the boards.
    private static void Frost(Transform parent, int winter, int patches, bool floor)
    {
        float mid = winter * Bay + Bay * 0.5f, centre = (Sill + WindowTop) * 0.5f;
        float reach = winter == 3 ? 0.46f : winter == 2 ? 0.36f : 0.26f;
        System.Random random = new System.Random(77 + winter);
        for (int i = 0; i < patches; i++)
        {
            // Rooted on the casing, all the way round.
            float angle = (i + (float)random.NextDouble() * 0.6f) / patches * Mathf.PI * 2f;
            float radius = reach * (0.7f + (float)random.NextDouble() * 0.5f);
            float along = Mathf.Cos(angle) * (WindowHalf + radius * 0.45f), y = centre + Mathf.Sin(angle) * (0.55f + radius * 0.45f);
            Blob("Frost", parent, new Vector3(-HalfWidth + 0.003f + i * 0.0002f, y, mid + along), Vector3.right, new Vector2(radius, radius), i, _common.Frost);
        }
        if (!floor) return;
        for (int i = 0; i < 5; i++)
        {
            Vector3 at = new Vector3(-0.75f + (float)random.NextDouble() * 0.6f, 0.0265f + i * 0.0002f, mid - 1.4f + (float)random.NextDouble() * 2.8f);
            Blob("Frost_Floor", parent, at, Vector3.up, new Vector2(0.55f, 0.5f), i + 1, _common.Frost);
        }
    }

    // Snow blown in through the broken window: highest against the wall under the sill, running out over the boards.
    private static void Drift(Transform parent, Vector3 at)
    {
        const int nx = 26, nz = 60;
        const float depth = 1.05f, length = 3.4f;
        Vector3[] vertices = new Vector3[(nx + 1) * (nz + 1)];
        Vector2[] uv = new Vector2[vertices.Length];
        List<int> triangles = new List<int>();
        for (int z = 0; z <= nz; z++)
        {
            for (int x = 0; x <= nx; x++)
            {
                float u = (float)x / nx, w = (float)z / nz * 2f - 1f;
                float body = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(u * u + w * w * (0.55f + 0.9f * u))), 1.35f);
                float px = u * depth, pz = w * length * 0.5f;
                float lumps = Mathf.PerlinNoise(px * 4.2f + 3f, pz * 3.1f + 8f) * 0.6f + Mathf.PerlinNoise(px * 13f, pz * 11f + 2f) * 0.18f;
                float height = body * (0.17f + 0.30f * lumps) - 0.012f;   // the edge dips under the boards instead of ending in a step
                vertices[z * (nx + 1) + x] = new Vector3(px, height, pz);
                uv[z * (nx + 1) + x] = new Vector2(px, pz);
                if (x == nx || z == nz) continue;
                int a = z * (nx + 1) + x, b = a + 1, c = a + nx + 1, d = c + 1;
                triangles.AddRange(new[] { a, c, b, b, c, d });
            }
        }
        const string path = MeshDir + "Winters_Drift.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = "Winters_Drift" };
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        GameObject drift = Group("Blown_Snow", parent, at).gameObject;
        drift.AddComponent<MeshFilter>().sharedMesh = mesh;
        drift.AddComponent<MeshRenderer>().sharedMaterial = _common.Snow;
    }

    // Small wet prints along a path, toes forward, alternating feet.
    private static void Footprints(Transform parent, Vector3[] path)
    {
        Transform prints = Group("Winters_Footprints", parent, Vector3.zero);
        int step = 0;
        float carried = 0f;
        for (int leg = 0; leg + 1 < path.Length; leg++)
        {
            Vector3 along = path[leg + 1] - path[leg];
            float length = along.magnitude;
            Vector3 forward = along / length;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            for (; carried < length; carried += 0.34f, step++)
            {
                Vector3 at = path[leg] + forward * carried + right * (step % 2 == 0 ? -0.065f : 0.065f) + Vector3.up * 0.031f;
                Quaternion turn = Quaternion.LookRotation(forward, Vector3.up);
                Print(prints, "Sole", at + forward * 0.025f, turn, new Vector2(0.038f, 0.058f), step);
                Print(prints, "Heel", at - forward * 0.055f, turn, new Vector2(0.028f, 0.028f), step + 2);
            }
            carried -= length;
        }
    }

    private static void Print(Transform parent, string name, Vector3 at, Quaternion turn, Vector2 radius, int seed)
    {
        Blob(name, parent, at, Vector3.up, radius, seed, _common.Wet).localRotation = turn;
    }

    // An ordinary chair, tipped on its side.
    private static void BuildChair(Transform parent, Vector3 at, Material wood)
    {
        Transform chair = Group("Winters_Chair", parent, at);
        Deco("Seat", chair, new Vector3(0f, 0.45f, 0f), new Vector3(0.42f, 0.05f, 0.42f), wood);
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                Deco("Leg", chair, new Vector3(x * 0.18f, 0.215f, z * 0.18f), new Vector3(0.045f, 0.43f, 0.045f), wood);
        for (int z = -1; z <= 1; z += 2)
            Deco("Back_Post", chair, new Vector3(-0.19f, 0.7f, z * 0.18f), new Vector3(0.045f, 0.46f, 0.045f), wood);
        Deco("Back_Rail", chair, new Vector3(-0.19f, 0.86f, 0f), new Vector3(0.03f, 0.12f, 0.36f), wood);
        chair.localRotation = Quaternion.Euler(90f, 0f, 0f);   // its height now lies along the wall, clear of the way through
        Blocker(parent, "Winters_Chair_Block", at + new Vector3(0f, 0f, 0.44f), new Vector3(0.46f, 0.44f, 0.9f));
    }

    // ------------------------------------------------------------------ markers, blockers and the two moving lights

    private static void BuildMarkers(Transform set)
    {
        Transform markers = Group("Winters_Markers", set, Vector3.zero);
        float[] outFromGlass = { 2.6f, 1.5f, 0.24f };
        float[] ahead = { 0.6f, 0.35f, 0f };
        for (int i = 0; i < outFromGlass.Length; i++)
        {
            float mid = i * Bay + Bay * 0.5f;
            Vector3 facing = new Vector3(1f, 0f, -ahead[i] * 0.6f);   // toward the player coming up the corridor
            _marks.ChildSpots[i] = Marker(markers, "Child_" + Years[i], new Vector3(WallLeft - outFromGlass[i], OutsideGround[i], mid + ahead[i]), facing);
        }
        for (int i = 0; i < Winters; i++)
            _marks.LightSpots[i] = Marker(markers, "WindowLight_" + Years[i], new Vector3(-1.56f, 2.3f, i * Bay + Bay * 0.5f - 0.7f), Vector3.forward);

        _marks.FrozenSpot = Marker(markers, "Frozen", new Vector3(0.88f, 0f, 3f * Bay - 0.55f), Vector3.right);
        _marks.MonsterSpot = Marker(markers, "Karakoncolos", new Vector3(0f, 0f, 3f * Bay - 0.42f), Vector3.forward);
        _marks.EndChildSpot = Marker(markers, "Child_Mirror", new Vector3(0f, 0f, BackZ - 0.65f), Vector3.forward);
        _marks.BehindGlassSpot = Marker(markers, "Child_BehindGlass", new Vector3(0f, 0f, BackZ + 0.55f), Vector3.back);
        _marks.EndLightSpot = Marker(markers, "EndLight_Room", new Vector3(0f, 2.55f, EndZ + 1.6f), Vector3.forward);
        _marks.MirrorLightSpot = Marker(markers, "EndLight_Mirror", new Vector3(0.32f, 1.85f, BackZ + 0.14f), Vector3.forward);

        _marks.FrozenBlock = Blocker(markers, "Winters_Frozen_Block", new Vector3(0.9f, 0.9f, 3f * Bay - 0.5f), new Vector3(0.6f, 1.8f, 0.6f));
        _marks.Threshold = Blocker(markers, "Winters_Threshold", new Vector3(0f, OpeningHeight * 0.5f, 3f * Bay), new Vector3(OpeningHalf * 2f, OpeningHeight, 0.16f));
        _marks.MonsterBlock = Blocker(markers, "Winters_Monster_Block", _marks.MonsterSpot.localPosition, new Vector3(0.9f, 2f, 0.6f));
        ((BoxCollider)_marks.MonsterBlock).center = new Vector3(0f, 1f, 0f);   // placed by its feet at run time
        _marks.FrozenBlock.enabled = _marks.Threshold.enabled = _marks.MonsterBlock.enabled = false;

        // What the reopened door looks onto.
        _marks.Void = Flat("Winters_Void", set, new Vector3(0f, Height * 0.5f, 3f * Bay - 2.2f), new Vector3(HalfWidth * 2f, Height, 0.05f), _common.Void);
        _marks.Void.SetActive(false);

        _marks.WindowLight = PointLight("Winters_WindowLight", set, _marks.LightSpots[0].localPosition, new Color(0.62f, 0.74f, 1f), 3.0f, 5.5f);
        _marks.EndLight = PointLight("Winters_EndLight", set, _marks.EndLightSpot.localPosition, new Color(0.86f, 0.86f, 0.9f), 4.5f, 6f);
        _marks.MonsterLight = PointLight("Winters_MonsterLight", set, _marks.MonsterSpot.localPosition + new Vector3(0f, 2.72f, 0.55f), new Color(0.80f, 0.84f, 0.92f), 7f, 5f);
        _marks.MonsterLight.type = LightType.Spot;
        _marks.MonsterLight.spotAngle = 52f;
        _marks.MonsterLight.innerSpotAngle = 18f;
    }

    // ------------------------------------------------------------------ wiring

    private static bool Wire(GameObject horror, Transform set)
    {
        WintersCorridor corridor = horror.GetComponent<WintersCorridor>();
        if (corridor == null) corridor = horror.AddComponent<WintersCorridor>();

        SerializedObject so = new SerializedObject(corridor);
        Ref(so, "_set", set);
        so.FindProperty("_bayLength").floatValue = Bay;
        so.FindProperty("_leafWidth").floatValue = LeafWidth;
        so.FindProperty("_leafOpenAngle").floatValue = LeafOpenAngle;

        SerializedProperty winters = so.FindProperty("_winters");
        winters.arraySize = Winters;
        for (int i = 0; i < Winters; i++)
        {
            SerializedProperty w = winters.GetArrayElementAtIndex(i);
            w.FindPropertyRelative("Lamp").objectReferenceValue = _marks.Lamps[i];
            w.FindPropertyRelative("Intensity").floatValue = LampIntensity[i];
            w.FindPropertyRelative("Flame").objectReferenceValue = _marks.Flames[i];
            w.FindPropertyRelative("Outside").objectReferenceValue = _marks.Outsides[i];
            w.FindPropertyRelative("Glass").objectReferenceValue = _marks.Glass[i];
            w.FindPropertyRelative("LightSpot").objectReferenceValue = _marks.LightSpots[i];
            w.FindPropertyRelative("ChildSpot").objectReferenceValue = _marks.ChildSpots[i];
            w.FindPropertyRelative("Ambient").colorValue = Ambient[i];
            w.FindPropertyRelative("Fog").floatValue = Fog[i];
        }

        SerializedProperty leaves = so.FindProperty("_leaves");
        leaves.arraySize = Winters - 1;
        for (int i = 0; i < Winters - 1; i++)
        {
            SerializedProperty leaf = leaves.GetArrayElementAtIndex(i);
            leaf.FindPropertyRelative("Hinge").objectReferenceValue = _marks.Hinges[i];
            leaf.FindPropertyRelative("Block").objectReferenceValue = _marks.LeafBlocks[i];
        }

        Ref(so, "_threshold", _marks.Threshold);
        Ref(so, "_void", _marks.Void);
        Ref(so, "_frozenSpot", _marks.FrozenSpot);
        Ref(so, "_frozenBlock", _marks.FrozenBlock);
        Ref(so, "_monsterSpot", _marks.MonsterSpot);
        Ref(so, "_monsterBlock", _marks.MonsterBlock);
        Ref(so, "_endChildSpot", _marks.EndChildSpot);
        Ref(so, "_behindGlassSpot", _marks.BehindGlassSpot);
        Ref(so, "_windowLight", _marks.WindowLight);
        so.FindProperty("_windowIntensity").floatValue = _marks.WindowLight.intensity;
        Ref(so, "_endLight", _marks.EndLight);
        so.FindProperty("_endIntensity").floatValue = _marks.EndLight.intensity;
        so.FindProperty("_mirrorIntensity").floatValue = 3.4f;
        Ref(so, "_monsterLight", _marks.MonsterLight);
        so.FindProperty("_monsterIntensity").floatValue = _marks.MonsterLight.intensity;
        so.FindProperty("_mirrorDistance").floatValue = 1.45f;
        so.FindProperty("_mirrorColor").colorValue = new Color(0.76f, 0.85f, 1f);
        Ref(so, "_endLightSpot", _marks.EndLightSpot);
        Ref(so, "_mirrorLightSpot", _marks.MirrorLightSpot);

        EncounterActors actors = Object.FindAnyObjectByType<EncounterActors>(FindObjectsInactive.Include);
        if (actors == null) Debug.LogWarning("[Zemheri] No EncounterActors yet: the corridor will have no figures (run Zemheri/Build/Encounter Actors).");
        Ref(so, "_actors", actors);
        GameObject moon = GameObject.Find("MoonLight");
        Ref(so, "_moon", moon != null ? moon.GetComponent<Light>() : null);
        Ref(so, "_ambient", Object.FindAnyObjectByType<AmbientAudio>(FindObjectsInactive.Include));

        Phase3Builder.SetFinaleVoice(so.FindProperty("_grandfatherFirst"), "WC_GRANDFATHER_01");
        Phase3Builder.SetFinaleVoice(so.FindProperty("_motherFirst"), "WC_MOTHER_01");
        Phase3Builder.SetFinaleVoice(so.FindProperty("_motherSecond"), "WC_MOTHER_02");
        Phase3Builder.SetFinaleVoice(so.FindProperty("_grandfatherSecond"), "WC_GRANDFATHER_02");

        Ref(so, "_slamClip", Clip("door_close.mp3"));
        Ref(so, "_creakOpenClip", Clip("door_open.mp3"));
        Ref(so, "_floorCreakClip", Clip("floor_creak.mp3"));
        Ref(so, "_windowWindClip", Clip("wind_loop.mp3"));
        Ref(so, "_clockClip", Clip("clock_tick.wav"));
        Ref(so, "_monsterBreathClip", Clip("monster_breath_close.wav"));
        Ref(so, "_lampOutClip", Clip("candle_puff.wav"));
        so.ApplyModifiedProperties();

        HouseBlockoutBuilder.SetArray(corridor, "_tapClips", Clips("nail_tap_glass_2.mp3", "nail_tap_glass_3.mp3", "nail_tap_glass_4.mp3"));
        HouseBlockoutBuilder.SetArray(corridor, "_oldBreathClips", Clips("breath_shiver_old_2.mp3", "breath_shiver_old_3.mp3", "breath_shiver_old_4.mp3"));

        Flashback1985Director memory = Object.FindAnyObjectByType<Flashback1985Director>(FindObjectsInactive.Include);
        if (memory == null)
        {
            Debug.LogWarning("[Zemheri] No Flashback1985Director: run Zemheri/Build/Finale, then this builder again.");
            return false;
        }
        HouseBlockoutBuilder.SetProp(memory, "_winters", corridor);
        return true;
    }

    private static void Ref(SerializedObject so, string field, Object value) => so.FindProperty(field).objectReferenceValue = value;

    private static AudioClip Clip(string file)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + file);
        if (clip == null) Debug.LogWarning("[Zemheri] Sound missing: " + Sfx + file);
        return clip;
    }

    private static Object[] Clips(params string[] files)
    {
        List<Object> found = new List<Object>();
        foreach (string file in files)
        {
            AudioClip clip = Clip(file);
            if (clip != null) found.Add(clip);
        }
        return found.ToArray();
    }

    // ------------------------------------------------------------------ materials

    private static Skin SkinFor(int i)
    {
        float wood = WoodTint[i];
        Color worn = new Color(wood, wood, wood);
        return new Skin
        {
            // The house's wall, floor and ceiling use 2 m tiles by material name; these copies ask for it by tiling.
            Wall = Tinted("Winters_Wall_" + i, "Blockout_Wall", WallTint[i], new Color(0.7f, 0.66f, 0.6f), 0.5f),
            Floor = Tinted("Winters_Floor_" + i, "Blockout_Floor", worn, new Color(0.3f, 0.2f, 0.13f), 0.5f),
            Ceiling = Tinted("Winters_Ceiling_" + i, "Blockout_Ceiling", worn, new Color(0.3f, 0.25f, 0.2f), 0.5f),
            Wood = Tinted("Winters_Wood_" + i, "Blockout_Door", worn, new Color(0.22f, 0.13f, 0.07f), 1f),
            Panel = Tinted("Winters_Panel_" + i, "Blockout_Furniture", worn * 0.9f, new Color(0.28f, 0.18f, 0.1f), 1f),
            RugDark = Tinted("Winters_RugDark_" + i, "Rug_Dark", worn, new Color(0.16f, 0.07f, 0.09f), 1f),
            RugCream = Tinted("Winters_RugCream_" + i, "Rug_Cream", worn, new Color(0.55f, 0.46f, 0.32f), 1f),
            RugRed = Tinted("Winters_RugRed_" + i, "Rug_Red", worn, new Color(0.34f, 0.07f, 0.06f), 1f),
        };
    }

    private static Material Tinted(string name, string sourceName, Color tint, Color fallback, float tiling)
    {
        Material m = HouseBlockoutBuilder.Mat(name, fallback * tint, 0.1f);
        Material source = HouseBlockoutBuilder.LoadMat(sourceName);
        if (source == null)
        {
            Debug.LogWarning("[Zemheri] Material missing: " + sourceName + " (" + name + " stays a flat colour).");
            return m;
        }
        m.shader = source.shader;
        m.CopyPropertiesFromMaterial(source);
        m.shaderKeywords = source.shaderKeywords;
        Color colour = source.GetColor("_BaseColor") * tint;
        colour.a = 1f;
        m.SetColor("_BaseColor", colour);
        m.SetTextureScale("_BaseMap", source.GetTextureScale("_BaseMap") * tiling);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Load(string name, Color fallback)
    {
        Material m = HouseBlockoutBuilder.LoadMat(name);
        if (m != null) return m;
        Debug.LogWarning("[Zemheri] Material missing: " + name);
        return HouseBlockoutBuilder.Mat("Winters_" + name, fallback, 0.1f);
    }

    private static Common CommonMaterials()
    {
        Common c = new Common
        {
            Glass = Transparent(Unlit("Winters_Glass", new Color(0.05f, 0.08f, 0.13f, 0.22f))),
            Paper = HouseBlockoutBuilder.Mat("Winters_Paper", new Color(0.86f, 0.81f, 0.68f), 0.05f),
            Post = HouseBlockoutBuilder.Mat("Winters_Post", new Color(0.52f, 0.45f, 0.34f), 0.08f),
            Pencil = HouseBlockoutBuilder.Mat("Winters_Pencil", new Color(0.05f, 0.05f, 0.055f), 0.3f),
            Scratch = Unlit("Winters_Scratch", new Color(0.56f, 0.6f, 0.68f)),
            Backdrop = Unlit("Winters_Backdrop", new Color(0.40f, 0.42f, 0.46f)),
            Night = Unlit("Winters_Night", new Color(0.020f, 0.027f, 0.040f)),
            Void = Unlit("Winters_Void", new Color(0f, 0f, 0f)),
            Snow = SnowMaterial(),
            SnowPatch = Transparent(Textured(HouseBlockoutBuilder.Mat("Winters_SnowPatch", new Color(0.78f, 0.80f, 0.83f), 0.10f), "Winters_SnowPatch.png")),
            Enamel = HouseBlockoutBuilder.Mat("Winters_Enamel", new Color(0.055f, 0.10f, 0.085f), 0.62f),
            Shard = Transparent(HouseBlockoutBuilder.Mat("Winters_Shard", new Color(0.55f, 0.66f, 0.75f, 0.35f), 0.92f)),
            Frost = Transparent(Textured(HouseBlockoutBuilder.Mat("Winters_Frost", new Color(0.52f, 0.60f, 0.70f, 0.40f), 0.35f), "Winters_Frost.png")),
            Stain = Transparent(Textured(HouseBlockoutBuilder.Mat("Winters_Stain", new Color(0.10f, 0.07f, 0.045f, 0.62f), 0.05f), "Winters_Patch.png")),
            Bare = Transparent(Textured(HouseBlockoutBuilder.Mat("Winters_Bare", new Color(0.17f, 0.12f, 0.085f, 0.95f), 0.04f), "Winters_Patch.png")),
            Wet = Transparent(HouseBlockoutBuilder.Mat("Winters_Wet", new Color(0.02f, 0.025f, 0.035f, 0.78f), 0.7f)),
            Niche = HouseBlockoutBuilder.Mat("Winters_Niche", new Color(0.035f, 0.038f, 0.048f), 0.02f),
            Flame = Unlit("Winters_Flame", new Color(3.2f, 1.9f, 0.8f)),
            Iron = HouseBlockoutBuilder.Mat("Winters_Iron", new Color(0.06f, 0.055f, 0.05f), 0.35f),
            Brass = HouseBlockoutBuilder.Mat("Winters_Brass", new Color(0.45f, 0.32f, 0.14f), 0.5f),
            Cloth = HouseBlockoutBuilder.Mat("Winters_Cloth", new Color(0.58f, 0.56f, 0.50f), 0.02f),
            Blobs = new Mesh[6],
        };
        c.Brass.SetFloat("_Metallic", 0.8f);
        Textured(c.Backdrop, "Winters_NightView.png");
        for (int i = 0; i < c.Blobs.Length; i++) c.Blobs[i] = BlobMesh(i);
        return c;
    }

    // The yard's own snow, tiled for boxes and the drift.
    private static Material SnowMaterial()
    {
        Material m = HouseBlockoutBuilder.MatTex("Winters_Snow", "snow_02", 1f, new Color(0.74f, 0.78f, 0.84f), 0.12f);
        m.SetTextureScale("_BaseMap", Vector2.one * 0.8f);
        return m;
    }

    private static Material Textured(Material m, string file)
    {
        string path = TextureDir + file;
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null) AssetDatabase.ImportAsset(path);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("[Zemheri] Texture missing: " + path + " (run Tools/gen_winters_textures.py).");
            return m;
        }
        bool cutOut = importer.DoesSourceTextureHaveAlpha();
        if (importer.wrapMode != TextureWrapMode.Clamp || importer.alphaIsTransparency != cutOut)
        {
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = cutOut;
            importer.SaveAndReimport();
        }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Unlit(string name, Color color)
    {
        string path = MatDir + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Transparent(Material m)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_BlendModePreserveSpecular", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ meshes

    // A flat disc of radius 1 in the XZ plane, facing +Y. The materials' textures give it its ragged outline; every seed
    // looks at them turned by another angle.
    private static Mesh BlobMesh(int seed)
    {
        const int points = 24;
        float turn = seed * 1.13f;
        string path = MeshDir + "Winters_Blob_" + seed + ".asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool fresh = mesh == null;
        if (fresh) mesh = new Mesh();

        Vector3[] vertices = new Vector3[points + 1];
        Vector3[] normals = new Vector3[points + 1];
        Vector2[] uv = new Vector2[points + 1];
        int[] triangles = new int[points * 3];
        normals[0] = Vector3.up;
        uv[0] = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < points; i++)
        {
            float angle = i * Mathf.PI * 2f / points;
            vertices[i + 1] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            normals[i + 1] = Vector3.up;
            uv[i + 1] = new Vector2(Mathf.Cos(angle + turn) * 0.5f + 0.5f, Mathf.Sin(angle + turn) * 0.5f + 0.5f);
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = 1 + (i + 1) % points;
            triangles[i * 3 + 2] = 1 + i;
        }

        mesh.Clear();
        mesh.name = "Winters_Blob_" + seed;
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        if (fresh) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // ------------------------------------------------------------------ helpers

    private static void RemoveOld()
    {
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            if (t != null && t.name == RootName && t.gameObject.scene.IsValid()) Object.DestroyImmediate(t.gameObject);
    }

    private static Transform Group(string name, Transform parent, Vector3 localPosition)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        return go.transform;
    }

    private static Transform Marker(Transform parent, string name, Vector3 localPosition, Vector3 facing)
    {
        Transform t = Group(name, parent, localPosition);
        t.localRotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
        return t;
    }

    // A box with its collider.
    private static GameObject Solid(string name, Transform parent, Vector3 localPosition, Vector3 size, Material material) =>
        HouseBlockoutBuilder.Box(name, localPosition, size, material, parent);

    // A box without a collider.
    private static GameObject Deco(string name, Transform parent, Vector3 localPosition, Vector3 size, Material material)
    {
        GameObject go = Solid(name, parent, localPosition, size, material);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // A thin or unlit thing: no collider and no shadow.
    private static GameObject Flat(string name, Transform parent, Vector3 localPosition, Vector3 size, Material material)
    {
        GameObject go = Deco(name, parent, localPosition, size, material);
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 scale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = scale;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    private static GameObject Ball(Transform parent, string name, Vector3 localPosition, Vector3 scale, Material material) =>
        Primitive(PrimitiveType.Sphere, name, parent, localPosition, scale, material);

    // radius.x and radius.y are the half sizes in the patch's own x and z; for a wall facing +-x, x is the height.
    private static Transform Blob(string name, Transform parent, Vector3 localPosition, Vector3 normal, Vector2 radius, int seed, Material material)
    {
        Transform t = Group(name, parent, localPosition);
        t.localRotation = Quaternion.FromToRotation(Vector3.up, normal);
        t.localScale = new Vector3(radius.x, 1f, radius.y);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = _common.Blobs[seed % _common.Blobs.Length];
        MeshRenderer r = t.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return t;
    }

    private static Collider Blocker(Transform parent, string name, Vector3 localPosition, Vector3 size)
    {
        BoxCollider box = Group(name, parent, localPosition).gameObject.AddComponent<BoxCollider>();
        box.size = size;
        return box;
    }

    private static Light PointLight(string name, Transform parent, Vector3 localPosition, Color color, float intensity, float range)
    {
        Light light = Group(name, parent, localPosition).gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        light.shadowNearPlane = 0.1f;
        light.lightmapBakeType = LightmapBakeType.Realtime;
        UniversalAdditionalLightData urp = light.gameObject.AddComponent<UniversalAdditionalLightData>();
        HouseBlockoutBuilder.SetProp(urp, "m_AdditionalLightsShadowResolutionTier", 1);
        return light;
    }
}
