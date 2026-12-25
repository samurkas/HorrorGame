using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the unified Single-Chapter mystery layer:
/// - Case file UI (J) with spoiler-free hints for the clues & 24 Village Cards
/// - All 5 deductive 4-digit CodeLocks:
///     1. Mirror_Cache (1401) in Corridor -> Note_MirrorSecret (cellar code riddle)
///     2. Pantry_Strongbox (0740) in Pantry -> Note_WellKey, Note_YusufNameTag, PhotoPiece1
///     3. Chest_North (1985) in Grandfather's Room -> Note_BehindMirror, Tape3, PhotoPiece2, Drawing, Receipt
///     4. WallClock (0300) in Living Room -> Item_Crowbar, Note_Hour, PhotoPiece4
///     5. Cellar_Lockbox (4085) in Cellar -> Tape5, Pickup_Mitten, Note_RuleFive (read_rule_five)
/// - The item chain between them (MysteryBuilder.Story.cs): Grandfather's key at the yard well, the covered
///   mirror with the barn key and Tape4, and the child in the cellar with the stones over the lockbox.
/// - All clue documents (Note_Calendar1985, Note_WallMarks, Envelope, Ledger, Doctor, MotherLetter,
///   PantryJars, Well, Scratches, GraveMap), 5 cassettes + TapeRecorder, and 4 photo pieces.
/// Runs inside "Player, Props and HUD" via BuildUnscaled(), or standalone via menu (handles HouseScaler).
/// </summary>
public static partial class MysteryBuilder
{
    private const string ItemDir = "Assets/_Project/ScriptableObjects/Items/";
    private static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);

    // Exact 1.0x furniture surfaces in the rebuilt house layout
    private static Vector2 Kitchen => new Vector2(8.9f, 2.15f);
    private static Vector2 LivingTable => new Vector2(4.85f, 4.35f);
    private static Vector2 LivingStool => new Vector2(1.50f, 3.65f);
    private static Vector2 BedroomBed => new Vector2(1.15f, 9.40f);
    private static Vector2 BedroomStand => new Vector2(2.25f, 10.45f);
    private static Vector2 BedroomCab => new Vector2(3.55f, 10.40f);
    private static Vector2 PantryShelf => new Vector2(8.08f, 9.25f);
    private static Vector2 Grandfather => new Vector2(9.08f, 8.55f);
    private static Vector2 GrandfatherBed => new Vector2(11.35f, 9.55f);
    private static Vector2 BarnBench => new Vector2(9.55f, -4.45f);
    private static Vector2 Cellar => new Vector2(7.9f, -3.7f);
    private static Vector2 CellarTable => new Vector2(7.2f, -1.6f);
    private static Vector2 Well => new Vector2(-3.5f, 1.5f);

    // group, flag, body key, optional spoiler-free hint key, first act in which the hint may be read (default 1)
    private static string[][] ClueTable()
    {
        return new[]
        {
            new[] { "q1", "note_Note_Journal_01", "#case.c1", "#case.hint.journal01" },
            new[] { "q1", "note_Note_TornPage_01", "#case.c2", "" },
            new[] { "q1", "note_Note_Envelope", "#case.c15", "#case.hint.envelope" },
            new[] { "q1", "note_Note_Ledger", "#case.c16", "" },
            new[] { "q1", "note_Note_Calendar1985", "#case.c29", "#case.hint.calendar1985" },
            new[] { "q1", "note_Note_MirrorSecret", "#case.c30", "#case.hint.mirror" },
            new[] { "q1", "note_Note_Journal_02", "#case.c3", "" },
            new[] { "q1", "note_Note_CombReceipt", "#case.c18", "" },
            new[] { "q1", "combs_locked", "#case.c4", "" },
            new[] { "q1", "note_Note_Journal_03", "#case.c5", "" },
            new[] { "q1", "kuymak_left", "#case.c6", "" },
            new[] { "q1", "note_Note_PantryJars", "#case.c19", "" },
            new[] { "q1", "note_Note_MotherLetter", "#case.c17", "" },
            new[] { "q1", "chest_open", "#case.c27", "#case.hint.chest", "3" },
            new[] { "q1", "clock_solved", "#case.c20", "#case.hint.clock" },
            new[] { "q2", "note_Note_WallMarks", "#case.c31", "#case.hint.wall_marks", "2" },
            new[] { "q2", "note_Note_YusufNameTag", "#case.c32", "#case.hint.pantry_box", "2" },
            new[] { "q2", "note_Note_TornPage_02", "#case.c7", "" },
            new[] { "q2", "note_Note_TornPage_03", "#case.c8", "" },
            new[] { "q2", "note_Note_TornPage_04", "#case.c9", "" },
            new[] { "q2", "note_Note_Doctor", "#case.c22", "" },
            new[] { "q2", "note_Note_ChildDrawing", "#case.c23", "" },
            new[] { "q2", "tapes_played", "#case.c21", "#case.hint.tapes" },
            new[] { "q2", "photo_complete", "#case.c26", "#case.hint.photo", "2" },
            new[] { "q2", "note_Note_Record", "#case.c10", "" },
            new[] { "q2", "note_Note_Photo", "#case.c11", "" },
            new[] { "q2", "note_Note_Scratches", "#case.c24", "" },
            new[] { "q2", "note_Note_GraveMap", "#case.c25", "" },
            new[] { "q2", "note_Note_Well", "#case.c28", "" },
            new[] { "q2", "attic_combs_found", "#case.c35", "#case.hint.attic" },
            new[] { "q2", "inspected_well_shaft", "#case.c36", "#case.hint.well" },
            new[] { "q3", "clue_name", "#case.c12", "#case.hint.clue_name", "4" },
            new[] { "q3", "clue_from", "#case.c13", "#case.hint.clue_from", "4" },
            new[] { "q3", "card_name", "#case.c14", "#case.hint.clue_to" },
            new[] { "q3", "read_rule_five", "#case.c33", "#case.hint.cellar_box", "4" },
            new[] { "q3", "picked_Pickup_Mitten", "#case.c34", "#case.hint.seventh_seal", "4" },
        };
    }

    // id, surface, offset x, offset z, isCellar, kind (0 person, 1 belief, 2 item)
    public static object[][] CardTable()
    {
        return new[]
        {
            new object[] { "zemheri", LivingTable, -0.18f, -0.05f, false, 1 },
            new object[] { "stove", LivingTable, 0.18f, 0.05f, false, 2 },
            new object[] { "fire", LivingStool, 0.0f, 0.0f, false, 1 },
            new object[] { "name", Kitchen, -0.52f, -0.22f, false, 1 },
            new object[] { "key", Kitchen, 0.08f, -0.26f, false, 2 },
            new object[] { "clock", Kitchen, 0.48f, -0.22f, false, 2 },
            new object[] { "anne", BedroomBed, -0.18f, -0.55f, false, 0 },
            new object[] { "gulsum", BedroomBed, 0.18f, -0.50f, false, 0 },
            new object[] { "lamp", BedroomStand, 0.14f, -0.06f, false, 2 },
            new object[] { "imam", BedroomBed, 0.22f, 0.25f, false, 0 },
            new object[] { "husrev", PantryShelf, -0.04f, -1.17f, false, 0 },
            new object[] { "muhtar", PantryShelf, -0.04f, -0.60f, false, 0 },
            new object[] { "mimic", PantryShelf, -0.04f, 0.00f, false, 1 },
            new object[] { "karakoncolos", PantryShelf, -0.04f, 0.58f, false, 1 },
            new object[] { "chest", PantryShelf, -0.04f, 1.13f, false, 2 },
            // Well out to the sides: they lie on the blanket, at the height of the two torn pages in its middle.
            new object[] { "comb", GrandfatherBed, -0.28f, -0.55f, false, 1 },
            new object[] { "kuymak", GrandfatherBed, 0.28f, -0.50f, false, 1 },
            new object[] { "storm", GrandfatherBed, -0.28f, 0.35f, false, 1 },
            new object[] { "doctor", GrandfatherBed, 0.28f, 0.35f, false, 0 },
            new object[] { "tarakci", BarnBench, -0.32f, 0.0f, false, 0 },
            new object[] { "threshold", BarnBench, 0.32f, 0.0f, false, 2 },
            new object[] { "yusuf", CellarTable, -0.22f, -0.12f, true, 0 },
            new object[] { "photo", CellarTable, -0.22f, 0.14f, true, 2 },
            new object[] { "tape", Cellar, 0.0f, -0.24f, true, 2 },
        };
    }

    [MenuItem("Zemheri/Build/Mystery (Case File + Cards)")]
    public static void Build()
    {
        HouseScaler.Unflatten();
        BuildUnscaled();
        PlayerAndPropsBuilder.EnforceHudSiblingOrder();
        HouseScaler.Flatten(false);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
    }

    public static void BuildUnscaled()
    {
        GameObject hud = GameObject.Find("HUD");
        GameObject player = GameObject.Find("Player");
        if (hud == null || player == null) { Debug.LogWarning("[Zemheri] Build 'Player, Props and HUD' first."); return; }
        PlayerInputReader input = player.GetComponent<PlayerInputReader>();
        HudMessages msgs = hud.GetComponent<HudMessages>();
        // Destroy old cards & puzzle props FIRST so SurfaceY never raycasts onto stale papers/cards!
        Object.DestroyImmediate(GameObject.Find("VillageCards"));
        Object.DestroyImmediate(GameObject.Find("MysteryProps"));
        Physics.SyncTransforms();
        BuildJournal(hud.transform, input, msgs);
        BuildCards();
        BuildPuzzles(hud.transform, input, msgs);
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Mystery layer built (5 CodeLocks + all clue documents + 24 Village Cards).");
    }

    // ---------- Case file ----------

    private static void BuildJournal(Transform hud, PlayerInputReader input, HudMessages msgs)
    {
        string[][] clues = ClueTable();
        object[][] cards = CardTable();
        Transform old = hud.Find("CaseJournal");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject root = new GameObject("CaseJournal", typeof(RectTransform));
        root.transform.SetParent(hud, false);
        Phase4Builder.Stretch(root);
        GameObject panel = Phase4Builder.Panel(root.transform, "Panel", new Color(0.05f, 0.04f, 0.035f, 0.94f));
        TextMeshProUGUI heading = Phase2Builder.MakeHudText(panel.transform, "Heading", 34f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 360f), new Vector2(1460f, 70f));
        heading.color = new Color(0.9f, 0.8f, 0.55f);
        TextMeshProUGUI body = Phase2Builder.MakeHudText(panel.transform, "Body", 25f, TextAlignmentOptions.TopLeft, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1460f, 720f));
        body.color = new Color(0.92f, 0.9f, 0.84f);
        body.textWrappingMode = TextWrappingModes.Normal;
        body.richText = true;
        Phase4Builder.Label(panel.transform, "Footer", "case.footer", 22f, TextAlignmentOptions.Center, new Vector2(0f, -470f), new Vector2(1400f, 50f));

        CaseJournalUI ui = root.AddComponent<CaseJournalUI>();
        P(ui, "_input", input); P(ui, "_hud", msgs);
        P(ui, "_panel", panel); P(ui, "_heading", heading); P(ui, "_body", body);

        SerializedObject so = new SerializedObject(ui);
        SerializedProperty list = so.FindProperty("_entries");
        list.arraySize = clues.Length + cards.Length;
        for (int i = 0; i < clues.Length; i++)
        {
            SerializedProperty e = list.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("Group").stringValue = clues[i][0];
            e.FindPropertyRelative("Flag").stringValue = clues[i][1];
            e.FindPropertyRelative("TitleKey").stringValue = string.Empty;
            e.FindPropertyRelative("BodyKey").stringValue = clues[i][2];
            e.FindPropertyRelative("HintKey").stringValue = clues[i].Length > 3 ? clues[i][3] : string.Empty;
            e.FindPropertyRelative("HintFromAct").intValue = clues[i].Length > 4 ? int.Parse(clues[i][4]) : 1;
        }
        for (int i = 0; i < cards.Length; i++)
        {
            string id = (string)cards[i][0];
            SerializedProperty e = list.GetArrayElementAtIndex(clues.Length + i);
            e.FindPropertyRelative("Group").stringValue = "cards";
            e.FindPropertyRelative("Flag").stringValue = "card_" + id;
            e.FindPropertyRelative("TitleKey").stringValue = "#card." + id + ".title";
            e.FindPropertyRelative("BodyKey").stringValue = "#card." + id + ".body";
            e.FindPropertyRelative("HintKey").stringValue = string.Empty;
            e.FindPropertyRelative("HintFromAct").intValue = 1;
        }
        so.ApplyModifiedProperties();
        panel.SetActive(false);
    }

    // ---------- Placement helpers ----------

    private static float SurfaceY(float x, float z, bool isCellar)
    {
        float startY = isCellar ? -1.2f : 1.32f;
        RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, startY, z), Vector3.down, 3.6f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = isCellar ? -2.68f : 0.01f;
        float bestDist = float.MaxValue;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null) continue;
            // Ignore small pickups/notes so documents & cards always sit flush on furniture surfaces!
            if (c.GetComponentInParent<PickupItem>() != null || c.GetComponentInParent<NoteInteractable>() != null) continue;
            if (hits[i].distance < bestDist) { bestDist = hits[i].distance; bestY = hits[i].point.y; }
        }
        return bestY;
    }

    private static GameObject Paper(string name, Transform parent, Vector2 at, float ox, float oz, bool isCellar, Vector3 size, Material mat, float yaw)
    {
        float floorY = isCellar ? -2.7f : 0f;
        float x = at.x + ox, z = at.y + oz, sy = SurfaceY(x, z, isCellar);
        if (sy < floorY + 0.25f && SurfaceY(at.x, at.y, isCellar) > floorY + 0.25f)
        {
            foreach (float f in new[] { 0.6f, 0.35f, 0.15f, 0f })
            {
                x = at.x + ox * f; z = at.y + oz * f; sy = SurfaceY(x, z, isCellar);
                if (sy > floorY + 0.25f) break;
            }
        }
        float y = sy + size.y * 0.5f + 0.004f;
        GameObject g = HouseBlockoutBuilder.Box(name, new Vector3(x, y, z), size, mat, parent);
        g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        return g;
    }

    // A picture shown on the screen at close range: sharp, clamped, with its cut-out edge kept clean.
    private static Texture2D PanelArt(string name)
    {
        string path = "Assets/_Project/Textures/Keepsakes/" + name + ".png";
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) { Debug.LogError("[Zemheri] Picture missing: " + path); return null; }
        if (!importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp || importer.textureCompression != TextureImporterCompression.CompressedHQ)
        {
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static GameObject PaperExact(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, float yaw)
    {
        GameObject g = HouseBlockoutBuilder.Box(name, pos, size, mat, parent);
        g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        return g;
    }

    private static void MakeReadable(GameObject g, NoteData note, string flag, NoteReaderUI reader)
    {
        NoteInteractable ni = g.AddComponent<NoteInteractable>();
        P(ni, "_note", note); P(ni, "_reader", reader); P(ni, "_flagOnRead", flag);
    }

    private static GameObject MakePickup(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, ItemData item, float yaw = 0f)
    {
        GameObject g = HouseBlockoutBuilder.Box(name, pos, size, mat, parent);
        g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        PickupItem pi = g.AddComponent<PickupItem>();
        P(pi, "_item", item);
        return g;
    }

    // ---------- Cards ----------

    private static void BuildCards()
    {
        object[][] cards = CardTable();
        Object.DestroyImmediate(GameObject.Find("VillageCards"));
        Physics.SyncTransforms();
        GameObject root = new GameObject("VillageCards");
        NoteReaderUI reader = Object.FindAnyObjectByType<NoteReaderUI>();
        Material[] mats =
        {
            HouseBlockoutBuilder.Mat("Card_Person", new Color(0.68f, 0.52f, 0.36f), 0.1f),
            HouseBlockoutBuilder.Mat("Card_Belief", new Color(0.44f, 0.56f, 0.72f), 0.1f),
            HouseBlockoutBuilder.Mat("Card_Item", new Color(0.54f, 0.66f, 0.46f), 0.1f),
        };
        for (int i = 0; i < cards.Length; i++)
        {
            string id = (string)cards[i][0];
            NoteData data = HouseBlockoutBuilder.MakeNote("Card_" + id, "#card." + id + ".title", "#card." + id + ".body");
            GameObject g = Paper("Card_" + id, root.transform, (Vector2)cards[i][1], (float)cards[i][2], (float)cards[i][3], (bool)cards[i][4],
                new Vector3(0.12f, 0.008f, 0.18f), mats[(int)cards[i][5]], (i * 53f) % 360f);
            MakeReadable(g, data, "card_" + id, reader);
        }
    }

    // ---------- Puzzles, documents, keys, tapes ----------

    private static void BuildPuzzles(Transform hud, PlayerInputReader input, HudMessages msgs)
    {
        Object.DestroyImmediate(GameObject.Find("MysteryProps"));
        Physics.SyncTransforms();
        GameObject root = new GameObject("MysteryProps");
        NoteReaderUI reader = Object.FindAnyObjectByType<NoteReaderUI>();

        Material paper = HouseBlockoutBuilder.LoadMat("Blockout_Paper") ?? HouseBlockoutBuilder.Mat("Blockout_Paper", new Color(0.86f, 0.81f, 0.66f), 0.05f);
        Material keyM = HouseBlockoutBuilder.LoadMat("Blockout_Key") ?? HouseBlockoutBuilder.Mat("Blockout_Key", new Color(0.88f, 0.72f, 0.24f), 0.65f);
        Material tapeM = HouseBlockoutBuilder.Mat("Mystery_Tape", new Color(0.10f, 0.10f, 0.12f), 0.4f);
        Material wood = HouseBlockoutBuilder.Mat("Mystery_Wood", new Color(0.28f, 0.17f, 0.10f), 0.2f);
        Material iron = HouseBlockoutBuilder.Mat("Mystery_Iron", new Color(0.18f, 0.19f, 0.22f), 0.55f);
        iron.SetFloat("_Metallic", 0.72f);
        Material mirrorGlass = BuildCrackedMirrorMaterial();
        Material clockFace = HouseBlockoutBuilder.Mat("Mystery_ClockFace", new Color(0.86f, 0.82f, 0.72f), 0.15f);
        Material photoM = HouseBlockoutBuilder.Mat("Mystery_Photo", new Color(0.62f, 0.58f, 0.50f), 0.1f);
        Vector3 pSize = new Vector3(0.22f, 0.014f, 0.16f);

        ItemData gfKey = AssetDatabase.LoadAssetAtPath<ItemData>(ItemDir + "Item_GrandfatherKey.asset");
        ItemData barnKey = AssetDatabase.LoadAssetAtPath<ItemData>(ItemDir + "Item_BarnKey.asset");
        ItemData crowbar = AssetDatabase.LoadAssetAtPath<ItemData>(ItemDir + "Item_Crowbar.asset");

        NoteData Doc(string id, string key) => HouseBlockoutBuilder.MakeNote("Note_" + id, "#note." + key + ".title", "#note." + key + ".body");

        // --- Clue Documents (all continuously discoverable, zero spoiler dumps) ---
        // 1. Kitchen Cabinet top: Torn 1985 Calendar Page (clues 14 + January -> 1401 for Mirror_Cache!)
        GameObject cal1985 = PaperExact("Doc_Calendar1985", root.transform, new Vector3(11.55f, 0.915f, 2.65f), pSize, paper, -12f);
        MakeReadable(cal1985, Doc("Calendar1985", "calendar1985"), string.Empty, reader);

        // 2. Bedroom Nightstand: Gülsüm Nine's Note (clues 1985 year for Chest_North)
        GameObject env = Paper("Doc_Envelope", root.transform, BedroomStand, -0.14f, 0.02f, false, pSize, paper, 18f);
        MakeReadable(env, Doc("Envelope", "envelope"), string.Empty, reader);

        // 3. Bedroom Cabinet top: Mother's Letter & Tape 1 (spaced cleanly clear of Pickup_Comb_Bedroom at X=3.55)
        float bedCabY = SurfaceY(BedroomCab.x, BedroomCab.y, false);
        GameObject mLetter = PaperExact("Doc_MotherLetter", root.transform, new Vector3(3.22f, bedCabY + 0.01f, 10.40f), pSize, paper, 14f);
        MakeReadable(mLetter, Doc("MotherLetter", "mother"), string.Empty, reader);

        // 4. Pantry Shelves: Doorframe Tally Strip (clues 7 combs + 40 winters -> 0740), Doctor's Report (14 Jan 1985), Wood Ledger (03:00), Pantry Jars
        GameObject wallMarks = PaperExact("Doc_WallMarks", root.transform, new Vector3(8.08f, 0.845f, 8.35f), pSize, paper, 8f);
        MakeReadable(wallMarks, Doc("WallMarks", "wall_marks"), string.Empty, reader);

        GameObject doctor = PaperExact("Doc_Doctor", root.transform, new Vector3(8.08f, 0.845f, 9.55f), pSize, paper, -15f);
        MakeReadable(doctor, Doc("Doctor", "doctor"), string.Empty, reader);

        GameObject ledger = PaperExact("Doc_Ledger", root.transform, new Vector3(8.08f, 0.845f, 10.15f), pSize, paper, 10f);
        MakeReadable(ledger, Doc("Ledger", "ledger"), string.Empty, reader);

        GameObject jars = PaperExact("Doc_PantryJars", root.transform, new Vector3(8.04f, 1.205f, 10.10f), pSize, paper, -8f);
        MakeReadable(jars, Doc("PantryJars", "jars"), string.Empty, reader);

        // 5. Exterior Well: Well Note resting cleanly on the stone rim (center dark shaft is WellInteractable)
        GameObject wellNote = Paper("Doc_Well", root.transform, Well, 0.42f, 0.36f, false, pSize, paper, 12f);
        MakeReadable(wellNote, Doc("Well", "well"), string.Empty, reader);

        // 6. Cellar Table: Marks on the Wall & Hand-drawn Map
        GameObject scratches = PaperExact("Doc_Scratches", root.transform, new Vector3(7.35f, -1.89f, -1.46f), pSize, paper, 20f);
        MakeReadable(scratches, Doc("Scratches", "scratches"), string.Empty, reader);

        GameObject graveMap = PaperExact("Doc_GraveMap", root.transform, new Vector3(7.35f, -1.89f, -1.74f), pSize, paper, -14f);
        MakeReadable(graveMap, Doc("GraveMap", "gravemap"), string.Empty, reader);

        // --- Cassettes + Kitchen TapeRecorder. They turn up in the order he recorded them, one or two an act: Tape1 on the
        //     bedroom cabinet, Tape2 on the pantry shelf, Tape3 inside Chest_North (1985), Tape4 behind the covered mirror,
        //     Tape5 in the cellar lockbox ---
        NoteData tape1Data = HouseBlockoutBuilder.MakeNote("Note_Tape1", "#note.tape.title", "#note.tape1.body");
        NoteData tape2Data = HouseBlockoutBuilder.MakeNote("Note_Tape2", "#note.tape.title", "#note.tape2.body");
        NoteData tape3Data = HouseBlockoutBuilder.MakeNote("Note_Tape3", "#note.tape.title", "#note.tape3.body");
        NoteData tape4Data = HouseBlockoutBuilder.MakeNote("Note_Tape4", "#note.tape.title", "#note.tape4.body");
        NoteData tape5Data = HouseBlockoutBuilder.MakeNote("Note_Tape5", "#note.tape.title", "#note.tape5.body");

        GameObject t1 = PaperExact("Tape1", root.transform, new Vector3(3.84f, bedCabY + 0.014f, 10.40f), new Vector3(0.11f, 0.022f, 0.07f), tapeM, 25f);
        MakeReadable(t1, tape1Data, "tape_1", reader);

        // On the low shelf, between the first comb and the doctor's report.
        GameObject t2 = PaperExact("Tape2", root.transform, new Vector3(8.08f, 0.841f, 9.25f), new Vector3(0.11f, 0.022f, 0.07f), tapeM, 24f);
        MakeReadable(t2, tape2Data, "tape_2", reader);

        GameObject recorder = PaperExact("TapeRecorder", root.transform, new Vector3(8.42f, 0.86f, 2.15f), new Vector3(0.3f, 0.12f, 0.2f), tapeM, 0f);
        AudioSource rs = recorder.AddComponent<AudioSource>();
        rs.playOnAwake = false; rs.spatialBlend = 1f; rs.minDistance = 1f; rs.maxDistance = 10f;
        CassettePlayer cp = recorder.AddComponent<CassettePlayer>();
        SerializedObject cso = new SerializedObject(cp);
        string[] tapeFlags = { "tape_1", "tape_2", "tape_3", "tape_4", "tape_5" };
        cso.FindProperty("_tapeFlags").arraySize = tapeFlags.Length;
        cso.FindProperty("_clips").arraySize = tapeFlags.Length;
        cso.FindProperty("_subtitleKeys").arraySize = tapeFlags.Length;
        cso.FindProperty("_localizedClips").arraySize = tapeFlags.Length;   // VoiceBinder fills in the English takes
        for (int i = 0; i < tapeFlags.Length; i++)
        {
            cso.FindProperty("_tapeFlags").GetArrayElementAtIndex(i).stringValue = tapeFlags[i];
            cso.FindProperty("_clips").GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Voice/tr/TAPE_0" + (i + 1) + ".mp3");
            cso.FindProperty("_subtitleKeys").GetArrayElementAtIndex(i).stringValue = "#tape." + (i + 1);
        }
        cso.ApplyModifiedProperties();
        P(cp, "_source", rs); P(cp, "_hud", msgs);
        P(cp, "_clickClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/tape_motor_click.wav"));
        P(cp, "_hissLoopClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/tape_hiss_loop.wav"));

        // --- Tactile Torn Photograph Assembly Board on the Kitchen Table ---
        GameObject photoBoard = PaperExact("PhotoBoard_Prop", root.transform, new Vector3(9.42f, 0.818f, 2.22f), new Vector3(0.32f, 0.018f, 0.24f), wood, -8f);
        GameObject photoSurface = HouseBlockoutBuilder.Box("PhotoSurface", new Vector3(0f, 0.011f, 0f), new Vector3(0.27f, 0.004f, 0.19f), photoM, photoBoard.transform);
        Object.DestroyImmediate(photoSurface.GetComponent<Collider>());
        photoBoard.AddComponent<PhotoBoardUI>();

        // --- Photograph pieces (PF1 inside Pantry_Strongbox, PF2 inside Chest_North, PF3 Cellar Crate, PF4 behind WallClock) ---
        NoteData[] pf = new NoteData[4];
        for (int i = 0; i < 4; i++) pf[i] = HouseBlockoutBuilder.MakeNote("Note_PF" + (i + 1), "#note.pf" + (i + 1) + ".title", "#note.pf" + (i + 1) + ".body");
        GameObject p3 = PaperExact("PhotoPiece3", root.transform, new Vector3(8.22f, -2.292f, -3.48f), new Vector3(0.11f, 0.008f, 0.09f), photoM, 115f);
        MakeReadable(p3, pf[2], "photo_p3", reader);

        // --- CodeLock UI (shared by all 5 deductive locks) ---
        CodeLockUI lockUi = BuildLockUi(hud, input, msgs);

        // =========================================================================
        // CODELOCK 1: Grand Cracked Antique Hallway Mirror (1401 -> Note_MirrorSecret)
        // Real-time planar reflection (PlanarMirror) + alpha spiderweb cracks + candle on ledge so it's unmistakable!
        // =========================================================================
        Material brassFrame = HouseBlockoutBuilder.Mat("Mystery_MirrorBrass", new Color(0.54f, 0.42f, 0.20f), 0.55f);
        brassFrame.SetFloat("_Metallic", 0.65f);
        EditorUtility.SetDirty(brassFrame);

        GameObject mirror = HouseBlockoutBuilder.Box("Mirror_Cache", new Vector3(4.65f, 1.50f, 6.86f), new Vector3(0.76f, 1.06f, 0.05f), wood, root.transform);
        // Raised ornamental antique frame moldings
        void MirrorTrim(string n, Vector3 lp, Vector3 ls, Material mat)
        {
            GameObject t = HouseBlockoutBuilder.Box(n, lp, ls, mat, mirror.transform);
            Object.DestroyImmediate(t.GetComponent<Collider>());
        }
        MirrorTrim("FrameTop", new Vector3(0f, 0.51f, -0.032f), new Vector3(0.80f, 0.07f, 0.055f), wood);
        MirrorTrim("FrameBot", new Vector3(0f, -0.51f, -0.032f), new Vector3(0.80f, 0.07f, 0.055f), wood);
        MirrorTrim("FrameL", new Vector3(-0.365f, 0f, -0.032f), new Vector3(0.07f, 1.06f, 0.055f), wood);
        MirrorTrim("FrameR", new Vector3(0.365f, 0f, -0.032f), new Vector3(0.07f, 1.06f, 0.055f), wood);
        MirrorTrim("BrassTrimTop", new Vector3(0f, 0.465f, -0.044f), new Vector3(0.68f, 0.018f, 0.016f), brassFrame);
        MirrorTrim("BrassTrimBot", new Vector3(0f, -0.465f, -0.044f), new Vector3(0.68f, 0.018f, 0.016f), brassFrame);

        // Live planar mirror glass quad facing south (-Z into the corridor!)
        GameObject mGlass = GameObject.CreatePrimitive(PrimitiveType.Quad);
        mGlass.name = "MirrorGlass";
        mGlass.transform.SetParent(mirror.transform, false);
        mGlass.transform.localPosition = new Vector3(0f, 0f, -0.032f);
        mGlass.transform.localRotation = Quaternion.identity; // Quad faces -Z in Unity!
        mGlass.transform.localScale = new Vector3(0.64f, 0.90f, 1f);
        Object.DestroyImmediate(mGlass.GetComponent<Collider>());
        mGlass.GetComponent<MeshRenderer>().sharedMaterial = mirrorGlass;
        mGlass.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Transparent spiderweb crack + tarnished-edge glass overlay sitting 3mm in front of live reflection
        Material crackOverlayMat = BuildCrackedOverlayMaterial();
        GameObject mCracks = GameObject.CreatePrimitive(PrimitiveType.Quad);
        mCracks.name = "MirrorCrackOverlay";
        mCracks.transform.SetParent(mirror.transform, false);
        mCracks.transform.localPosition = new Vector3(0f, 0f, -0.036f);
        mCracks.transform.localRotation = Quaternion.identity;
        mCracks.transform.localScale = new Vector3(0.64f, 0.90f, 1f);
        Object.DestroyImmediate(mCracks.GetComponent<Collider>());
        mCracks.GetComponent<MeshRenderer>().sharedMaterial = crackOverlayMat;
        mCracks.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Attach real-time planar mirror reflection component!
        PlanarMirror pm = mirror.AddComponent<PlanarMirror>();
        P(pm, "_glassRenderer", mGlass.GetComponent<Renderer>());

        // Subtle ghostly apparition quad just inside the glass (flashed briefly by BehindYouDirector!)
        Material ghostMat = BuildMirrorGhostMaterial();
        GameObject mGhost = GameObject.CreatePrimitive(PrimitiveType.Quad);
        mGhost.name = "MirrorApparition";
        mGhost.transform.SetParent(mirror.transform, false);
        mGhost.transform.localPosition = new Vector3(0f, 0.02f, -0.042f);
        mGhost.transform.localRotation = Quaternion.identity;
        mGhost.transform.localScale = new Vector3(0.58f, 0.84f, 1f);
        Object.DestroyImmediate(mGhost.GetComponent<Collider>());
        MeshRenderer ghostMr = mGhost.GetComponent<MeshRenderer>();
        ghostMr.sharedMaterial = ghostMat;
        ghostMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mGhost.SetActive(false);

        HouseBlockoutBuilder.Box("Mirror_Ledge", new Vector3(4.65f, 0.88f, 6.72f), new Vector3(0.84f, 0.05f, 0.30f), wood, root.transform);
        // Dedicated flickering candle on the mirror ledge so the cracked glass glints unmistakably down the dark corridor
        Material waxM = HouseBlockoutBuilder.LoadMat("Rug_Cream") ?? paper;
        Material flameM = HouseBlockoutBuilder.LoadMat("Lamp_Glow") ?? brassFrame;
        // At the front of the ledge, away from the glass it used to burn out (LookBuilder sets the strength that counts).
        PlayerAndPropsBuilder.BuildCandle(root.transform, "Candle_Mirror", new Vector3(4.92f, 0.905f, 6.63f), 0.45f, 3.0f, waxM, flameM);

        GameObject mirrorSecret = PaperExact("Note_MirrorSecret_Obj", root.transform, new Vector3(4.52f, 0.915f, 6.72f), pSize, paper, 6f);
        MakeReadable(mirrorSecret, Doc("MirrorSecret", "mirror_secret"), "read_mirror_secret", reader);
        mirrorSecret.SetActive(false);

        CodeLock mirrorLock = mirror.AddComponent<CodeLock>();
        P(mirrorLock, "_code", "1401"); P(mirrorLock, "_titleKey", "#lock.mirror"); P(mirrorLock, "_hintKey", "#lock.hint.mirror");
        P(mirrorLock, "_solvedFlag", "mirror_cache_open"); P(mirrorLock, "_ui", lockUi);
        SetObjects(mirrorLock, "_reveal", mirrorSecret);

        // =========================================================================
        // CODELOCK 2: Iron Pantry Strongbox (0740 -> Note_WellKey + Note_YusufNameTag + PhotoPiece1)
        // The key itself is not here: the slip sends the player out to the yard well.
        // =========================================================================
        GameObject strongbox = HouseBlockoutBuilder.Box("Pantry_Strongbox", new Vector3(6.75f, 0.22f, 9.75f), new Vector3(0.64f, 0.44f, 0.44f), iron, root.transform);
        GameObject sbBand = HouseBlockoutBuilder.Box("StrongboxBand", new Vector3(0f, 0f, -0.225f), new Vector3(0.66f, 0.08f, 0.02f), keyM, strongbox.transform);
        Object.DestroyImmediate(sbBand.GetComponent<Collider>());

        GameObject wellKeyNote = PaperExact("Note_WellKey_Obj", root.transform, new Vector3(6.75f, 0.448f, 9.72f), new Vector3(0.18f, 0.012f, 0.14f), paper, 8f);
        MakeReadable(wellKeyNote, Doc("WellKey", "well_key"), "read_well_key", reader);
        GameObject yusufTag = PaperExact("Note_YusufNameTag_Obj", root.transform, new Vector3(6.55f, 0.452f, 9.78f), new Vector3(0.16f, 0.015f, 0.14f), paper, -14f);
        MakeReadable(yusufTag, Doc("YusufNameTag", "yusuf_tag"), "read_yusuf_tag", reader);
        GameObject p1 = PaperExact("PhotoPiece1", root.transform, new Vector3(6.95f, 0.450f, 9.78f), new Vector3(0.11f, 0.008f, 0.09f), photoM, 35f);
        MakeReadable(p1, pf[0], "photo_p1", reader);
        wellKeyNote.SetActive(false); yusufTag.SetActive(false); p1.SetActive(false);

        CodeLock pantryLock = strongbox.AddComponent<CodeLock>();
        P(pantryLock, "_code", "0740"); P(pantryLock, "_titleKey", "#lock.pantry_box"); P(pantryLock, "_hintKey", "#lock.hint.pantry_box");
        P(pantryLock, "_solvedFlag", "pantry_box_open"); P(pantryLock, "_ui", lockUi);
        SetObjects(pantryLock, "_reveal", wellKeyNote, yusufTag, p1);
        BuildWellKey(gfKey, keyM);

        // =========================================================================
        // CODELOCK 3: Coded Chest in Grandfather's Room (1985 -> Note_BehindMirror + Tape3 + PhotoPiece2 + Drawing + Receipt)
        // =========================================================================
        Vector3 chestPos = new Vector3(9.60f, 0.27f, 10.50f);
        GameObject chest = HouseBlockoutBuilder.Box("Chest_North", chestPos, new Vector3(0.90f, 0.54f, 0.50f), wood, root.transform);
        GameObject cStrap = HouseBlockoutBuilder.Box("ChestLockPlate", new Vector3(0f, 0.08f, -0.255f), new Vector3(0.18f, 0.14f, 0.02f), iron, chest.transform);
        Object.DestroyImmediate(cStrap.GetComponent<Collider>());

        float chestTop = 0.545f;
        GameObject behindMirror = PaperExact("Note_BehindMirror_Obj", root.transform, new Vector3(9.60f, chestTop + 0.008f, 10.42f), pSize, paper, -10f);
        MakeReadable(behindMirror, Doc("BehindMirror", "behind_mirror"), "read_behind_mirror", reader);
        GameObject t3 = PaperExact("Tape3", root.transform, new Vector3(9.30f, chestTop + 0.011f, 10.54f), new Vector3(0.11f, 0.022f, 0.07f), tapeM, 30f);
        MakeReadable(t3, tape3Data, "tape_3", reader);
        GameObject p2 = PaperExact("PhotoPiece2", root.transform, new Vector3(9.88f, chestTop + 0.005f, 10.54f), new Vector3(0.11f, 0.008f, 0.09f), photoM, 18f);
        MakeReadable(p2, pf[1], "photo_p2", reader);
        GameObject drawing = PaperExact("Drawing", root.transform, new Vector3(9.34f, chestTop + 0.008f, 10.38f), pSize, paper, 10f);
        MakeReadable(drawing, Doc("ChildDrawing", "drawing"), string.Empty, reader);
        GameObject receipt = PaperExact("Receipt", root.transform, new Vector3(9.84f, chestTop + 0.008f, 10.38f), pSize, paper, -18f);
        MakeReadable(receipt, Doc("CombReceipt", "receipt"), string.Empty, reader);
        behindMirror.SetActive(false); t3.SetActive(false); p2.SetActive(false); drawing.SetActive(false); receipt.SetActive(false);

        CodeLock chestLock = chest.AddComponent<CodeLock>();
        P(chestLock, "_code", "1985"); P(chestLock, "_titleKey", "#lock.chest"); P(chestLock, "_hintKey", "#lock.hint.chest");
        P(chestLock, "_solvedFlag", "chest_open"); P(chestLock, "_ui", lockUi);
        SetObjects(chestLock, "_reveal", behindMirror, t3, p2, drawing, receipt);
        BuildCoveredMirror(root.transform, barnKey, keyM, tapeM, wood, tape4Data, reader);

        // =========================================================================
        // PUZZLE 4: Interactive Antique Living Room Wall Clock (03:00 dial -> Item_Crowbar + HourNote + PhotoPiece4)
        // =========================================================================
        GameObject clock = HouseBlockoutBuilder.Box("WallClock", new Vector3(5.84f, 1.62f, 1.25f), new Vector3(0.10f, 0.46f, 0.46f), wood, root.transform);
        GameObject cFace = HouseBlockoutBuilder.Box("ClockFace", new Vector3(-0.055f, 0f, 0f), new Vector3(0.01f, 0.34f, 0.34f), clockFace, clock.transform);
        Object.DestroyImmediate(cFace.GetComponent<Collider>());
        // Visible 3D hour & minute hands on the physical wall clock face
        GameObject cHandH = HouseBlockoutBuilder.Box("ClockHandHour", new Vector3(-0.064f, 0.03f, 0.01f), new Vector3(0.008f, 0.10f, 0.016f), iron, clock.transform);
        cHandH.transform.localEulerAngles = new Vector3(-35f, 0f, 0f);
        Object.DestroyImmediate(cHandH.GetComponent<Collider>());
        GameObject cHandM = HouseBlockoutBuilder.Box("ClockHandMin", new Vector3(-0.066f, 0.01f, -0.04f), new Vector3(0.008f, 0.014f, 0.13f), iron, clock.transform);
        cHandM.transform.localEulerAngles = new Vector3(22f, 0f, 0f);
        Object.DestroyImmediate(cHandM.GetComponent<Collider>());
        HouseBlockoutBuilder.Box("ClockShelf", new Vector3(5.68f, 0.95f, 1.25f), new Vector3(0.36f, 0.05f, 0.62f), wood, root.transform);

        float shelfTop = 0.985f;
        GameObject crowbarPick = MakePickup("Pickup_Crowbar", root.transform, new Vector3(5.68f, shelfTop + 0.018f, 1.25f), new Vector3(0.06f, 0.035f, 0.46f), iron, crowbar, 6f);
        GameObject hour = PaperExact("HourNote", root.transform, new Vector3(5.66f, shelfTop + 0.008f, 1.06f), pSize, paper, 12f);
        MakeReadable(hour, Doc("Hour", "hour"), string.Empty, reader);
        GameObject p4 = PaperExact("PhotoPiece4", root.transform, new Vector3(5.66f, shelfTop + 0.006f, 1.44f), new Vector3(0.11f, 0.008f, 0.09f), photoM, 165f);
        MakeReadable(p4, pf[3], "photo_p4", reader);
        crowbarPick.SetActive(false); hour.SetActive(false); p4.SetActive(false);

        ClockDialUI clockDial = clock.AddComponent<ClockDialUI>();
        P(clockDial, "_solvedFlag", "clock_solved");
        P(clockDial, "_tickLoopClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/clock_tick.wav"));
        P(clockDial, "_gongClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/clock_gong.wav"));
        P(clockDial, "_faceArt", PanelArt("Clock_Face"));
        P(clockDial, "_hourArt", PanelArt("Clock_Hour"));
        P(clockDial, "_minuteArt", PanelArt("Clock_Minute"));
        SetObjects(clockDial, "_reveal", crowbarPick, hour, p4);

        // =========================================================================
        // CODELOCK 5: Cellar Iron Lockbox (4085 -> Tape5 + Pickup_Mitten + Note_RuleFive)
        // Against the south wall, buried behind loose stones until the player answers the child.
        // =========================================================================
        GameObject cellarBox = HouseBlockoutBuilder.Box("Cellar_Lockbox", new Vector3(9.25f, -2.48f, -4.62f), new Vector3(0.65f, 0.44f, 0.44f), iron, root.transform);
        GameObject cbBand = HouseBlockoutBuilder.Box("CellarBoxBand", new Vector3(0f, 0.02f, 0.225f), new Vector3(0.67f, 0.08f, 0.02f), keyM, cellarBox.transform);
        Object.DestroyImmediate(cbBand.GetComponent<Collider>());

        GameObject t5 = PaperExact("Tape5", root.transform, new Vector3(9.01f, -2.248f, -4.62f), new Vector3(0.11f, 0.022f, 0.07f), tapeM, 24f);
        MakeReadable(t5, tape5Data, "tape_5", reader);

        ItemData mitten = HouseBlockoutBuilder.MakeItem("Item_Mitten", "#item.mitten", "#item.mitten.desc");
        AddToCatalog(mitten);
        Material redWoolMat = HouseBlockoutBuilder.Mat("Mystery_RedWool", new Color(0.46f, 0.06f, 0.05f), 0.15f);
        GameObject mittenPick = MakePickup("Pickup_Mitten", root.transform, new Vector3(9.21f, -2.234f, -4.61f), new Vector3(0.11f, 0.05f, 0.17f), redWoolMat, mitten, 14f);

        GameObject ruleFive = PaperExact("Note_RuleFive_Obj", root.transform, new Vector3(9.44f, -2.252f, -4.62f), new Vector3(0.20f, 0.012f, 0.09f), paper, -12f);
        MakeReadable(ruleFive, Doc("RuleFive", "rule_five"), "read_rule_five", reader);
        t5.SetActive(false); mittenPick.SetActive(false); ruleFive.SetActive(false);

        CodeLock cellarLock = cellarBox.AddComponent<CodeLock>();
        P(cellarLock, "_code", "4085"); P(cellarLock, "_titleKey", "#lock.cellar_box"); P(cellarLock, "_hintKey", "#lock.hint.cellar_box");
        P(cellarLock, "_solvedFlag", "cellar_box_open"); P(cellarLock, "_ui", lockUi);
        SetObjects(cellarLock, "_reveal", t5, mittenPick, ruleFive);
        BuildCellarChild(root.transform, cellarBox, hud);

        // --- FlagCombiner (tracks mystery_mastered, sealed_truth_found, all_cards_collected; PhotoBoardUI sets photo_complete!) ---
        GameObject horror = GameObject.Find("Horror");
        FlagCombiner old = horror.GetComponent<FlagCombiner>();
        if (old != null) Object.DestroyImmediate(old);
        horror.AddComponent<FlagCombiner>();
    }

    private static Material BuildCrackedMirrorMaterial()
    {
        const string texPath = "Assets/_Project/Textures/Mirror_Cracked.png";
        if (!System.IO.File.Exists(texPath))
        {
            const int w = 256, h = 384;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, true, false);
            Color[] px = new Color[w * h];
            Vector2 impact = new Vector2(w * 0.62f, h * 0.58f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w, v = y / (float)h;
                    float edgeDist = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    float tarnish = Mathf.PerlinNoise(u * 9f + 4.2f, v * 12f + 1.8f);
                    float edgeRot = 1f - Mathf.SmoothStep(0.0f, 0.16f, edgeDist);
                    Color silver = new Color(0.26f, 0.30f, 0.34f);
                    Color oxidized = new Color(0.07f, 0.075f, 0.085f);
                    Color c = Color.Lerp(silver, oxidized, Mathf.Clamp01(edgeRot * 0.82f + tarnish * 0.32f));
                    px[y * w + x] = c;
                }
            }
            // Branching spiderweb glass cracks radiating from impact point
            void DrawCrack(Vector2 a, Vector2 b, float thickness)
            {
                float len = Vector2.Distance(a, b);
                int steps = Mathf.CeilToInt(len * 2f);
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)Mathf.Max(1, steps);
                    Vector2 p = Vector2.Lerp(a, b, t);
                    p.x += Mathf.Sin(t * 14f + a.y) * 1.6f;
                    p.y += Mathf.Cos(t * 11f + b.x) * 1.4f;
                    int cx = Mathf.RoundToInt(p.x), cy = Mathf.RoundToInt(p.y);
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            int ix = cx + dx, iy = cy + dy;
                            if (ix < 0 || iy < 0 || ix >= w || iy >= h) continue;
                            float d = Mathf.Sqrt(dx * dx + dy * dy);
                            if (d <= thickness) px[iy * w + ix] = new Color(0.02f, 0.025f, 0.03f);
                            else if (d <= thickness + 1.0f) px[iy * w + ix] = Color.Lerp(px[iy * w + ix], new Color(0.65f, 0.72f, 0.80f), 0.35f);
                        }
                }
            }
            DrawCrack(impact, new Vector2(12, h - 18), 1.3f);
            DrawCrack(impact, new Vector2(w - 14, h - 42), 1.1f);
            DrawCrack(impact, new Vector2(36, 18), 1.2f);
            DrawCrack(impact, new Vector2(w - 22, 48), 1.0f);
            DrawCrack(impact, new Vector2(18, h * 0.45f), 0.9f);
            DrawCrack(Vector2.Lerp(impact, new Vector2(36, 18), 0.45f), new Vector2(115, 22), 0.8f);
            DrawCrack(Vector2.Lerp(impact, new Vector2(12, h - 18), 0.50f), new Vector2(140, h - 24), 0.8f);

            tex.SetPixels(px); tex.Apply();
            System.IO.File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
        }
        Texture2D crackTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        Material m = HouseBlockoutBuilder.Mat("Mystery_Mirror", new Color(0.75f, 0.80f, 0.86f), 0.92f);
        if (crackTex != null) m.SetTexture("_BaseMap", crackTex);
        m.SetFloat("_Metallic", 0.55f);
        m.SetFloat("_Smoothness", 0.92f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material BuildCrackedOverlayMaterial()
    {
        const string texPath = "Assets/_Project/Textures/Mirror_CrackOverlay_Fine.png";
        DrawCrackOverlay(texPath);
        TextureImporter ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (ti != null && (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp))
        {
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.anisoLevel = 8;
            ti.SaveAndReimport();
        }

        Texture2D ovTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        const string matPath = "Assets/_Project/Materials/Mirror_CrackOverlay.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, matPath);
        }
        // Lit, so that the cracks only show where a light finds them.
        m.shader = Shader.Find("Universal Render Pipeline/Lit");
        // Matte: no highlight and no reflection, or the candle turns the lines into white bars.
        m.SetFloat("_Smoothness", 0.05f);
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_SpecularHighlights", 0f);
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.SetFloat("_EnvironmentReflections", 0f);
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        m.SetFloat("_BlendModePreserveSpecular", 0f);
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        if (ovTex != null) m.SetTexture("_BaseMap", ovTex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 1;
        EditorUtility.SetDirty(m);
        return m;
    }

    // One blow, low to the right of the middle: a crushed spot, thin crooked cracks running out to the edges and a few
    // broken arcs between them. Dark lines only, with a hair of pale edge near the blow. Same picture every build.
    private static void DrawCrackOverlay(string path)
    {
        const int w = 512, h = 720;
        float[] dark = new float[w * h], pale = new float[w * h];
        System.Random rng = new System.Random(1401);
        float Next(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void Stroke(float[] into, Vector2 a, Vector2 b, float fromWidth, float toWidth, float alpha)
        {
            float reach = Mathf.Max(fromWidth, toWidth) + 1f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - reach)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + reach));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - reach)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + reach));
            Vector2 d = b - a;
            float squared = Mathf.Max(1e-4f, d.sqrMagnitude);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / squared);
                    float half = Mathf.Lerp(fromWidth, toWidth, t) * 0.5f;
                    float cover = Mathf.Clamp01(half + 0.5f - Vector2.Distance(p, a + d * t)) * alpha;
                    if (cover > into[y * w + x]) into[y * w + x] = cover;
                }
        }

        Vector2 impact = new Vector2(w * 0.63f, h * 0.60f);
        const int count = 11;
        List<List<Vector2>> radials = new List<List<Vector2>>();
        for (int i = 0; i < count; i++)
        {
            float heading = (i + Next(-0.35f, 0.35f)) * Mathf.PI * 2f / count;
            float length = i % 3 == 2 ? Next(70f, 190f) : Next(360f, 760f);
            List<Vector2> path2 = new List<Vector2> { impact };
            Vector2 at = impact;
            float walked = 0f;
            while (walked < length && at.x >= 0f && at.x < w && at.y >= 0f && at.y < h)
            {
                float step = Next(14f, 40f), a = heading + Next(-0.32f, 0.32f);
                Vector2 next = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * step;
                float from = Mathf.Lerp(2.3f, 0.7f, walked / length), to = Mathf.Lerp(2.3f, 0.7f, (walked + step) / length);
                Stroke(dark, at, next, from, to, 0.92f);
                if (walked < 130f) Stroke(pale, at + new Vector2(1.8f, 1.2f), next + new Vector2(1.8f, 1.2f), 1f, 1f, 0.3f);
                if (rng.NextDouble() < 0.14)   // a short side crack
                {
                    float side = a + (rng.NextDouble() < 0.5 ? -1f : 1f) * Next(0.5f, 1.1f);
                    Vector2 knee = next + new Vector2(Mathf.Cos(side), Mathf.Sin(side)) * Next(12f, 30f);
                    Stroke(dark, next, knee, 1.3f, 0.9f, 0.8f);
                    Stroke(dark, knee, knee + new Vector2(Mathf.Cos(side + Next(-0.4f, 0.4f)), Mathf.Sin(side + Next(-0.4f, 0.4f))) * Next(8f, 24f), 0.9f, 0.5f, 0.7f);
                }
                at = next;
                walked += step;
                path2.Add(at);
            }
            radials.Add(path2);
        }

        Vector2? Along(List<Vector2> path2, float radius)
        {
            for (int k = 1; k < path2.Count; k++)
            {
                float a = Vector2.Distance(path2[k - 1], impact), b = Vector2.Distance(path2[k], impact);
                if (b >= radius) return Vector2.Lerp(path2[k - 1], path2[k], Mathf.InverseLerp(a, b, radius));
            }
            return null;
        }

        float[] rings = { 34f, 78f, 150f };
        float[] chance = { 0.85f, 0.5f, 0.28f };
        for (int r = 0; r < rings.Length; r++)
            for (int i = 0; i < count; i++)
            {
                if (rng.NextDouble() > chance[r]) continue;
                Vector2? a = Along(radials[i], rings[r] * Next(0.8f, 1.2f)), b = Along(radials[(i + 1) % count], rings[r] * Next(0.8f, 1.2f));
                if (a == null || b == null) continue;
                Vector2 mid = (a.Value + b.Value) * 0.5f;
                mid = Vector2.Lerp(mid, impact, Next(0.02f, 0.14f)) + new Vector2(Next(-5f, 5f), Next(-5f, 5f));
                Stroke(dark, a.Value, mid, 1.2f, 0.9f, 0.85f);
                Stroke(dark, mid, b.Value, 0.9f, 1.2f, 0.85f);
            }

        // The point of impact: crushed to splinters.
        for (int i = 0; i < 70; i++)
        {
            float a = Next(0f, Mathf.PI * 2f), near = Next(0f, 15f);
            Vector2 from = impact + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * near;
            Vector2 to = from + new Vector2(Next(-9f, 9f), Next(-9f, 9f));
            Stroke(dark, from, to, 1.6f, 0.6f, 0.9f);
            if (i % 3 == 0) Stroke(pale, from + Vector2.one, to + Vector2.one, 1f, 0.6f, 0.45f);
        }
        Stroke(dark, impact + new Vector2(-3f, -1f), impact + new Vector2(3f, 2f), 8f, 6f, 0.85f);

        Color[] pixels = new Color[w * h];
        for (int i = 0; i < pixels.Length; i++)
        {
            float d = dark[i], p = pale[i] * (1f - d);
            float a = d + p;
            float share = a > 0f ? p / a : 0f;
            pixels[i] = new Color(Mathf.Lerp(0.035f, 0.42f, share), Mathf.Lerp(0.04f, 0.45f, share), Mathf.Lerp(0.048f, 0.48f, share), a);
        }
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(pixels);
        tex.Apply();
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }

    private static Material BuildMirrorGhostMaterial()
    {
        const string texPath = "Assets/_Project/Textures/Mirror_Ghost.png";
        if (!System.IO.File.Exists(texPath))
        {
            const int w = 128, h = 192;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x / (float)w) * 2f - 1f;
                    float v = (y / (float)h) * 2f - 1f;
                    // Looming dark hunched silhouette behind the player's shoulder + two pale icy eye pinpricks!
                    float head = Mathf.Sqrt(Mathf.Pow((u - 0.14f) / 0.34f, 2f) + Mathf.Pow((v - 0.38f) / 0.34f, 2f));
                    float torso = Mathf.Sqrt(Mathf.Pow((u - 0.16f) / 0.62f, 2f) + Mathf.Pow((v + 0.42f) / 0.78f, 2f));
                    float sil = Mathf.Clamp01(1f - Mathf.Min(head, torso));
                    sil = Mathf.SmoothStep(0f, 0.55f, sil);
                    float eyeL = Mathf.Exp(-((u - 0.04f) * (u - 0.04f) + (v - 0.42f) * (v - 0.42f)) * 420f);
                    float eyeR = Mathf.Exp(-((u - 0.24f) * (u - 0.24f) + (v - 0.42f) * (v - 0.42f)) * 420f);
                    float eyes = Mathf.Clamp01(eyeL + eyeR);
                    Color c = Color.Lerp(new Color(0.02f, 0.025f, 0.035f), new Color(0.85f, 0.92f, 1f), eyes);
                    float a = Mathf.Clamp01(sil * 0.78f + eyes * 0.95f);
                    px[y * w + x] = new Color(c.r, c.g, c.b, a);
                }
            }
            tex.SetPixels(px); tex.Apply();
            System.IO.File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            TextureImporter ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (ti != null) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
        }
        Texture2D gTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        const string matPath = "Assets/_Project/Materials/Mirror_Ghost.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, matPath);
        }
        if (gTex != null) m.SetTexture("_BaseMap", gTex);
        m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.88f));
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void SetObjects(Object target, string prop, params GameObject[] objs)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty sp = so.FindProperty(prop);
        sp.arraySize = objs.Length;
        for (int i = 0; i < objs.Length; i++) sp.GetArrayElementAtIndex(i).objectReferenceValue = objs[i];
        so.ApplyModifiedProperties();
    }

    private static CodeLockUI BuildLockUi(Transform hud, PlayerInputReader input, HudMessages msgs)
    {
        Transform old = hud.Find("CodeLockUI");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject root = new GameObject("CodeLockUI", typeof(RectTransform));
        root.transform.SetParent(hud, false);
        Phase4Builder.Stretch(root);
        GameObject panel = Phase4Builder.Panel(root.transform, "Panel", new Color(0.03f, 0.03f, 0.03f, 0.90f));
        TextMeshProUGUI title = Phase2Builder.MakeHudText(panel.transform, "Title", 38f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1500f, 80f));
        title.color = new Color(0.9f, 0.8f, 0.55f);
        TextMeshProUGUI digits = Phase2Builder.MakeHudText(panel.transform, "Digits", 120f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1200f, 200f));
        digits.color = new Color(0.92f, 0.9f, 0.84f);
        digits.richText = true;
        Phase4Builder.Label(panel.transform, "Footer", "lock.footer", 22f, TextAlignmentOptions.Center, new Vector2(0f, -260f), new Vector2(1600f, 54f));
        CodeLockUI ui = root.AddComponent<CodeLockUI>();
        P(ui, "_input", input); P(ui, "_hud", msgs); P(ui, "_panel", panel); P(ui, "_title", title); P(ui, "_digits", digits);
        panel.SetActive(false);
        return ui;
    }
}
