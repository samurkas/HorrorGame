using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using MemoryMesh = FinaleBuilder.MemoryMesh;
using Object = UnityEngine.Object;

/// <summary>
/// Replaces the grey boxes of the stove, the barn, the cellar and the attic with modelled objects. A replaced object
/// keeps its GameObject, collider, components, children and position: only its MeshRenderer is switched off and one
/// collider-free child "Dress" is added. New things hang under "HouseRoot/StoveAndBarn". All numbers are plan metres.
/// Menu: Zemheri/Build/Stove And Barn. The rooms are in StoveAndBarnBuilder.Rooms.cs.
/// </summary>
public static partial class StoveAndBarnBuilder
{
    private const string RootName = "StoveAndBarn";
    private const string DressName = "Dress";

    private static Transform _house, _root;
    private static System.Random _rng;
    private static long _triangles;
    private static int _replaced;
    private static readonly Dictionary<string, Transform> Named = new Dictionary<string, Transform>();
    private static readonly List<string> Missing = new List<string>();

    private static Material _iron, _steel, _rust, _soot, _tin, _sootStain;
    private static Material _beam, _plank, _furn, _hay, _twine, _leather, _stone, _stoneDark, _damp, _wet, _rootWood, _sheet, _leaf, _web;
    private static Material _straw, _earth;

    [MenuItem("Zemheri/Build/Stove And Barn")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Zemheri] Leave Play mode first."); return; }
        GameObject house = GameObject.Find("HouseRoot");
        if (house == null) { Debug.LogWarning("[Zemheri] Stove and barn: open the house scene first."); return; }
        _house = house.transform;

        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (t != null && t.name == RootName) Object.DestroyImmediate(t.gameObject);

        Named.Clear();
        Missing.Clear();
        foreach (Transform t in _house.GetComponentsInChildren<Transform>(true))
            if (!Named.ContainsKey(t.name)) Named.Add(t.name, t);

        _rng = new System.Random(1971);
        _triangles = 0;
        _replaced = 0;
        PrepareMaterials();
        _root = new GameObject(RootName).transform;
        _root.SetParent(_house, false);

        Do("stove", BuildStove);
        Do("fire", BuildFire);
        Do("stove pipe", BuildPipe);
        Do("hearth plate", BuildHearthPlate);
        Do("hay bales", BuildBales);
        Do("trough", BuildTrough);
        Do("stall divider", BuildDivider);
        Do("bench", BuildBench);
        Do("barn frame", BuildBarnFrame);
        Do("tack", BuildTack);
        Do("barn straw and webs", BuildBarnLitter);
        Do("loose stones", BuildLooseStones);
        Do("cellar stair", BuildStair);
        Do("cellar beams", BuildCellarBeams);
        Do("drain and damp", BuildDrainAndDamp);
        Do("roots", BuildRoots);
        Do("cellar floor", BuildCellarFloor);
        Do("board walls", BuildBoardWalls);
        Do("attic roof", BuildAtticRoof);
        Do("attic things", BuildAtticThings);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(_root.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        string missing = Missing.Count > 0 ? ", missing: " + string.Join(", ", Missing) : string.Empty;
        Debug.Log("[Zemheri] Stove and barn: " + _replaced + " objects redressed, " + _triangles + " triangles" + missing);
    }

    // One broken part must not stop the rest.
    private static void Do(string name, Action build)
    {
        try { build(); }
        catch (Exception e) { Debug.LogWarning("[Zemheri] Stove and barn: " + name + " failed: " + e); }
    }

    // ------------------------------------------------------------------ stove

