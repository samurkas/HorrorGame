using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only tool for Phase 3 content: barn + cellar annex, night-specific props (combs, kuymak
/// ingredients, notes), puzzle interactables, Night 3/7/11/12 data, grandfather door voice and the
/// night 12 interrogation. Runs at the end of "Player, Props and HUD" (after Phase2Builder).
/// </summary>
public static class Phase3Builder
{
    private const string SoDir = "Assets/_Project/ScriptableObjects/";

    private static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);

    [MenuItem("Zemheri/Build/Phase 3 Content")]
    public static void Build()
    {
        foreach (string n in new[] { "Annex", "Night3Props", "Night7Props", "Night11Props", "NoteProps" })
        {
            GameObject old = GameObject.Find(n);
            if (old != null) Object.DestroyImmediate(old);
        }

        NoteReaderUI reader = Object.FindAnyObjectByType<NoteReaderUI>();
        HudMessages hud = Object.FindAnyObjectByType<HudMessages>();
        Stove stove = Object.FindAnyObjectByType<Stove>();
        ScareDirector director = Object.FindAnyObjectByType<ScareDirector>();
        GameObject horror = GameObject.Find("Horror");
        Transform anchorsRoot = horror.transform.Find("Anchors");

        Material wood = HouseBlockoutBuilder.LoadMat("Blockout_Door");
        Material plank = HouseBlockoutBuilder.LoadMat("Blockout_Ceiling");
        Material wall = HouseBlockoutBuilder.LoadMat("Blockout_Wall");
        Material furn = HouseBlockoutBuilder.LoadMat("Blockout_Furniture");
        Material paper = HouseBlockoutBuilder.LoadMat("Blockout_Paper");
        Material combM = HouseBlockoutBuilder.LoadMat("Blockout_Comb");
        Material hay = HouseBlockoutBuilder.Mat("Hay", new Color(0.55f, 0.46f, 0.22f), 0.05f);
        Material copper = HouseBlockoutBuilder.Mat("Pot_Copper", new Color(0.5f, 0.28f, 0.14f), 0.55f);
        Material food = HouseBlockoutBuilder.Mat("Food_Cream", new Color(0.8f, 0.72f, 0.5f), 0.15f);
        Material figureM = HouseBlockoutBuilder.Mat("Figure_Dark", new Color(0.04f, 0.045f, 0.06f), 0.1f);
        figureM.EnableKeyword("_EMISSION");
        figureM.SetColor("_EmissionColor", new Color(0.16f, 0.2f, 0.28f));

        // ---------- Items ----------
        ItemData comb = AssetDatabase.LoadAssetAtPath<ItemData>(SoDir + "Items/Item_WoolComb.asset");
        ItemData flour = HouseBlockoutBuilder.MakeItem("Item_CornFlour", "#item.cornflour", "#item.cornflour.desc");
        ItemData butter = HouseBlockoutBuilder.MakeItem("Item_Butter", "#item.butter", "#item.butter.desc");
        ItemData cheese = HouseBlockoutBuilder.MakeItem("Item_Cheese", "#item.cheese", "#item.cheese.desc");
        ItemData kuymak = HouseBlockoutBuilder.MakeItem("Item_Kuymak", "#item.kuymak", "#item.kuymak.desc");

        // ---------- Notes ----------
        NoteData j2 = HouseBlockoutBuilder.MakeNote("Note_Journal_02", "#note.journal02.title", "#note.journal02.body");
        NoteData j3 = HouseBlockoutBuilder.MakeNote("Note_Journal_03", "#note.journal03.title", "#note.journal03.body");
        NoteData t2 = HouseBlockoutBuilder.MakeNote("Note_TornPage_02", "#note.torn02.title", "#note.torn02.body");
        NoteData t3 = HouseBlockoutBuilder.MakeNote("Note_TornPage_03", "#note.torn03.title", "#note.torn03.body");
        NoteData t4 = HouseBlockoutBuilder.MakeNote("Note_TornPage_04", "#note.torn04.title", "#note.torn04.body");
        NoteData confession = HouseBlockoutBuilder.MakeNote("Note_Confession", "#note.confession.title", "#note.confession.body");
        NoteData photo = HouseBlockoutBuilder.MakeNote("Note_Photo", "#note.photo.title", "#note.photo.body");
        NoteData record = HouseBlockoutBuilder.MakeNote("Note_Record", "#note.record.title", "#note.record.body");
        AssetDatabase.SaveAssets();

        // ---------- Barn + cellar annex ----------
        GameObject annex = new GameObject("Annex");
        Transform a = annex.transform;
        BuildBarnAndCellar(a, wood, plank, wall, furn, hay);

        // Existing pantry comb only exists on night 3 (one of four).
        GameObject pantryComb = GameObject.Find("Pickup_WoolComb");
        if (pantryComb != null) Only(pantryComb, 3, 3);

        // ---------- Night 3: combs + chest ----------
        GameObject n3 = new GameObject("Night3Props");
        Pickup("Pickup_Comb_Barn1", comb, new Vector3(8.6f, 0.55f, -3.6f), new Vector3(0.25f, 0.03f, 0.08f), combM, n3.transform, 3, 3);
        Pickup("Pickup_Comb_Barn2", comb, new Vector3(7.0f, 0.62f, -1.2f), new Vector3(0.25f, 0.03f, 0.08f), combM, n3.transform, 3, 3);
        Pickup("Pickup_Comb_Bedroom", comb, new Vector3(3.8f, 0.04f, 10.6f), new Vector3(0.25f, 0.03f, 0.08f), combM, n3.transform, 3, 3);

        while (GameObject.Find("CombChest") != null) Object.DestroyImmediate(GameObject.Find("CombChest"));   // earlier builds left duplicates
        GameObject chest = new GameObject("CombChest");
        chest.transform.position = new Vector3(10.5f, 0f, 4.5f);
        HouseBlockoutBuilder.Box("Body", new Vector3(0f, 0.25f, 0f), new Vector3(0.9f, 0.5f, 0.5f), furn, chest.transform);
        HouseBlockoutBuilder.Box("Band1", new Vector3(-0.25f, 0.26f, 0f), new Vector3(0.06f, 0.52f, 0.52f), combM, chest.transform);
        HouseBlockoutBuilder.Box("Band2", new Vector3(0.25f, 0.26f, 0f), new Vector3(0.06f, 0.52f, 0.52f), combM, chest.transform);
        HouseBlockoutBuilder.Box("Lid", new Vector3(0f, 0.53f, 0f), new Vector3(0.92f, 0.06f, 0.52f), furn, chest.transform);
        chest.AddComponent<NightOnly>(); P(chest.GetComponent<NightOnly>(), "_fromNight", 3);
        GameObject chestTrigger = HouseBlockoutBuilder.Box("DepositTrigger", new Vector3(0f, 0.9f, 0f), new Vector3(0.9f, 0.6f, 0.5f), furn, chest.transform);
        chestTrigger.GetComponent<MeshRenderer>().enabled = false;
        ItemDeposit combDeposit = chestTrigger.AddComponent<ItemDeposit>();
        P(combDeposit, "_item", comb); P(combDeposit, "_required", 4); P(combDeposit, "_flagId", "combs_locked"); P(combDeposit, "_hud", hud);
        P(combDeposit, "_prompt", "#ui.combs_prompt"); P(combDeposit, "_needMessage", "#ui.combs_need");
        P(combDeposit, "_progressMessage", "#ui.combs_progress"); P(combDeposit, "_doneMessage", "#ui.combs_done");
        Only(chestTrigger, 3, 3);

        // ---------- Night 7: kuymak ----------
        GameObject n7 = new GameObject("Night7Props");
        Pickup("Pickup_CornFlour", flour, new Vector3(8.2f, 1.46f, 8.3f), new Vector3(0.18f, 0.24f, 0.14f), food, n7.transform, 7, 7);
        Pickup("Pickup_Butter", butter, new Vector3(8.2f, 0.85f, 8.0f), new Vector3(0.14f, 0.07f, 0.1f), food, n7.transform, 7, 7);
        Pickup("Pickup_Cheese", cheese, new Vector3(8.2f, 1.45f, 9.8f), new Vector3(0.18f, 0.1f, 0.14f), food, n7.transform, 7, 7);

        GameObject pot = HouseBlockoutBuilder.Box("KuymakPot", new Vector3(0.55f, 0.92f, 2.5f), new Vector3(0.34f, 0.24f, 0.34f), copper, n7.transform);
        CookingPot cookingPot = pot.AddComponent<CookingPot>();
        P(cookingPot, "_stove", stove); P(cookingPot, "_hud", hud); P(cookingPot, "_result", kuymak);
        SerializedObject potSo = new SerializedObject(cookingPot);
        SerializedProperty ing = potSo.FindProperty("_ingredients");
        ing.arraySize = 3;
        ing.GetArrayElementAtIndex(0).objectReferenceValue = flour;
        ing.GetArrayElementAtIndex(1).objectReferenceValue = butter;
        ing.GetArrayElementAtIndex(2).objectReferenceValue = cheese;
        potSo.ApplyModifiedProperties();

        GameObject bowl = HouseBlockoutBuilder.Box("Doorstep_Bowl", new Vector3(3f, 0.05f, 0.55f), new Vector3(0.3f, 0.1f, 0.3f), copper, n7.transform);
        ItemDeposit bowlDeposit = bowl.AddComponent<ItemDeposit>();
        P(bowlDeposit, "_item", kuymak); P(bowlDeposit, "_required", 1); P(bowlDeposit, "_flagId", "kuymak_left"); P(bowlDeposit, "_hud", hud);
        P(bowlDeposit, "_prompt", "#ui.kuymak_prompt"); P(bowlDeposit, "_needMessage", "#ui.kuymak_need"); P(bowlDeposit, "_doneMessage", "#ui.kuymak_done");
        Only(bowl, 7, 7);
        Only(pot, 7, 7);

        // ---------- Notes spread over the nights ----------
        GameObject notes = new GameObject("NoteProps");
        NoteProp("Note_Journal_02", j2, "", new Vector3(2.4f, 0.73f, 10.55f), paper, notes.transform, reader, 3, 0);
        NoteProp("Note_Journal_03", j3, "", new Vector3(9.4f, 0.815f, 2.25f), paper, notes.transform, reader, 7, 0);
        NoteProp("Note_Torn_02", t2, "", new Vector3(11.2f, 0.53f, 8.8f), paper, notes.transform, reader, 7, 0);
        NoteProp("Note_Torn_03", t3, "", new Vector3(2.4f, 0.73f, 10.2f), paper, notes.transform, reader, 7, 0);
        NoteProp("Note_Torn_04", t4, "", new Vector3(8.2f, 0.84f, 10.2f), paper, notes.transform, reader, 7, 0);

        GameObject n11 = new GameObject("Night11Props");
        GameObject crate = HouseBlockoutBuilder.Box("Crate_Yusuf", new Vector3(8.0f, 0.2f - 2.7f, -3.8f), new Vector3(0.9f, 0.4f, 0.6f), furn, n11.transform);
        Only(crate, 11, 0);
        NoteProp("Note_Confession", confession, "clue_name", new Vector3(7.8f, 0.42f - 2.7f, -3.8f), paper, n11.transform, reader, 11, 0);
        NoteProp("Note_Photo", photo, "clue_from", new Vector3(8.1f, 0.42f - 2.7f, -3.7f), paper, n11.transform, reader, 11, 0);
        NoteProp("Note_Record", record, "clue_to", new Vector3(8.4f, 0.42f - 2.7f, -3.9f), paper, n11.transform, reader, 11, 0);
        GameObject coat = HouseBlockoutBuilder.Box("Yusuf_Coat", new Vector3(10.0f, 0.1f - 2.7f, -1.2f), new Vector3(0.5f, 0.2f, 0.4f), figureM, n11.transform);
        Only(coat, 11, 0);
        GameObject cellarLamp = new GameObject("CellarLamp");
        cellarLamp.transform.SetParent(n11.transform, false);
        cellarLamp.transform.position = new Vector3(9f, -1.3f, -2.5f);
        Light cl = cellarLamp.AddComponent<Light>();
        cl.type = LightType.Point; cl.color = new Color(1f, 0.6f, 0.3f); cl.intensity = 1.3f; cl.range = 6.5f; cl.shadows = LightShadows.None;
        Only(cellarLamp, 11, 0);

        // ---------- Anchors / doors / figures ----------
        Transform aBarn = Anchor(anchorsRoot, "Barn", new Vector3(9f, 1.2f, -2.5f));
        Transform aCellar = Anchor(anchorsRoot, "Cellar", new Vector3(9f, -1.4f, -2.5f));
        GameObject figWindow = BuildFigure("Figure_Window", anchorsRoot, new Vector3(4.8f, 0f, -0.9f), 0f, figureM);
        GameObject figDoor = BuildFigure("Figure_Door", anchorsRoot, new Vector3(3f, 0f, -0.7f), 0f, figureM);
        GameObject figBehind = BuildFigure("Figure_Behind", anchorsRoot, new Vector3(0f, -50f, 0f), 0f, figureM);
        figWindow.SetActive(false); figDoor.SetActive(false);
        figBehind.SetActive(false);

        AppendIds(director, "_anchors", "Target", new[] { "Barn", "Cellar", "Figure_Window", "Figure_Door", "Figure_Behind" },
            new Object[] { aBarn, aCellar, figWindow.transform, figDoor.transform, figBehind.transform });
        AppendIds(director, "_doors", "Door", new[] { "Door_Barn" }, new Object[] { GameObject.Find("Door_Barn").GetComponent<Door>() });

        // ---------- Door voice: grandfather ----------
        DoorVoiceData grand = BuildGrandfatherVoice();

        // ---------- Scare events + nights ----------
        BuildNights(grand);

        P(horror.GetComponent<NightManager>(), "_ending", horror.GetComponent<EndingController>());

        // ---------- Interrogation (night 12) ----------
        BuildInterrogation(horror, director);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[Zemheri] Phase 3 content built.");
    }

    // ---------- Geometry ----------

    private static void BuildBarnAndCellar(Transform a, Material wood, Material plank, Material wall, Material furn, Material hay)
    {
        GameObject g = a.gameObject;
        // Barn shell: x 6..12, z -5..0 (south of the kitchen). Door_Barn is in the front wall at x = 11.
        HouseBlockoutBuilder.Wall(g, true, -5f, 6f, 12f, new float[0], wood);
        HouseBlockoutBuilder.Wall(g, false, 6f, -5f, 0f, new float[0], wood);
        HouseBlockoutBuilder.Wall(g, false, 12f, -5f, 0f, new float[0], wood);
        HouseBlockoutBuilder.Box("Barn_Ceiling", new Vector3(9f, 2.7f, -2.5f), new Vector3(6.4f, 0.2f, 5.4f), plank, a).isStatic = true;

        // Barn floor slab with a 1.3 x 4 m opening (x 10.4..11.7, z -4.8..-0.8) for the cellar ramp.
        HouseBlockoutBuilder.Box("Barn_Floor_A", new Vector3(8.2f, -0.1f, -2.5f), new Vector3(4.4f, 0.2f, 5.2f), plank, a);
        HouseBlockoutBuilder.Box("Barn_Floor_B", new Vector3(11.9f, -0.1f, -2.5f), new Vector3(0.4f, 0.2f, 5.2f), plank, a);
        HouseBlockoutBuilder.Box("Barn_Floor_C", new Vector3(11.05f, -0.1f, -0.4f), new Vector3(1.3f, 0.2f, 0.8f), plank, a);
        HouseBlockoutBuilder.Box("Barn_Floor_D", new Vector3(11.05f, -0.1f, -4.9f), new Vector3(1.3f, 0.2f, 0.2f), plank, a);

        // Cellar: floor at y -2.7, earth/stone walls, a ramp down.
        HouseBlockoutBuilder.Box("Cellar_Floor", new Vector3(9f, -2.8f, -2.5f), new Vector3(6.4f, 0.2f, 5.4f), plank, a);
        HouseBlockoutBuilder.Box("Cellar_WallW", new Vector3(6f, -1.4f, -2.5f), new Vector3(0.2f, 2.6f, 5.2f), wall, a);
        HouseBlockoutBuilder.Box("Cellar_WallE", new Vector3(12f, -1.4f, -2.5f), new Vector3(0.2f, 2.6f, 5.2f), wall, a);
        HouseBlockoutBuilder.Box("Cellar_WallS", new Vector3(9f, -1.4f, -5f), new Vector3(6.2f, 2.6f, 0.2f), wall, a);
        HouseBlockoutBuilder.Box("Cellar_WallN", new Vector3(9f, -1.4f, 0f), new Vector3(6.2f, 2.6f, 0.2f), wall, a);
        GameObject ramp = HouseBlockoutBuilder.Box("Cellar_Ramp", new Vector3(11.05f, -1.433f, -2.744f), new Vector3(1.3f, 0.2f, 4.83f), plank, a);
        ramp.transform.localEulerAngles = new Vector3(-34f, 0f, 0f);

        // Boards covering the opening until night 11 ("the trapdoor is open").
        GameObject lid = HouseBlockoutBuilder.Box("Cellar_Boards", new Vector3(11.05f, 0.03f, -2.8f), new Vector3(1.3f, 0.06f, 4.0f), wood, a);
        Only(lid, 0, 10);

        // Barn furnishing.
        HouseBlockoutBuilder.Box("Hay_1", new Vector3(7.0f, 0.3f, -1.0f), new Vector3(1.4f, 0.6f, 0.8f), hay, a);
        HouseBlockoutBuilder.Box("Hay_2", new Vector3(6.8f, 0.3f, -2.2f), new Vector3(1.0f, 0.6f, 0.8f), hay, a);
        HouseBlockoutBuilder.Box("Hay_3", new Vector3(7.2f, 0.9f, -1.2f), new Vector3(1.0f, 0.6f, 0.7f), hay, a);
        HouseBlockoutBuilder.Box("Trough", new Vector3(8.6f, 0.25f, -3.8f), new Vector3(1.6f, 0.5f, 0.5f), furn, a);
        HouseBlockoutBuilder.Box("Stall_Divider", new Vector3(8.5f, 0.6f, -2.6f), new Vector3(0.1f, 1.2f, 2.0f), furn, a);
        HouseBlockoutBuilder.Box("Barn_Bench", new Vector3(9.8f, 0.4f, -4.5f), new Vector3(1.4f, 0.1f, 0.4f), furn, a);
        HouseBlockoutBuilder.Box("Barn_Crate", new Vector3(10.0f, 0.25f, -1.0f), new Vector3(0.6f, 0.5f, 0.6f), furn, a);
        GameObject lamp = new GameObject("Barn_Lamp");
        lamp.transform.SetParent(a, false);
        lamp.transform.position = new Vector3(9f, 1.7f, -2.5f);
        Light l = lamp.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.62f, 0.3f); l.intensity = 0.9f; l.range = 6f; l.shadows = LightShadows.None;
    }

    public static GameObject BuildFigure(string name, Transform parent, Vector3 pos, float yaw, Material mat, bool running = false)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        root.transform.eulerAngles = new Vector3(0f, yaw, 0f);
        if (MonsterBuilder.Available)
        {
            MonsterBuilder.Attach(root.transform, running, 2.05f);
            return root;
        }
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Karakoncolos.fbx");
        if (model != null)
        {
            // Blender model faces -Z, so the child is turned: the root's +Z is the creature's front.
            GameObject m = (GameObject)PrefabUtility.InstantiatePrefab(model);
            m.name = "Karakoncolos";
            m.transform.SetParent(root.transform, false);
            m.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            m.transform.localScale = Vector3.one * 0.85f;
            foreach (Renderer r in m.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            return root;
        }
        // Tall, hunched, with arms that hang too far. Deliberately crude: it is seen for a second.
        Part(root.transform, "Legs", new Vector3(0f, 0.55f, 0f), new Vector3(0.38f, 1.1f, 0.22f), mat);
        Part(root.transform, "Torso", new Vector3(0f, 1.45f, 0.08f), new Vector3(0.5f, 0.85f, 0.3f), mat, new Vector3(12f, 0f, 0f));
        Part(root.transform, "Head", new Vector3(0f, 2.0f, 0.25f), new Vector3(0.26f, 0.32f, 0.26f), mat);
        Part(root.transform, "ArmL", new Vector3(-0.38f, 1.05f, 0.18f), new Vector3(0.1f, 1.4f, 0.1f), mat);
        Part(root.transform, "ArmR", new Vector3(0.38f, 1.05f, 0.18f), new Vector3(0.1f, 1.4f, 0.1f), mat);
        return root;
    }

    private static void Part(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, Vector3? euler = null)
    {
        GameObject p = HouseBlockoutBuilder.Box(name, pos, size, mat, parent);
        Object.DestroyImmediate(p.GetComponent<BoxCollider>());   // visual only: never blocks the player
        if (euler.HasValue) p.transform.localEulerAngles = euler.Value;
    }

    // ---------- Props helpers ----------

    private static GameObject Pickup(string name, ItemData item, Vector3 pos, Vector3 size, Material mat, Transform parent, int from, int to)
    {
        GameObject g = HouseBlockoutBuilder.Box(name, pos, size, mat, parent);
        P(g.AddComponent<PickupItem>(), "_item", item);
        Only(g, from, to);
        return g;
    }

    private static void NoteProp(string name, NoteData note, string flag, Vector3 pos, Material paper, Transform parent, NoteReaderUI reader, int from, int to)
    {
        GameObject g = HouseBlockoutBuilder.Box(name, pos, new Vector3(0.3f, 0.02f, 0.2f), paper, parent);
        NoteInteractable ni = g.AddComponent<NoteInteractable>();
        P(ni, "_note", note); P(ni, "_reader", reader); P(ni, "_flagOnRead", flag);
        Only(g, from, to);
    }

    private static void Only(GameObject g, int from, int to)
    {
        NightOnly n = g.GetComponent<NightOnly>() ?? g.AddComponent<NightOnly>();
        P(n, "_fromNight", from);
        P(n, "_toNight", to);
    }

    private static Transform Anchor(Transform parent, string id, Vector3 pos)
    {
        GameObject g = new GameObject(id);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        return g.transform;
    }

    private static void AppendIds(Object target, string listProp, string objField, string[] ids, Object[] objects)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty arr = so.FindProperty(listProp);
        int start = arr.arraySize;
        arr.arraySize = start + ids.Length;
        for (int i = 0; i < ids.Length; i++)
        {
            SerializedProperty e = arr.GetArrayElementAtIndex(start + i);
            e.FindPropertyRelative("Id").stringValue = ids[i];
            e.FindPropertyRelative(objField).objectReferenceValue = objects[i];
        }
        so.ApplyModifiedProperties();
    }

    // ---------- Data ----------

    private static DoorVoiceData BuildGrandfatherVoice()
    {
        DoorVoiceData v = Phase2Builder.LoadOrCreate<DoorVoiceData>(SoDir + "Voices/DoorVoice_Grandfather_N07.asset");
        SerializedObject so = new SerializedObject(v);
        so.FindProperty("_speaker").stringValue = "#speaker.grandfather";
        so.FindProperty("_knockCount").intValue = 4;
        so.FindProperty("_patienceSeconds").floatValue = 9f;
        string[] ids = { "N07_DOOR_GRANDFATHER_01", "N07_DOOR_GRANDFATHER_02", "N07_DOOR_GRANDFATHER_03" };
        SerializedProperty lines = so.FindProperty("_lines");
        lines.arraySize = ids.Length;
        for (int i = 0; i < ids.Length; i++)
        {
            SerializedProperty l = lines.GetArrayElementAtIndex(i);
            l.FindPropertyRelative("Id").stringValue = ids[i];
            l.FindPropertyRelative("Text").stringValue = "#voice." + ids[i];
            l.FindPropertyRelative("FallbackSeconds").floatValue = 3.6f;
            l.FindPropertyRelative("PauseAfter").floatValue = 2.4f;
            l.FindPropertyRelative("Clip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Voice/tr/" + ids[i] + ".mp3");
        }
        so.FindProperty("_fearOnAnswer").floatValue = 0.7f;
        so.FindProperty("_fearSeconds").floatValue = 45f;
        so.FindProperty("_answeredSubtitle").stringValue = "#sys.answered";
        so.FindProperty("_endingTitle").stringValue = "#end.door.title";
        so.FindProperty("_endingBody").stringValue = "#end.door.body";
        so.FindProperty("_resolvedSubtitle").stringValue = "#sys.resolved";
        so.ApplyModifiedProperties();

        ScareEventData after = Phase2Builder.MakeScare("N07_AFTER_ANSWER", ScareTrigger.Manual, 0f, "", StoveCondition.Any, true, true,
            Phase2Builder.A(ScareActionType.DoorSlam, 0.8f, "Door_Grandfather", ProceduralSound.Thump, 1f),
            Phase2Builder.A(ScareActionType.LightsOut, 0.3f, "Grandfather", ProceduralSound.None, 1f, 10f),
            Phase2Builder.A(ScareActionType.PlaySound, 0.9f, "Kitchen", ProceduralSound.Thump, 0.9f));
        SerializedObject so2 = new SerializedObject(v);
        so2.FindProperty("_onAnswer").objectReferenceValue = after;
        so2.ApplyModifiedProperties();
        EditorUtility.SetDirty(v);
        return v;
    }

    private static void BuildNights(DoorVoiceData grand)
    {
        Phase2Builder.Act A(ScareActionType t, float d, string anchor, ProceduralSound ph, float vol, float dur = 3f, float intensity = 0.5f, string text = "", DoorVoiceData voice = null)
            => Phase2Builder.A(t, d, anchor, ph, vol, dur, intensity, text, voice);
        ScareEventData M(string id, float time, StoveCondition cond, bool jump, params Phase2Builder.Act[] acts)
            => Phase2Builder.MakeScare(id, ScareTrigger.NightTime, time, "", cond, true, jump, acts);

        // Night 3: combs
        ScareEventData[] n3 =
        {
            M("N03_COMB_SCRAPE", 60f, StoveCondition.Any, false,
                A(ScareActionType.PlaySound, 0f, "Ceiling_Living", ProceduralSound.Scratch, 0.9f),
                A(ScareActionType.Subtitle, 0.6f, "", ProceduralSound.None, 1f, 4.5f, 0.5f, "#sys.n03_comb")),
            M("N03_BABY", 135f, StoveCondition.Any, false,
                A(ScareActionType.PlaySound, 0f, "Barn", ProceduralSound.BabyCry, 0.8f),
                A(ScareActionType.Subtitle, 1.5f, "", ProceduralSound.None, 1f, 5f, 0.5f, "#sys.baby")),
            M("N03_BARN_THUMP", 110f, StoveCondition.Any, false,
                A(ScareActionType.PlaySound, 0f, "Barn", ProceduralSound.Thump, 0.9f)),
            M("N03_FLICKER", 150f, StoveCondition.Any, false,
                A(ScareActionType.FlickerFlashlight, 0f, "", ProceduralSound.None, 1f, 4f, 0.8f),
                A(ScareActionType.FlickerLights, 0.4f, "Kitchen", ProceduralSound.None, 1f, 3f)),
            M("N03_WINDOW", 205f, StoveCondition.Any, true,
                A(ScareActionType.Apparition, 0f, "Figure_Window", ProceduralSound.None, 1f, 1.1f),
                A(ScareActionType.PlaySound, 0f, "Door_Front", ProceduralSound.Thump, 0.8f),
                A(ScareActionType.Tremble, 0.2f, "", ProceduralSound.None, 1f, 8f, 0.6f)),
            M("N03_KNOCK", 255f, StoveCondition.Out, false,
                A(ScareActionType.Knock, 0f, "Door_Front", ProceduralSound.None, 1f, 0f, 4f))
        };
        ConfigureNight("Night_03", 300f, 2, "#obj.03", new[] { "combs_locked" }, n3);

        // Night 7: power cut + kuymak + grandfather at the door
        ScareEventData[] n7 =
        {
            M("N07_POWER", 6f, StoveCondition.Any, false,
                A(ScareActionType.LightsOut, 0f, "Kitchen", ProceduralSound.None, 1f, 0f),
                A(ScareActionType.Subtitle, 0.4f, "", ProceduralSound.None, 1f, 5f, 0.5f, "#sys.n07_power")),
            M("N07_BABY", 45f, StoveCondition.Any, false,
                A(ScareActionType.PlaySound, 0f, "Ceiling_Living", ProceduralSound.BabyCry, 0.8f)),
            M("N07_CREAK", 80f, StoveCondition.Any, false,
                A(ScareActionType.PlaySound, 0f, "Grandfather", ProceduralSound.Creak, 0.9f)),
            M("N07_GRANDFATHER", 190f, StoveCondition.Any, false,
                A(ScareActionType.StartDoorVoice, 0f, "", ProceduralSound.None, 1f, 0f, 0f, "", grand)),
            M("N07_WINDOW", 300f, StoveCondition.Any, true,
                A(ScareActionType.Apparition, 0f, "Figure_Window", ProceduralSound.None, 1f, 0.9f),
                A(ScareActionType.PlaySound, 0f, "Door_Front", ProceduralSound.Thump, 0.9f),
                A(ScareActionType.Tremble, 0.2f, "", ProceduralSound.None, 1f, 10f, 0.7f)),
            M("N07_BEHIND", 335f, StoveCondition.Any, true,
                A(ScareActionType.AppearBehind, 0f, "Figure_Behind", ProceduralSound.Creak, 1f, 6f, 1.8f)) 
        };
        ConfigureNight("Night_07", 360f, 2, "#obj.07", new[] { "kuymak_left" }, n7);

        // Night 11: cellar
        ScareEventData[] n11 =
        {
            M("N11_TRAPDOOR", 20f, StoveCondition.Any, false,
                A(ScareActionType.PlaySound, 0f, "Cellar", ProceduralSound.Knock, 0.9f),
                A(ScareActionType.Subtitle, 0.4f, "", ProceduralSound.None, 1f, 5f, 0.5f, "#sys.n11_trapdoor")),
            M("N11_BABY", 75f, StoveCondition.Any, false,
                A(ScareActionType.PlaySound, 0f, "Cellar", ProceduralSound.BabyCry, 0.9f),
                A(ScareActionType.Tremble, 0.5f, "", ProceduralSound.None, 1f, 4f, 0.4f)),
            M("N11_STEPS", 130f, StoveCondition.Any, false,
                A(ScareActionType.PlaySound, 0f, "Ceiling_Living", ProceduralSound.Creak, 0.9f)),
            M("N11_FLICKER", 190f, StoveCondition.Any, false,
                A(ScareActionType.FlickerFlashlight, 0f, "", ProceduralSound.None, 1f, 5f, 0.9f),
                A(ScareActionType.LightsOut, 0.5f, "Grandfather", ProceduralSound.None, 1f, 6f)),
            M("N11_WINDOW", 270f, StoveCondition.Any, true,
                A(ScareActionType.Apparition, 0f, "Figure_Window", ProceduralSound.None, 1f, 1.0f),
                A(ScareActionType.Tremble, 0.2f, "", ProceduralSound.None, 1f, 10f, 0.75f)),
            M("N11_TOUCH", 320f, StoveCondition.Any, true,
                A(ScareActionType.Touch, 0f, "Figure_Behind", ProceduralSound.Thump, 0.9f))
        };
        ConfigureNight("Night_11", 360f, 2, "#obj.11", new[] { "clue_name", "clue_from", "clue_to" }, n11);

        // Night 12: the door opens, the questions
        ScareEventData[] n12 =
        {
            M("N12_FLICKER", 30f, StoveCondition.Any, false,
                A(ScareActionType.FlickerFlashlight, 0f, "", ProceduralSound.None, 1f, 5f, 1f),
                A(ScareActionType.FlickerLights, 0.2f, "Kitchen", ProceduralSound.None, 1f, 4f)),
            M("N12_DOOR", 70f, StoveCondition.Any, false,
                A(ScareActionType.Knock, 0f, "Door_Front", ProceduralSound.None, 1f, 0f, 3f),
                A(ScareActionType.Subtitle, 2.5f, "", ProceduralSound.None, 1f, 4f, 0.5f, "#sys.n12_door"),
                A(ScareActionType.OpenDoor, 2.6f, "Door_Front", ProceduralSound.None, 1f),
                A(ScareActionType.LightsOut, 3f, "Kitchen", ProceduralSound.None, 1f, 0f),
                A(ScareActionType.Apparition, 4f, "Figure_Door", ProceduralSound.None, 1f, 900f),
                A(ScareActionType.Tremble, 4f, "", ProceduralSound.None, 1f, 900f, 0.8f),
                A(ScareActionType.StartInterrogation, 6f, "", ProceduralSound.None, 1f))
        };
        ConfigureNight("Night_12", 3600f, 0, "#obj.12", new string[0], n12);
    }

    private static void ConfigureNight(string file, float duration, int jumpBudget, string hint, string[] flags, ScareEventData[] events)
    {
        // Real baby-cry recording (ElevenLabs SFX) replaces the synthesized placeholder on the *_BABY events.
        AudioClip babyCry = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/baby_cry.mp3");
        if (babyCry != null)
        {
            foreach (ScareEventData e in events)
            {
                if (!e.Id.EndsWith("_BABY")) continue;
                SerializedObject eso = new SerializedObject(e);
                eso.FindProperty("_actions").GetArrayElementAtIndex(0).FindPropertyRelative("Clip").objectReferenceValue = babyCry;
                eso.ApplyModifiedProperties();
                EditorUtility.SetDirty(e);
            }
        }
        NightData n = AssetDatabase.LoadAssetAtPath<NightData>(SoDir + "Nights/" + file + ".asset");
        SerializedObject so = new SerializedObject(n);
        so.FindProperty("_durationSeconds").floatValue = duration;
        so.FindProperty("_maxJumpScares").intValue = Mathf.Max(1, jumpBudget);
        so.FindProperty("_objectiveHint").stringValue = hint;
        SerializedProperty f = so.FindProperty("_requiredFlags");
        f.arraySize = flags.Length;
        for (int i = 0; i < flags.Length; i++) f.GetArrayElementAtIndex(i).stringValue = flags[i];
        SerializedProperty ev = so.FindProperty("_events");
        ev.arraySize = events.Length;
        for (int i = 0; i < events.Length; i++) ev.GetArrayElementAtIndex(i).objectReferenceValue = events[i];
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(n);
    }

    private static void BuildInterrogation(GameObject horror, ScareDirector director)
    {
        InterrogationData data = Phase2Builder.LoadOrCreate<InterrogationData>(SoDir + "Interrogation_Night12.asset");
        SerializedObject so = new SerializedObject(data);
        so.FindProperty("_speakerKey").stringValue = "#speaker.karakoncolos";

        (string prompt, (string text, AnswerOutcome outcome, string flag)[] options)[] qs =
        {
            ("#karakoncolos.q1", new[] { ("#answer.q1.deniz", AnswerOutcome.Self, ""), ("#answer.q1.yusuf", AnswerOutcome.Brother, ""), ("#answer.q1.husrev", AnswerOutcome.Correct, "clue_name") }),
            ("#karakoncolos.q2", new[] { ("#answer.q2.istanbul", AnswerOutcome.Wrong, ""), ("#answer.q2.snow", AnswerOutcome.Correct, "clue_from"), ("#answer.q2.house", AnswerOutcome.Wrong, "") }),
            ("#karakoncolos.q3", new[] { ("#answer.q3.stove", AnswerOutcome.Wrong, ""), ("#answer.q3.home", AnswerOutcome.Correct, "clue_to"), ("#answer.q3.nowhere", AnswerOutcome.Wrong, "") })
        };
        SerializedProperty list = so.FindProperty("_questions");
        list.arraySize = qs.Length;
        for (int i = 0; i < qs.Length; i++)
        {
            SerializedProperty q = list.GetArrayElementAtIndex(i);
            q.FindPropertyRelative("PromptKey").stringValue = qs[i].prompt;
            q.FindPropertyRelative("Voice").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Voice/tr/N12_QUESTION_KARAKONCOLOS_0" + (i + 1) + ".mp3");
            SerializedProperty opts = q.FindPropertyRelative("Options");
            opts.arraySize = qs[i].options.Length;
            for (int k = 0; k < qs[i].options.Length; k++)
            {
                SerializedProperty o = opts.GetArrayElementAtIndex(k);
                o.FindPropertyRelative("TextKey").stringValue = qs[i].options[k].text;
                o.FindPropertyRelative("Outcome").enumValueIndex = (int)qs[i].options[k].outcome;
                o.FindPropertyRelative("RequiredFlag").stringValue = qs[i].options[k].flag;
            }
        }
        SetEnding(so, "_good", "#end.good.title", "#end.good.body");
        SetEnding(so, "_self", "#end.deniz.title", "#end.deniz.body");
        SetEnding(so, "_brother", "#end.yusuf.title", "#end.yusuf.body");
        SetEnding(so, "_comb", "#end.comb.title", "#end.comb.body");
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(data);

        // UI panel
        GameObject hudGo = GameObject.Find("HUD");
        GameObject panel = new GameObject("Interrogation");
        panel.transform.SetParent(hudGo.transform, false);
        RectTransform prt = panel.AddComponent<RectTransform>();
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
        UnityEngine.UI.Image dim = Phase2Builder.MakeFullImage(panel.transform, "Dim", new Color(0f, 0f, 0f, 0.82f));
        dim.raycastTarget = false;
        TextMeshProUGUI speaker = Phase2Builder.MakeHudText(panel.transform, "Speaker", 32f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), new Vector2(1200f, 60f));
        speaker.color = new Color(0.7f, 0.8f, 1f, 0.8f);
        TextMeshProUGUI question = Phase2Builder.MakeHudText(panel.transform, "Question", 62f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(1500f, 120f));
        TextMeshProUGUI[] opts3 = new TextMeshProUGUI[3];
        for (int i = 0; i < 3; i++)
            opts3[i] = Phase2Builder.MakeHudText(panel.transform, "Option" + i, 40f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f - 80f * i), new Vector2(1300f, 70f));
        TextMeshProUGUI hint = Phase2Builder.MakeHudText(panel.transform, "Hint", 26f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, -320f), new Vector2(1200f, 50f));
        hint.color = new Color(1f, 1f, 1f, 0.5f);
        panel.SetActive(false);

        InterrogationSystem sys = horror.AddComponent<InterrogationSystem>();
        P(sys, "_data", data);
        P(sys, "_input", GameObject.Find("Player").GetComponent<PlayerInputReader>());
        P(sys, "_director", director);
        P(sys, "_ending", horror.GetComponent<EndingController>());
        P(sys, "_panel", panel); P(sys, "_speaker", speaker); P(sys, "_question", question); P(sys, "_hint", hint);
        SerializedObject sysSo = new SerializedObject(sys);
        SerializedProperty labels = sysSo.FindProperty("_optionLabels");
        labels.arraySize = 3;
        for (int i = 0; i < 3; i++) labels.GetArrayElementAtIndex(i).objectReferenceValue = opts3[i];
        sysSo.ApplyModifiedProperties();
        P(director, "_interrogation", sys);
    }

    private static void SetEnding(SerializedObject so, string field, string title, string body)
    {
        SerializedProperty e = so.FindProperty(field);
        e.FindPropertyRelative("TitleKey").stringValue = title;
        e.FindPropertyRelative("BodyKey").stringValue = body;
    }
}
