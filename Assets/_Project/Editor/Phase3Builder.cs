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
        Physics.SyncTransforms();

        // Single-Chapter Mode: all 4 iron wool combs can be found as soon as the task is given (1 in the pantry, 1 on top of
        // the bedroom cabinet, 1 on the low table in the attic, 1 on the telephone stand in the corridor). The barn opens too
        // late for any of them; the two "Barn" object names are kept because the audit looks them up.
        GameObject n3 = new GameObject("Night3Props");
        // Attic_Crate is built later (AtticBuilder): its top is at 3.36, and this end of it is free of the note and the candle.
        Pickup("Pickup_Comb_Barn1", comb, new Vector3(3.44f, 3.375f, 5.27f), new Vector3(0.25f, 0.03f, 0.08f), combM, n3.transform)
            .transform.localEulerAngles = new Vector3(0f, 98f, 0f);
        // The telephone stand (Phase6Builder, later) is at x 6, z 5.35 with its top at 0.75; the telephone fills x 5.85..6.15.
        Pickup("Pickup_Comb_Barn2", comb, new Vector3(6.215f, 0.765f, 5.37f), new Vector3(0.25f, 0.03f, 0.08f), combM, n3.transform)
            .transform.localEulerAngles = new Vector3(0f, 90f, 0f);
        float bedCabTop = RaySurfaceY(3.55f, 10.40f, 2.2f, 0.95f);
        Pickup("Pickup_Comb_Bedroom", comb, new Vector3(3.55f, bedCabTop + 0.025f, 10.40f), new Vector3(0.25f, 0.03f, 0.08f), combM, n3.transform);

        while (GameObject.Find("CombChest") != null) Object.DestroyImmediate(GameObject.Find("CombChest"));   // earlier builds left duplicates
        GameObject chest = new GameObject("CombChest");
        chest.transform.position = new Vector3(10.75f, 0f, 4.55f);
        GameObject chestBody = HouseBlockoutBuilder.Box("Body", new Vector3(0f, 0.25f, 0f), new Vector3(0.9f, 0.5f, 0.5f), furn, chest.transform);
        HouseBlockoutBuilder.Box("Band1", new Vector3(-0.25f, 0.26f, 0f), new Vector3(0.06f, 0.52f, 0.52f), combM, chest.transform).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("Band2", new Vector3(0.25f, 0.26f, 0f), new Vector3(0.06f, 0.52f, 0.52f), combM, chest.transform).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("Lid", new Vector3(0f, 0.53f, 0f), new Vector3(0.92f, 0.06f, 0.52f), furn, chest.transform).GetComponent<Collider>().enabled = false;
        ItemDeposit combDeposit = chestBody.AddComponent<ItemDeposit>();
        P(combDeposit, "_item", comb); P(combDeposit, "_required", 4); P(combDeposit, "_flagId", "combs_locked"); P(combDeposit, "_hud", hud);
        P(combDeposit, "_prompt", "#ui.combs_prompt"); P(combDeposit, "_needMessage", "#ui.combs_need");
        P(combDeposit, "_progressMessage", "#ui.combs_progress"); P(combDeposit, "_doneMessage", "#ui.combs_done");

        // ---------- Kuymak ingredients & pot (aligned cleanly to lowered eye-reachable Shelf_High at y=1.16) ----------
        GameObject n7 = new GameObject("Night7Props");
        Pickup("Pickup_CornFlour", flour, new Vector3(8.08f, 1.315f, 8.95f), new Vector3(0.18f, 0.24f, 0.14f), food, n7.transform);
        Pickup("Pickup_Butter", butter, new Vector3(8.08f, 1.23f, 8.35f), new Vector3(0.14f, 0.07f, 0.1f), food, n7.transform);
        Pickup("Pickup_Cheese", cheese, new Vector3(8.08f, 1.245f, 9.55f), new Vector3(0.18f, 0.1f, 0.14f), food, n7.transform);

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
        P(bowlDeposit, "_setDownSound", (int)Foley.BowlSetDown);
        P(bowlDeposit, "_prompt", "#ui.kuymak_prompt"); P(bowlDeposit, "_needMessage", "#ui.kuymak_need"); P(bowlDeposit, "_doneMessage", "#ui.kuymak_done");

        // ---------- Story notes placed in proper mystery progression order (zero early spoilers in Bedroom!) ----------
        GameObject notes = new GameObject("NoteProps");
        // Comb lore sits inside the locked Pantry beside the first iron comb (not in unlocked Bedroom at minute 1!)
        NoteProp("Note_Journal_02", j2, "", new Vector3(8.08f, 0.855f, 8.65f), paper, notes.transform, reader);
        NoteProp("Note_Journal_03", j3, "", new Vector3(9.25f, 0.815f, 8.65f), paper, notes.transform, reader);
        NoteProp("Note_Torn_02", t2, "", new Vector3(11.35f, 0.555f, 9.15f), paper, notes.transform, reader);
        // Moved Note_Torn_03 into Grandfather's locked room so Yusuf's fate is never spoiled in minute 1!
        NoteProp("Note_Torn_03", t3, "", new Vector3(11.35f, 0.555f, 9.85f), paper, notes.transform, reader);
        float pantryCrateTop = RaySurfaceY(5.55f, 8.85f, 2.0f, 0.42f);
        NoteProp("Note_Torn_04", t4, "", new Vector3(5.55f, pantryCrateTop + 0.015f, 8.85f), paper, notes.transform, reader);

        // Physical preserved pantry jars on the high pantry shelf (matching Doc_PantryJars!)
        Material jarGlass = HouseBlockoutBuilder.Mat("Pantry_JarGlass", new Color(0.42f, 0.34f, 0.20f), 0.72f);
        for (int j = 0; j < 4; j++)
        {
            float jz = 9.78f + j * 0.16f;
            GameObject jar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            jar.name = "Pantry_Jar_" + j;
            jar.transform.SetParent(notes.transform, false);
            // Standing on Shelf_High (top at 1.19), behind the Doc_PantryJars slip that lies in front of them.
            jar.transform.position = new Vector3(8.27f, 1.264f, jz);
            jar.transform.localScale = new Vector3(0.085f, 0.075f, 0.085f);
            jar.GetComponent<MeshRenderer>().sharedMaterial = jarGlass;
            Object.DestroyImmediate(jar.GetComponent<Collider>());
            GameObject lid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lid.name = "Lid";
            lid.transform.SetParent(jar.transform, false);
            lid.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            lid.transform.localScale = new Vector3(1.06f, 0.16f, 1.06f);
            lid.GetComponent<MeshRenderer>().sharedMaterial = wood;
            Object.DestroyImmediate(lid.GetComponent<Collider>());
        }

        // ---------- Cellar truth props, rocking baby cradle, Yusuf's coat & candle (gated physically by Cellar_Boards!) ----------
        GameObject n11 = new GameObject("Night11Props");
        HouseBlockoutBuilder.Box("Crate_Yusuf", new Vector3(7.9f, -2.5f, -3.7f), new Vector3(1.1f, 0.4f, 0.7f), furn, n11.transform);
        NoteProp("Note_Confession", confession, "clue_name", new Vector3(7.55f, -2.285f, -3.70f), paper, n11.transform, reader);
        NoteProp("Note_Photo", photo, "clue_from", new Vector3(7.90f, -2.285f, -3.62f), paper, n11.transform, reader);
        NoteProp("Note_Record", record, "clue_to", new Vector3(8.25f, -2.285f, -3.74f), paper, n11.transform, reader);
        HouseBlockoutBuilder.Box("Cellar_Table", new Vector3(7.2f, -2.3f, -1.6f), new Vector3(0.9f, 0.8f, 0.6f), furn, n11.transform);

        // Interactive folded wool coat of Yusuf (no longer an empty black cube!)
        Material coatMat = HouseBlockoutBuilder.Mat("Yusuf_WoolCoat", new Color(0.14f, 0.12f, 0.11f), 0.08f);
        NoteData coatNote = HouseBlockoutBuilder.MakeNote("Note_YusufCoat", "#note.yusuf_coat.title", "#note.yusuf_coat.body");
        GameObject yCoat = HouseBlockoutBuilder.Box("Yusuf_Coat", new Vector3(10.0f, -2.62f, -1.2f), new Vector3(0.56f, 0.16f, 0.44f), coatMat, n11.transform);
        HouseBlockoutBuilder.Box("Coat_Collar", new Vector3(0f, 0.09f, 0.10f), new Vector3(0.32f, 0.05f, 0.16f), coatMat, yCoat.transform).GetComponent<Collider>().enabled = false;
        NoteInteractable coatNi = yCoat.AddComponent<NoteInteractable>();
        P(coatNi, "_note", coatNote); P(coatNi, "_reader", reader); P(coatNi, "_flagOnRead", "inspected_yusuf_coat");

        // Eerie antique wooden rocking baby cradle (Bebek Beşiği) hidden in the cellar corner!
        BuildWoodenCrib(n11.transform, "Baby_Crib_Cellar", new Vector3(6.85f, -2.70f, -3.85f), 22f, wood, false);

        Material waxMat = HouseBlockoutBuilder.LoadMat("Rug_Cream");
        Material flameMat = HouseBlockoutBuilder.LoadMat("Lamp_Glow");
        GameObject cellarCandle = PlayerAndPropsBuilder.BuildCandle(n11.transform, "Candle_6", new Vector3(6.95f, -1.90f, -1.55f), 0.62f, 3.2f, waxMat, flameMat);

        GameObject cellarLamp = new GameObject("CellarLamp");
        cellarLamp.transform.SetParent(n11.transform, false);
        cellarLamp.transform.position = new Vector3(8.8f, -1.1f, -2.5f);
        Light cl = cellarLamp.AddComponent<Light>();
        cl.type = LightType.Point; cl.color = new Color(0.88f, 0.52f, 0.24f); cl.intensity = 0.30f; cl.range = 3.2f; cl.shadows = LightShadows.None;
        cellarLamp.AddComponent<OilLampFlicker>();

        // ---------- Anchors / doors / figures ----------
        Transform aBarn = Anchor(anchorsRoot, "Barn", new Vector3(9f, 1.2f, -2.5f));
        Transform aCellar = Anchor(anchorsRoot, "Cellar", new Vector3(9f, -1.4f, -2.5f));
        GameObject figWindow = BuildFigure("Figure_Window", anchorsRoot, new Vector3(4.8f, 0f, -0.9f), 0f, figureM);
        GameObject figDoor = BuildFigure("Figure_Door", anchorsRoot, new Vector3(3f, 0f, -0.7f), 0f, figureM);
        GameObject figBehind = BuildFigure("Figure_Behind", anchorsRoot, new Vector3(0f, -50f, 0f), 0f, figureM);
        GameObject figPeeker = BuildFigure("Figure_Peeker", anchorsRoot, new Vector3(0f, -55f, 0f), 0f, figureM);
        figWindow.SetActive(false); figDoor.SetActive(false);
        figBehind.SetActive(false); figPeeker.SetActive(false);

        AppendIds(director, "_anchors", "Target", new[] { "Barn", "Cellar", "Candle_6", "Figure_Window", "Figure_Door", "Figure_Behind", "Figure_Peeker" },
            new Object[] { aBarn, aCellar, cellarCandle.transform, figWindow.transform, figDoor.transform, figBehind.transform, figPeeker.transform });
        AppendIds(director, "_doors", "Door", new[] { "Door_Barn" }, new Object[] { GameObject.Find("Door_Barn").GetComponent<Door>() });

        // ---------- Door voice: grandfather ----------
        DoorVoiceData grand = BuildGrandfatherVoice();

        // ---------- Scare events + nights ----------
        BuildNights(grand);
        WireStoryBeats();

        // ---------- Interrogation (night 12) ----------
        BuildInterrogation(horror, director);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[Zemheri] Phase 3 content built.");
    }

    // ---------- Props helpers ----------

    private static GameObject Pickup(string name, ItemData item, Vector3 pos, Vector3 size, Material mat, Transform parent)
    {
        GameObject g = HouseBlockoutBuilder.Box(name, pos, size, mat, parent);
        P(g.AddComponent<PickupItem>(), "_item", item);
        return g;
    }

    private static void NoteProp(string name, NoteData note, string flag, Vector3 pos, Material paper, Transform parent, NoteReaderUI reader)
    {
        GameObject g = HouseBlockoutBuilder.Box(name, pos, new Vector3(0.28f, 0.018f, 0.19f), paper, parent);
        NoteInteractable ni = g.AddComponent<NoteInteractable>();
        P(ni, "_note", note); P(ni, "_reader", reader); P(ni, "_flagOnRead", flag);
    }

    private static float RaySurfaceY(float x, float z, float startY, float fallbackY)
    {
        if (Physics.Raycast(new Vector3(x, startY, z), Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return fallbackY;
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