    // Local space of Ocak_Stove: half size (0.4, 0.4, 0.5), front toward +x. The fire sits at x 0.395..0.46,
    // y -0.23..0.11, z -0.24..0.24, so the body stops at x 0.385 and the door frame goes round that opening.
    private static void BuildStove()
    {
        Transform stove = Target("Ocak_Stove");
        if (stove == null) return;
        const int iron = 0, rust = 1, steel = 2, soot = 3, stain = 4;
        MemoryMesh m = new MemoryMesh();

        // Body: rounded corners, a rusted skirt and a moulding under the top plate.
        m.Loft(new List<Vector3[]> { RoundRect(-0.325f, 0.36f, 0.465f, 0.04f), RoundRect(-0.31f, 0.385f, 0.49f, 0.045f), RoundRect(-0.285f, 0.385f, 0.49f, 0.045f) },
            rust, rust, true, false);
        m.Loft(new List<Vector3[]> { RoundRect(-0.285f, 0.385f, 0.49f, 0.045f), RoundRect(0.325f, 0.385f, 0.49f, 0.045f) }, iron);
        m.Loft(new List<Vector3[]>
        {
            RoundRect(0.325f, 0.385f, 0.49f, 0.045f), RoundRect(0.34f, 0.412f, 0.515f, 0.055f), RoundRect(0.358f, 0.406f, 0.51f, 0.055f),
            RoundRect(0.366f, 0.43f, 0.533f, 0.06f), RoundRect(0.39f, 0.432f, 0.535f, 0.062f), RoundRect(0.4f, 0.422f, 0.525f, 0.056f),
        }, iron, iron, false, true);

        // Two ring lids, flush with the top so that the pan still stands on it.
        foreach (float z in new[] { -0.265f, 0.265f })
        {
            Vector3 c = new Vector3(0.03f, 0.398f, z);
            m.Torus(steel, c, Vector3.right, Vector3.forward, 0.115f, 0.004f, 24, 6);
            m.Torus(rust, c, Vector3.right, Vector3.forward, 0.072f, 0.0035f, 20, 5);
            Box(m, soot, new Vector3(0.03f, 0.4005f, z), new Vector3(0.05f, 0.002f, 0.014f));
        }

        // Rail round the front and sides.
        Tube(m, steel, 0.011f, 7, new Vector3(-0.3f, 0.3f, -0.56f), new Vector3(0.4f, 0.3f, -0.56f), new Vector3(0.45f, 0.3f, -0.54f),
            new Vector3(0.466f, 0.3f, -0.5f), new Vector3(0.466f, 0.3f, 0.5f), new Vector3(0.45f, 0.3f, 0.54f), new Vector3(0.4f, 0.3f, 0.56f), new Vector3(-0.3f, 0.3f, 0.56f));
        foreach (float side in new[] { -1f, 1f })
        {
            foreach (float x in new[] { -0.27f, 0.3f })
                Tube(m, iron, 0.009f, 6, new Vector3(x, 0.3f, side * 0.48f), new Vector3(x, 0.3f, side * 0.56f));
            Tube(m, iron, 0.009f, 6, new Vector3(0.37f, 0.3f, side * 0.4f), new Vector3(0.466f, 0.3f, side * 0.4f));
        }

        // The dark inside of the fire box and the moulded door frame round it.
        m.Span(soot, 0.383f, 0.389f, -0.232f, 0.112f, -0.242f, 0.242f);
        Frame(m, iron, 0.385f, 0.462f, -0.23f, 0.11f, -0.24f, 0.24f, 0.045f);
        Frame(m, rust, 0.455f, 0.468f, -0.262f, 0.142f, -0.272f, 0.272f, 0.012f);
        foreach (float y in new[] { -0.17f, 0.05f })                                                    // hinges
        {
            Tube(m, steel, 0.014f, 8, new Vector3(0.45f, y - 0.03f, -0.295f), new Vector3(0.45f, y + 0.03f, -0.295f));
            Box(m, iron, new Vector3(0.42f, y, -0.3f), new Vector3(0.05f, 0.028f, 0.026f));
        }
        Tube(m, steel, 0.009f, 7, new Vector3(0.46f, -0.04f, 0.268f), new Vector3(0.49f, -0.045f, 0.285f), new Vector3(0.49f, -0.11f, 0.288f));   // latch
        foreach (float z in new[] { -0.262f, -0.13f, 0f, 0.13f, 0.262f })
        {
            Rivet(m, steel, new Vector3(0.466f, 0.133f, z), Vector3.right);
            Rivet(m, steel, new Vector3(0.466f, -0.253f, z), Vector3.right);
        }

        // Ash drawer and its knob.
        m.Span(iron, 0.383f, 0.41f, -0.318f, -0.282f, -0.2f, 0.2f);
        Tube(m, steel, 0.006f, 6, new Vector3(0.41f, -0.3f, 0f), new Vector3(0.43f, -0.3f, 0f));
        Box(m, steel, new Vector3(0.437f, -0.3f, 0f), new Vector3(0.018f, 0.024f, 0.024f));

        // Oven door beside the fire.
        m.Span(iron, 0.383f, 0.4f, -0.22f, 0.2f, 0.308f, 0.442f);
        Frame(m, rust, 0.396f, 0.406f, -0.19f, 0.17f, 0.33f, 0.42f, 0.01f);
        Tube(m, steel, 0.008f, 7, new Vector3(0.4f, 0.11f, 0.335f), new Vector3(0.44f, 0.11f, 0.34f), new Vector3(0.44f, 0.11f, 0.41f), new Vector3(0.4f, 0.11f, 0.415f));
        foreach (float y in new[] { -0.14f, 0.14f }) Box(m, steel, new Vector3(0.404f, y, 0.44f), new Vector3(0.014f, 0.05f, 0.018f));

        // Damper handle and a cast relief on the other side of the door.
        Frame(m, iron, 0.383f, 0.396f, -0.19f, 0.13f, -0.425f, -0.34f, 0.012f);
        Diamond(m, rust, new Vector3(0.39f, -0.03f, -0.382f), Vector3.forward, 0.034f, 0.11f, 0.006f);
        Box(m, iron, new Vector3(0.392f, 0.235f, -0.37f), new Vector3(0.018f, 0.05f, 0.05f));
        Tube(m, steel, 0.008f, 7, new Vector3(0.39f, 0.235f, -0.37f), new Vector3(0.43f, 0.235f, -0.37f), new Vector3(0.438f, 0.175f, -0.41f));

        // Side panels: a raised frame, a rosette and rivets.
        foreach (float side in new[] { -1f, 1f })
        {
            float z = side * 0.494f;
            Tube(m, iron, 0.009f, 6, new Vector3(-0.29f, -0.23f, z), new Vector3(0.29f, -0.23f, z));
            Tube(m, iron, 0.009f, 6, new Vector3(-0.29f, 0.24f, z), new Vector3(0.29f, 0.24f, z));
            foreach (float x in new[] { -0.29f, 0.29f })
                Tube(m, iron, 0.009f, 6, new Vector3(x, -0.23f, z), new Vector3(x, 0.24f, z));
            m.Torus(rust, new Vector3(0f, 0.005f, side * 0.491f), Vector3.right, Vector3.up, 0.075f, 0.006f, 20, 5);
            Diamond(m, iron, new Vector3(0f, 0.005f, z), Vector3.right, 0.21f, 0.2f, 0.006f);
            Diamond(m, rust, new Vector3(0f, 0.005f, z), Vector3.right, 0.035f, 0.035f, 0.006f);
            foreach (float x in new[] { -0.33f, 0.33f })
                foreach (float y in new[] { -0.26f, 0.27f })
                    Rivet(m, steel, new Vector3(x, y, side * 0.491f), Vector3.forward);
        }

        // Four bowed legs.
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                m.Tube(rust, new[] { new Vector3(sx * 0.31f, -0.31f, sz * 0.41f), new Vector3(sx * 0.368f, -0.335f, sz * 0.47f),
                    new Vector3(sx * 0.362f, -0.362f, sz * 0.462f), new Vector3(sx * 0.385f, -0.384f, sz * 0.486f) },
                    new[] { 0.048f, 0.036f, 0.022f, 0.03f }, 8);
            }

