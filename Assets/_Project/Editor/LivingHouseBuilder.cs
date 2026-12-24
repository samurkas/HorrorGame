using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using MemoryMesh = FinaleBuilder.MemoryMesh;
using Object = UnityEngine.Object;

/// <summary>
/// Menu: Zemheri/Build/Living House (re-runnable). Fills <see cref="LivingHouseChanges"/> with the small things that
/// are different when the player is not looking. Run it after every builder whose objects it points at (furniture,
/// set dressing, windows, television). Rebuilding one of those on its own loses the references: run this again.
/// Positions are plan metres (local to HouseRoot). Nothing already in the scene is left moved: a destination is tried,
/// measured and put back. Every destination is tested against what stands there; a change with no free spot is left out.
/// </summary>
public static class LivingHouseBuilder
{
    private const string RootName = "LivingHouse";
    private const string ModelRoot = "Assets/ThirdParty/PolyHaven/";
    private const string ModelMaterials = "Assets/_Project/Materials/PolyHaven/";
    private const float Skin = 0.008f;              // world metres a piece may sink into what it rests against
    private const float LargestObstacle = 2.6f;     // anything longer is a wall, floor or beam: colliders cover those

    private static Transform _root;
    private static readonly List<LivingHouseChanges.HouseChange> Changes = new List<LivingHouseChanges.HouseChange>();
    private static readonly List<Renderer> Obstacles = new List<Renderer>();
    private static readonly List<Bounds> Reserved = new List<Bounds>();

