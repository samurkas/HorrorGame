using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds Hüsrev's black-and-white television in the living room (Poly Haven CC0 "Television 01" on a low
/// cabinet against the east wall, a lace cover on top, its plug lying pulled out on the floor) and the hidden
/// set it shows: the front of the same house on a snowy night, far below the map, with Hüsrev, Yusuf and the
/// Karakoncolos as actors and a camera rendered into the screen. Safe to run again: both are replaced.
/// </summary>
public static class TelevisionBuilder
{
    private const string TvName = "Living_Television";
    private const string SetName = "TVFeedSet";
    private const string MatDir = "Assets/_Project/Materials/";
    private const string Sfx = "Assets/_Project/Audio/SFX/";
    private const string TvFbx = "Assets/ThirdParty/PolyHaven/Television_01/Television_01_1k.fbx";
    private const string TvTex = "Assets/ThirdParty/PolyHaven/Television_01/textures/";

    // Living room east wall (inner face x 7.375), between the kitchen passage and the north corner.
    private static readonly Vector3 CabinetPos = new Vector3(7.1f, 0f, 5.0f);
    private const float CabinetHeight = 0.55f;
    // Far below and away from the house: nothing of the real map is in the set camera's reach.
    private static readonly Vector3 SetOrigin = new Vector3(-220f, -60f, -220f);

    [MenuItem("Zemheri/Build/Living Room Television")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }
        foreach (string n in new[] { TvName, SetName })
        {
            GameObject old = GameObject.Find(n);
            if (old != null) Object.DestroyImmediate(old);
        }

        TVFeedDirector director = BuildSet();
        BuildTelevision(director);

        EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Living room television and its 1985 set built.");
    }

    // ------------------------------------------------------------------ the television

    private static void BuildTelevision(TVFeedDirector director)
    {
        // The scan is dark and nearly pure red: the tint evens the channels out, as on the other dark furniture.
        Material wood = FinaleBuilder.Textured("TV_CabinetWood", "dark_wood", new Color(0.74f, 1.08f, 1.30f), 0.24f);
        Material lace = Mat("TV_Lace", new Color(0.46f, 0.43f, 0.38f), 0.05f);
        Material rubber = Mat("TV_Cable", new Color(0.02f, 0.02f, 0.02f), 0.3f);

        GameObject root = new GameObject(TvName);
        root.transform.position = CabinetPos;
        root.transform.rotation = Quaternion.Euler(0f, -90f, 0f);   // its front (+Z) faces west, into the room

        // Low cabinet with two doors and short legs.
        Transform t = root.transform;
        WoodBox("Cabinet", t, new Vector3(0f, CabinetHeight * 0.5f + 0.04f, 0f), new Vector3(0.95f, CabinetHeight - 0.08f, 0.5f), wood);
        WoodBox("Top", t, new Vector3(0f, CabinetHeight - 0.015f, 0.01f), new Vector3(1f, 0.03f, 0.53f), wood);
        foreach (float side in new[] { -1f, 1f })
        {
            WoodBox("Door" + (side < 0f ? "L" : "R"), t, new Vector3(side * 0.232f, 0.3f, 0.253f), new Vector3(0.43f, 0.39f, 0.012f), wood);
            WoodBox("DoorPanel" + (side < 0f ? "L" : "R"), t, new Vector3(side * 0.232f, 0.3f, 0.261f), new Vector3(0.33f, 0.29f, 0.008f), wood);
            Prim(PrimitiveType.Sphere, "Knob" + (side < 0f ? "L" : "R"), t, new Vector3(side * 0.04f, 0.33f, 0.268f), Vector3.zero, Vector3.one * 0.022f, rubber);
        }
        Prim(PrimitiveType.Cube, "DoorSplit", t, new Vector3(0f, 0.3f, 0.252f), Vector3.zero, new Vector3(0.008f, 0.38f, 0.006f), rubber);
        for (int i = 0; i < 4; i++)
            WoodBox("Leg" + i, t, new Vector3(i < 2 ? -0.43f : 0.43f, 0.02f, i % 2 == 0 ? -0.2f : 0.2f), new Vector3(0.05f, 0.04f, 0.05f), wood);

        // The set itself, as the Poly Haven FBX (its own axis fix kept) with a logo-free copy of its texture.
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TvFbx);
        if (prefab == null) throw new System.Exception("[Zemheri] Missing " + TvFbx);
        GameObject tv = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        tv.name = "Television";
        tv.transform.SetParent(t, false);
        tv.transform.localPosition = new Vector3(0f, CabinetHeight, 0f);
        tv.transform.localRotation = prefab.transform.localRotation;
        tv.transform.localScale = prefab.transform.localScale;
        Material body = TvBodyMaterial();
        foreach (Renderer r in tv.GetComponentsInChildren<Renderer>()) r.sharedMaterial = body;

        // Lace cover on the top, hanging a little over the front.
        Prim(PrimitiveType.Cube, "LaceCover", t, new Vector3(0.02f, CabinetHeight + 0.46f, 0.02f), Vector3.zero, new Vector3(0.44f, 0.004f, 0.36f), lace);
        Prim(PrimitiveType.Cube, "LaceFringe", t, new Vector3(0.02f, CabinetHeight + 0.44f, 0.205f), new Vector3(6f, 0f, 0f), new Vector3(0.44f, 0.035f, 0.003f), lace);

        // The plug: out of the back, down the wall, lying pulled out on the floor in front of the socket.
        Prim(PrimitiveType.Cylinder, "Cable_Down", t, new Vector3(-0.3f, CabinetHeight * 0.5f + 0.1f, -0.28f), Vector3.zero, new Vector3(0.012f, CabinetHeight * 0.5f + 0.05f, 0.012f), rubber);
        Prim(PrimitiveType.Cylinder, "Cable_Floor", t, new Vector3(-0.62f, 0.008f, -0.12f), new Vector3(90f, 0f, 60f), new Vector3(0.012f, 0.3f, 0.012f), rubber);
        Prim(PrimitiveType.Cube, "Plug", t, new Vector3(-0.86f, 0.018f, 0.05f), new Vector3(0f, 25f, 0f), new Vector3(0.045f, 0.03f, 0.06f), rubber);
        Material socketMat = Mat("TV_Socket", new Color(0.55f, 0.52f, 0.46f), 0.2f);
        Prim(PrimitiveType.Cube, "WallSocket", t, new Vector3(-0.85f, 0.3f, -0.262f), Vector3.zero, new Vector3(0.08f, 0.08f, 0.015f), socketMat);

        // Screen: a quad just in front of the tube, drawn by the CRT shader from the set camera's texture.
        Shader crt = Shader.Find("Zemheri/CRTScreen");
        Material screenMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "TV_Screen.mat");
        if (screenMat == null)
        {
            screenMat = new Material(crt) { name = "TV_Screen" };
            AssetDatabase.CreateAsset(screenMat, MatDir + "TV_Screen.mat");
        }
        screenMat.shader = crt;
        screenMat.SetFloat("_Power", 0f);
        EditorUtility.SetDirty(screenMat);
        GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
        screen.name = "Screen";
        Object.DestroyImmediate(screen.GetComponent<Collider>());
        screen.transform.SetParent(t, false);
        screen.transform.localPosition = new Vector3(0.074f, CabinetHeight + 0.262f, 0.196f);
        screen.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // quad faces -Z; turn it to face out
        screen.transform.localScale = new Vector3(0.41f, 0.31f, 1f);
        Renderer sr = screen.GetComponent<Renderer>();
        sr.sharedMaterial = screenMat;
        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Its cold glow on the room.
        GameObject glowGo = new GameObject("ScreenGlow");
        glowGo.transform.SetParent(t, false);
        glowGo.transform.localPosition = new Vector3(0.074f, CabinetHeight + 0.26f, 0.95f);
        Light glow = glowGo.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(0.72f, 0.82f, 1f);
        glow.range = 4.2f;
        glow.intensity = 1.3f;
        glow.shadows = LightShadows.None;
        glow.lightmapBakeType = LightmapBakeType.Realtime;
        glow.enabled = false;

        AudioSource hiss = root.AddComponent<AudioSource>();
        hiss.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "tv_static_loop.wav");
        hiss.loop = true;
        hiss.playOnAwake = false;
        hiss.spatialBlend = 1f;
        hiss.volume = 0.32f;
        hiss.minDistance = 1f;
        hiss.maxDistance = 12f;
        hiss.rolloffMode = AudioRolloffMode.Logarithmic;

        foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, (CabinetHeight + 0.47f) * 0.5f, 0f);
        col.size = new Vector3(1f, CabinetHeight + 0.47f, 0.55f);

        HauntedTelevision set = root.AddComponent<HauntedTelevision>();
        SerializedObject so = new SerializedObject(set);
        so.FindProperty("_feed").objectReferenceValue = director;
        so.FindProperty("_screen").objectReferenceValue = sr;
        so.FindProperty("_glow").objectReferenceValue = glow;
        so.FindProperty("_hiss").objectReferenceValue = hiss;
        so.FindProperty("_powerOn").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "tv_power_on.wav");
        so.FindProperty("_powerOff").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "tv_power_off.wav");
        so.FindProperty("_hud").objectReferenceValue = Object.FindAnyObjectByType<HudMessages>(FindObjectsInactive.Include);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Material TvBodyMaterial()
    {
        Material m = Mat("TV_Body", Color.white, 0.32f);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/TV_Body_NoLogo.png"));
        string nor = TvTex + "Television_01_nor_gl_1k.exr";
        TextureImporter imp = AssetImporter.GetAtPath(nor) as TextureImporter;
        if (imp != null && imp.textureType != TextureImporterType.NormalMap)
        {
            imp.textureType = TextureImporterType.NormalMap;
            imp.SaveAndReimport();
        }
        Texture2D n = AssetDatabase.LoadAssetAtPath<Texture2D>(nor);
        if (n != null)
        {
            m.SetTexture("_BumpMap", n);
            m.EnableKeyword("_NORMALMAP");
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ the hidden set

    private static TVFeedDirector BuildSet()
    {
        GameObject root = new GameObject(SetName);
        root.transform.position = SetOrigin;
        Transform s = root.transform;

        Material snow = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "Exterior_Snow.mat") ?? Mat("TVSet_Snow", new Color(0.8f, 0.82f, 0.86f), 0.2f);
        Material plaster = SceneMaterial("Wall_X0_0_L") ?? AssetDatabase.LoadAssetAtPath<Material>(MatDir + "Plaster_Grey.mat");
        Material darkWood = Mat("TVSet_DarkWood", new Color(0.07f, 0.05f, 0.035f), 0.15f);
        Material roofSnow = Mat("TVSet_RoofSnow", new Color(0.85f, 0.87f, 0.9f), 0.3f);
        Material inside = Mat("TVSet_Inside", new Color(0.3f, 0.2f, 0.12f), 0.1f);
        Material windowMat = Mat("TVSet_WindowGlow", new Color(1f, 0.72f, 0.4f), 0f, unlit: true);

        // Snow field and the front of the house facing -Z, with a door gap in the middle.
        Prim(PrimitiveType.Cube, "Ground", s, new Vector3(0f, -0.05f, -6f), Vector3.zero, new Vector3(40f, 0.1f, 40f), snow);
        Prim(PrimitiveType.Cube, "Wall_L", s, new Vector3(-2.525f, 1.6f, 0f), Vector3.zero, new Vector3(3.95f, 3.2f, 0.4f), plaster);
        Prim(PrimitiveType.Cube, "Wall_R", s, new Vector3(2.525f, 1.6f, 0f), Vector3.zero, new Vector3(3.95f, 3.2f, 0.4f), plaster);
        Prim(PrimitiveType.Cube, "Wall_Top", s, new Vector3(0f, 2.65f, 0f), Vector3.zero, new Vector3(1.1f, 1.1f, 0.4f), plaster);
        Prim(PrimitiveType.Cube, "Lintel", s, new Vector3(0f, 2.13f, -0.21f), Vector3.zero, new Vector3(1.3f, 0.1f, 0.05f), darkWood);
        Prim(PrimitiveType.Cube, "Eave", s, new Vector3(0f, 3.3f, -0.45f), new Vector3(-12f, 0f, 0f), new Vector3(9.6f, 0.18f, 1.3f), darkWood);
        Prim(PrimitiveType.Cube, "EaveSnow", s, new Vector3(0f, 3.43f, -0.4f), new Vector3(-12f, 0f, 0f), new Vector3(9.6f, 0.12f, 1.25f), roofSnow);
        Prim(PrimitiveType.Cube, "Step", s, new Vector3(0f, 0.06f, -0.45f), Vector3.zero, new Vector3(1.5f, 0.12f, 0.5f), plaster);
        // A dim room behind the door, seen when it opens.
        Prim(PrimitiveType.Cube, "Room_Back", s, new Vector3(0f, 1.6f, 3.2f), Vector3.zero, new Vector3(4f, 3.2f, 0.2f), inside);
        Prim(PrimitiveType.Cube, "Room_Floor", s, new Vector3(0f, 0.01f, 1.6f), Vector3.zero, new Vector3(4f, 0.02f, 3.2f), inside);
        GameObject roomLightGo = new GameObject("RoomLight");
        roomLightGo.transform.SetParent(s, false);
        roomLightGo.transform.localPosition = new Vector3(0.6f, 2f, 1.8f);
        Light roomLight = roomLightGo.AddComponent<Light>();
        roomLight.type = LightType.Point; roomLight.color = new Color(1f, 0.6f, 0.3f); roomLight.range = 4f; roomLight.intensity = 1.6f; roomLight.shadows = LightShadows.None;

        // The door, hinged on its left post.
        GameObject hinge = new GameObject("DoorHinge");
        hinge.transform.SetParent(s, false);
        hinge.transform.localPosition = new Vector3(-0.55f, 0f, -0.05f);
        Prim(PrimitiveType.Cube, "DoorLeaf", hinge.transform, new Vector3(0.55f, 1.05f, 0f), Vector3.zero, new Vector3(1.08f, 2.1f, 0.06f), darkWood);
        Prim(PrimitiveType.Cube, "DoorBar", hinge.transform, new Vector3(0.55f, 1.4f, -0.04f), Vector3.zero, new Vector3(0.9f, 0.06f, 0.03f), darkWood);

        // Lit window to the left of the door, its light falling on the snow.
        Prim(PrimitiveType.Cube, "WindowFrame", s, new Vector3(-2.6f, 1.6f, -0.21f), Vector3.zero, new Vector3(1f, 0.9f, 0.04f), darkWood);
        GameObject glass = Prim(PrimitiveType.Cube, "WindowGlass", s, new Vector3(-2.6f, 1.6f, -0.235f), Vector3.zero, new Vector3(0.86f, 0.76f, 0.01f), windowMat);
        Prim(PrimitiveType.Cube, "WindowBarV", s, new Vector3(-2.6f, 1.6f, -0.245f), Vector3.zero, new Vector3(0.04f, 0.76f, 0.01f), darkWood);
        Prim(PrimitiveType.Cube, "WindowBarH", s, new Vector3(-2.6f, 1.6f, -0.245f), Vector3.zero, new Vector3(0.86f, 0.04f, 0.01f), darkWood);
        GameObject wlGo = new GameObject("WindowLight");
        wlGo.transform.SetParent(s, false);
        wlGo.transform.localPosition = new Vector3(-2.4f, 1.5f, -1.1f);
        Light windowLight = wlGo.AddComponent<Light>();
        windowLight.type = LightType.Point; windowLight.color = new Color(1f, 0.66f, 0.34f); windowLight.range = 6.5f; windowLight.intensity = 2.2f; windowLight.shadows = LightShadows.None;

        // Cold moonlight on the snow, so anything standing out in the yard shows as a black shape against it.
        GameObject moonGo = new GameObject("MoonOnSnow");
        moonGo.transform.SetParent(s, false);
        moonGo.transform.localPosition = new Vector3(1.5f, 6.5f, -7f);
        Light moon = moonGo.AddComponent<Light>();
        moon.type = LightType.Point; moon.color = new Color(0.62f, 0.72f, 0.9f); moon.range = 22f; moon.intensity = 14f; moon.shadows = LightShadows.None;

        // A low fence line across the yard, and the dark beyond.
        for (int i = 0; i < 9; i++)
        {
            float x = -6f + i * 1.5f;
            if (Mathf.Abs(x - 0.75f) < 1f) continue;   // the gate gap on the path
            Prim(PrimitiveType.Cube, "FencePost" + i, s, new Vector3(x, 0.5f, -6.5f), new Vector3(0f, 0f, Random.Range(-6f, 6f)), new Vector3(0.09f, 1f, 0.09f), darkWood);
        }
        Prim(PrimitiveType.Cube, "FenceRail", s, new Vector3(-3f, 0.8f, -6.5f), Vector3.zero, new Vector3(6f, 0.05f, 0.04f), darkWood);
        Prim(PrimitiveType.Cube, "FenceRail2", s, new Vector3(4f, 0.8f, -6.5f), Vector3.zero, new Vector3(4f, 0.05f, 0.04f), darkWood);

        // Marks.
        Transform markInside = Mark(s, "Mark_Inside", new Vector3(0f, 0f, 1.3f));
        Transform markDoor = Mark(s, "Mark_Door", new Vector3(0f, 0f, -0.85f));
        Transform markOut = Mark(s, "Mark_Out", new Vector3(5.5f, 0f, -6.8f));
        Transform markFar = Mark(s, "Mark_Far", new Vector3(2.9f, 0f, -3.7f));
        Transform markMid = Mark(s, "Mark_Mid", new Vector3(1.5f, 0f, -2.2f));
        Transform markLens = Mark(s, "Mark_Lens", new Vector3(0.75f, 0f, -8.05f));

        // Camera: up by the yard gate, looking down at the door, like the old footage it pretends to be.
        GameObject camGo = new GameObject("FeedCamera");
        camGo.transform.SetParent(s, false);
        camGo.transform.localPosition = new Vector3(0.8f, 2.35f, -9.2f);
        camGo.transform.rotation = Quaternion.LookRotation(s.TransformPoint(new Vector3(0.5f, 1.05f, 0f)) - camGo.transform.position);
        Camera cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 48f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 30f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.035f, 0.04f, 0.05f);
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.enabled = false;
        UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        data.antialiasing = AntialiasingMode.None;

        // Burned-in timestamp, bottom right.
        GameObject stampGo = new GameObject("Timestamp");
        stampGo.transform.SetParent(camGo.transform, false);
        stampGo.transform.localPosition = new Vector3(0.33f, -0.235f, 0.6f);
        TextMeshPro stamp = stampGo.AddComponent<TextMeshPro>();
        stamp.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Zemheri_Body_SDF.asset");
        stamp.fontSize = 0.3f;
        stamp.alignment = TextAlignmentOptions.BottomRight;
        stamp.color = new Color(1f, 1f, 1f, 0.9f);
        stamp.rectTransform.sizeDelta = new Vector2(0.5f, 0.08f);
        stamp.rectTransform.pivot = new Vector2(1f, 0f);
        stamp.text = "14.01.1985  03:00";

        // Snow falling across the picture.
        SnowFall(camGo.transform);

        // Actors.
        RuntimeAnimatorController villager = VillagerController();
        Transform husrev = Holder(s, "Husrev", markInside.localPosition);
        Animator husrevAnim = GraveDiggerBuilder.BuildVillager(husrev, villager, 0.95f);
        Light lantern = Lantern(husrev, husrevAnim.transform);
        Transform yusuf = Holder(s, "Yusuf", markInside.localPosition);
        Animator yusufAnim = GraveDiggerBuilder.BuildVillager(yusuf, villager, 0.9f);
        Transform thing = Holder(s, "Thing", markFar.localPosition);
        if (MonsterBuilder.Available) MonsterBuilder.Attach(thing, false, 2.15f);
        foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.allowOcclusionWhenDynamic = false;
        }
        husrev.gameObject.SetActive(false);
        yusuf.gameObject.SetActive(false);
        thing.gameObject.SetActive(false);

        TVFeedDirector director = root.AddComponent<TVFeedDirector>();
        GameObject setContent = new GameObject("Content");
        setContent.transform.SetParent(s, false);
        for (int i = s.childCount - 1; i >= 0; i--)
        {
            Transform child = s.GetChild(i);
            if (child != setContent.transform) child.SetParent(setContent.transform, true);
        }

        SerializedObject so = new SerializedObject(director);
        so.FindProperty("_set").objectReferenceValue = setContent;
        so.FindProperty("_cam").objectReferenceValue = cam;
        so.FindProperty("_stamp").objectReferenceValue = stamp;
        so.FindProperty("_husrev").objectReferenceValue = husrev;
        so.FindProperty("_husrevAnim").objectReferenceValue = husrevAnim;
        so.FindProperty("_lantern").objectReferenceValue = lantern;
        so.FindProperty("_yusuf").objectReferenceValue = yusuf;
        so.FindProperty("_yusufAnim").objectReferenceValue = yusufAnim;
        so.FindProperty("_thing").objectReferenceValue = thing;
        so.FindProperty("_markInside").objectReferenceValue = markInside;
        so.FindProperty("_markDoor").objectReferenceValue = markDoor;
        so.FindProperty("_markOut").objectReferenceValue = markOut;
        so.FindProperty("_markFar").objectReferenceValue = markFar;
        so.FindProperty("_markMid").objectReferenceValue = markMid;
        so.FindProperty("_markLens").objectReferenceValue = markLens;
        so.FindProperty("_doorLeaf").objectReferenceValue = hinge.transform;
        so.FindProperty("_windowLight").objectReferenceValue = windowLight;
        so.FindProperty("_windowGlass").objectReferenceValue = glass.GetComponent<Renderer>();
        GameObject realDoor = GameObject.Find("Door_Front");
        so.FindProperty("_realDoor").objectReferenceValue = realDoor != null ? realDoor.transform : null;
        so.FindProperty("_knock").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "door_knock_wood.wav");
        so.ApplyModifiedPropertiesWithoutUndo();
        setContent.SetActive(false);
        return director;
    }

    private static RuntimeAnimatorController VillagerController()
    {
        AnimationClip idle = GraveDiggerBuilder.LibraryClip(false, "Idle_Loop", "TVVillager_Idle", true);
        AnimationClip walk = GraveDiggerBuilder.LibraryClip(false, "|Walk_Loop", "TVVillager_Walk", true);
        AnimationClip jog = GraveDiggerBuilder.LibraryClip(false, "Jog_Fwd_Loop", "TVVillager_Jog", true);
        const string path = "Assets/_Project/Animation/TVVillager.controller";
        AssetDatabase.DeleteAsset(path);
        var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(path);
        var sm = ctrl.layers[0].stateMachine;
        var sIdle = sm.AddState("Idle"); sIdle.motion = idle; sIdle.speed = 0.8f;
        var sWalk = sm.AddState("Walk"); sWalk.motion = walk; sWalk.speed = 0.85f;
        var sJog = sm.AddState("Jog"); sJog.motion = jog; sJog.speed = 1f;
        sm.defaultState = sIdle;
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        return ctrl;
    }

    private static Light Lantern(Transform holder, Transform man)
    {
        Transform hand = null;
        foreach (Transform b in man.GetComponentsInChildren<Transform>(true)) if (b.name == "hand_r") { hand = b; break; }
        Material iron = Mat("GraveDigger_Iron", new Color(0.09f, 0.09f, 0.1f), 0.45f);
        Material glow = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "GraveDigger_LanternGlow.mat") ?? Mat("TVSet_LanternGlow", new Color(1f, 0.62f, 0.25f), 0.5f, unlit: true);
        GameObject lantern = new GameObject("Lantern");
        lantern.transform.SetParent(holder, false);
        Vector3 at = hand != null ? hand.position : holder.position + holder.right * 0.3f + Vector3.up * 0.85f;
        lantern.transform.position = at - Vector3.up * 0.2f;
        Prim(PrimitiveType.Cube, "Base", lantern.transform, new Vector3(0f, 0f, 0f), Vector3.zero, new Vector3(0.12f, 0.06f, 0.12f), iron);
        Prim(PrimitiveType.Sphere, "Glass", lantern.transform, new Vector3(0f, 0.1f, 0f), Vector3.zero, new Vector3(0.1f, 0.14f, 0.1f), glow);
        Prim(PrimitiveType.Cube, "Cap", lantern.transform, new Vector3(0f, 0.19f, 0f), Vector3.zero, new Vector3(0.1f, 0.03f, 0.1f), iron);
        if (hand != null) lantern.transform.SetParent(hand, true);
        GameObject lightGo = new GameObject("LanternLight");
        lightGo.transform.SetParent(lantern.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
        Light l = lightGo.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.64f, 0.3f); l.range = 6f; l.intensity = 2.6f; l.shadows = LightShadows.None;
        l.enabled = false;
        return l;
    }

    private static ParticleSystem SnowFall(Transform cam)
    {
        GameObject go = new GameObject("SnowFall");
        go.transform.SetParent(cam, false);
        go.transform.localPosition = new Vector3(0f, 2.5f, 5f);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = 4f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
        main.maxParticles = 900;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.06f;
        var emission = ps.emission;
        emission.rateOverTime = 150f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(12f, 0.2f, 10f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
        vel.y = new ParticleSystem.MinMaxCurve(-1.2f, -0.6f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.4f;
        noise.frequency = 0.6f;
        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        Material m = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "TVSet_SnowFlake.mat");
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "TVSet_SnowFlake" };
            AssetDatabase.CreateAsset(m, MatDir + "TVSet_SnowFlake.mat");
        }
        m.SetColor("_BaseColor", new Color(0.85f, 0.88f, 0.92f, 1f));
        EditorUtility.SetDirty(m);
        pr.sharedMaterial = m;
        return ps;
    }

    // ------------------------------------------------------------------ helpers

    private static Material SceneMaterial(string objectName)
    {
        GameObject g = GameObject.Find(objectName);
        Renderer r = g != null ? g.GetComponent<Renderer>() : null;
        return r != null ? r.sharedMaterial : null;
    }

    private static Transform Holder(Transform parent, string name, Vector3 localPos)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        return g.transform;
    }

    private static Transform Mark(Transform parent, string name, Vector3 localPos) => Holder(parent, name, localPos);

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

    // A box whose texture keeps its size on every face, the grain running along the longer side.
    private static void WoodBox(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        GameObject g = Prim(PrimitiveType.Cube, name, parent, pos, Vector3.zero, size, mat);
        g.GetComponent<MeshFilter>().sharedMesh = HouseBlockoutBuilder.BoxMesh(size, 1f, true);
        g.transform.localScale = Vector3.one;
    }

    private static Material Mat(string name, Color color, float smoothness, bool unlit = false)
    {
        string path = MatDir + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit")) { name = name };
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        if (!unlit) m.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(m);
        return m;
    }
}