        // Poker and tongs hanging from the rail.
        Vector3 top = new Vector3(0.06f, 0.3f, -0.577f);
        m.Torus(steel, top + Vector3.down * 0.008f, Vector3.forward, Vector3.up, 0.021f, 0.005f, 12, 5);
        Tube(m, iron, 0.0075f, 6, top + Vector3.down * 0.025f, new Vector3(0.063f, -0.22f, -0.575f), new Vector3(0.072f, -0.255f, -0.572f), new Vector3(0.11f, -0.252f, -0.572f));
        Box(m, rust, new Vector3(0.062f, 0.24f, -0.576f), new Vector3(0.024f, 0.05f, 0.018f));
        Vector3 pin = new Vector3(0.2f, 0.245f, -0.577f);
        m.Torus(steel, pin + Vector3.up * 0.05f, Vector3.forward, Vector3.up, 0.018f, 0.005f, 12, 5);
        foreach (float s in new[] { -1f, 1f })
            Tube(m, iron, 0.0065f, 6, pin + Vector3.up * 0.035f, pin, new Vector3(0.2f + s * 0.035f, -0.04f, -0.577f), new Vector3(0.2f + s * 0.012f, -0.2f, -0.575f));

        // Soot where smoke has licked out over the door.
        Decal(m, stain, new Vector3(0.3865f, 0.245f, 0f), Vector3.right, 0.62f, 0.22f);

        Dress(stove, m, "Hearth_Kuzine", true, true, _iron, _rust, _steel, _soot, _sootStain);

