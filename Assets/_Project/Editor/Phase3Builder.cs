using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only tool for Phase 3 content: barn + cellar annex, night-specific props (combs, kuymak
/// ingredients, notes), puzzle interactables, Night 3/7/11/12 data, grandfather door voice and the
/// night 12 interrogation. Runs at the end of "Player, Props and HUD" (after Phase2Builder).
/// </summary>
public static partial class Phase3Builder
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
        BuildBarnAndCellar(annex.transform, wood, plank, wall, furn, hay);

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

        // ---------- Interrogation (night 12) ----------
        BuildInterrogation(horror, director);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[Zemheri] Phase 3 content built.");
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
}
