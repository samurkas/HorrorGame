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
public static partial class FinaleBuilder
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
    // The look of the set (ground, house, old man, prints, snowfall) is in FinaleBuilder.MemorySet.cs.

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

    // ------------------------------------------------------------------ closing props

    private static Transform BuildBowl(Transform root)
    {
        Material skin = HouseBlockoutBuilder.Mat("Finale_Skin", new Color(0.5f, 0.36f, 0.27f), 0.2f);
        Material sleeve = HouseBlockoutBuilder.Mat("Finale_Coat", new Color(0.07f, 0.06f, 0.055f), 0.05f);

        Transform bowl = Group("Finale_Bowl", root, Vector3.zero);
        const float foot = -0.030f;   // the hand holds it from below, around the origin
        TablewareBuilder.Bowl("Bowl", bowl).transform.localPosition = new Vector3(0f, foot, 0f);
        TablewareBuilder.Soup("Soup", bowl).transform.localPosition = new Vector3(0f, foot + TablewareBuilder.SoupHeight, 0f);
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