        // The old flat bars are replaced by the moulded frame; the four upright grate bars stay.
        foreach (string part in new[] { "Firebox_Top", "Firebox_Bot", "Firebox_L", "Firebox_R" })
        {
            Transform bar = stove.Find(part);
            if (bar != null) Hide(bar);
        }
    }

    // Stove.cs drives the glow of Stove_Embers' renderer, so that renderer stays and only its flat slab becomes a bed
    // of coals. The two logs get rounder shapes with their own material.
    private static void BuildFire()
    {
        Transform stove = Target("Ocak_Stove");
        if (stove == null) return;

        // Stove.cs sets the emission colour of the coals; this map, never brighter than 0.75, keeps the glow orange-red
        // and gives every coal its ash and its hot cracks.
        Texture2D coals = CoalTexture();

        Transform embers = stove.Find("Stove_Embers");
        if (embers != null)
        {
            // A heap, highest toward the back of the middle: the upper half of the door stays dark behind the flames.
            MemoryMesh m = new MemoryMesh();
            int[] rows = { 10, 9, 7, 5, 2 };
            for (int row = 0; row < rows.Length; row++)
            {
                float spread = 0.21f - row * 0.028f;
                for (int i = 0; i < rows[row]; i++)
                {
                    float z = Mathf.Lerp(-spread, spread, (i + 0.5f) / rows[row]) + Range(-0.014f, 0.014f);
                    Vector3 half = new Vector3(Range(0.01f, 0.017f), Range(0.012f, 0.024f), Range(0.016f, 0.032f));
                    RoughBox(m, 0, new Vector3(Range(-0.011f, 0.011f), -0.152f + row * 0.032f + Range(-0.008f, 0.012f), z), half, 0.012f, 0.008f, 2);
                }
            }
            embers.GetComponent<MeshFilter>().sharedMesh = Save(m, "Hearth_Coals");
            Material glow = embers.GetComponent<MeshRenderer>().sharedMaterial;
            glow.SetColor("_BaseColor", new Color(0.16f, 0.12f, 0.1f));
            SetGlowMap(glow, coals, 5f);
            _replaced++;
        }

        // The tongues of flame: smaller and deeper, so that they never add up to a cream-coloured block.
        Transform flames = stove.Find("Stove_Flames");
        ParticleSystem particles = flames != null ? flames.GetComponent<ParticleSystem>() : null;
        Material additive = HouseBlockoutBuilder.LoadMat("Particle_FireAdditive");
        if (particles != null && additive != null)
        {
            ParticleSystem.MainModule main = particles.main;
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.15f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.52f, 0.1f, 0.7f), new Color(0.95f, 0.22f, 0.02f, 0.62f));
            Material soft = HouseBlockoutBuilder.LoadMat("Particle_StoveFlame");
            if (soft == null)
            {
                soft = new Material(additive);
                AssetDatabase.CreateAsset(soft, "Assets/_Project/Materials/Particle_StoveFlame.mat");
            }
            soft.shader = additive.shader;
            soft.CopyPropertiesFromMaterial(additive);
            soft.SetColor("_BaseColor", new Color(1f, 0.82f, 0.62f, 1f));
            EditorUtility.SetDirty(soft);
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = soft;
        }

        for (int i = 0; i < 2; i++)
        {
            Transform log = stove.Find("Stove_Log_" + i);
            if (log == null) continue;
            Material own = log.GetComponent<MeshRenderer>().sharedMaterial;
            SetGlowMap(own, coals, 4f);
            Vector3 half = log.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
            List<Vector3[]> rings = new List<Vector3[]>();
            for (int k = 0; k <= 5; k++)
            {
                float z = Mathf.Lerp(-half.z, half.z, k / 5f), r = half.y * Range(0.82f, 1.15f) * (k == 0 || k == 5 ? 0.75f : 1f);
                Vector3[] ring = new Vector3[8];
                for (int s = 0; s < 8; s++)
                {
                    float a = s * Mathf.PI / 4f, rr = r * Range(0.85f, 1.1f);
                    ring[s] = new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr, z);
                }
                rings.Add(ring);
            }
            MemoryMesh m = new MemoryMesh();
            m.Loft(rings, 0, 0, true, true);
            Dress(log, m, "Hearth_Log_" + i, false, true, own);
        }
    }

    // The old straight pipe ran up through the middle of the pan, so the new one leaves at the back of the top plate.
    private static void BuildPipe()
    {
        Transform pipe = Target("StovePipe");
        if (pipe == null) return;
        const float x = -0.3f, r = 0.066f;
        MemoryMesh m = new MemoryMesh();
        float bottom = -0.9f, top = 0.9f;   // stove top to ceiling, seen from the pipe's centre
        m.Loft(new List<Vector3[]> { Circle(x, bottom, r + 0.035f, 16), Circle(x, bottom + 0.012f, r + 0.035f, 16), Circle(x, bottom + 0.022f, r + 0.012f, 16),
            Circle(x, bottom + 0.06f, r + 0.012f, 16) }, 1, 1, false, true);
        m.Loft(new List<Vector3[]> { Circle(x, bottom + 0.05f, r, 16), Circle(x, top, r, 16) }, 0);
        foreach (float y in new[] { -0.45f, 0.12f, 0.62f })
            m.Loft(new List<Vector3[]> { Circle(x, y, r, 16), Circle(x, y + 0.006f, r + 0.007f, 16), Circle(x, y + 0.04f, r + 0.007f, 16), Circle(x, y + 0.046f, r, 16) }, 1);
        m.Loft(new List<Vector3[]> { Circle(x, top - 0.03f, r + 0.07f, 18), Circle(x, top, r + 0.075f, 18) }, 1, 1, true, false);
        Tube(m, 2, 0.006f, 6, new Vector3(x, -0.6f, -r - 0.035f), new Vector3(x, -0.6f, r + 0.035f));               // damper
        Box(m, 2, new Vector3(x, -0.6f, r + 0.042f), new Vector3(0.014f, 0.06f, 0.014f));
        Tube(m, 0, 0.006f, 5, new Vector3(x, 0.35f, 0f), new Vector3(-0.45f, 0.35f, 0f));                            // wall stay
        m.Torus(0, new Vector3(x, 0.35f, 0f), Vector3.right, Vector3.forward, r + 0.004f, 0.006f, 16, 5);
        Dress(pipe, m, "Hearth_Pipe", false, true, _iron, _rust, _steel);
    }

    private static void BuildHearthPlate()
    {
        MemoryMesh m = new MemoryMesh();
        const float x0 = 0.11f, x1 = 1.3f, z0 = 1.83f, z1 = 3.17f, top = 0.016f;    // 2 cm in the world
        m.Loft(new List<Vector3[]>
        {
            Rect(x0, x1, z0, z1, 0.001f), Rect(x0 + 0.008f, x1 - 0.008f, z0 + 0.008f, z1 - 0.008f, top),
        }, 0, 0, false, true);
        for (int i = 0; i <= 5; i++)
        {
            Rivet(m, 1, new Vector3(x1 - 0.045f, top, Mathf.Lerp(z0 + 0.05f, z1 - 0.05f, i / 5f)), Vector3.up);
            float x = Mathf.Lerp(x0 + 0.05f, x1 - 0.045f, i / 5f);
            Rivet(m, 1, new Vector3(x, top, z0 + 0.045f), Vector3.up);
            Rivet(m, 1, new Vector3(x, top, z1 - 0.045f), Vector3.up);
        }
        Add(m, "Hearth_Plate", false, _tin, _rust);
    }

    // ------------------------------------------------------------------ scene

    private static Transform Target(string name)
    {
        if (Named.TryGetValue(name, out Transform t) && t != null) return t;
        if (!Missing.Contains(name)) Missing.Add(name);
        return null;
    }

    private static void Hide(Transform target)
    {
        MeshRenderer r = target.GetComponent<MeshRenderer>();
        if (r != null) r.enabled = false;
    }

    // The mesh is in plan units centred on the target; the child's scale undoes a scaled primitive.
    private static Transform Dress(Transform target, MemoryMesh mesh, string meshName, bool shadows, bool isStatic, params Material[] materials)
    {
        Transform old = target.Find(DressName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Vector3 s = target.localScale;
        GameObject go = Node(DressName, target, Save(mesh, meshName), shadows, isStatic, materials);
        go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
        Hide(target);
        _replaced++;
        return go.transform;
    }

    // Something new, in house plan coordinates.
    private static void Add(MemoryMesh mesh, string name, bool shadows, params Material[] materials) =>
        Node(name, _root, Save(mesh, name), shadows, true, materials);

    private static Mesh Save(MemoryMesh mesh, string name)
    {
        Mesh m = mesh.Save(name);
        for (int i = 0; i < m.subMeshCount; i++) _triangles += m.GetIndexCount(i) / 3;
        return m;
    }

    private static GameObject Node(string name, Transform parent, Mesh mesh, bool shadows, bool isStatic, Material[] materials)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        // As many materials as submeshes: a surplus one would draw the last submesh a second time.
        Material[] used = new Material[mesh.subMeshCount];
        Array.Copy(materials, used, used.Length);
        r.sharedMaterials = used;
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        if (isStatic)
            GameObjectUtility.SetStaticEditorFlags(go,
                StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
        return go;
    }

    // ------------------------------------------------------------------ materials

    private static void PrepareMaterials()
    {
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models/Generated");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Textures");

        // Black cast iron, but light enough that the mouldings and rivets catch the fire.
        _iron = Metal("Hearth_Iron", new Color(0.05f, 0.047f, 0.045f), 0.38f, 0.35f);   // the fire's light stands right before it
        _steel = Metal("Hearth_Steel", new Color(0.24f, 0.22f, 0.2f), 0.5f, 0.85f);
        _rust = Metal("Hearth_Rust", new Color(0.15f, 0.07f, 0.035f), 0.16f, 0.35f);
        _tin = Metal("Hearth_Tin", new Color(0.13f, 0.13f, 0.125f), 0.3f, 0.7f);
        _soot = HouseBlockoutBuilder.Mat("Hearth_Soot", new Color(0.012f, 0.01f, 0.009f), 0.02f);

        Texture2D blotch = StainTexture();
        _sootStain = Stain("Hearth_SootStain", new Color(0.008f, 0.006f, 0.005f, 0.85f), 0.02f, blotch);
        _damp = Stain("Barn_New_Damp", new Color(0.02f, 0.028f, 0.018f, 0.8f), 0.6f, blotch);

        _beam = Existing("Blockout_Door", "Barn_New_Beam", new Color(0.16f, 0.1f, 0.06f), 0.1f);
        _plank = Existing("Yard_Wood", "Barn_New_Plank", new Color(0.24f, 0.19f, 0.13f), 0.08f);
        _furn = Existing("Blockout_Furniture", "Barn_New_Furniture", new Color(0.22f, 0.15f, 0.09f), 0.12f);
        _hay = Existing("Hay", "Barn_New_Hay", new Color(0.55f, 0.46f, 0.22f), 0.05f);
        _straw = StrawMaterial();
        _earth = EarthMaterial();
        _sheet = Existing("Dress_Sheet", "Barn_New_Sheet", new Color(0.4f, 0.38f, 0.34f), 0.02f);
        _twine = HouseBlockoutBuilder.Mat("Barn_New_Twine", new Color(0.19f, 0.13f, 0.07f), 0.05f);
        _leather = HouseBlockoutBuilder.Mat("Barn_New_Leather", new Color(0.085f, 0.048f, 0.028f), 0.22f);
        _wet = HouseBlockoutBuilder.Mat("Barn_New_Wet", new Color(0.018f, 0.022f, 0.018f), 0.85f);
        _rootWood = HouseBlockoutBuilder.Mat("Barn_New_Root", new Color(0.12f, 0.08f, 0.048f), 0.05f);
        _leaf = HouseBlockoutBuilder.Mat("Barn_New_Leaf", new Color(0.16f, 0.085f, 0.028f), 0.04f);
        _web = HouseBlockoutBuilder.LoadMat("Dress_Cobweb");   // made by the set dressing

        // The loose stones carry the cellar wall's own material, every third one a shade darker.
        _stone = Existing("Cellar_Stone", "Barn_New_Stone", new Color(0.31f, 0.3f, 0.29f), 0.08f);
        _stoneDark = HouseBlockoutBuilder.LoadMat("Barn_New_LooseStone");
        if (_stoneDark == null)
        {
            _stoneDark = new Material(_stone);
            AssetDatabase.CreateAsset(_stoneDark, "Assets/_Project/Materials/Barn_New_LooseStone.mat");
        }
        _stoneDark.shader = _stone.shader;
        _stoneDark.CopyPropertiesFromMaterial(_stone);
        Color c = _stone.GetColor("_BaseColor");
        _stoneDark.SetColor("_BaseColor", new Color(c.r * 0.76f, c.g * 0.76f, c.b * 0.78f, 1f));
        EditorUtility.SetDirty(_stoneDark);
    }

    // Mat() overwrites colours, so a material that another builder owns is only loaded.
    private static Material Existing(string name, string fallback, Color color, float smooth)
    {
        Material m = HouseBlockoutBuilder.LoadMat(name);
        return m != null ? m : HouseBlockoutBuilder.Mat(fallback, color, smooth);
    }

    private static Material Metal(string name, Color color, float smooth, float metallic)
    {
        Material m = HouseBlockoutBuilder.Mat(name, color, smooth);
        m.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static Material Stain(string name, Color color, float smooth, Texture2D blotch)
    {
        Material m = HouseBlockoutBuilder.Mat(name, color, smooth);
        m.SetTexture("_BaseMap", blotch);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_BlendModePreserveSpecular", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetShaderPassEnabled("DepthOnly", false);
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // A ragged blotch, fading to nothing before the edges.
    internal static Texture2D StainTexture()
    {
        const int n = 128;
        Color[] pixels = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
                float noise = Mathf.PerlinNoise(u * 5f + 2f, v * 5f + 9f) * 0.65f + Mathf.PerlinNoise(u * 17f, v * 17f) * 0.35f;
                float a = Mathf.Clamp01((1f - r) * 2.2f - noise * 1.1f + 0.15f) * Mathf.Clamp01((1f - r) * 5f);
                pixels[y * n + x] = new Color(1f, 1f, 1f, a);
            }

        const string path = "Assets/_Project/Textures/Barn_New_Stain.png";
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.alphaIsTransparency = true;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ------------------------------------------------------------------ pictures the project does not have

    private const string TextureDir = "Assets/_Project/Textures/";

    private static Texture2D WriteTexture(string file, Color[] pixels, int size, bool normal, bool linear)
    {
        string path = TextureDir + file + ".png";
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (!normal) ti.sRGBTexture = !linear;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.anisoLevel = 8;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // A tangent space normal map of a height field that wraps round; row 0 is the bottom of the picture.
    private static Color[] Normals(float[] height, int n, float strength)
    {
        Color[] pixels = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = height[y * n + (x + n - 1) % n] - height[y * n + (x + 1) % n];
                float dy = height[(y + n - 1) % n * n + x] - height[(y + 1) % n * n + x];
                Vector3 v = new Vector3(dx * strength, dy * strength, 1f).normalized * 0.5f + Vector3.one * 0.5f;
                pixels[y * n + x] = new Color(v.x, v.y, v.z, 1f);
            }
        return pixels;
    }

    private static float Hash(int x, int y)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
        }
    }

    // Value noise on a grid of cellsX by cellsY that repeats over the unit square.
    private static float Noise(float u, float v, int cellsX, int cellsY, int seed)
    {
        float x = u * cellsX, y = v * cellsY;
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float tx = x - ix, ty = y - iy;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        float At(int i, int j) => Hash((i % cellsX + cellsX) % cellsX + seed * 131, (j % cellsY + cellsY) % cellsY + seed * 57);
        return Mathf.Lerp(Mathf.Lerp(At(ix, iy), At(ix + 1, iy), tx), Mathf.Lerp(At(ix, iy + 1), At(ix + 1, iy + 1), tx), ty);
    }

    private static float Step(float from, float to, float x)
    {
        float t = Mathf.Clamp01((x - from) / (to - from));
        return t * t * (3f - 2f * t);
    }

    // Charred lumps with grey ash on some and fire in the cracks between them.
    private static Texture2D CoalTexture()
    {
        const int n = 256, cells = 8;
        Color[] pixels = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                float px = u * cells + (Noise(u, v, 24, 24, 3) - 0.5f) * 0.5f, py = v * cells + (Noise(u, v, 24, 24, 4) - 0.5f) * 0.5f;
                int cx = Mathf.FloorToInt(px), cy = Mathf.FloorToInt(py);
                float first = 9f, second = 9f, heat = 0f;
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        int wx = ((cx + i) % cells + cells) % cells, wy = ((cy + j) % cells + cells) % cells;
                        Vector2 point = new Vector2(cx + i + Hash(wx, wy), cy + j + Hash(wx + 71, wy + 13));
                        float d = Vector2.Distance(new Vector2(px, py), point);
                        if (d < first) { second = first; first = d; heat = Hash(wx + 5, wy + 101); }
                        else if (d < second) second = d;
                    }
                float crack = 1f - Mathf.Clamp01((second - first) / 0.16f);
                float glow = 0.05f + heat * heat * 0.42f + crack * (0.22f + 0.45f * Noise(u, v, 12, 12, 7));
                glow = Mathf.Lerp(glow, 0.07f, Step(0.55f, 0.75f, Noise(u, v, 10, 10, 9)) * 0.85f);
                glow = Mathf.Clamp(glow * (0.75f + 0.5f * Noise(u, v, 48, 48, 11)), 0.02f, 0.75f);
                pixels[y * n + x] = new Color(glow, glow * 0.93f, glow * 0.88f, 1f);
            }
        return WriteTexture("Hearth_Coals", pixels, n, false, false);
    }

    private static void SetGlowMap(Material m, Texture2D map, float tiles)
    {
        m.SetTexture("_BaseMap", map);       // URP Lit reads every map with the tiling of the base map
        m.SetTexture("_EmissionMap", map);
        m.SetTextureScale("_BaseMap", Vector2.one * tiles);
        EmissionFixer.Enable(m);
    }

    // Thousands of stalks lying mostly along u, later ones on top.
    private static Material StrawMaterial()
    {
        const int n = 512, stalks = 3600;
        Color[] pixels = new Color[n * n];
        float[] height = new float[n * n];
        for (int i = 0; i < pixels.Length; i++) { pixels[i] = new Color(0.17f, 0.12f, 0.05f, 1f); height[i] = 0.05f; }

        System.Random random = new System.Random(204);
        float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
        for (int s = 0; s < stalks; s++)
        {
            Vector2 start = new Vector2(Next(0f, n), Next(0f, n));
            float angle = s % 11 == 0 ? Next(-1.4f, 1.4f) : Next(-0.28f, 0.28f);
            Vector2 along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), across = new Vector2(-along.y, along.x);
            float length = Next(35f, 130f), half = Next(1f, 2.3f), layer = s / (float)stalks;
            Color colour = Color.Lerp(new Color(0.40f, 0.29f, 0.12f), new Color(0.80f, 0.67f, 0.34f), Next(0f, 1f)) * Next(0.75f, 1.1f);
            for (float a = 0f; a < length; a += 0.7f)
                for (float b = -half; b <= half; b += 0.7f)
                {
                    Vector2 p = start + along * a + across * b;
                    int at = (Mathf.FloorToInt(p.y) % n + n) % n * n + (Mathf.FloorToInt(p.x) % n + n) % n;
                    float round = 1f - (b * b) / (half * half);
                    Color c = colour * ((0.65f + 0.35f * round) * (0.62f + 0.38f * layer));
                    c.a = 1f;
                    pixels[at] = c;
                    height[at] = 0.15f + 0.7f * layer + 0.15f * round;
                }
        }

        Material m = HouseBlockoutBuilder.Mat("Barn_Straw_Bale", new Color(0.92f, 0.86f, 0.72f), 0.06f);
        m.SetTexture("_BaseMap", WriteTexture("Barn_Straw_diff", pixels, n, false, false));
        m.SetTexture("_BumpMap", WriteTexture("Barn_Straw_nor", Normals(height, n, 2.2f), n, true, true));
        m.SetFloat("_BumpScale", 1f);
        m.EnableKeyword("_NORMALMAP");
        m.SetTextureScale("_BaseMap", Vector2.one * 1.6f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // Trodden earth: damp patches, small stones pressed in, a few lost straws.
    private static Material EarthMaterial()
    {
        const int n = 512;
        Color[] pixels = new Color[n * n];
        float[] height = new float[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                float f = 0.45f * Noise(u, v, 4, 4, 21) + 0.27f * Noise(u, v, 9, 9, 22) + 0.18f * Noise(u, v, 27, 27, 23) + 0.1f * Noise(u, v, 90, 90, 24);
                Color c = Color.Lerp(new Color(0.15f, 0.108f, 0.075f), new Color(0.33f, 0.255f, 0.18f), Step(0.28f, 0.72f, f));
                c *= Mathf.Lerp(1f, 0.6f, Step(0.55f, 0.75f, Noise(u, v, 3, 3, 25)));
                float grain = (Hash(x, y) - 0.5f) * 0.05f;
                pixels[y * n + x] = new Color(c.r + grain, c.g + grain, c.b + grain, 1f);
                height[y * n + x] = f * 0.55f;
            }

        System.Random random = new System.Random(77);
        float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
        for (int s = 0; s < 460; s++)
        {
            float cx = Next(0f, n), cy = Next(0f, n), rx = Next(1.5f, s % 17 == 0 ? 11f : 6f), ry = rx * Next(0.55f, 1f);
            Color stone = Color.Lerp(new Color(0.22f, 0.19f, 0.16f), new Color(0.44f, 0.4f, 0.34f), Next(0f, 1f));
            for (int y = Mathf.FloorToInt(cy - ry); y <= Mathf.CeilToInt(cy + ry); y++)
                for (int x = Mathf.FloorToInt(cx - rx); x <= Mathf.CeilToInt(cx + rx); x++)
                {
                    float dx = (x - cx) / rx, dy = (y - cy) / ry, d = dx * dx + dy * dy;
                    if (d > 1f) continue;
                    int at = (y % n + n) % n * n + (x % n + n) % n;
                    float dome = Mathf.Sqrt(1f - d);
                    pixels[at] = new Color(stone.r, stone.g, stone.b, 1f) * (0.7f + 0.3f * dome);
                    pixels[at].a = 1f;
                    height[at] = 0.3f + 0.5f * dome;
                }
        }
        for (int s = 0; s < 180; s++)
        {
            Vector2 start = new Vector2(Next(0f, n), Next(0f, n));
            float angle = Next(0f, Mathf.PI * 2f), length = Next(8f, 28f);
            Color straw = new Color(0.46f, 0.36f, 0.17f, 1f) * Next(0.7f, 1.05f);
            straw.a = 1f;
            for (float a = 0f; a < length; a += 0.6f)
            {
                Vector2 p = start + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * a;
                pixels[(Mathf.FloorToInt(p.y) % n + n) % n * n + (Mathf.FloorToInt(p.x) % n + n) % n] = straw;
            }
        }

        Material m = HouseBlockoutBuilder.Mat("Cellar_Earth", new Color(0.95f, 0.9f, 0.85f), 0.05f);
        m.SetTexture("_BaseMap", WriteTexture("Cellar_Earth_diff", pixels, n, false, false));
        m.SetTexture("_BumpMap", WriteTexture("Cellar_Earth_nor", Normals(height, n, 2.5f), n, true, true));
        m.SetFloat("_BumpScale", 1f);
        m.EnableKeyword("_NORMALMAP");
        m.SetTextureScale("_BaseMap", Vector2.one * 0.5f);    // the floor box counts its UVs in metres
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ geometry

    private static float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

    private static void Box(MemoryMesh m, int sub, Vector3 centre, Vector3 size) =>
        m.Box(sub, centre, size, Quaternion.identity, new Vector2(centre.x + centre.z, centre.y));

    // A squared timber from a to b.
    private static void Beam(MemoryMesh m, int sub, Vector3 a, Vector3 b, float width, float height)
    {
        Vector3 d = b - a;
        Vector3 up = Mathf.Abs(d.normalized.y) > 0.98f ? Vector3.forward : Vector3.up;
        m.Box(sub, (a + b) * 0.5f, new Vector3(width, height, d.magnitude), Quaternion.LookRotation(d, up), new Vector2(a.x + a.y, a.z), 2);
    }

    private static void Tube(MemoryMesh m, int sub, float radius, int sides, params Vector3[] path)
    {
        float[] radii = new float[path.Length];
        for (int i = 0; i < radii.Length; i++) radii[i] = radius;
        m.Tube(sub, path, radii, sides);
    }

    private static void Loop(MemoryMesh m, int sub, Vector3 centre, Vector3 a, Vector3 b, float ra, float rb, float radius, int around, int sides)
    {
        Vector3[] path = new Vector3[around + 1];
        for (int i = 0; i <= around; i++)
        {
            float t = (i % around) * Mathf.PI * 2f / around;
            path[i] = centre + a * (Mathf.Cos(t) * ra) + b * (Mathf.Sin(t) * rb);
        }
        Tube(m, sub, radius, sides, path);
    }

    // Four bars round an opening in the y-z plane, "band" wide outward from it.
    private static void Frame(MemoryMesh m, int sub, float x0, float x1, float y0, float y1, float z0, float z1, float band)
    {
        m.Span(sub, x0, x1, y1, y1 + band, z0 - band, z1 + band);
        m.Span(sub, x0, x1, y0 - band, y0, z0 - band, z1 + band);
        m.Span(sub, x0, x1, y0, y1, z0 - band, z0);
        m.Span(sub, x0, x1, y0, y1, z1, z1 + band);
    }

    private static void Diamond(MemoryMesh m, int sub, Vector3 c, Vector3 across, float halfWidth, float halfHeight, float radius)
    {
        Vector3 a = across * halfWidth, u = Vector3.up * halfHeight;
        Tube(m, sub, radius, 5, c + u, c + a);
        Tube(m, sub, radius, 5, c + a, c - u);
        Tube(m, sub, radius, 5, c - u, c - a);
        Tube(m, sub, radius, 5, c - a, c + u);
    }

    private static void Rivet(MemoryMesh m, int sub, Vector3 at, Vector3 axis)
    {
        Vector3 size = new Vector3(0.015f, 0.015f, 0.015f) - new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z)) * 0.007f;
        m.Box(sub, at + axis * 0.002f, size, Quaternion.AngleAxis(45f, axis), Vector2.zero);
    }

    // A picture on a surface, seen from the side "normal" points to.
    private static void Decal(MemoryMesh m, int sub, Vector3 centre, Vector3 normal, float width, float height)
    {
        Vector3 up = Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up;
        Vector3 x = Vector3.Cross(up, normal).normalized * width * 0.5f, y = up * height * 0.5f;
        m.Quad(sub, centre - x - y, centre + x - y, centre + x + y, centre - x + y, normal,
            Vector2.zero, new Vector2(1f, 0f), Vector2.one, new Vector2(0f, 1f));
    }

    private static Vector3[] RoundRect(float y, float halfX, float halfZ, float radius)
    {
        const int arc = 4;
        Vector3[] ring = new Vector3[(arc + 1) * 4];
        for (int corner = 0; corner < 4; corner++)
        {
            float cx = (corner == 0 || corner == 3 ? 1f : -1f) * (halfX - radius);
            float cz = (corner < 2 ? 1f : -1f) * (halfZ - radius);
            for (int k = 0; k <= arc; k++)
            {
                float a = (corner + k / (float)arc) * Mathf.PI * 0.5f;
                ring[corner * (arc + 1) + k] = new Vector3(cx + Mathf.Cos(a) * radius, y, cz + Mathf.Sin(a) * radius);
            }
        }
        return ring;
    }

    private static Vector3[] Rect(float x0, float x1, float z0, float z1, float y) =>
        new[] { new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1) };

    private static Vector3[] Circle(float x, float y, float radius, int sides)
    {
        Vector3[] ring = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            ring[i] = new Vector3(x + Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
        }
        return ring;
    }

    // A flat-shaded box with chamfered edges, its skin pushed inward by noise: it never leaves the size it is given.
    private static void RoughBox(MemoryMesh m, int sub, Vector3 centre, Vector3 half, float chamfer, float rough, int inner)
    {
        chamfer = Mathf.Min(chamfer, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * 0.9f);
        float seed = Range(0f, 40f);
        float[][] cuts = new float[3][];
        for (int a = 0; a < 3; a++)
        {
            float h = half[a], e = h - chamfer;
            List<float> list = new List<float> { -h };
            for (int i = 0; i <= inner; i++) list.Add(Mathf.Lerp(-e, e, i / (float)inner));
            list.Add(h);
            cuts[a] = list.ToArray();
        }

        Vector3 Shape(Vector3 p)
        {
            Vector3 core = new Vector3(Mathf.Clamp(p.x, -half.x + chamfer, half.x - chamfer),
                Mathf.Clamp(p.y, -half.y + chamfer, half.y - chamfer), Mathf.Clamp(p.z, -half.z + chamfer, half.z - chamfer));
            Vector3 q = core + (p - core).normalized * chamfer;
            float noise = Mathf.PerlinNoise(q.x * 11f + seed, (q.y + q.z * 1.7f) * 11f) * 0.6f
                + Mathf.PerlinNoise(q.z * 23f + seed * 2f, (q.x - q.y) * 23f) * 0.4f;
            return q - q.normalized * (Mathf.Clamp01(noise * 1.6f - 0.3f) * rough);
        }

        void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, a + b + c) < 0f) { Vector3 t = b; b = c; c = t; n = -n; }
            Vector3 an = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            Vector2 Uv(Vector3 p)
            {
                Vector3 w = p + centre + Vector3.one * (seed * 0.13f);   // each piece takes its own patch of the texture
                return an.x > an.y && an.x > an.z ? new Vector2(w.z, w.y) : an.y > an.z ? new Vector2(w.x, w.z) : new Vector2(w.x, w.y);
            }
            int i = m.Add(centre + a, Uv(a));
            m.Add(centre + b, Uv(b));
            m.Add(centre + c, Uv(c));
            m.Triangle(sub, i, i + 1, i + 2);
        }

        for (int axis = 0; axis < 3; axis++)
        {
            int u = (axis + 1) % 3, v = (axis + 2) % 3;
            for (int sign = -1; sign <= 1; sign += 2)
                for (int i = 0; i < cuts[u].Length - 1; i++)
                    for (int j = 0; j < cuts[v].Length - 1; j++)
                    {
                        Vector3 P(int iu, int iv)
                        {
                            Vector3 p = Vector3.zero;
                            p[axis] = half[axis] * sign;
                            p[u] = cuts[u][iu];
                            p[v] = cuts[v][iv];
                            return Shape(p);
                        }
                        Vector3 a = P(i, j), b = P(i + 1, j), c = P(i + 1, j + 1), d = P(i, j + 1);
                        Triangle(a, b, c);
                        Triangle(a, c, d);
                    }
        }
    }
}
