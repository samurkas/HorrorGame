using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the mystery layer: case file UI (J), Village Cards, new documents, the chest and clock code locks,
/// the tape recorder with three cassettes, and the photograph pieces. Data lives in the tables below,
/// so a new clue or card is one line. Runs inside "Player, Props and HUD".
/// </summary>
public static class MysteryBuilder
{
    private static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);

    // Surfaces that are known to be tables/shelves (existing notes lie on them). Items are placed relative to them.
    private static Vector2 Kitchen => new Vector2(9.4f, 2.25f);
    private static Vector2 Grandfather => new Vector2(2.4f, 10.4f);
    private static Vector2 Pantry => new Vector2(8.2f, 10.2f);
    private static Vector2 Shelf => new Vector2(11.2f, 8.8f);
    private static Vector2 Cellar => new Vector2(8.1f, -3.8f);

    // group, flag, body key, optional spoiler-free hint key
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
            new[] { "q1", "chest_open", "#case.c27", "#case.hint.chest" },
            new[] { "q1", "clock_solved", "#case.c20", "#case.hint.clock" },
            new[] { "q2", "note_Note_WallMarks", "#case.c31", "#case.hint.wall_marks" },
            new[] { "q2", "note_Note_YusufNameTag", "#case.c32", "#case.hint.pantry_box" },
            new[] { "q2", "note_Note_TornPage_02", "#case.c7", "" },
            new[] { "q2", "note_Note_TornPage_03", "#case.c8", "" },
            new[] { "q2", "note_Note_TornPage_04", "#case.c9", "" },
            new[] { "q2", "note_Note_Doctor", "#case.c22", "" },
            new[] { "q2", "note_Note_ChildDrawing", "#case.c23", "" },
            new[] { "q2", "tapes_played", "#case.c21", "#case.hint.tapes" },
            new[] { "q2", "photo_complete", "#case.c26", "#case.hint.photo" },
            new[] { "q2", "note_Note_Record", "#case.c10", "" },
            new[] { "q2", "note_Note_Photo", "#case.c11", "" },
            new[] { "q2", "note_Note_Scratches", "#case.c24", "" },
            new[] { "q2", "note_Note_GraveMap", "#case.c25", "" },
            new[] { "q2", "note_Note_Well", "#case.c28", "" },
            new[] { "q3", "clue_name", "#case.c12", "#case.hint.clue_name" },
            new[] { "q3", "clue_from", "#case.c13", "#case.hint.clue_from" },
            new[] { "q3", "clue_to", "#case.c14", "#case.hint.clue_to" },
            new[] { "q3", "note_Note_LastWill", "#case.c33", "#case.hint.cellar_box" },
        };
    }

    // id, surface, offset x, offset z, first night, kind (0 person, 1 belief, 2 item)
    private static object[][] CardTable()
    {
        return new[]
        {
            new object[] { "husrev", Pantry, -0.55f, 0.0f, 1, 0 }, new object[] { "zemheri", Kitchen, -0.7f, 0.3f, 1, 1 },
            new object[] { "stove", Kitchen, 0.7f, -0.3f, 1, 2 }, new object[] { "anne", Shelf, -0.5f, 0.2f, 1, 0 },
            new object[] { "comb", Shelf, 0.0f, 0.35f, 3, 1 }, new object[] { "lamp", Grandfather, 0.6f, -0.2f, 3, 2 },
            new object[] { "gulsum", Grandfather, -0.55f, 0.35f, 3, 0 }, new object[] { "karakoncolos", Pantry, 0.55f, 0.3f, 7, 1 },
            new object[] { "key", Kitchen, 0.0f, 0.65f, 7, 2 }, new object[] { "kuymak", Shelf, 0.35f, -0.3f, 7, 1 },
            new object[] { "threshold", Cellar, 0.9f, 0.3f, 11, 2 }, new object[] { "yusuf", Cellar, -0.9f, 0.0f, 11, 0 },
            new object[] { "muhtar", Pantry, 0.1f, -0.4f, 1, 0 }, new object[] { "name", Kitchen, -0.3f, -0.5f, 1, 1 },
            new object[] { "fire", Kitchen, 0.35f, 0.5f, 1, 1 }, new object[] { "storm", Shelf, -0.2f, -0.4f, 3, 1 },
            new object[] { "imam", Grandfather, 0.1f, 0.55f, 3, 0 }, new object[] { "mimic", Pantry, -0.2f, 0.45f, 3, 1 },
            new object[] { "tarakci", Grandfather, -0.2f, -0.5f, 7, 0 }, new object[] { "doctor", Shelf, 0.3f, 0.45f, 7, 0 },
            new object[] { "chest", Pantry, 0.5f, -0.35f, 7, 2 }, new object[] { "clock", Kitchen, -0.1f, -0.7f, 7, 2 },
            new object[] { "photo", Cellar, 0.5f, -0.7f, 11, 2 }, new object[] { "tape", Cellar, -0.5f, 0.6f, 11, 2 },
        };
    }

    [MenuItem("Zemheri/Build/Mystery (Case File + Cards)")]
    public static void Build()
    {
        GameObject hud = GameObject.Find("HUD");
        GameObject player = GameObject.Find("Player");
        if (hud == null || player == null) { Debug.LogWarning("[Zemheri] Build 'Player, Props and HUD' first."); return; }
        PlayerInputReader input = player.GetComponent<PlayerInputReader>();
        HudMessages msgs = hud.GetComponent<HudMessages>();
        Physics.SyncTransforms();
        BuildJournal(hud.transform, input, msgs);
        BuildCards();
        BuildPuzzles(hud.transform, input, msgs);
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Mystery layer built.");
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
        TextMeshProUGUI heading = Phase2Builder.MakeHudText(panel.transform, "Heading", 38f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 400f), new Vector2(1500f, 90f));
        heading.color = new Color(0.9f, 0.8f, 0.55f);
        TextMeshProUGUI body = Phase2Builder.MakeHudText(panel.transform, "Body", 28f, TextAlignmentOptions.TopLeft, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1500f, 800f));
        body.color = new Color(0.92f, 0.9f, 0.84f);
        body.textWrappingMode = TextWrappingModes.Normal;
        body.richText = true;
        body.fontSizeMin = 18f; body.fontSizeMax = 28f; body.enableAutoSizing = true;
        Phase4Builder.Label(panel.transform, "Footer", "case.footer", 26f, TextAlignmentOptions.Center, new Vector2(0f, -490f), new Vector2(1400f, 60f));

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
        }
        so.ApplyModifiedProperties();
        panel.SetActive(false);
    }

    // ---------- Placement helpers ----------

    // Drops a point onto whatever is below it (table, shelf, floor). Cellar points start lower.
    private static float SurfaceY(float x, float z)
    {
        float startY = z < 0f ? -1.4f : 1.1f;
        if (Physics.Raycast(new Vector3(x, startY, z), Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore)) return hit.point.y;
        return z < 0f ? -2.68f : 0.01f;
    }

    private static GameObject Paper(string name, Transform parent, Vector2 at, float ox, float oz, Vector3 size, Material mat, float yaw)
    {
        // Pull the offset back toward the known table until the item rests on it instead of the floor.
        float floorY = at.y < 0f ? -2.7f : 0f;
        float x = at.x + ox, z = at.y + oz, sy = SurfaceY(x, z);
        if (sy < floorY + 0.3f && SurfaceY(at.x, at.y) > floorY + 0.3f)
        {
            foreach (float f in new[] { 0.6f, 0.35f, 0.15f, 0f })
            {
                x = at.x + ox * f; z = at.y + oz * f; sy = SurfaceY(x, z);
                if (sy > floorY + 0.3f) break;
            }
        }
        float y = sy + size.y * 0.5f + 0.002f;
        GameObject g = HouseBlockoutBuilder.Box(name, new Vector3(x, y, z), size, mat, parent);
        g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        return g;
    }

    private static void MakeReadable(GameObject g, NoteData note, string flag, NoteReaderUI reader, int fromNight)
    {
        NoteInteractable ni = g.AddComponent<NoteInteractable>();
        P(ni, "_note", note); P(ni, "_reader", reader); P(ni, "_flagOnRead", flag);
        if (fromNight > 0)
        {
            NightOnly n = g.AddComponent<NightOnly>();
            P(n, "_fromNight", fromNight); P(n, "_toNight", 0);
        }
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
            HouseBlockoutBuilder.Mat("Card_Person", new Color(0.62f, 0.46f, 0.32f), 0.1f),
            HouseBlockoutBuilder.Mat("Card_Belief", new Color(0.38f, 0.48f, 0.62f), 0.1f),
            HouseBlockoutBuilder.Mat("Card_Item", new Color(0.5f, 0.6f, 0.42f), 0.1f),
        };
        for (int i = 0; i < cards.Length; i++)
        {
            string id = (string)cards[i][0];
            NoteData data = HouseBlockoutBuilder.MakeNote("Card_" + id, "#card." + id + ".title", "#card." + id + ".body");
            GameObject g = Paper("Card_" + id, root.transform, (Vector2)cards[i][1], (float)cards[i][2], (float)cards[i][3], new Vector3(0.12f, 0.008f, 0.18f), mats[(int)cards[i][5]], (i * 53f) % 360f);
            MakeReadable(g, data, "card_" + id, reader, (int)cards[i][4]);
        }
    }

    // ---------- Puzzles, documents, tapes ----------

    private static void BuildPuzzles(Transform hud, PlayerInputReader input, HudMessages msgs)
    {
        Object.DestroyImmediate(GameObject.Find("MysteryProps"));
        Physics.SyncTransforms();
        GameObject root = new GameObject("MysteryProps");
        NoteReaderUI reader = Object.FindAnyObjectByType<NoteReaderUI>();
        Material paper = HouseBlockoutBuilder.Mat("Blockout_Paper", new Color(0.8f, 0.75f, 0.6f), 0.05f);
        Material tapeM = HouseBlockoutBuilder.Mat("Mystery_Tape", new Color(0.08f, 0.08f, 0.09f), 0.4f);
        Material wood = HouseBlockoutBuilder.Mat("Mystery_Wood", new Color(0.22f, 0.13f, 0.08f), 0.2f);
        Material photoM = HouseBlockoutBuilder.Mat("Mystery_Photo", new Color(0.55f, 0.52f, 0.46f), 0.1f);
        Vector3 pSize = new Vector3(0.22f, 0.012f, 0.16f);

        // Free documents lying around (id, surface, offset, night)
        NoteData Doc(string id, string key) => HouseBlockoutBuilder.MakeNote("Note_" + id, "#note." + key + ".title", "#note." + key + ".body");
        Doc1(root, reader, paper, pSize, Doc("Envelope", "envelope"), "Envelope", Grandfather, 0.35f, 0.0f, 1, 20f);
        Doc1(root, reader, paper, pSize, Doc("Ledger", "ledger"), "Ledger", Pantry, 0.3f, 0.0f, 1, 75f);
        Doc1(root, reader, paper, pSize, Doc("MotherLetter", "mother"), "MotherLetter", Grandfather, -0.3f, 0.3f, 3, 140f);
        Doc1(root, reader, paper, pSize, Doc("PantryJars", "jars"), "PantryJars", Pantry, -0.45f, -0.3f, 3, 10f);
        Doc1(root, reader, paper, pSize, Doc("Doctor", "doctor"), "Doctor", Pantry, -0.3f, 0.0f, 7, 200f);
        Doc1(root, reader, paper, pSize, Doc("Well", "well"), "Well", new Vector2(-3.5f, 1.5f), 0f, 0f, 3, 0f);
        Doc1(root, reader, paper, pSize, Doc("Scratches", "scratches"), "Scratches", Cellar, 0.5f, 0.2f, 11, 35f);
        Doc1(root, reader, paper, pSize, Doc("GraveMap", "gravemap"), "GraveMap", Cellar, 0.0f, 0.5f, 11, 95f);

        // Cassettes (flags tape_1..3) and the recorder
        for (int i = 1; i <= 3; i++)
        {
            NoteData d = HouseBlockoutBuilder.MakeNote("Note_Tape" + i, "#note.tape.title", "#note.tape" + i + ".body");
            Vector2 at = i == 1 ? Grandfather : (i == 2 ? Shelf : Cellar);
            float ox = i == 1 ? 0.0f : (i == 2 ? 0.25f : -0.4f);
            float oz = i == 1 ? -0.3f : (i == 2 ? 0.2f : 0.1f);
            GameObject g = Paper("Tape" + i, root.transform, at, ox, oz, new Vector3(0.1f, 0.02f, 0.065f), tapeM, 30f * i);
            MakeReadable(g, d, "tape_" + i, reader, i == 1 ? 3 : (i == 2 ? 7 : 11));
        }
        GameObject recorder = Paper("TapeRecorder", root.transform, Kitchen, -0.45f, 0.0f, new Vector3(0.3f, 0.12f, 0.2f), tapeM, 0f);
        AudioSource rs = recorder.AddComponent<AudioSource>();
        rs.playOnAwake = false; rs.spatialBlend = 1f; rs.minDistance = 1f; rs.maxDistance = 10f;
        CassettePlayer cp = recorder.AddComponent<CassettePlayer>();
        SerializedObject cso = new SerializedObject(cp);
        string[] tapeFlags = { "tape_1", "tape_2", "tape_3" };
        cso.FindProperty("_tapeFlags").arraySize = 3;
        cso.FindProperty("_clips").arraySize = 3;
        cso.FindProperty("_subtitleKeys").arraySize = 3;
        for (int i = 0; i < 3; i++)
        {
            cso.FindProperty("_tapeFlags").GetArrayElementAtIndex(i).stringValue = tapeFlags[i];
            cso.FindProperty("_clips").GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Voice/tr/TAPE_0" + (i + 1) + ".mp3");
            cso.FindProperty("_subtitleKeys").GetArrayElementAtIndex(i).stringValue = "#tape." + (i + 1);
        }
        cso.ApplyModifiedProperties();
        P(cp, "_source", rs); P(cp, "_hud", msgs);
        NightOnly rn = recorder.AddComponent<NightOnly>();
        P(rn, "_fromNight", 3); P(rn, "_toNight", 0);

        // Photograph pieces (p1 kitchen table, p2 in the chest, p3 cellar, p4 behind the clock)
        NoteData[] pf = new NoteData[4];
        for (int i = 0; i < 4; i++) pf[i] = HouseBlockoutBuilder.MakeNote("Note_PF" + (i + 1), "#note.pf" + (i + 1) + ".title", "#note.pf" + (i + 1) + ".body");
        GameObject p1 = Paper("PhotoPiece1", root.transform, Kitchen, 0.4f, 0.25f, new Vector3(0.1f, 0.006f, 0.08f), photoM, 60f);
        MakeReadable(p1, pf[0], "photo_p1", reader, 7);
        GameObject p3 = Paper("PhotoPiece3", root.transform, Cellar, 0.0f, -0.4f, new Vector3(0.1f, 0.006f, 0.08f), photoM, 120f);
        MakeReadable(p3, pf[2], "photo_p3", reader, 11);

        // CodeLock UI (shared by chest and clock)
        CodeLockUI lockUi = BuildLockUi(hud, input, msgs);

        // The chest (north-east room): opens with 1985 and holds the drawing, the comb receipt and a photo piece
        float cx = 10.8f, cz = 10.6f;
        float cy = SurfaceY(cx, cz);
        GameObject chest = HouseBlockoutBuilder.Box("Chest_North", new Vector3(cx, cy + 0.27f, cz), new Vector3(0.9f, 0.54f, 0.5f), wood, root.transform);
        GameObject drawing = Paper("Drawing", root.transform, new Vector2(cx, cz), -0.2f, 0f, pSize, paper, 10f);
        drawing.transform.position += Vector3.up * 0.6f;
        MakeReadable(drawing, HouseBlockoutBuilder.MakeNote("Note_ChildDrawing", "#note.drawing.title", "#note.drawing.body"), string.Empty, reader, 0);
        GameObject receipt = Paper("Receipt", root.transform, new Vector2(cx, cz), 0.15f, 0.05f, pSize, paper, 80f);
        receipt.transform.position += Vector3.up * 0.6f;
        MakeReadable(receipt, HouseBlockoutBuilder.MakeNote("Note_CombReceipt", "#note.receipt.title", "#note.receipt.body"), string.Empty, reader, 0);
        GameObject p2 = Paper("PhotoPiece2", root.transform, new Vector2(cx, cz), 0.0f, -0.12f, new Vector3(0.1f, 0.006f, 0.08f), photoM, 15f);
        p2.transform.position += Vector3.up * 0.6f;
        MakeReadable(p2, pf[1], "photo_p2", reader, 0);
        drawing.SetActive(false); receipt.SetActive(false); p2.SetActive(false);
        CodeLock chestLock = chest.AddComponent<CodeLock>();
        P(chestLock, "_code", "1985"); P(chestLock, "_titleKey", "#lock.chest"); P(chestLock, "_solvedFlag", "chest_open"); P(chestLock, "_ui", lockUi);
        SetObjects(chestLock, "_reveal", drawing, receipt, p2);

        // The wall clock (living room, south wall): stopped at the hour it comes, 0300
        GameObject clock = HouseBlockoutBuilder.Box("WallClock", new Vector3(7.5f, 1.7f, 0.2f), new Vector3(0.4f, 0.4f, 0.1f), wood, root.transform);
        GameObject hour = Paper("HourNote", root.transform, new Vector2(7.5f, 0.55f), 0f, 0f, pSize, paper, 0f);
        MakeReadable(hour, HouseBlockoutBuilder.MakeNote("Note_Hour", "#note.hour.title", "#note.hour.body"), string.Empty, reader, 0);
        GameObject p4 = Paper("PhotoPiece4", root.transform, new Vector2(7.5f, 0.55f), 0.3f, 0f, new Vector3(0.1f, 0.006f, 0.08f), photoM, 170f);
        MakeReadable(p4, pf[3], "photo_p4", reader, 0);
        hour.SetActive(false); p4.SetActive(false);
        CodeLock clockLock = clock.AddComponent<CodeLock>();
        P(clockLock, "_code", "0300"); P(clockLock, "_titleKey", "#lock.clock"); P(clockLock, "_solvedFlag", "clock_solved"); P(clockLock, "_ui", lockUi);
        SetObjects(clockLock, "_reveal", hour, p4);

        // Collect-them-all rule: four photo pieces make the whole photograph
        GameObject horror = GameObject.Find("Horror");
        FlagCombiner old = horror.GetComponent<FlagCombiner>();
        if (old != null) Object.DestroyImmediate(old);
        FlagCombiner fc = horror.AddComponent<FlagCombiner>();
        SerializedObject fso = new SerializedObject(fc);
        SerializedProperty rules = fso.FindProperty("_rules");
        rules.arraySize = 1;
        SerializedProperty r0 = rules.GetArrayElementAtIndex(0);
        r0.FindPropertyRelative("Result").stringValue = "photo_complete";
        SerializedProperty req = r0.FindPropertyRelative("Required");
        req.arraySize = 4;
        for (int i = 0; i < 4; i++) req.GetArrayElementAtIndex(i).stringValue = "photo_p" + (i + 1);
        fso.ApplyModifiedProperties();
    }

    private static void Doc1(GameObject root, NoteReaderUI reader, Material paper, Vector3 size, NoteData data, string name, Vector2 at, float ox, float oz, int night, float yaw)
    {
        GameObject g = Paper("Doc_" + name, root.transform, at, ox, oz, size, paper, yaw);
        MakeReadable(g, data, string.Empty, reader, night);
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
        GameObject panel = Phase4Builder.Panel(root.transform, "Panel", new Color(0.03f, 0.03f, 0.03f, 0.9f));
        TextMeshProUGUI title = Phase2Builder.MakeHudText(panel.transform, "Title", 40f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1500f, 90f));
        title.color = new Color(0.9f, 0.8f, 0.55f);
        TextMeshProUGUI digits = Phase2Builder.MakeHudText(panel.transform, "Digits", 130f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1200f, 220f));
        digits.color = new Color(0.92f, 0.9f, 0.84f);
        digits.richText = true;
        Phase4Builder.Label(panel.transform, "Footer", "lock.footer", 26f, TextAlignmentOptions.Center, new Vector2(0f, -260f), new Vector2(1800f, 60f));
        CodeLockUI ui = root.AddComponent<CodeLockUI>();
        P(ui, "_input", input); P(ui, "_hud", msgs); P(ui, "_panel", panel); P(ui, "_title", title); P(ui, "_digits", digits);
        panel.SetActive(false);
        return ui;
    }
}
