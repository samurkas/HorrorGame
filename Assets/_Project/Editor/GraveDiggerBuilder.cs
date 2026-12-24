using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the distant grave digger seen through the living-room (south) window: a skinned, animated villager with
/// a pickaxe, an open pit with a mound of earth and a lantern on the snow, about 18 m out past the yard fence.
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

        // ---- the figure: a skinned villager (Quaternius base man, CC0) in a dark coat and kalpak, facing +x
        // (profile from the house), breaking the frozen ground of the pit in front of it with a pickaxe.
        GameObject figure = new GameObject("Figure");
        figure.transform.SetParent(root.transform, false);
        // Facing +x into the pit, turned a little toward the house: a half profile from the window.
        figure.transform.localRotation = Quaternion.Euler(0f, 70f, 0f);
        Rig rig = BuildMan(Controller(), figure.transform, cloth, iron);

        Transform lookTarget = Pivot("LookTarget", figure.transform, new Vector3(0f, 1.15f, 0f));

        // Chips of frozen earth knocked up where the blade bites (moved to the blade tip on each stroke).
        GameObject dirtGo = new GameObject("DirtToss");
        dirtGo.transform.SetParent(figure.transform, false);
        dirtGo.transform.localPosition = new Vector3(0f, 0.1f, 0.7f);
        ParticleSystem ps = dirtGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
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
        dirtGo.transform.localRotation = Quaternion.Euler(-80f, 0f, 0f);
        shape.angle = 35f;
        var renderer = dirtGo.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = ParticleMat();

        // No colliders on any of it: it is scenery the player can never reach.
        foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        // The baked occlusion data still treats this wall as solid, so seen from inside the house the digger
        // would be culled as hidden behind it. It is a handful of primitives: never occlusion-cull it.
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            r.allowOcclusionWhenDynamic = false;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        WindowGraveDigger digger = root.AddComponent<WindowGraveDigger>();
        SerializedObject so = new SerializedObject(digger);
        so.FindProperty("_figure").objectReferenceValue = figure.transform;
        so.FindProperty("_animator").objectReferenceValue = rig.Animator;
        so.FindProperty("_spine1").objectReferenceValue = rig.Bone("spine_01");
        so.FindProperty("_spine2").objectReferenceValue = rig.Bone("spine_02");
        so.FindProperty("_neck").objectReferenceValue = rig.Bone("neck_01");
        so.FindProperty("_head").objectReferenceValue = rig.Bone("Head");
        so.FindProperty("_handL").objectReferenceValue = rig.Bone("hand_l");
        so.FindProperty("_handR").objectReferenceValue = rig.Bone("hand_r");
        so.FindProperty("_tool").objectReferenceValue = rig.Tool;
        so.FindProperty("_toolTip").objectReferenceValue = rig.ToolTip;
        so.FindProperty("_eyeGlints").objectReferenceValue = rig.EyeGlints;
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
        // Any glow of its own lies over the view as blue haze and swallows whoever stands outside.
        clear.SetColor("_EmissionColor", Color.black);
        clear.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        clear.DisableKeyword("_EMISSION");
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

    // ------------------------------------------------------------------ the man

    private const string CharPath = "Assets/ThirdParty/Quaternius/UniversalBaseCharacters/Superhero_Male_FullBody.fbx";
    private const string BodyTex = "Assets/ThirdParty/Quaternius/UniversalBaseCharacters/Textures/T_Superhero_Male_Dark.png";
    private const string Ual1 = "Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/UAL1_Standard.fbx";
    private const string Ual2 = "Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/UAL2_Standard.fbx";
    private const string AnimDir = "Assets/_Project/Animation/";

    /// <summary>
    /// The same dressed villager without the pickaxe or eye glints, for other scenes (the television's 1985 set).
    /// Returns his Animator, already given <paramref name="controller"/>.
    /// </summary>
    public static Animator BuildVillager(Transform holder, RuntimeAnimatorController controller, float scale)
    {
        Material cloth = Mat("GraveDigger_Cloth", new Color(0.025f, 0.023f, 0.025f), 0.08f);
        Material iron = Mat("GraveDigger_Iron", new Color(0.09f, 0.09f, 0.1f), 0.45f);
        Rig rig = BuildMan(controller, holder, cloth, iron);
        if (rig.Tool != null) Object.DestroyImmediate(rig.Tool.gameObject);
        if (rig.EyeGlints != null) Object.DestroyImmediate(rig.EyeGlints);
        rig.Animator.transform.localScale *= scale / 0.94f;
        return rig.Animator;
    }

    /// <summary>Copies a clip out of the CC0 animation library into Assets/_Project/Animation.</summary>
    public static AnimationClip LibraryClip(bool secondPack, string contains, string name, bool loop) =>
        CopyClip(secondPack ? Ual2 : Ual1, contains, name, loop);

    private sealed class Rig
    {
        public Animator Animator;
        public Transform Tool;
        public Transform ToolTip;
        public GameObject EyeGlints;
        public readonly System.Collections.Generic.Dictionary<string, Transform> Bones =
            new System.Collections.Generic.Dictionary<string, Transform>();
        public Transform Bone(string name) { Transform t; return Bones.TryGetValue(name, out t) ? t : null; }
    }

    /// <summary>
    /// The CC0 base man (Quaternius Universal Base Characters) under <paramref name="holder"/>, turned so the
    /// holder's forward is the way he faces, dressed by hand: the skin texture darkened to read as an old coat
    /// at night, a coat skirt and a kalpak on the bones, a pickaxe (placed every frame by WindowGraveDigger)
    /// and two tiny lantern glints for eyes. Driven by an Animator with clips from the CC0 Universal
    /// Animation Library: Dig (a chop, bent into the ground at runtime), Rest (stooping to clear the pit),
    /// Stand (still, watching).
    /// </summary>
    private static Rig BuildMan(RuntimeAnimatorController controller, Transform holder, Material cloth, Material iron)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharPath);
        if (prefab == null) throw new System.Exception("[Zemheri] Missing " + CharPath);
        GameObject man = (GameObject)Object.Instantiate(prefab, holder, false);
        man.name = "Man";
        man.transform.localPosition = Vector3.zero;
        man.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // the model faces -Z
        man.transform.localScale = Vector3.one * 0.94f;                 // a little smaller than the superhero base

        Rig rig = new Rig();
        foreach (Transform t in man.GetComponentsInChildren<Transform>(true)) rig.Bones[t.name] = t;

        // Weathered skin: only the face and hands still show once the coat is on.
        Material body = Mat("GraveDigger_Body", new Color(0.42f, 0.37f, 0.34f), 0.1f);
        body.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(BodyTex));
        EditorUtility.SetDirty(body);
        Bounds eyes = new Bounds();
        bool haveEyes = false;
        foreach (SkinnedMeshRenderer smr in man.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.name == "Eyes") { eyes = smr.bounds; haveEyes = true; }
            if (smr.name == "Eyes" || smr.name == "Eyebrows") { smr.enabled = false; continue; }
            smr.sharedMaterial = body;
            smr.updateWhenOffscreen = false;
        }

        // Clothes: a coat and trousers grown out of the body itself (see ClothShell), skinned to the same bones so
        // they bend with every swing; a kalpak on the head bone, placed in the bind pose in world space.
        foreach (SkinnedMeshRenderer smr in man.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.name != "SuperHero_Male") continue;
            GameObject coatGo = new GameObject("Coat");
            coatGo.transform.SetParent(smr.transform.parent, false);
            coatGo.transform.localPosition = smr.transform.localPosition;
            coatGo.transform.localRotation = smr.transform.localRotation;
            coatGo.transform.localScale = smr.transform.localScale;
            SkinnedMeshRenderer coat = coatGo.AddComponent<SkinnedMeshRenderer>();
            coat.sharedMesh = ClothShell(smr.sharedMesh, smr.bones);
            coat.bones = smr.bones;
            coat.rootBone = smr.rootBone;
            coat.sharedMaterial = Mat("GraveDigger_Coat", new Color(0.05f, 0.043f, 0.038f), 0.04f);
            coat.localBounds = smr.localBounds;
            coat.updateWhenOffscreen = false;
        }
        Vector3 fwd = holder.forward, up = holder.up;
        Transform head = rig.Bone("Head");
        if (head != null)
        {
            GameObject kalpak = Prim(PrimitiveType.Cylinder, "Kalpak", holder, Vector3.zero, Vector3.zero, new Vector3(0.2f, 0.045f, 0.21f), cloth);
            kalpak.transform.position = head.position + up * 0.235f * 0.94f - fwd * 0.012f;
            kalpak.transform.rotation = Quaternion.LookRotation(fwd, up);
            kalpak.transform.SetParent(head, true);

            // Two pin-points of lantern light in the eyes, switched on only while it stares at the house.
            Material glint = Mat("GraveDigger_EyeGlint", new Color(0.9f, 0.75f, 0.5f), 0.9f);
            glint.EnableKeyword("_EMISSION");
            glint.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.4f) * 6f);
            glint.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(glint);
            GameObject glints = new GameObject("EyeGlints");
            glints.transform.SetParent(holder, false);
            Vector3 c = haveEyes ? eyes.center : head.position + up * 0.09f;
            glints.transform.position = c + fwd * 0.035f;
            glints.transform.rotation = Quaternion.LookRotation(fwd, up);
            Prim(PrimitiveType.Sphere, "L", glints.transform, new Vector3(-0.032f, 0f, 0f), Vector3.zero, Vector3.one * 0.018f, glint);
            Prim(PrimitiveType.Sphere, "R", glints.transform, new Vector3(0.032f, 0f, 0f), Vector3.zero, Vector3.one * 0.018f, glint);
            glints.transform.SetParent(head, true);
            glints.SetActive(false);
            rig.EyeGlints = glints;
        }

        // Pickaxe (kazma): pivot at the grip, handle up +Y, the double head across +Z at the far end.
        Transform tool = Pivot("Pickaxe", holder, Vector3.zero);
        const float length = 0.95f;
        Prim(PrimitiveType.Cylinder, "Handle", tool, new Vector3(0f, length * 0.5f - 0.03f, 0f), Vector3.zero, new Vector3(0.038f, length * 0.5f + 0.03f, 0.038f), cloth);
        Prim(PrimitiveType.Cube, "Head", tool, new Vector3(0f, length, 0f), Vector3.zero, new Vector3(0.045f, 0.055f, 0.36f), iron);
        Prim(PrimitiveType.Cube, "Pick", tool, new Vector3(0f, length - 0.015f, 0.27f), new Vector3(-12f, 0f, 0f), new Vector3(0.03f, 0.035f, 0.22f), iron);
        Prim(PrimitiveType.Cube, "Adze", tool, new Vector3(0f, length - 0.015f, -0.25f), new Vector3(12f, 0f, 0f), new Vector3(0.05f, 0.02f, 0.18f), iron);
        rig.Tool = tool;
        rig.ToolTip = Pivot("Tip", tool, new Vector3(0f, length, 0.36f));

        // Animator: clips copied out of the library FBX into project .anim assets with the right loop settings
        // (the ThirdParty import settings are left untouched).
        Animator animator = man.GetComponent<Animator>();
        if (animator == null) animator = man.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.runtimeAnimatorController = controller;
        rig.Animator = animator;
        return rig;
    }

    /// <summary>
    /// A second skin over the body for clothes: every vertex weighted mostly to the torso, arms or legs is pushed
    /// out along its normal (a loose coat over the chest and thighs, tighter trousers and boots below the knee),
    /// head, neck and hands are left out. Same bone weights and bind poses, so it deforms exactly with the body.
    /// </summary>
    private static Mesh ClothShell(Mesh src, Transform[] bones)
    {
        const string path = "Assets/_Project/Models/GraveDigger_Clothes.asset";
        float[] push = new float[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            string n = bones[i] != null ? bones[i].name : "";
            if (n == "Head" || n.StartsWith("neck") || n.StartsWith("hand") || n.Contains("thumb") || n.Contains("index") ||
                n.Contains("middle") || n.Contains("ring") || n.Contains("pinky")) push[i] = -1f;     // bare
            else if (n.StartsWith("thigh") || n == "pelvis") push[i] = 0.045f;                     // coat skirt
            else if (n.StartsWith("calf")) push[i] = 0.018f;                                       // trousers
            else if (n.StartsWith("foot") || n.StartsWith("ball")) push[i] = 0.014f;               // boots
            else if (n.StartsWith("lowerarm")) push[i] = 0.02f;                                    // sleeves
            else push[i] = 0.032f;                                                                 // coat body
        }

        Vector3[] v = src.vertices;
        Vector3[] nrm = src.normals;
        BoneWeight[] bw = src.boneWeights;
        bool[] keep = new bool[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            BoneWeight w = bw[i];
            int dom = w.boneIndex0;
            float best = w.weight0;
            if (w.weight1 > best) { best = w.weight1; dom = w.boneIndex1; }
            if (w.weight2 > best) { best = w.weight2; dom = w.boneIndex2; }
            if (w.weight3 > best) { dom = w.boneIndex3; }
            // Blend the push by weight so neighbouring regions meet without a step.
            float p = 0f, sum = 0f;
            AddPush(push, w.boneIndex0, w.weight0, ref p, ref sum);
            AddPush(push, w.boneIndex1, w.weight1, ref p, ref sum);
            AddPush(push, w.boneIndex2, w.weight2, ref p, ref sum);
            AddPush(push, w.boneIndex3, w.weight3, ref p, ref sum);
            keep[i] = push[dom] >= 0f;
            if (sum > 0f) v[i] += nrm[i] * (p / sum);
        }

        Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool create = m == null;
        if (create) m = new Mesh();
        m.Clear();
        m.name = "GraveDigger_Clothes";
        m.vertices = v;
        m.normals = nrm;
        m.uv = src.uv;
        m.boneWeights = bw;
        m.bindposes = src.bindposes;
        var tris = new System.Collections.Generic.List<int>();
        for (int sm = 0; sm < src.subMeshCount; sm++)
        {
            int[] t = src.GetTriangles(sm);
            for (int i = 0; i + 2 < t.Length; i += 3)
                if (keep[t[i]] && keep[t[i + 1]] && keep[t[i + 2]]) { tris.Add(t[i]); tris.Add(t[i + 1]); tris.Add(t[i + 2]); }
        }
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        if (create)
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Models")) AssetDatabase.CreateFolder("Assets/_Project", "Models");
            AssetDatabase.CreateAsset(m, path);
        }
        else EditorUtility.SetDirty(m);
        return m;
    }

    private static void AddPush(float[] push, int bone, float weight, ref float p, ref float sum)
    {
        if (weight <= 0f || bone < 0 || bone >= push.Length) return;
        p += Mathf.Max(0f, push[bone]) * weight;
        sum += weight;
    }

    private static UnityEditor.Animations.AnimatorController Controller()
    {
        if (!AssetDatabase.IsValidFolder("Assets/_Project/Animation")) AssetDatabase.CreateFolder("Assets/_Project", "Animation");
        AnimationClip dig = CopyClip(Ual2, "TreeChopping_Loop", "GraveDigger_Dig", true);
        AnimationClip rest = CopyClip(Ual2, "Farm_Harvest", "GraveDigger_Rest", false);
        AnimationClip stand = CopyClip(Ual1, "Idle_Loop", "GraveDigger_Stand", true);

        string path = AnimDir + "GraveDigger.controller";
        AssetDatabase.DeleteAsset(path);
        var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(path);
        var sm = ctrl.layers[0].stateMachine;
        var sDig = sm.AddState("Dig");
        sDig.motion = dig;
        sDig.speed = 0.45f;          // a heavy, tired swing: about 2.2 s a stroke
        var sRest = sm.AddState("Rest");
        sRest.motion = rest;
        sRest.speed = 0.7f;
        var sStand = sm.AddState("Stand");
        sStand.motion = stand;
        sStand.speed = 0.6f;
        sm.defaultState = sDig;
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        return ctrl;
    }

    private static AnimationClip CopyClip(string fbx, string contains, string name, bool loop)
    {
        AnimationClip src = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(fbx))
        {
            AnimationClip c = o as AnimationClip;
            if (c != null && !c.name.StartsWith("__preview") && c.name.Contains(contains)) { src = c; break; }
        }
        if (src == null) throw new System.Exception("[Zemheri] Clip " + contains + " not found in " + fbx);
        string path = AnimDir + name + ".anim";
        AssetDatabase.DeleteAsset(path);
        AnimationClip copy = new AnimationClip { name = name, frameRate = src.frameRate };
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(src))
            AnimationUtility.SetEditorCurve(copy, b, AnimationUtility.GetEditorCurve(src, b));
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(src);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(copy, settings);
        AssetDatabase.CreateAsset(copy, path);
        return copy;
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
