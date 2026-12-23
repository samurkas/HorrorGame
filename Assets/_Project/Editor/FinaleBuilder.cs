using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu: Zemheri/Build/Finale (re-runnable). Builds the set of the first memory far from the house, the
/// few objects the closings need, and wires <see cref="Flashback1985Director"/>,
/// <see cref="EndingEpilogue"/> and the interrogation. Run it after every other builder, in particular
/// after "Phase 3 Content" and "Phase 6 Tension + Phone".
/// </summary>
public static class FinaleBuilder
{
    private const string RootName = "FinaleSet";
    private const string Sfx = "Assets/_Project/Audio/SFX/";

    // Far from the house and above it: nothing of the village is visible from here.
    private static readonly Vector3 MemoryOrigin = new Vector3(-140f, 60f, -140f);

    [MenuItem("Zemheri/Build/Finale")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[Zemheri] Leave Play mode before running Zemheri/Build/Finale.");
            return;
        }

        GameObject horror = GameObject.Find("Horror");
        GameObject player = GameObject.Find("Player");
        GameObject hud = GameObject.Find("HUD");
        ScareDirector director = Object.FindAnyObjectByType<ScareDirector>();
        if (horror == null || player == null || hud == null || director == null)
        {
            Debug.LogError("[Zemheri] Finale needs the house scene with Horror, Player, HUD and a ScareDirector. Open it and run the earlier builders first.");
            return;
        }

        RemoveOld();
        GameObject root = new GameObject(RootName);

        var lights = new List<Light>();
        Transform set = Group("MemorySet", root.transform, MemoryOrigin);
        BuildGround(set);
        Transform hinge;
        GameObject cracks;
        BuildDoorway(set, lights, out hinge, out cracks);
        GameObject grandfather = BuildGrandfather(set, lights);
        Transform watcher = BuildWatcher(set);
        BuildFootprints(set);
        Transform snow = BuildSnow(set);
        grandfather.SetActive(false);
        set.gameObject.SetActive(false);

        Transform bowl = BuildBowl(root.transform);
        Light spill = BuildSpill(root.transform);
        Transform scratch = BuildScratch(root.transform);

        AudioClip[] snowSteps = { Clip("step_snow_1.mp3"), Clip("step_snow_2.mp3"), Clip("step_snow_3.mp3") };

        // ---------- The first memory ----------
        Flashback1985Director memory = horror.GetComponent<Flashback1985Director>();
        if (memory == null) memory = horror.AddComponent<Flashback1985Director>();
        P(memory, "_set", set);
        P(memory, "_doorHinge", hinge);
        P(memory, "_doorCracks", cracks);
        P(memory, "_grandfather", grandfather);
        P(memory, "_watcher", watcher);
        P(memory, "_snow", snow);
        HouseBlockoutBuilder.SetArray(memory, "_lights", lights.ToArray());
        P(memory, "_windClip", Clip("wind_loop.mp3"));
        P(memory, "_doorClip", Clip("door_open.mp3"));
        P(memory, "_stingClip", Clip("child_hum_2.mp3"));
        HouseBlockoutBuilder.SetArray(memory, "_watcherSteps", snowSteps);
        SetVoice(memory, "_grandfatherVoice", "FB_GRANDFATHER_01");

        // ---------- The closings ----------
        EndingEpilogue epilogue = horror.GetComponent<EndingEpilogue>();
        if (epilogue == null) epilogue = horror.AddComponent<EndingEpilogue>();
        P(epilogue, "_hud", Object.FindAnyObjectByType<HudMessages>(FindObjectsInactive.Include));
        P(epilogue, "_input", player.GetComponent<PlayerInputReader>());
        P(epilogue, "_player", player.GetComponent<FirstPersonController>());
        EncounterActors actors = Object.FindAnyObjectByType<EncounterActors>(FindObjectsInactive.Include);
        if (actors == null) Debug.LogWarning("[Zemheri] No EncounterActors yet: the child and the Frozen will be looked up at run time (run Zemheri/Build/Encounter Actors).");
        P(epilogue, "_actors", actors);
        Door frontDoor = FrontDoor();
        if (frontDoor == null) Debug.LogWarning("[Zemheri] Door_Front not found: the closings cannot move the front door.");
        P(epilogue, "_frontDoor", frontDoor);
        P(epilogue, "_doorSpill", spill);
        P(epilogue, "_bowl", bowl);
        P(epilogue, "_scratchLine", scratch);
        P(epilogue, "_phoneRing", Clip("phone_ring.mp3"));
        P(epilogue, "_lineStatic", Clip("tv_static_loop.wav"));
        P(epilogue, "_childHum", Clip("child_hum_1.mp3"));
        P(epilogue, "_smallKnock", Clip("door_knock_wood.wav"));
        P(epilogue, "_dawnCalm", Clip("dawn_wind_calm.wav"));
        HouseBlockoutBuilder.SetArray(epilogue, "_snowSteps", snowSteps);
        SetVoice(epilogue, "_motherVoice", "END_MOTHER_01");

