using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// The picture behind the main menu: Grandfather's table set for two, seen from one of the two places. The things on
/// the table, the stools and the two figures are copied from the house scene (opened beside the menu, never saved),
/// the table and the room around it are built here. Called by Phase4Builder.BuildMainMenu; all light is realtime.
/// </summary>
public static class MenuDioramaBuilder
{
    private const string RootName = "MenuDiorama";
    private const string HouseScenePath = "Assets/_Project/Scenes/House_Blockout.unity";
    private const string MaterialDir = "Assets/_Project/Materials/";
    private const string PostFxPath = "Assets/_Project/Settings/Zemheri_PostFX.asset";
    private const string CookiePath = "Assets/_Project/Textures/Cookie_Window.png";
    private const string SfxDir = "Assets/_Project/Audio/SFX/";

    // ---------- Frame (metres; the camera stands at x = 0, z = 0 and looks down +Z) ----------

    private const float CameraHeight = 1.22f;
    private const float CameraPitch = 10f;
    private const float FieldOfView = 38f;

    // ---------- Table ----------

    private const float TableTop = 0.78f;
    private const float TableLeft = -0.24f;
    private const float TableRight = 0.84f;
    private const float TableNear = 0.5f;
    private const float TableFar = 2.05f;

    // The bowls keep their distance from each other; the far one only sets the direction of the line.
    private static readonly Vector3 NearBowl = new Vector3(0.07f, TableTop, 0.95f);
    private static readonly Vector3 FarBowl = new Vector3(0.40f, TableTop, 1.74f);
    private static readonly Vector3 CandleSpot = new Vector3(-0.08f, TableTop, 1.38f);
    private static readonly Vector3 MirrorSpot = new Vector3(0.52f, TableTop, 1.46f);
    private const float MirrorLean = 22f;

    // ---------- Behind the table ----------

    private const float FarStoolZ = 1.95f;
    private static readonly Vector3 NearStoolSpot = new Vector3(0.1f, 0f, 0.3f);
    private static readonly Vector3 FrozenSpot = new Vector3(1.24f, -0.12f, 3.15f);
    private static readonly Vector3 ChildSpot = new Vector3(0.66f, 0.28f, 4.1f);

    private const float WallZ = 3.7f;          // inner face of the far wall
    private const float WallThickness = 0.16f;
    private const float CeilingHeight = 2.6f;
    private const float RoomLeft = -2.6f;
    private const float RoomRight = 2.4f;
    private const float WindowLeft = 0.22f;
    private const float WindowRight = 0.98f;
    private const float WindowBottom = 0.92f;
    private const float WindowTop = 1.72f;

    // ---------- Light ----------

    // sRGB; do not go redder, the colour arrives much warmer in linear space.
    private static readonly Color Flame = new Color(1f, 0.84f, 0.64f);
    private static readonly Color Moon = new Color(0.62f, 0.75f, 1f);
    private const float CandleIntensity = 1.6f;
    private const float CandleRange = 5f;
    private const float MoonIntensity = 7f;
    private const float FogDensity = 0.07f;

    public static MenuDiorama Build(Scene menuScene)
    {
        SceneManager.SetActiveScene(menuScene);
        HouseBlockoutBuilder.DestroyIfExists(RootName);
        Transform root = new GameObject(RootName).transform;
        MenuDiorama diorama = root.gameObject.AddComponent<MenuDiorama>();

        Camera cam = SetupCamera(menuScene);
        SetupAtmosphere(root);
        BuildRoom(root);
        Renderer sky = BuildOutside(root);
        Light moon = BuildMoonLight(root);
        CopyFromHouse(menuScene, root, diorama);
        BuildCandle(root, diorama);

        Set(diorama, "_camera", cam != null ? cam.transform : null);
        Set(diorama, "_moon", moon);
        Set(diorama, "_nightSky", sky);
        Set(diorama, "_creakClip", Sfx("house_creak.mp3"));
        Set(diorama, "_breathClip", Sfx("monster_breath_close.wav"));

        EditorSceneManager.MarkSceneDirty(menuScene);
        Debug.Log("[Zemheri] Menu diorama built.");
        return diorama;
    }

    private static void Set(Object target, string prop, Object value) => HouseBlockoutBuilder.SetProp(target, prop, value);

