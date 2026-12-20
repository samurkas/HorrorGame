using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the distant grave digger seen through the living-room (south) window: a primitive silhouette with a
/// shovel, an open pit with a mound of earth and a lantern on the snow, about 18 m out past the yard fence.
/// World units, top level of the scene. Safe to run again: the old one is replaced.
/// </summary>
public static class GraveDiggerBuilder
{
    private const string RootName = "WindowGraveDigger";
    private const string MatDir = "Assets/_Project/Materials/";

    [MenuItem("Zemheri/Build/Window Grave Digger")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }
        GameObject old = GameObject.Find(RootName);
        if (old != null) Object.DestroyImmediate(old);

        Material cloth = Mat("GraveDigger_Cloth", new Color(0.025f, 0.023f, 0.025f), 0.08f);
        Material dirt = Mat("GraveDigger_Dirt", new Color(0.075f, 0.055f, 0.042f), 0.05f);
        Material pit = Mat("GraveDigger_Pit", new Color(0.006f, 0.005f, 0.005f), 0f);
        Material iron = Mat("GraveDigger_Iron", new Color(0.09f, 0.09f, 0.1f), 0.45f);
        Material glow = Mat("GraveDigger_LanternGlow", new Color(1f, 0.62f, 0.25f), 0.5f);
        glow.EnableKeyword("_EMISSION");
        glow.SetColor("_EmissionColor", new Color(1f, 0.55f, 0.2f) * 3f);
        glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(glow);

        // Out of the living-room window (x 1.6), past the invisible yard fence at z -11.3, offset so that from
        // the middle of the room it sits in the lower-right pane instead of behind the window's centre bar.
        GameObject root = new GameObject(RootName);
        root.transform.position = new Vector3(4.6f, -0.04f, -15f);

        // Open pit (long along z) and the heap of earth beside it.
        Prim(PrimitiveType.Cube, "Pit", root.transform, new Vector3(0.75f, 0.005f, 0f), Vector3.zero, new Vector3(0.9f, 0.02f, 1.9f), pit);
        Prim(PrimitiveType.Sphere, "Mound", root.transform, new Vector3(1.75f, 0.05f, 0.1f), new Vector3(0f, 12f, 0f), new Vector3(1.1f, 0.55f, 1.7f), dirt);
        Prim(PrimitiveType.Cube, "PitRim", root.transform, new Vector3(0.75f, 0.03f, -1f), Vector3.zero, new Vector3(1f, 0.06f, 0.12f), dirt);