        // ---------- The questions ----------
        Phase3Builder.BuildInterrogation(horror, director);
        P(horror.GetComponent<InterrogationSystem>(), "_epilogue", epilogue);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Finale built: first memory set, closings and interrogation wired.");
    }

    // ------------------------------------------------------------------ memory set

    private static void BuildGround(Transform set)
    {
        Material snow = HouseBlockoutBuilder.Mat("Finale_Snow", new Color(0.62f, 0.68f, 0.78f), 0.12f);
        // "Snow" in the collider name picks the snow footsteps.
        HouseBlockoutBuilder.Box("FB_Snow_Ground", new Vector3(0f, -0.25f, 12f), new Vector3(30f, 0.5f, 44f), snow, set);

        Vector3[] drifts =
        {
            new Vector3(-3.6f, 0f, 3f), new Vector3(3.9f, 0f, 9f), new Vector3(-4.1f, 0f, 15f),
            new Vector3(3.5f, 0f, 20f), new Vector3(-3.4f, 0f, 24f)
        };
        foreach (Vector3 at in drifts)
            Primitive(PrimitiveType.Sphere, "FB_Snow_Drift", set, at, new Vector3(2.6f, 0.5f, 3.4f), snow);

        Material trunk = HouseBlockoutBuilder.Mat("Finale_Trunk", new Color(0.04f, 0.035f, 0.03f), 0.05f);
        for (int i = 0; i < 9; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            Visual("FB_Trunk", set, new Vector3(side * (8.5f + (i * 37 % 5) * 0.7f), 2.5f, -2f + i * 4.1f), new Vector3(0.35f, 5f, 0.35f), trunk);
        }

        Blocker(set, "FB_Wall_Left", new Vector3(-4.5f, 1.5f, 12f), new Vector3(0.3f, 3f, 34f));
        Blocker(set, "FB_Wall_Right", new Vector3(4.5f, 1.5f, 12f), new Vector3(0.3f, 3f, 34f));
        Blocker(set, "FB_Wall_Back", new Vector3(0f, 1.5f, -4f), new Vector3(9.3f, 3f, 0.3f));
        Blocker(set, "FB_Wall_Doorway", new Vector3(0f, 1.5f, 27.05f), new Vector3(1.4f, 3f, 0.2f));
        // Close the gaps beside the house front.
        Blocker(set, "FB_Wall_FrontLeft", new Vector3(-2.6f, 1.5f, 27.05f), new Vector3(3.8f, 3f, 0.2f));
        Blocker(set, "FB_Wall_FrontRight", new Vector3(2.6f, 1.5f, 27.05f), new Vector3(3.8f, 3f, 0.2f));
    }

    private static void BuildDoorway(Transform set, List<Light> lights, out Transform hinge, out GameObject cracks)
    {
        Material wall = HouseBlockoutBuilder.Mat("Finale_Wall", new Color(0.16f, 0.12f, 0.09f), 0.05f);
        Material wood = HouseBlockoutBuilder.Mat("Finale_Wood", new Color(0.2f, 0.11f, 0.05f), 0.15f);
        Material roofSnow = HouseBlockoutBuilder.Mat("Finale_Snow", new Color(0.62f, 0.68f, 0.78f), 0.12f);
        Material glow = Unlit("Finale_Glow", new Color(3.2f, 1.75f, 0.6f));
        Material warm = Unlit("Finale_Warm", new Color(0.62f, 0.34f, 0.13f));

        HouseBlockoutBuilder.Box("FB_Front_Left", new Vector3(-1.9f, 1.5f, 27.6f), new Vector3(2.6f, 3f, 0.2f), wall, set);
        HouseBlockoutBuilder.Box("FB_Front_Right", new Vector3(1.9f, 1.5f, 27.6f), new Vector3(2.6f, 3f, 0.2f), wall, set);
        HouseBlockoutBuilder.Box("FB_Front_Lintel", new Vector3(0f, 2.65f, 27.6f), new Vector3(1.2f, 0.7f, 0.2f), wall, set);
        HouseBlockoutBuilder.Box("FB_Side_Left", new Vector3(-3.1f, 1.5f, 29.05f), new Vector3(0.2f, 3f, 2.7f), wall, set);
        HouseBlockoutBuilder.Box("FB_Side_Right", new Vector3(3.1f, 1.5f, 29.05f), new Vector3(0.2f, 3f, 2.7f), wall, set);
        HouseBlockoutBuilder.Box("FB_Back", new Vector3(0f, 1.5f, 30.4f), new Vector3(6.4f, 3f, 0.2f), wall, set);
        HouseBlockoutBuilder.Box("FB_Roof", new Vector3(0f, 3.15f, 29f), new Vector3(7f, 0.3f, 3.6f), wall, set);
        HouseBlockoutBuilder.Box("FB_Roof_Snow", new Vector3(0f, 3.38f, 29f), new Vector3(7.2f, 0.16f, 3.8f), roofSnow, set);
        HouseBlockoutBuilder.Box("FB_Floor", new Vector3(0f, -0.02f, 29f), new Vector3(6f, 0.06f, 2.8f), wood, set);
        Visual("FB_Hearth_Glow", set, new Vector3(0f, 1.25f, 29.9f), new Vector3(2.2f, 2.4f, 0.05f), warm);

        Visual("FB_Window", set, new Vector3(-2.2f, 1.5f, 27.48f), new Vector3(0.7f, 0.6f, 0.03f), glow);
        Visual("FB_Window_BarV", set, new Vector3(-2.2f, 1.5f, 27.455f), new Vector3(0.05f, 0.62f, 0.02f), wood);
        Visual("FB_Window_BarH", set, new Vector3(-2.2f, 1.5f, 27.455f), new Vector3(0.72f, 0.05f, 0.02f), wood);

        hinge = Group("FB_Door_Hinge", set, new Vector3(-0.58f, 0f, 27.68f));
        HouseBlockoutBuilder.Box("FB_Door_Leaf", new Vector3(0.58f, 1.14f, 0f), new Vector3(1.16f, 2.28f, 0.08f), wood, hinge);

        // Light leaking round the closed door; hidden when it opens.
        Transform leak = Group("FB_Door_Cracks", set, Vector3.zero);
        Visual("FB_Crack_Bottom", leak, new Vector3(0f, 0.03f, 27.62f), new Vector3(1.16f, 0.035f, 0.02f), glow);
        Visual("FB_Crack_Latch", leak, new Vector3(0.59f, 1.15f, 27.62f), new Vector3(0.022f, 2.28f, 0.02f), glow);
        cracks = leak.gameObject;

        var warmLight = new Color(1f, 0.6f, 0.26f);
        lights.Add(PointLight("FB_Light_Inside", set, new Vector3(0.6f, 2f, 28.9f), warmLight, 3f, 7f));
        lights.Add(PointLight("FB_Light_Porch", set, new Vector3(0.9f, 2.5f, 27.15f), warmLight, 2.2f, 7f));
    }

    // The old man of forty winters ago: a silhouette with a lamp, seen against the warm room.
    private static GameObject BuildGrandfather(Transform set, List<Light> lights)
    {
        Material coat = HouseBlockoutBuilder.Mat("Finale_Coat", new Color(0.07f, 0.06f, 0.055f), 0.05f);
        Material skin = HouseBlockoutBuilder.Mat("Finale_Skin", new Color(0.5f, 0.36f, 0.27f), 0.2f);
        Material beard = HouseBlockoutBuilder.Mat("Finale_Beard", new Color(0.75f, 0.74f, 0.71f), 0.1f);
        Material flame = Unlit("Finale_Lamp", new Color(3.6f, 2.1f, 0.75f));

        Transform g = Group("FB_Grandfather", set, new Vector3(0.15f, 0f, 28.25f));
        g.localRotation = Quaternion.Euler(0f, 180f, 0f);   // local +Z faces the player
        Visual("Legs", g, new Vector3(0f, 0.375f, 0f), new Vector3(0.28f, 0.75f, 0.18f), coat);
        Visual("Coat", g, new Vector3(0f, 1.1f, 0.03f), new Vector3(0.5f, 0.75f, 0.3f), coat).transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
        Primitive(PrimitiveType.Sphere, "Head", g, new Vector3(0f, 1.62f, 0.09f), new Vector3(0.23f, 0.26f, 0.23f), skin);
        Visual("Cap", g, new Vector3(0f, 1.75f, 0.08f), new Vector3(0.27f, 0.09f, 0.27f), coat);
        Visual("Beard", g, new Vector3(0f, 1.49f, 0.19f), new Vector3(0.17f, 0.2f, 0.08f), beard);
        Visual("Arm", g, new Vector3(-0.27f, 1.26f, 0.22f), new Vector3(0.1f, 0.1f, 0.46f), coat);
        Primitive(PrimitiveType.Sphere, "Lamp", g, new Vector3(-0.27f, 1.12f, 0.45f), new Vector3(0.12f, 0.16f, 0.12f), flame);
        lights.Add(PointLight("Lamp_Light", g, new Vector3(-0.27f, 1.2f, 0.55f), new Color(1f, 0.55f, 0.2f), 1.6f, 4.5f));
        return g.gameObject;
    }

    private static Transform BuildWatcher(Transform set)
    {
        Transform watcher = Group("FB_Tall", set, new Vector3(-6f, 0f, -4f));
        if (MonsterBuilder.Available)
        {
            MonsterBuilder.Attach(watcher, false, 2.7f);
            return watcher;
        }
        Object.DestroyImmediate(watcher.gameObject);
        Material dark = HouseBlockoutBuilder.Mat("Finale_Tall", new Color(0.015f, 0.015f, 0.018f), 0.05f);
        Transform figure = Phase3Builder.BuildFigure("FB_Tall", set, Vector3.zero, 0f, dark).transform;
        figure.localPosition = new Vector3(-6f, 0f, -4f);
        figure.localScale = Vector3.one * 1.3f;
        return figure;
    }

    // Small prints that come out of the doorway and go past the player, the other way.
    private static void BuildFootprints(Transform set)
    {
        Material print = HouseBlockoutBuilder.Mat("Finale_Footprint", new Color(0.24f, 0.29f, 0.4f), 0.05f);
        Transform prints = Group("FB_Footprints", set, Vector3.zero);
        int i = 0;
        for (float z = 26f; z >= -5f; z -= 0.45f, i++)
        {
            float x = 0.8f + (i % 2 == 0 ? -0.09f : 0.09f);
            Visual("Sole", prints, new Vector3(x, 0.004f, z), new Vector3(0.085f, 0.008f, 0.12f), print);
            Visual("Heel", prints, new Vector3(x, 0.004f, z + 0.095f), new Vector3(0.065f, 0.008f, 0.05f), print);   // toes point away from the door
        }
    }

    private static Transform BuildSnow(Transform set)
    {
        GameObject go = new GameObject("FB_Snowfall");
        go.transform.SetParent(set, false);
        go.transform.localPosition = new Vector3(0f, 3f, 0f);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = 6f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
        main.startColor = new Color(0.85f, 0.9f, 1f, 0.8f);
        main.maxParticles = 1800;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 260f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(14f, 1f, 16f);

        ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
        velocity.y = new ParticleSystem.MinMaxCurve(-1.1f, -0.6f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.1f);

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        Material flake = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Particle_Soft.mat");
        if (flake == null) Debug.LogWarning("[Zemheri] Particle_Soft.mat missing (run Zemheri/Build/Phase 2 Systems); the memory has no visible snowfall.");
        renderer.sharedMaterial = flake;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return go.transform;
    }

    // ------------------------------------------------------------------ closing props

    private static Transform BuildBowl(Transform root)
    {
        Material copper = HouseBlockoutBuilder.Mat("Finale_Copper", new Color(0.55f, 0.27f, 0.14f), 0.55f);
        copper.SetFloat("_Metallic", 0.8f);
        Material soup = HouseBlockoutBuilder.Mat("Finale_Soup", new Color(0.62f, 0.45f, 0.18f), 0.4f);
        Material skin = HouseBlockoutBuilder.Mat("Finale_Skin", new Color(0.5f, 0.36f, 0.27f), 0.2f);
        Material sleeve = HouseBlockoutBuilder.Mat("Finale_Coat", new Color(0.07f, 0.06f, 0.055f), 0.05f);

        Transform bowl = Group("Finale_Bowl", root, Vector3.zero);
        Primitive(PrimitiveType.Cylinder, "Bowl", bowl, Vector3.zero, new Vector3(0.17f, 0.035f, 0.17f), copper);
        Primitive(PrimitiveType.Cylinder, "Soup", bowl, new Vector3(0f, 0.034f, 0f), new Vector3(0.14f, 0.004f, 0.14f), soup);
        Primitive(PrimitiveType.Sphere, "Hand", bowl, new Vector3(0.08f, -0.045f, -0.01f), new Vector3(0.09f, 0.06f, 0.09f), skin);
        Visual("Sleeve", bowl, new Vector3(0.11f, -0.07f, -0.16f), new Vector3(0.09f, 0.09f, 0.28f), sleeve);
        bowl.gameObject.SetActive(false);
        return bowl;
    }

    private static Light BuildSpill(Transform root)
    {
        Light spill = PointLight("Finale_DoorSpill", root, new Vector3(0f, 2f, 0f), new Color(1f, 0.62f, 0.3f), 1.6f, 8f);
        spill.gameObject.SetActive(false);
        return spill;
    }

    private static Transform BuildScratch(Transform root)
    {
        Material pale = HouseBlockoutBuilder.Mat("Finale_Scratch", new Color(0.78f, 0.66f, 0.45f), 0.1f);
        GameObject line = Primitive(PrimitiveType.Cube, "Finale_ScratchLine", root, Vector3.zero, new Vector3(0.012f, 0.12f, 0.004f), pale);
        line.SetActive(false);
        return line.transform;
    }

    // ------------------------------------------------------------------ helpers

    private static void RemoveOld()
    {
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            if (t != null && t.name == RootName && t.gameObject.scene.IsValid()) Object.DestroyImmediate(t.gameObject);
    }

    private static Door FrontDoor()
    {
        foreach (Door door in Resources.FindObjectsOfTypeAll<Door>())
            if (door != null && door.name == "Door_Front" && door.gameObject.scene.IsValid()) return door;
        return null;
    }

    private static Transform Group(string name, Transform parent, Vector3 localPosition)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        return go.transform;
    }

    // A box without a collider.
    private static GameObject Visual(string name, Transform parent, Vector3 localPosition, Vector3 size, Material material)
    {
        GameObject go = HouseBlockoutBuilder.Box(name, localPosition, size, material, parent);
        Object.DestroyImmediate(go.GetComponent<Collider>());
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

    private static void Blocker(Transform parent, string name, Vector3 localPosition, Vector3 size)
    {
        Transform t = Group(name, parent, localPosition);
        t.gameObject.AddComponent<BoxCollider>().size = size;
    }

    private static Light PointLight(string name, Transform parent, Vector3 localPosition, Color color, float intensity, float range)
    {
        Light light = Group(name, parent, localPosition).gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        return light;
    }

    private static Material Unlit(string name, Color color)
    {
        string path = "Assets/_Project/Materials/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static AudioClip Clip(string file)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + file);
        if (clip == null) Debug.LogWarning("[Zemheri] Sound missing: " + Sfx + file);
        return clip;
    }

    private static void SetVoice(Object target, string field, string id)
    {
        SerializedObject so = new SerializedObject(target);
        Phase3Builder.SetFinaleVoice(so.FindProperty(field), id);
        so.ApplyModifiedProperties();
    }

    private static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);
}