    [MenuItem("Zemheri/Build/Living House")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Zemheri] Leave Play mode first."); return; }
        GameObject house = GameObject.Find("HouseRoot");
        if (house == null) { Debug.LogWarning("[Zemheri] Living house: open the house scene first."); return; }

        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (t != null && t.name == RootName) Object.DestroyImmediate(t.gameObject);

        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Materials");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models/Generated");

        Changes.Clear();
        Reserved.Clear();
        Physics.SyncTransforms();
        Survey();

        _root = new GameObject(RootName).transform;
        _root.SetParent(house.transform, false);
        KeepCellarChildSpots();

        SpoonTooMany();
        PhotographToTheWall();
        StoolToTheWall();
        CoatGone();
        BootsAtTheThreshold();
        ChairToTheDoor();
        GlassByTheTelevision();
        SmallShoes();
        CradleElsewhere();
        Handprints();
        SlippersByTheBed();
        ClockToTheWall();
        ThirdBowl();

        Write(_root.gameObject.AddComponent<LivingHouseChanges>());
        Physics.SyncTransforms();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(_root.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Living house: " + Changes.Count + " changes.");
    }

    // ------------------------------------------------------------------ act 2

    // The table is laid for two. Now there is a third spoon.
    private static void SpoonTooMany()
    {
        if (!TableTop(out float top)) return;
        GameObject spoon = TablewareBuilder.Spoon("Spoon_Third", _root);
        if (!Settle("spoon", spoon.transform, Quaternion.identity, false,
                new Vector4(9.46f, top, 2.48f, 8f), new Vector4(8.22f, top, 2.44f, 96f), new Vector4(9.55f, top, 1.95f, -20f)))
        {
            Object.DestroyImmediate(spoon);
            return;
        }
        Shown("act2_third_spoon", 2, spoon);
    }

    // A framed picture hangs in the corridor from the start; later only its back is left to see.
    private static void PhotographToTheWall()
    {
        GameObject photo = Photograph();
        const float z = 6.883f;   // half the frame's depth off the north wall of the corridor
        if (!Settle("photograph", photo.transform, Quaternion.identity, false,
                new Vector4(5.65f, 1.38f, z, 0f), new Vector4(5.5f, 1.38f, z, 0f), new Vector4(5.85f, 1.38f, z, 0f)))
        {
            Object.DestroyImmediate(photo);
            return;
        }
        Release(photo.transform);

        LivingHouseChanges.HouseChange change = NewChange("act2_photo_turned", 2);
        LivingHouseChanges.TransformMove move = Pose(photo.transform);
        move.LocalEulerAngles += new Vector3(0f, 180f, 0f);
        change.Moves.Add(move);
    }

    // At the blind east end of the corridor, a stool set close before the wall.
    private static void StoolToTheWall()
    {
        GameObject stool = Model("wooden_stool_01", "Stool_Wall");
        if (stool == null) return;
        Quaternion upright = stool.transform.rotation;
        if (!Settle("stool", stool.transform, upright, false,
                new Vector4(11.68f, 0f, 6.0f, 0f), new Vector4(11.68f, 0f, 5.6f, 0f), new Vector4(11.68f, 0f, 6.4f, 0f)))
        {
            Object.DestroyImmediate(stool);
            return;
        }
        Shown("act2_stool_at_wall", 2, stool);
        MakeSolid(stool);
    }

    // ------------------------------------------------------------------ act 3

    // The coat that reads as somebody waiting is gone; only the peg it hung on is left.
    private static void CoatGone()
    {
        Transform coat = Find("SetDressing/Dress_Corridor_CoatAndScarf");
        if (coat == null) return;

        // The coat's frame: the origin at the nail, +z out of the wall, world metres.
        MemoryMesh m = new MemoryMesh();
        m.Box(0, new Vector3(0f, 0f, 0.045f), new Vector3(0.022f, 0.022f, 0.09f), Quaternion.identity, Vector2.zero);
        m.Box(0, new Vector3(0f, 0.02f, 0.085f), new Vector3(0.022f, 0.046f, 0.018f), Quaternion.identity, Vector2.zero);
        GameObject peg = FinaleBuilder.Node("Coat_Peg", _root, m.Save("LivingHouse_Peg"), Mat("Mystery_Iron", new Color(0.18f, 0.19f, 0.22f), 0.4f));
        peg.transform.SetPositionAndRotation(coat.position, coat.rotation);
        peg.transform.localScale = Vector3.one / _root.lossyScale.x;

        Release(coat);
        LivingHouseChanges.HouseChange change = Shown("act3_coat_gone", 3, peg);
        change.Hide.Add(coat.gameObject);
    }

    // The boots from under the coat now stand inside the front door, toes into the house.
    private static void BootsAtTheThreshold()
    {
        Relocate("act3_boots_inward", 3, "", Find("SetDressing/Dress_Corridor_Boots"),
            new Vector4(3.36f, 0f, 0.27f, 180f), new Vector4(3.38f, 0f, 0.31f, 176f));
    }

    // A chair drawn out in the kitchen, turned to the arch the player comes through.
    private static void ChairToTheDoor()
    {
        GameObject chair = Model("painted_wooden_chair_01", "Chair_Facing_Door");
        if (chair == null) return;
        Quaternion upright = chair.transform.rotation;
        bool knowsFront = TryFront(chair.transform, out Vector3 front);
        if (!knowsFront)
        {
            front = Vector3.forward;
            Debug.LogWarning("[Zemheri] Living house: could not tell the chair's front; check which way it faces.");
        }

        Vector3 door = _root.TransformPoint(9f, 0f, 5f);
        Vector4[] spots = { new Vector4(10.75f, 0f, 1.25f), new Vector4(10.6f, 0f, 0.95f), new Vector4(10.3f, 0f, 3.45f) };
        for (int i = 0; i < spots.Length; i++)
        {
            Vector3 to = door - _root.TransformPoint(spots[i].x, 0f, spots[i].z);
            to.y = 0f;
            spots[i].w = Vector3.SignedAngle(front, to, Vector3.up);
        }

        if (!Settle("chair", chair.transform, upright, false, spots))
        {
            Object.DestroyImmediate(chair);
            return;
        }
        Shown("act3_chair_to_door", 3, chair);
        MakeSolid(chair);
    }

    // Someone has been sitting on the floor in front of the television, drinking tea.
    private static void GlassByTheTelevision()
    {
        Transform television = Find("Living_Television");
        if (television == null) return;

        GameObject tea = new GameObject("Tea_By_Television");
        tea.transform.SetParent(_root, false);
        Mesh saucer = TablewareBuilder.Revolve("LivingHouse_Saucer", new List<Vector2>
        {
            new Vector2(0f, 0.002f), new Vector2(0.030f, 0f), new Vector2(0.052f, 0.012f), new Vector2(0.049f, 0.013f),
            new Vector2(0.031f, 0.005f), new Vector2(0f, 0.006f),
        });
        Mesh glass = TablewareBuilder.Revolve("LivingHouse_TeaGlass", new List<Vector2>
        {
            new Vector2(0f, 0.006f), new Vector2(0.021f, 0.006f), new Vector2(0.025f, 0.018f), new Vector2(0.018f, 0.045f),
            new Vector2(0.021f, 0.065f), new Vector2(0.028f, 0.090f), new Vector2(0.025f, 0.090f), new Vector2(0.020f, 0.072f), new Vector2(0f, 0.070f),
        });
        FinaleBuilder.Node("Saucer", tea.transform, saucer, Mat("Tableware_Copper", new Color(0.74f, 0.40f, 0.25f), 0.62f));
        FinaleBuilder.Node("Glass", tea.transform, glass, Mat("Pantry_JarGlass", new Color(0.42f, 0.34f, 0.20f), 0.72f));

        // The television's own frame: +z is out into the room, world metres.
        Vector4[] spots = new Vector4[3];
        Vector3[] local = { new Vector3(-0.18f, 0f, 0.52f), new Vector3(0.18f, 0f, 0.5f), new Vector3(-0.3f, 0f, 0.68f) };
        for (int i = 0; i < local.Length; i++)
        {
            Vector3 plan = _root.InverseTransformPoint(television.TransformPoint(local[i]));
            spots[i] = new Vector4(plan.x, 0f, plan.z, 25f);
        }

        if (!Settle("tea glass", tea.transform, Quaternion.identity, false, spots))
        {
            Object.DestroyImmediate(tea);
            return;
        }
        Shown("act3_tea_by_television", 3, tea);
    }

    // ------------------------------------------------------------------ act 4

    // Beside the boots, a second pair: red, and a child's.
    private static void SmallShoes()
    {
        Transform boots = Find("SetDressing/Dress_Corridor_Boots");
        if (boots == null) return;

        GameObject shoes = Object.Instantiate(boots.gameObject, _root);
        shoes.name = "Shoes_Small";
        shoes.transform.localScale = Vector3.one * (0.55f / _root.lossyScale.x);
        Material red = Mat("Dress_ChildShoe", new Color(0.24f, 0.045f, 0.035f), 0.18f);
        Material hollow = Mat("Dress_Shadow", new Color(0.012f, 0.01f, 0.009f), 0f);
        foreach (MeshRenderer r in shoes.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] materials = r.sharedMaterials;
            // The shoe meshes keep leather, rubber, child and inside in submeshes 0 to 3.
            for (int i = 0; i < materials.Length; i++) materials[i] = i == 3 ? hollow : red;
            r.sharedMaterials = materials;
        }

        if (!Settle("small shoes", shoes.transform, Quaternion.identity, false,
                new Vector4(3.19f, 0.001f, 0.21f, 180f), new Vector4(3.56f, 0.001f, 0.22f, 184f), new Vector4(3.17f, 0.001f, 0.18f, 174f)))
        {
            Object.DestroyImmediate(shoes);
            return;
        }
        Shown("act4_small_shoes", 4, shoes);
    }

    // Once the player has read the confession beside it, the cradle does not stay where it was.
    private static void CradleElsewhere()
    {
        Relocate("act4_cradle_moved", 4, "clue_name", Find("Night11Props/Baby_Crib_Cellar"),
            new Vector4(7.55f, -2.7f, -0.55f, 90f), new Vector4(9.0f, -2.7f, -0.95f, 90f),
            new Vector4(8.2f, -2.7f, -4.35f, 90f), new Vector4(9.7f, -2.7f, -1.45f, 0f), new Vector4(9.6f, -2.7f, -2.2f, 10f));
    }

    // Small wet hands, low on the inside of the west living room window.
    private static void Handprints()
    {
        Vector3 wanted = new Vector3(1.3f, 1.5f, 0.11f);
        Renderer pane = null;
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (t.name != "Glass" || t.parent == null || t.parent.name != "Window") continue;
            if (Vector3.Distance(_root.InverseTransformPoint(t.position), wanted) > 0.2f) continue;
            pane = t.GetComponent<Renderer>();
            if (pane != null) break;
        }
        if (pane == null) { Debug.LogWarning("[Zemheri] Living house: not found: Window/Glass of the west living room window."); return; }

        // The window looks south, so the room side of the pane is its +z face.
        float face = _root.InverseTransformPoint(new Vector3(pane.bounds.center.x, pane.bounds.center.y, pane.bounds.max.z)).z;

        MemoryMesh m = new MemoryMesh();
        Hand(m, new Vector2(-0.065f, -0.012f), 9f, -1f);
        Hand(m, new Vector2(0.062f, 0.018f), -14f, 1f);

        Material wet = HouseBlockoutBuilder.Mat("LivingHouse_WetPrint", new Color(0.015f, 0.028f, 0.042f, 0.62f), 0.92f);
        FinaleBuilder.Blend(wet, false);
        wet.renderQueue = (int)RenderQueue.Transparent + 1;   // over the frosted pane

        GameObject prints = FinaleBuilder.Node("Handprints", _root, m.Save("LivingHouse_Handprints"), wet);
        prints.transform.localPosition = new Vector3(1.12f, 1.09f, face + 0.0015f);
        Shown("act4_handprints", 4, prints);
    }

    // The slippers have gone over to the bed, toes to it.
    private static void SlippersByTheBed()
    {
        Relocate("act4_slippers_by_bed", 4, "", Find("SetDressing/Dress_Bedroom_Slippers"),
            new Vector4(1.86f, 0f, 9.45f, 90f), new Vector4(1.98f, 0f, 9.3f, 90f), new Vector4(2.08f, 0f, 9.6f, 96f));
    }

    // The mantel clock has been turned to the wall.
    private static void ClockToTheWall()
    {
        Transform clock = Find("Props/Decor/Models/mantel_clock_01");
        if (clock == null) return;

        Vector3 position = clock.localPosition;
        Quaternion rotation = clock.localRotation;
        Vector3 centre = MeshBounds(clock).center;
        Quaternion half = Quaternion.AngleAxis(180f, Vector3.up);
        clock.SetPositionAndRotation(centre + half * (clock.position - centre), half * clock.rotation);
        LivingHouseChanges.TransformMove move = Pose(clock);
        clock.localPosition = position;
        clock.localRotation = rotation;

        Release(clock);
        NewChange("act4_clock_turned", 4).Moves.Add(move);
    }

    // ------------------------------------------------------------------ act 5

    // A third place at the table: a small bowl, filled.
    private static void ThirdBowl()
    {
        if (!TableTop(out float top)) return;
        GameObject bowl = TablewareBuilder.Bowl("Bowl_Third", _root);
        TablewareBuilder.Soup("Soup", bowl.transform).transform.localPosition = new Vector3(0f, TablewareBuilder.SoupHeight, 0f);
        bowl.transform.localScale = Vector3.one * 0.75f;
        if (!Settle("third bowl", bowl.transform, Quaternion.identity, false,
                new Vector4(9.61f, top, 2.48f, 40f), new Vector4(8.2f, top, 2.44f, 40f), new Vector4(9.55f, top, 1.84f, 40f)))
        {
            Object.DestroyImmediate(bowl);
            return;
        }
        Shown("act5_third_bowl", 5, bowl);
    }

    // ------------------------------------------------------------------ new things

    // Centred on its origin in every axis, so that half a turn leaves it where it hangs. The picture faces -z.
    private static GameObject Photograph()
    {
        const int wood = 0, print = 1, dark = 2, back = 3, cord = 4, scratch = 5;
        MemoryMesh m = new MemoryMesh();
        foreach (float side in new[] { -1f, 1f })
        {
            m.Box(wood, new Vector3(side * 0.136f, 0f, -0.004f), new Vector3(0.028f, 0.36f, 0.024f), Quaternion.identity, new Vector2(side, 0f));
            m.Box(wood, new Vector3(0f, side * 0.166f, -0.004f), new Vector3(0.244f, 0.028f, 0.024f), Quaternion.identity, new Vector2(0f, side));
            // The hanging cord on the back.
            m.Box(cord, new Vector3(side * 0.052f, 0.075f, 0.013f), new Vector3(0.12f, 0.004f, 0.006f), Quaternion.Euler(0f, 0f, side * -26f), Vector2.zero);
        }
        m.Box(back, new Vector3(0f, 0f, 0.007f), new Vector3(0.246f, 0.306f, 0.006f), Quaternion.identity, Vector2.zero);
        m.Facing(print, new Vector3(0f, 0f, -0.006f), 0.246f, 0.306f);

        // Two boys side by side. The one on the right has had his face scratched out.
        foreach (float side in new[] { -1f, 1f })
        {
            Ellipse(m, dark, new Vector2(side * 0.052f, -0.085f), 0.046f, 0.065f, 0f, -0.0072f, false);
            Ellipse(m, dark, new Vector2(side * 0.05f, 0.012f), 0.027f, 0.033f, 0f, -0.0074f, false);
        }
        for (int i = 0; i < 4; i++)
            m.Box(scratch, new Vector3(0.05f, -0.002f + i * 0.01f, -0.0082f), new Vector3(0.05f, 0.0025f, 0.001f), Quaternion.Euler(0f, 0f, 24f + i * 9f), Vector2.zero);

        return FinaleBuilder.Node("Photograph", _root, m.Save("LivingHouse_Photograph"),
            Mat("Mystery_Wood", new Color(0.28f, 0.17f, 0.10f), 0.2f),
            Mat("Mystery_Photo", new Color(0.62f, 0.58f, 0.50f), 0.1f),
            Mat("Dress_Shadow", new Color(0.012f, 0.01f, 0.009f), 0f),
            Mat("Dress_CutWood", new Color(0.36f, 0.26f, 0.16f), 0.06f),
            Mat("Dress_Cord", new Color(0.2f, 0.15f, 0.09f), 0.05f),
            Mat("Blockout_Paper", new Color(0.86f, 0.81f, 0.66f), 0.05f));
    }

    // One small hand, fingers up. "thumb" picks the side the thumb sticks out of.
    private static void Hand(MemoryMesh m, Vector2 at, float roll, float thumb)
    {
        Quaternion turn = Quaternion.Euler(0f, 0f, roll);
        void Part(float x, float y, float rx, float ry, float angle)
        {
            Vector2 centre = at + (Vector2)(turn * new Vector3(x, y, 0f));
            Ellipse(m, 0, centre, rx, ry, roll + angle, 0f, true);
        }

        Part(0f, 0f, 0.021f, 0.023f, 0f);                        // palm
        Part(-0.018f, 0.040f, 0.0052f, 0.0150f, 10f);            // fingers
        Part(-0.006f, 0.047f, 0.0055f, 0.0175f, 3f);
        Part(0.0065f, 0.046f, 0.0055f, 0.0170f, -3f);
        Part(0.018f, 0.038f, 0.0050f, 0.0140f, -11f);
        Part(thumb * 0.031f, 0.008f, 0.0065f, 0.0145f, thumb * -48f);
        Part(thumb * -0.006f, -0.043f, 0.0024f, 0.017f, 0f);     // water running from the heel of the hand
    }

    // A flat ellipse in the XY plane facing +z or -z.
    private static void Ellipse(MemoryMesh m, int sub, Vector2 centre, float rx, float ry, float angle, float z, bool towardPlusZ)
    {
        const int sides = 14;
        Quaternion turn = Quaternion.Euler(0f, 0f, angle);
        int middle = m.Add(new Vector3(centre.x, centre.y, z), centre);
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            Vector3 p = new Vector3(centre.x, centre.y, z) + turn * new Vector3(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry, 0f);
            m.Add(p, p);
        }
        for (int i = 0; i < sides; i++)
        {
            int a = middle + 1 + i, b = middle + 1 + (i + 1) % sides;
            if (towardPlusZ) m.Triangle(sub, middle, a, b);
            else m.Triangle(sub, middle, b, a);
        }
    }

    // A Poly Haven model as a plain object under the root, with the project's material and no collider.
    private static GameObject Model(string id, string name)
    {
        string path = ModelRoot + id + "/" + id + "_1k.fbx";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("[Zemheri] Living house: model missing: " + path); return null; }

        GameObject go = Object.Instantiate(prefab, _root);
        go.name = name;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = r.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                string slot = materials[i] != null ? materials[i].name : id;
                string file = ModelMaterials + (id + "_" + slot).Replace(' ', '_').Replace('.', '_') + ".mat";
                Material ours = AssetDatabase.LoadAssetAtPath<Material>(file);
                if (ours != null) materials[i] = ours;
                else Debug.LogWarning("[Zemheri] Living house: material missing: " + file);
            }
            r.sharedMaterials = materials;
        }
        return go;
    }

    // An existing project material is only loaded: Mat() would overwrite its colour.
    private static Material Mat(string existing, Color fallback, float smoothness)
    {
        Material m = HouseBlockoutBuilder.LoadMat(existing);
        return m != null ? m : HouseBlockoutBuilder.Mat("LivingHouse_" + existing, fallback, smoothness);
    }

    // The front of a chair is away from its highest part, the back rest. Measured on the upright, unturned model.
    private static bool TryFront(Transform chair, out Vector3 front)
    {
        Bounds b = MeshBounds(chair);
        float high = b.min.y + b.size.y * 0.75f;
        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (MeshFilter f in chair.GetComponentsInChildren<MeshFilter>(true))
        {
            if (f.sharedMesh == null) continue;
            foreach (Vector3 v in f.sharedMesh.vertices)
            {
                Vector3 p = f.transform.TransformPoint(v);
                if (p.y < high) continue;
                sum += p;
                count++;
            }
        }
        front = count > 0 ? b.center - sum / count : Vector3.zero;
        front.y = 0f;
        if (front.magnitude < 0.05f) return false;
        front.Normalize();
        return true;
    }

    // ------------------------------------------------------------------ placing

    // Each spot is x, y, z in plan metres (y: where the underside goes) and a yaw. Keeps the first one that is free.
    private static bool Settle(string what, Transform piece, Quaternion upright, bool keepHeight, params Vector4[] spots)
    {
        string blocker = null;
        foreach (Vector4 spot in spots)
        {
            piece.rotation = Quaternion.Euler(0f, spot.w, 0f) * upright;
            Bounds b = MeshBounds(piece);
            Vector3 shift = _root.TransformPoint(spot.x, spot.y, spot.z) - new Vector3(b.center.x, b.min.y, b.center.z);
            if (keepHeight) shift.y = 0f;
            piece.position += shift;
            Physics.SyncTransforms();

            b = MeshBounds(piece);
            blocker = Obstruction(b, piece);
            if (blocker != null) continue;
            Reserved.Add(b);
            return true;
        }
        Debug.LogWarning("[Zemheri] Living house: no free spot for the " + what + " (last one hits " + blocker + "); left out.");
        return false;
    }

    // Moves something that already stands in the house: tries the destination, records it and puts it back.
    private static void Relocate(string id, int act, string flag, Transform target, params Vector4[] spots)
    {
        if (target == null) return;

        Vector3 position = target.localPosition;
        Quaternion rotation = target.localRotation;
        LivingHouseChanges.TransformMove move = Settle(id, target, Quaternion.identity, true, spots) ? Pose(target) : null;
        target.localPosition = position;
        target.localRotation = rotation;
        Physics.SyncTransforms();
        if (move == null) return;

        Release(target);
        LivingHouseChanges.HouseChange change = NewChange(id, act);
        change.RequiredFlag = flag;
        change.Moves.Add(move);
    }

    private static LivingHouseChanges.TransformMove Pose(Transform t) =>
        new LivingHouseChanges.TransformMove { Target = t, LocalPosition = t.localPosition, LocalEulerAngles = t.localEulerAngles };

    private static LivingHouseChanges.HouseChange NewChange(string id, int act)
    {
        LivingHouseChanges.HouseChange change = new LivingHouseChanges.HouseChange { Id = id, FirstAct = act, RequiredFlag = "" };
        Changes.Add(change);
        return change;
    }

    // Something that appears later: no collider, casts shadows, hidden until then.
    private static LivingHouseChanges.HouseChange Shown(string id, int act, GameObject go)
    {
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.On;
        Release(go.transform);
        go.SetActive(false);

        LivingHouseChanges.HouseChange change = NewChange(id, act);
        change.Show.Add(go);
        return change;
    }

    // Furniture the player can walk into. It only ever appears three metres away, so nobody gets stuck inside it.
    private static void MakeSolid(GameObject go)
    {
        foreach (MeshFilter f in go.GetComponentsInChildren<MeshFilter>(true))
            if (f.sharedMesh != null) f.gameObject.AddComponent<BoxCollider>();   // fits itself to the mesh
    }

    // What moves or vanishes at run time must not be batched, baked or culled as static.
    private static void Release(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject)) PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
        }
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.receiveGI = ReceiveGI.LightProbes;
            if (PrefabUtility.IsPartOfPrefabInstance(r)) PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
    }

    // ------------------------------------------------------------------ what is already there

    private static void Survey()
    {
        Obstacles.Clear();
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            Vector3 size = r.bounds.size;
            // Flat things (rugs, floor decals) may be covered; light shafts are not solid.
            if (!r.enabled || size.y < 0.05f || Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > LargestObstacle) continue;
            if (r.name.StartsWith("WindowShaft") || r.GetComponentInParent<CharacterController>() != null) continue;
            Obstacles.Add(r);
        }
    }

    // Where the cellar child stands (the same columns the set dressing keeps free).
    private static void KeepCellarChildSpots()
    {
        foreach (Vector2 p in new[] { new Vector2(6.7f, -4.45f), new Vector2(6.7f, -0.7f), new Vector2(10.1f, -0.7f), new Vector2(10.2f, -3.2f) })
            Reserved.Add(new Bounds(_root.TransformPoint(p.x, -2.7f, p.y) + Vector3.up * 0.55f, new Vector3(0.7f, 1f, 0.7f)));
    }

    // Null when nothing stands where the box is, otherwise the name of what does.
    private static string Obstruction(Bounds b, Transform self)
    {
        Vector3 half = Vector3.Max(b.extents - Vector3.one * Skin, Vector3.one * 0.002f);
        foreach (Collider c in Physics.OverlapBox(b.center, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            if (!(c is CharacterController) && !c.transform.IsChildOf(self)) return c.name;   // the player moves away

        Bounds core = new Bounds(b.center, half * 2f);
        foreach (Renderer r in Obstacles)
            if (r != null && !r.transform.IsChildOf(self) && core.Intersects(r.bounds)) return r.name;
        foreach (Bounds other in Reserved)
            if (core.Intersects(other)) return "a reserved spot";
        return null;
    }

    private static bool TableTop(out float planY)
    {
        planY = 0f;
        Transform table = Find("Props/Kitchen_Table");
        Collider c = table != null ? table.GetComponent<Collider>() : null;
        if (c == null) return false;
        planY = _root.InverseTransformPoint(new Vector3(c.bounds.center.x, c.bounds.max.y, c.bounds.center.z)).y;
        return true;
    }

    // The object whose name and nearest parents match the path.
    private static Transform Find(string path)
    {
        string[] names = path.Split('/');
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (t.name != names[names.Length - 1]) continue;
            Transform parent = t.parent;
            int i = names.Length - 2;
            while (i >= 0 && parent != null && parent.name == names[i])
            {
                parent = parent.parent;
                i--;
            }
            if (i < 0) return t;
        }
        Debug.LogWarning("[Zemheri] Living house: not found: " + path);
        return null;
    }

    // World box from the meshes; also right for objects that are inactive.
    private static Bounds MeshBounds(Transform root)
    {
        Bounds b = new Bounds(root.position, Vector3.zero);
        bool any = false;
        foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (f.sharedMesh == null) continue;
            Bounds local = f.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 sign = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
                Vector3 p = f.transform.TransformPoint(local.center + Vector3.Scale(local.extents, sign));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        return b;
    }

    // ------------------------------------------------------------------ writing

    private static void Write(LivingHouseChanges target)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty list = so.FindProperty("_changes");
        if (list == null) { Debug.LogError("[Zemheri] LivingHouseChanges has no _changes list."); return; }

        list.arraySize = Changes.Count;
        for (int i = 0; i < Changes.Count; i++)
        {
            LivingHouseChanges.HouseChange change = Changes[i];
            SerializedProperty element = list.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("Id").stringValue = change.Id;
            element.FindPropertyRelative("FirstAct").intValue = change.FirstAct;
            element.FindPropertyRelative("RequiredFlag").stringValue = change.RequiredFlag;
            element.FindPropertyRelative("Chance").floatValue = change.Chance;

            SerializedProperty moves = element.FindPropertyRelative("Moves");
            moves.arraySize = change.Moves.Count;
            for (int k = 0; k < change.Moves.Count; k++)
            {
                SerializedProperty move = moves.GetArrayElementAtIndex(k);
                move.FindPropertyRelative("Target").objectReferenceValue = change.Moves[k].Target;
                move.FindPropertyRelative("LocalPosition").vector3Value = change.Moves[k].LocalPosition;
                move.FindPropertyRelative("LocalEulerAngles").vector3Value = change.Moves[k].LocalEulerAngles;
            }

            WriteObjects(element.FindPropertyRelative("Show"), change.Show);
            WriteObjects(element.FindPropertyRelative("Hide"), change.Hide);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void WriteObjects(SerializedProperty list, List<GameObject> objects)
    {
        list.arraySize = objects.Count;
        for (int i = 0; i < objects.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = objects[i];
    }
}
