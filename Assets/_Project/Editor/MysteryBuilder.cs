using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the mystery layer: the case file UI (J) and the collectible Village Cards placed around the house.
/// Data lives in the tables below, so a new clue or card is one line. Runs inside "Player, Props and HUD".
/// </summary>
public static class MysteryBuilder
{
    private static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);

    // group, flag, body key
    private static string[][] ClueTable()
    {
        return new[]
    {
        new[] { "q1", "note_Note_Journal_01", "#case.c1" },
        new[] { "q1", "note_Note_TornPage_01", "#case.c2" },
        new[] { "q1", "note_Note_Journal_02", "#case.c3" },
        new[] { "q1", "combs_locked", "#case.c4" },
        new[] { "q1", "note_Note_Journal_03", "#case.c5" },
        new[] { "q1", "kuymak_left", "#case.c6" },
        new[] { "q2", "note_Note_TornPage_02", "#case.c7" },
        new[] { "q2", "note_Note_TornPage_03", "#case.c8" },
        new[] { "q2", "note_Note_TornPage_04", "#case.c9" },
        new[] { "q2", "note_Note_Record", "#case.c10" },
        new[] { "q2", "note_Note_Photo", "#case.c11" },
        new[] { "q3", "clue_name", "#case.c12" },
        new[] { "q3", "clue_from", "#case.c13" },
        new[] { "q3", "clue_to", "#case.c14" },
    };
    }

    // id, x, z, first night, kind (0 person, 1 belief, 2 item)
    private static object[][] CardTable()
    {
        return new[]
    {
        new object[] { "husrev", 1.5f, 2.0f, 1, 0 }, new object[] { "zemheri", 4.5f, 1.0f, 1, 1 },
        new object[] { "stove", 2.0f, 4.0f, 1, 2 }, new object[] { "anne", 8.5f, 1.2f, 1, 0 },
        new object[] { "comb", 10.5f, 4.5f, 3, 1 }, new object[] { "lamp", 8.0f, 4.0f, 3, 2 },
        new object[] { "gulsum", 2.5f, 8.0f, 3, 0 }, new object[] { "karakoncolos", 9.5f, 8.0f, 7, 1 },
        new object[] { "key", 2.5f, 10.0f, 7, 2 }, new object[] { "kuymak", 9.5f, 10.2f, 7, 1 },
        new object[] { "threshold", 11.0f, 2.0f, 11, 2 }, new object[] { "yusuf", 5.2f, 6.0f, 11, 0 },
    };
    }

    [MenuItem("Zemheri/Build/Mystery (Case File + Cards)")]
    public static void Build()
    {
        GameObject hud = GameObject.Find("HUD");
        GameObject player = GameObject.Find("Player");
        if (hud == null || player == null) { Debug.LogWarning("[Zemheri] Build 'Player, Props and HUD' first."); return; }
        BuildJournal(hud.transform, player.GetComponent<PlayerInputReader>(), hud.GetComponent<HudMessages>());
        BuildCards();
        Debug.Log("[Zemheri] Mystery layer built.");
    }

    private static void BuildJournal(Transform hud, PlayerInputReader input, HudMessages msgs)
    {
        string[][] Clues = ClueTable();
        object[][] Cards = CardTable();
        Transform old = hud.Find("CaseJournal");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject root = new GameObject("CaseJournal", typeof(RectTransform));
        root.transform.SetParent(hud, false);
        Phase4Builder.Stretch(root);
        GameObject panel = Phase4Builder.Panel(root.transform, "Panel", new Color(0.05f, 0.04f, 0.035f, 0.94f));
        TextMeshProUGUI heading = Phase2Builder.MakeHudText(panel.transform, "Heading", 38f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 400f), new Vector2(1500f, 90f));
        heading.color = new Color(0.9f, 0.8f, 0.55f);
        TextMeshProUGUI body = Phase2Builder.MakeHudText(panel.transform, "Body", 30f, TextAlignmentOptions.TopLeft, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1400f, 700f));
        body.color = new Color(0.92f, 0.9f, 0.84f);
        body.textWrappingMode = TextWrappingModes.Normal;
        body.richText = true;
        Phase4Builder.Label(panel.transform, "Footer", "case.footer", 26f, TextAlignmentOptions.Center, new Vector2(0f, -470f), new Vector2(1400f, 60f));

        CaseJournalUI ui = root.AddComponent<CaseJournalUI>();
        P(ui, "_input", input); P(ui, "_hud", msgs);
        P(ui, "_panel", panel); P(ui, "_heading", heading); P(ui, "_body", body);

        SerializedObject so = new SerializedObject(ui);
        SerializedProperty list = so.FindProperty("_entries");
        int total = Clues.Length + Cards.Length;
        list.arraySize = total;
        for (int i = 0; i < Clues.Length; i++)
        {
            SerializedProperty e = list.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("Group").stringValue = Clues[i][0];
            e.FindPropertyRelative("Flag").stringValue = Clues[i][1];
            e.FindPropertyRelative("TitleKey").stringValue = string.Empty;
            e.FindPropertyRelative("BodyKey").stringValue = Clues[i][2];
        }
        for (int i = 0; i < Cards.Length; i++)
        {
            string id = (string)Cards[i][0];
            SerializedProperty e = list.GetArrayElementAtIndex(Clues.Length + i);
            e.FindPropertyRelative("Group").stringValue = "cards";
            e.FindPropertyRelative("Flag").stringValue = "card_" + id;
            e.FindPropertyRelative("TitleKey").stringValue = "#card." + id + ".title";
            e.FindPropertyRelative("BodyKey").stringValue = "#card." + id + ".body";
        }
        so.ApplyModifiedProperties();
        panel.SetActive(false);
    }

    private static void BuildCards()
    {
        object[][] Cards = CardTable();
        Object.DestroyImmediate(GameObject.Find("VillageCards"));
        GameObject root = new GameObject("VillageCards");
        Physics.SyncTransforms();
        NoteReaderUI reader = Object.FindAnyObjectByType<NoteReaderUI>();
        Material[] mats =
        {
            HouseBlockoutBuilder.Mat("Card_Person", new Color(0.62f, 0.46f, 0.32f), 0.1f),
            HouseBlockoutBuilder.Mat("Card_Belief", new Color(0.38f, 0.48f, 0.62f), 0.1f),
            HouseBlockoutBuilder.Mat("Card_Item", new Color(0.5f, 0.6f, 0.42f), 0.1f),
        };
        for (int i = 0; i < Cards.Length; i++)
        {
            string id = (string)Cards[i][0];
            float x = (float)Cards[i][1], z = (float)Cards[i][2];
            int night = (int)Cards[i][3], kind = (int)Cards[i][4];
            NoteData data = HouseBlockoutBuilder.MakeNote("Card_" + id, "#card." + id + ".title", "#card." + id + ".body");
            float y = 0.02f;
            if (Physics.Raycast(new Vector3(x, 1.1f, z), Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore)) y = hit.point.y + 0.006f;
            GameObject g = HouseBlockoutBuilder.Box("Card_" + id, new Vector3(x, y, z), new Vector3(0.12f, 0.008f, 0.18f), mats[kind], root.transform);
            g.transform.rotation = Quaternion.Euler(0f, (i * 53f) % 360f, 0f);
            NoteInteractable ni = g.AddComponent<NoteInteractable>();
            P(ni, "_note", data); P(ni, "_reader", reader); P(ni, "_flagOnRead", "card_" + id);
            NightOnly n = g.AddComponent<NightOnly>();
            P(n, "_fromNight", night); P(n, "_toNight", 0);
        }
        AssetDatabase.SaveAssets();
    }
}