        // Lantern hung on a stake beside the pit, on the house side, so it lights the digger and the snow.
        Prim(PrimitiveType.Cylinder, "Stake", root.transform, new Vector3(-0.45f, 0.55f, 0.85f), new Vector3(0f, 0f, 4f), new Vector3(0.04f, 0.55f, 0.04f), cloth);
        Prim(PrimitiveType.Cube, "Hook", root.transform, new Vector3(-0.38f, 1.08f, 0.85f), Vector3.zero, new Vector3(0.16f, 0.02f, 0.02f), iron);
        GameObject lantern = new GameObject("Lantern");
        lantern.transform.SetParent(root.transform, false);
        lantern.transform.localPosition = new Vector3(-0.3f, 0.78f, 0.85f);
        Prim(PrimitiveType.Cube, "Base", lantern.transform, new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(0.14f, 0.08f, 0.14f), iron);
        Prim(PrimitiveType.Sphere, "Glass", lantern.transform, new Vector3(0f, 0.16f, 0f), Vector3.zero, new Vector3(0.11f, 0.15f, 0.11f), glow);
        Prim(PrimitiveType.Cube, "Cap", lantern.transform, new Vector3(0f, 0.26f, 0f), Vector3.zero, new Vector3(0.12f, 0.04f, 0.12f), iron);
        GameObject lightGo = new GameObject("LanternLight");
        lightGo.transform.SetParent(lantern.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 7.5f;
        light.intensity = 4.2f;
        light.color = new Color(1f, 0.62f, 0.26f);
        light.shadows = LightShadows.None;
        light.lightmapBakeType = LightmapBakeType.Realtime;

        // ---- the figure: faces +x (profile from the house), digging into the pit in front of it
        GameObject figure = new GameObject("Figure");
        figure.transform.SetParent(root.transform, false);
        figure.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

        Prim(PrimitiveType.Capsule, "Leg_L", figure.transform, new Vector3(-0.11f, 0.44f, 0.05f), new Vector3(-8f, 0f, 0f), new Vector3(0.17f, 0.45f, 0.17f), cloth);
        Prim(PrimitiveType.Capsule, "Leg_R", figure.transform, new Vector3(0.11f, 0.44f, -0.08f), new Vector3(10f, 0f, 0f), new Vector3(0.17f, 0.45f, 0.17f), cloth);

        Transform hips = Pivot("Hips", figure.transform, new Vector3(0f, 0.86f, 0f));
        Prim(PrimitiveType.Capsule, "Torso", hips, new Vector3(0f, 0.34f, 0f), Vector3.zero, new Vector3(0.46f, 0.38f, 0.3f), cloth);
        // Long coat skirt so the silhouette reads as a villager, not a mannequin.
        Prim(PrimitiveType.Cylinder, "CoatSkirt", hips, new Vector3(0f, -0.05f, 0f), Vector3.zero, new Vector3(0.44f, 0.2f, 0.34f), cloth);

        Transform head = Pivot("Head", hips, new Vector3(0f, 0.7f, 0.02f));
        Prim(PrimitiveType.Sphere, "Skull", head, new Vector3(0f, 0.11f, 0f), Vector3.zero, new Vector3(0.2f, 0.23f, 0.21f), cloth);
        Prim(PrimitiveType.Cylinder, "Kalpak", head, new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(0.22f, 0.07f, 0.22f), cloth);

        Transform arms = Pivot("Arms", hips, new Vector3(0f, 0.6f, 0.04f));
        Prim(PrimitiveType.Capsule, "Arm_L", arms, new Vector3(-0.2f, -0.17f, 0.17f), new Vector3(55f, 0f, 0f), new Vector3(0.11f, 0.27f, 0.11f), cloth);
        Prim(PrimitiveType.Capsule, "Arm_R", arms, new Vector3(0.2f, -0.17f, 0.17f), new Vector3(55f, 0f, 0f), new Vector3(0.11f, 0.27f, 0.11f), cloth);
        // Shovel held in both hands, pointing forward-down into the pit.
        Transform shovel = Pivot("Shovel", arms, new Vector3(0f, -0.33f, 0.36f));
        shovel.localRotation = Quaternion.Euler(40f, 0f, 0f);
        Prim(PrimitiveType.Cylinder, "Handle", shovel, new Vector3(0f, 0f, 0.45f), new Vector3(90f, 0f, 0f), new Vector3(0.035f, 0.62f, 0.035f), cloth);
        Prim(PrimitiveType.Cube, "Blade", shovel, new Vector3(0f, 0f, 1.12f), Vector3.zero, new Vector3(0.22f, 0.02f, 0.28f), iron);

        Transform lookTarget = Pivot("LookTarget", figure.transform, new Vector3(0f, 1.15f, 0f));

        // Clods of earth thrown off the shovel to the side.
        GameObject dirtGo = new GameObject("DirtToss");
        dirtGo.transform.SetParent(figure.transform, false);
        dirtGo.transform.localPosition = new Vector3(0.55f, 1.05f, 0.65f);
        ParticleSystem ps = dirtGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        main.startColor = new Color(0.09f, 0.07f, 0.055f, 1f);
        main.gravityModifier = 1.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 64;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = 0.05f;
        dirtGo.transform.localRotation = Quaternion.Euler(-55f, 70f, 0f);
        var renderer = dirtGo.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = ParticleMat();

        // No colliders on any of it: it is scenery the player can never reach.
        foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        // The baked occlusion data still treats this wall as solid, so seen from inside the house the digger
        // would be culled as hidden behind it. It is a handful of primitives: never occlusion-cull it.
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true)) r.allowOcclusionWhenDynamic = false;

        WindowGraveDigger digger = root.AddComponent<WindowGraveDigger>();
        SerializedObject so = new SerializedObject(digger);
        so.FindProperty("_figure").objectReferenceValue = figure.transform;
        so.FindProperty("_hips").objectReferenceValue = hips;
        so.FindProperty("_arms").objectReferenceValue = arms;
        so.FindProperty("_head").objectReferenceValue = head;
        so.FindProperty("_lookTarget").objectReferenceValue = lookTarget;
        so.FindProperty("_dirt").objectReferenceValue = ps;
        so.FindProperty("_lantern").objectReferenceValue = light;
        so.ApplyModifiedPropertiesWithoutUndo();

        ClearLivingRoomWindow();
        bool opened = OpenLivingRoomWall();
        EditorSceneManager.SaveOpenScenes();
        // Re-bake occlusion so the new opening counts: otherwise the snow, trees and lantern light out there
        // stay culled from inside the house whenever the old data says the wall hides them.
        if (!UnityEditor.StaticOcclusionCulling.isRunning) UnityEditor.StaticOcclusionCulling.Compute();
        if (opened) Debug.Log("[Zemheri] Opened the living-room south wall behind its window.");

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Window grave digger built at " + root.transform.position);
    }

    /// <summary>
    /// Every other pane is frosted over; the living-room south window gets thin, clear glass with only a
    /// faint tint and reflection, so it is the one place the player can see out into the dark.
    /// </summary>
    private static void ClearLivingRoomWindow()
    {
        const string clearPath = MatDir + "Window_Glass_Clear.mat";
        Material frosted = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "Window_Glass.mat");
        Material clear = AssetDatabase.LoadAssetAtPath<Material>(clearPath);
        if (clear == null && frosted != null)
        {
            clear = new Material(frosted) { name = "Window_Glass_Clear" };
            AssetDatabase.CreateAsset(clear, clearPath);
        }
        if (clear == null) return;
        clear.SetTexture("_BaseMap", null);
        clear.SetTexture("_MainTex", null);
        clear.SetTexture("_BumpMap", null);          // the frost cracks live in the normal map
        clear.DisableKeyword("_NORMALMAP");
        clear.SetTexture("_OcclusionMap", null);
        clear.SetTexture("_MetallicGlossMap", null);
        clear.DisableKeyword("_METALLICSPECGLOSSMAP");
        clear.SetColor("_BaseColor", new Color(0.05f, 0.07f, 0.1f, 0.14f));
        clear.SetFloat("_Smoothness", 0.9f);
        // No specular highlights: the stove and the flashlight would otherwise glare across the pane and hide the view.
        clear.SetFloat("_SpecularHighlights", 0f);
        clear.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        EditorUtility.SetDirty(clear);

        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.name != "Glass") continue;
            Vector3 c = r.bounds.center;
            if (Mathf.Abs(c.x - 1.6f) < 0.3f && Mathf.Abs(c.z - 0.1f) < 0.3f)
            {
                r.sharedMaterial = clear;
                EditorUtility.SetDirty(r);
            }
        }
    }

    /// <summary>
    /// The blockout windows are panes on a solid wall. Replace the living-room south wall segment
    /// (Wall_X0_0, Blockout space: x 0..2.5, y 0..2.6) with four pieces around a real opening that the
    /// window frame overlaps, so the clear pane actually shows the outside.
    /// </summary>
    private static bool OpenLivingRoomWall()
    {
        GameObject wall = GameObject.Find("Wall_X0_0");
        if (wall == null) return false;   // already opened
        Transform parent = wall.transform.parent;
        Material mat = wall.GetComponent<Renderer>().sharedMaterial;
        StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(wall);
        int layer = wall.layer;
        const float x0 = 0f, x1 = 2.5f, y0 = 0f, y1 = 2.6f, depth = 0.2f;
        const float ox0 = 0.83f, ox1 = 1.77f, oy0 = 0.98f, oy1 = 2.02f;   // opening, inside the frame
        Vector4[] pieces =
        {
            new Vector4(x0, y0, ox0, y1),   // left
            new Vector4(ox1, y0, x1, y1),   // right
            new Vector4(ox0, y0, ox1, oy0), // below the sill
            new Vector4(ox0, oy1, ox1, y1), // above the lintel
        };
        string[] names = { "Wall_X0_0_L", "Wall_X0_0_R", "Wall_X0_0_B", "Wall_X0_0_T" };
        for (int i = 0; i < pieces.Length; i++)
        {
            Vector4 p = pieces[i];
            Vector3 size = new Vector3(p.z - p.x, p.w - p.y, depth);
            Vector3 center = new Vector3((p.x + p.z) * 0.5f, (p.y + p.w) * 0.5f, 0f);
            GameObject g = HouseBlockoutBuilder.Box(names[i], center, size, mat, parent);
            g.layer = layer;
            GameObjectUtility.SetStaticEditorFlags(g, flags);
        }
        Object.DestroyImmediate(wall);
        return true;
    }

    private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(euler);
        g.transform.localScale = scale;
        Renderer r = g.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    private static Transform Pivot(string name, Transform parent, Vector3 pos)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        return g.transform;
    }

    private static Material Mat(string name, Color color, float smoothness)
    {
        string path = MatDir + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material ParticleMat()
    {
        string path = MatDir + "GraveDigger_DirtParticle.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "GraveDigger_DirtParticle" };
        m.SetColor("_BaseColor", new Color(0.09f, 0.07f, 0.055f, 1f));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