    private static AudioClip Sfx(string file)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + file);
        if (clip == null) Debug.LogWarning("[Zemheri] Menu diorama: sound '" + file + "' not found.");
        return clip;
    }

    // ---------- Camera, grading, fog ----------

    private static Camera SetupCamera(Scene menuScene)
    {
        Camera cam = null;
        foreach (GameObject go in menuScene.GetRootGameObjects())
            if (go.TryGetComponent(out cam)) break;
        if (cam == null) { Debug.LogWarning("[Zemheri] Menu diorama: the menu scene has no camera."); return null; }

        cam.transform.SetPositionAndRotation(new Vector3(0f, CameraHeight, 0f), Quaternion.Euler(CameraPitch, 0f, 0f));
        cam.fieldOfView = FieldOfView;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 30f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.015f, 0.02f, 0.03f);

        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        EditorUtility.SetDirty(data);
        EditorUtility.SetDirty(cam);
        return cam;
    }

    private static void SetupAtmosphere(Transform root)
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.042f, 0.054f, 0.085f);
        RenderSettings.ambientEquatorColor = new Color(0.028f, 0.036f, 0.058f);
        RenderSettings.ambientGroundColor = new Color(0.012f, 0.015f, 0.024f);
        RenderSettings.reflectionIntensity = 0.2f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.055f);
        RenderSettings.fogDensity = FogDensity;

        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostFxPath);
        if (profile == null) { Debug.LogWarning("[Zemheri] Menu diorama: " + PostFxPath + " not found."); return; }
        GameObject go = new GameObject("MenuPostFX");
        go.transform.SetParent(root, false);
        Volume volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    // ---------- Room ----------

    private static void BuildRoom(Transform root)
    {
        Transform room = Group("Room", root);
        Material wall = HouseBlockoutBuilder.LoadMat("Blockout_Wall");
        Material floor = HouseBlockoutBuilder.LoadMat("Blockout_Floor");
        Material ceiling = HouseBlockoutBuilder.LoadMat("Blockout_Ceiling");
        Material wood = HouseBlockoutBuilder.LoadMat("Blockout_Door");

        const float back = -1f;
        float width = RoomRight - RoomLeft, depth = WallZ + WallThickness - back;
        float midX = (RoomLeft + RoomRight) * 0.5f, midZ = back + depth * 0.5f;
        Box(room, "Floor", new Vector3(midX, -0.05f, midZ), new Vector3(width, 0.1f, depth), floor);
        Box(room, "Ceiling", new Vector3(midX, CeilingHeight + 0.05f, midZ), new Vector3(width, 0.1f, depth), ceiling);
        Box(room, "Wall_Left", new Vector3(RoomLeft - WallThickness * 0.5f, CeilingHeight * 0.5f, midZ), new Vector3(WallThickness, CeilingHeight, depth), wall);
        Box(room, "Wall_Right", new Vector3(RoomRight + WallThickness * 0.5f, CeilingHeight * 0.5f, midZ), new Vector3(WallThickness, CeilingHeight, depth), wall);

        // The far wall in four pieces around the window.
        float wz = WallZ + WallThickness * 0.5f;
        float winW = WindowRight - WindowLeft, winH = WindowTop - WindowBottom;
        float winX = (WindowLeft + WindowRight) * 0.5f, winY = (WindowBottom + WindowTop) * 0.5f;
        Box(room, "Wall_Far_Left", new Vector3((RoomLeft + WindowLeft) * 0.5f, CeilingHeight * 0.5f, wz), new Vector3(WindowLeft - RoomLeft, CeilingHeight, WallThickness), wall);
        Box(room, "Wall_Far_Right", new Vector3((WindowRight + RoomRight) * 0.5f, CeilingHeight * 0.5f, wz), new Vector3(RoomRight - WindowRight, CeilingHeight, WallThickness), wall);
        Box(room, "Wall_Far_Below", new Vector3(winX, WindowBottom * 0.5f, wz), new Vector3(winW, WindowBottom, WallThickness), wall);
        Box(room, "Wall_Far_Above", new Vector3(winX, (WindowTop + CeilingHeight) * 0.5f, wz), new Vector3(winW, CeilingHeight - WindowTop, WallThickness), wall);

        const float t = 0.055f;
        float fz = WallZ - 0.02f;
        Box(room, "Frame_Top", new Vector3(winX, WindowTop, fz), new Vector3(winW + t * 2f, t, 0.07f), wood);
        Box(room, "Frame_Bottom", new Vector3(winX, WindowBottom, fz), new Vector3(winW + t * 2f, t, 0.07f), wood);
        Box(room, "Frame_Left", new Vector3(WindowLeft, winY, fz), new Vector3(t, winH, 0.07f), wood);
        Box(room, "Frame_Right", new Vector3(WindowRight, winY, fz), new Vector3(t, winH, 0.07f), wood);
        Box(room, "Mullion_V", new Vector3(winX, winY, WallZ + 0.05f), new Vector3(0.028f, winH, 0.035f), wood);
        Box(room, "Mullion_H", new Vector3(winX, winY + 0.04f, WallZ + 0.05f), new Vector3(winW, 0.028f, 0.035f), wood);
        Box(room, "Sill", new Vector3(winX, WindowBottom - 0.045f, WallZ - 0.06f), new Vector3(winW + 0.2f, 0.035f, 0.14f), wood);
        BuildPane(room, new Vector3(winX, winY, WallZ + 0.075f), new Vector2(winW, winH));
    }

    // The house's own window glass (frost at the rim, clear in the middle) behind the mullions.
    private static void BuildPane(Transform room, Vector3 centre, Vector2 size)
    {
        Material glass = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "Window_Glass.mat");
        if (glass == null) { Debug.LogWarning("[Zemheri] Menu diorama: Window_Glass material not found; the window stays open."); return; }
        GameObject pane = Primitive(PrimitiveType.Quad, "Glass", room, glass);   // UVs 0..1, faces the room
        pane.transform.position = centre;
        pane.transform.localScale = new Vector3(size.x, size.y, 1f);
        pane.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;   // the moonlight comes through
    }

    // A flat winter night and falling snow, seen only through the window.
    private static Renderer BuildOutside(Transform root)
    {
        Transform outside = Group("Outside", root);

        Material night = AssetMaterial("Menu_NightSky", "Universal Render Pipeline/Unlit");
        night.SetColor("_BaseColor", new Color(0.085f, 0.12f, 0.2f));
        EditorUtility.SetDirty(night);
        GameObject sky = Primitive(PrimitiveType.Quad, "NightSky", outside, night);
        sky.transform.position = new Vector3(0.7f, 1.4f, 6.2f);
        sky.transform.localScale = new Vector3(5f, 4f, 1f);
        MeshRenderer renderer = sky.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        BuildSnow(outside);
        return renderer;
    }

    private static void BuildSnow(Transform parent)
    {
        GameObject go = new GameObject("Snow");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(1f, 2.25f, 4.7f);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.prewarm = true;
        main.duration = 6f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
        main.startColor = new Color(0.75f, 0.82f, 0.95f, 0.55f);
        main.maxParticles = 260;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 45f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(2.6f, 0.1f, 0.9f);

        ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.3f, -0.12f);
        velocity.y = new ParticleSystem.MinMaxCurve(-0.45f, -0.28f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "Particle_Soft.mat");
        if (mat != null) renderer.sharedMaterial = mat;
        else Debug.LogWarning("[Zemheri] Menu diorama: Particle_Soft material not found.");
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private static Light BuildMoonLight(Transform root)
    {
        GameObject go = new GameObject("MoonThroughWindow");
        go.transform.SetParent(root, false);
        go.transform.position = new Vector3(0.9f, 1.98f, 5.2f);
        go.transform.LookAt(new Vector3((WindowLeft + WindowRight) * 0.5f, (WindowBottom + WindowTop) * 0.5f, WallZ));

        Light light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.spotAngle = 52f;
        light.innerSpotAngle = 42f;
        light.range = 9f;
        light.color = Moon;
        light.intensity = MoonIntensity;
        light.lightmapBakeType = LightmapBakeType.Realtime;
        light.shadows = LightShadows.Soft;
        light.shadowNearPlane = 0.2f;
        light.cookie = AssetDatabase.LoadAssetAtPath<Texture2D>(CookiePath);
        UniversalAdditionalLightData urp = go.AddComponent<UniversalAdditionalLightData>();
        HouseBlockoutBuilder.SetProp(urp, "m_AdditionalLightsShadowResolutionTier", 1);
        return light;
    }

    // ---------- Copies from the house ----------

    private static void CopyFromHouse(Scene menuScene, Transform root, MenuDiorama diorama)
    {
        Scene house = SceneManager.GetSceneByPath(HouseScenePath);
        bool wasOpen = house.IsValid() && house.isLoaded;
        if (!wasOpen)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(HouseScenePath) == null)
            {
                Debug.LogWarning("[Zemheri] Menu diorama: " + HouseScenePath + " not found; the table stays empty.");
                BuildTable(root, HouseBlockoutBuilder.LoadMat("Blockout_Furniture"));
                return;
            }
            house = EditorSceneManager.OpenScene(HouseScenePath, OpenSceneMode.Additive);
        }
        SceneManager.SetActiveScene(menuScene);

        try
        {
            Transform table = Find(house, "Kitchen_Table");
            Renderer tableRenderer = table != null ? table.GetComponent<Renderer>() : null;
            float houseTop = tableRenderer != null ? tableRenderer.bounds.max.y : 1f;
            Material wood = tableRenderer != null ? tableRenderer.sharedMaterial : HouseBlockoutBuilder.LoadMat("Blockout_Furniture");
            BuildTable(root, wood);

            CopyTableSetting(house, menuScene, root, diorama, houseTop);
            CopyMirror(house, menuScene, root, wood);
            CopyStools(house, menuScene, root, diorama);
            CopyFigures(house, menuScene, root, diorama);
        }
        finally
        {
            SceneManager.SetActiveScene(menuScene);
            if (!wasOpen) EditorSceneManager.CloseScene(house, true);
        }
    }

    // A plank table of its own, longer in the direction of view than the kitchen's solid block, in the same wood.
    private static void BuildTable(Transform root, Material wood)
    {
        Transform table = Group("Table", root);
        const int planks = 4;
        const float gap = 0.005f, thickness = 0.045f, leg = 0.075f;
        float width = (TableRight - TableLeft - gap * (planks - 1)) / planks;
        float length = TableFar - TableNear, midZ = (TableFar + TableNear) * 0.5f, midX = (TableLeft + TableRight) * 0.5f;

        for (int i = 0; i < planks; i++)
            Box(table, "Plank_" + i, new Vector3(TableLeft + width * 0.5f + i * (width + gap), TableTop - thickness * 0.5f, midZ),
                new Vector3(width, thickness, length), wood);

        float legHeight = TableTop - thickness;
        foreach (float x in new[] { TableLeft + leg, TableRight - leg })
            foreach (float z in new[] { TableNear + leg, TableFar - leg })
                Box(table, "Leg", new Vector3(x, legHeight * 0.5f, z), new Vector3(leg, legHeight, leg), wood);

        float apronY = legHeight - 0.05f;
        Box(table, "Apron_Far", new Vector3(midX, apronY, TableFar - leg), new Vector3(TableRight - TableLeft - leg * 2f, 0.1f, 0.03f), wood);
        Box(table, "Apron_Left", new Vector3(TableLeft + leg, apronY, midZ), new Vector3(0.03f, 0.1f, length - leg * 2f), wood);
        Box(table, "Apron_Right", new Vector3(TableRight - leg, apronY, midZ), new Vector3(0.03f, 0.1f, length - leg * 2f), wood);
    }

    // Bowls, soup, spoons, steam and the rules paper move as one rigid piece, so they lie as they do in the kitchen.
    private static void CopyTableSetting(Scene house, Scene menu, Transform root, MenuDiorama diorama, float houseTop)
    {
        Transform opening = Find(house, "OpeningTable");
        Transform south = opening != null ? Child(opening, "Bowl_South") : null;
        Transform north = opening != null ? Child(opening, "Bowl_North") : null;
        // Fallbacks are OpeningBuilder's bowl positions in world metres.
        Vector3 southCentre = south != null ? WorldBounds(south.gameObject).center : new Vector3(11.46f, houseTop, 2.29f);
        Vector3 northCentre = north != null ? WorldBounds(north.gameObject).center : new Vector3(11.04f, houseTop, 3.04f);

        Vector3 from = northCentre - southCentre;
        from.y = 0f;
        Vector3 to = FarBowl - NearBowl;
        Quaternion turn = Quaternion.Euler(0f, Vector3.SignedAngle(from, to, Vector3.up), 0f);
        Vector3 pivot = new Vector3(southCentre.x, houseTop, southCentre.z);

        void Place(Transform t) => t.SetPositionAndRotation(NearBowl + turn * (t.position - pivot), turn * t.rotation);

        if (opening == null) Missing("OpeningTable");
        else
        {
            GameObject setting = Copy(opening, menu, root);
            Place(setting.transform);
            foreach (ParticleSystem steam in setting.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = steam.main;
                main.startColor = new Color(0.76f, 0.75f, 0.73f, 0.13f);   // unlit: the kitchen's strength glows in this dark
                if (steam.name == "Steam_North") Set(diorama, "_farSteam", steam);
            }
        }

        Transform note = Find(house, "Note_Journal");
        if (note == null) { Missing("Note_Journal"); return; }
        GameObject paper = Copy(note, menu, root);
        Place(paper.transform);
        WriteFiveRules(paper);
    }

    // Five lines of dark strokes: from the table it reads as a short handwritten list.
    private static void WriteFiveRules(GameObject paper)
    {
        MeshFilter filter = paper.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null) return;
        Bounds b = filter.sharedMesh.bounds;
        Material ink = HouseBlockoutBuilder.Mat("Menu_Ink", new Color(0.09f, 0.06f, 0.045f), 0.05f);
        System.Random random = new System.Random(5);

        float left = b.min.x + b.size.x * 0.1f, right = b.max.x - b.size.x * 0.1f;
        for (int line = 0; line < 5; line++)
        {
            float z = Mathf.Lerp(b.max.z - b.size.z * 0.18f, b.min.z + b.size.z * 0.18f, line / 4f);
            float end = right - (float)random.NextDouble() * b.size.x * 0.22f;
            float x = left;
            while (x < end - 0.008f)
            {
                float word = Mathf.Min(0.012f + (float)random.NextDouble() * 0.03f, end - x);
                GameObject stroke = Primitive(PrimitiveType.Cube, "Ink", paper.transform, ink);
                stroke.transform.localPosition = new Vector3(x + word * 0.5f, b.max.y + 0.0004f, z);
                stroke.transform.localScale = new Vector3(word, 0.0006f, 0.0055f);
                stroke.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                x += word + 0.007f;
            }
        }
    }

    // The mirror lies face down in the house; here it leans on a block, its dark glass toward the chair.
    private static void CopyMirror(Scene house, Scene menu, Transform root, Material wood)
    {
        Transform pickup = Find(house, "Pickup_HandMirror");
        Transform model = pickup != null ? Child(pickup, "Model") : null;
        if (model == null) { Missing("Pickup_HandMirror/Model"); return; }

        GameObject mirror = Copy(model, menu, root);
        mirror.name = "HandMirror";

        Transform haze = Child(mirror.transform, "Fog");
        if (haze != null) Object.DestroyImmediate(haze.gameObject);
        Transform glass = Child(mirror.transform, "Glass");
        Renderer glassRenderer = glass != null ? glass.GetComponent<Renderer>() : null;
        if (glassRenderer != null)
        {
            Material dark = HouseBlockoutBuilder.Mat("Menu_MirrorGlass", new Color(0.11f, 0.14f, 0.18f), 0.86f);
            dark.SetFloat("_Metallic", 0.7f);
            dark.EnableKeyword("_EMISSION");
            dark.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            dark.SetColor("_EmissionColor", new Color(0.035f, 0.05f, 0.075f));
            EditorUtility.SetDirty(dark);
            glassRenderer.sharedMaterial = dark;
        }

        // Local -Z is the glass side: turn it to the camera, then tip the top away.
        float yaw = Mathf.Atan2(MirrorSpot.x, MirrorSpot.z) * Mathf.Rad2Deg;
        mirror.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(MirrorLean, 0f, 0f);
        Stand(mirror, MirrorSpot.x, TableTop, MirrorSpot.z);

        GameObject prop = Box(root, "MirrorSupport", new Vector3(MirrorSpot.x, TableTop + 0.055f, MirrorSpot.z) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 0.032f),
            new Vector3(0.06f, 0.11f, 0.04f), wood);
        prop.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    private static void CopyStools(Scene house, Scene menu, Transform root, MenuDiorama diorama)
    {
        Transform far = Find(house, "Shift_Stool_Kitchen");
        if (far == null) Missing("Shift_Stool_Kitchen");
        else
        {
            GameObject stool = Copy(far, menu, root);
            stool.name = "Stool_Far";
            // Just clear of the table's right side, where it can be seen from the other place.
            float halfWidth = WorldBounds(stool).extents.x;
            Stand(stool, TableRight + halfWidth + 0.02f, 0f, FarStoolZ);
            Set(diorama, "_farStool", stool.transform);
        }

        Transform near = Find(house, "Opening_Stool");
        if (near == null) { Missing("Opening_Stool"); return; }
        GameObject own = Copy(near, menu, root);
        own.name = "Stool_Near";
        Stand(own, NearStoolSpot.x, 0f, NearStoolSpot.z);
    }

    // Both figures start hidden; MenuDiorama shows one of them after a gutter.
    private static void CopyFigures(Scene house, Scene menu, Transform root, MenuDiorama diorama)
    {
        Transform frozen = Find(house, "Actor_Frozen");
        if (frozen == null) Missing("Actor_Frozen");
        else
        {
            GameObject figure = Copy(frozen, menu, root);
            Vector3 toCamera = new Vector3(-FrozenSpot.x, 0f, -FrozenSpot.z);
            figure.transform.SetPositionAndRotation(FrozenSpot, Quaternion.LookRotation(toCamera));
            Animator animator = figure.GetComponentInChildren<Animator>(true);
            if (animator == null || animator.runtimeAnimatorController == null)
                Debug.LogWarning("[Zemheri] Menu diorama: the Frozen has no animator controller and would stand in a T-pose.");
            figure.SetActive(false);
            Set(diorama, "_frozen", figure);
        }

        Transform child = Find(house, "Actor_Child");
        if (child == null) { Missing("Actor_Child"); return; }
        GameObject small = Copy(child, menu, root);
        small.transform.SetPositionAndRotation(ChildSpot, Quaternion.Euler(0f, 180f, 0f));
        small.SetActive(false);
        Set(diorama, "_child", small);
    }

    // ---------- Candle ----------

    private static void BuildCandle(Transform root, MenuDiorama diorama)
    {
        Material wax = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "Candle_Wax.mat");
        if (wax == null) wax = HouseBlockoutBuilder.LoadMat("Rug_Cream");
        Material flameMat = AssetMaterial("Menu_Flame", "Universal Render Pipeline/Unlit");
        flameMat.SetColor("_BaseColor", new Color(2.6f, 1.75f, 0.85f));   // above 1 so the bloom takes it
        EditorUtility.SetDirty(flameMat);

        GameObject candle = PlayerAndPropsBuilder.BuildCandle(root, "Candle", CandleSpot, 0f, 0f, wax, flameMat);
        candle.transform.localScale = Vector3.one * HouseScaler.Factor;   // the size it has in the house

        Transform builtLight = candle.transform.Find("Light");
        if (builtLight != null) Object.DestroyImmediate(builtLight.gameObject);
        Transform waxBody = candle.transform.Find("Wax");
        if (waxBody != null) waxBody.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        GameObject wick = Primitive(PrimitiveType.Cube, "Wick", candle.transform, HouseBlockoutBuilder.Mat("Menu_Ink", new Color(0.09f, 0.06f, 0.045f), 0.05f));
        wick.transform.localPosition = new Vector3(0f, 0.125f, 0f);
        wick.transform.localScale = new Vector3(0.0025f, 0.012f, 0.0025f);
        wick.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        // A teardrop with its origin at the wick, so the flicker stretches it upward.
        Transform flame = candle.transform.Find("Flame");
        flame.localPosition = new Vector3(0f, 0.128f, 0f);
        flame.localScale = Vector3.one;
        flame.GetComponent<MeshFilter>().sharedMesh = FlameMesh(0.0085f, 0.038f);
        MeshRenderer flameRenderer = flame.GetComponent<MeshRenderer>();
        flameRenderer.shadowCastingMode = ShadowCastingMode.Off;
        flameRenderer.receiveShadows = false;

        GameObject lightGo = new GameObject("CandleLight");
        lightGo.transform.SetParent(root, false);
        lightGo.transform.position = flame.position + Vector3.up * 0.035f;
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = Flame;
        light.intensity = CandleIntensity;
        light.range = CandleRange;
        light.lightmapBakeType = LightmapBakeType.Realtime;
        light.shadows = LightShadows.Soft;
        light.shadowNearPlane = 0.1f;
        UniversalAdditionalLightData urp = lightGo.AddComponent<UniversalAdditionalLightData>();
        HouseBlockoutBuilder.SetProp(urp, "m_AdditionalLightsShadowResolutionTier", 1);

        Set(diorama, "_candle", light);
        Set(diorama, "_flame", flame);
    }

    // Saved inside the menu scene; no asset needed for one small shape.
    private static Mesh FlameMesh(float radius, float height)
    {
        const int sides = 12;
        Vector2[] profile =
        {
            new Vector2(0f, 0f), new Vector2(0.65f, 0.1f), new Vector2(1f, 0.28f), new Vector2(0.84f, 0.48f),
            new Vector2(0.52f, 0.68f), new Vector2(0.22f, 0.85f), new Vector2(0f, 1f),
        };
        Vector3[] vertices = new Vector3[profile.Length * sides];
        int[] triangles = new int[(profile.Length - 1) * sides * 6];
        for (int r = 0; r < profile.Length; r++)
            for (int s = 0; s < sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                vertices[r * sides + s] = new Vector3(Mathf.Cos(a) * profile[r].x * radius, profile[r].y * height, Mathf.Sin(a) * profile[r].x * radius);
            }
        int n = 0;
        for (int r = 0; r < profile.Length - 1; r++)
            for (int s = 0; s < sides; s++)
            {
                int a = r * sides + s, b = r * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                triangles[n++] = a; triangles[n++] = c; triangles[n++] = b;
                triangles[n++] = b; triangles[n++] = c; triangles[n++] = d;
            }
        Mesh mesh = new Mesh { name = "MenuFlame" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // ---------- Helpers ----------

    private static void Missing(string name) => Debug.LogWarning("[Zemheri] Menu diorama: '" + name + "' not found in the house scene.");

    private static Transform Find(Scene scene, string name)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            Transform found = Child(go.transform, name);
            if (found != null) return found;
        }
        return null;
    }

    // The transform itself or any descendant, active or not.
    private static Transform Child(Transform parent, string name)
    {
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    // A still copy in the menu scene, at the size and place it has in the house: pictures and particles only.
    private static GameObject Copy(Transform source, Scene menu, Transform parent)
    {
        GameObject copy = Object.Instantiate(source.gameObject);
        copy.name = source.name;
        if (copy.transform.parent != null) copy.transform.SetParent(null, false);
        if (copy.scene != menu) SceneManager.MoveGameObjectToScene(copy, menu);
        copy.transform.SetPositionAndRotation(source.position, source.rotation);
        copy.transform.localScale = source.lossyScale;

        foreach (Transform t in copy.GetComponentsInChildren<Transform>(true))
        {
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            t.gameObject.layer = 0;
        }
        Strip<MonoBehaviour>(copy);
        Strip<Collider>(copy);
        Strip<Light>(copy);
        Strip<AudioSource>(copy);
        Strip<Rigidbody>(copy);
        foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true))
        {
            r.enabled = true;
            r.lightmapIndex = -1;   // the house's lightmaps do not come along
        }

        copy.transform.SetParent(parent, true);
        copy.SetActive(true);
        return copy;
    }

    private static void Strip<T>(GameObject go) where T : Component
    {
        T[] found = go.GetComponentsInChildren<T>(true);
        for (int i = found.Length - 1; i >= 0; i--)
            if (found[i] != null) Object.DestroyImmediate(found[i]);
    }

    private static Bounds WorldBounds(GameObject go)
    {
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        bool first = true;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    // Centres the object's bounds over (x, z) and puts its lowest point at the given height.
    private static void Stand(GameObject go, float x, float bottom, float z)
    {
        Bounds b = WorldBounds(go);
        go.transform.position += new Vector3(x - b.center.x, bottom - b.min.y, z - b.center.z);
    }

    private static Transform Group(string name, Transform parent)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material mat)
    {
        GameObject go = HouseBlockoutBuilder.Box(name, position, size, mat, parent);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.DestroyImmediate(c);
        return go;
    }

    private static Material AssetMaterial(string name, string shader)
    {
        string path = MaterialDir + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
        }
        return m;
    }
}
