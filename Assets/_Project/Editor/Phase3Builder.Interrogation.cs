using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Night 12 final interrogation ScriptableObject and HUD panel setup for Phase3Builder.
/// </summary>
public static partial class Phase3Builder
{
    private static void BuildInterrogation(GameObject horror, ScareDirector director)
    {
        InterrogationData data = Phase2Builder.LoadOrCreate<InterrogationData>(SoDir + "Interrogation_Night12.asset");
        SerializedObject so = new SerializedObject(data);
        so.FindProperty("_speakerKey").stringValue = "#speaker.karakoncolos";
        so.FindProperty("_mysteryAckKey").stringValue = "#karakoncolos.mystery_ack";
        so.FindProperty("_willAckKey").stringValue = "#voice.N12_KARAKONCOLOS_WILL_ACK";
        so.FindProperty("_willRequiredFlag").stringValue = "read_last_will";

        (string prompt, (string text, AnswerOutcome outcome, string flag, bool hideWhenLocked, string flagOnChoose, string reaction)[] options)[] qs =
        {
            ("#karakoncolos.q1", new[]
            {
                ("#answer.q1.deniz", AnswerOutcome.Self, "", false, "", ""),
                ("#answer.q1.yusuf", AnswerOutcome.Brother, "", false, "", ""),
                ("#answer.q1.husrev", AnswerOutcome.Correct, "clue_name", false, "", ""),
                ("#answer.q1.husrev_will", AnswerOutcome.Correct, "read_last_will", true, "answered_with_will", "#voice.N12_REACT_KARAKONCOLOS_WILL")
            }),
            ("#karakoncolos.q2", new[]
            {
                ("#answer.q2.istanbul", AnswerOutcome.Wrong, "", false, "", ""),
                ("#answer.q2.snow", AnswerOutcome.Correct, "clue_from", false, "", ""),
                ("#answer.q2.house", AnswerOutcome.Wrong, "", false, "", ""),
                ("#answer.q2.mirror_tag", AnswerOutcome.Correct, "read_yusuf_tag", true, "answered_with_yusuf_tag", "#voice.N12_REACT_KARAKONCOLOS_TAG")
            }),
            ("#karakoncolos.q3", new[]
            {
                ("#answer.q3.stove", AnswerOutcome.Wrong, "", false, "", ""),
                ("#answer.q3.home", AnswerOutcome.Correct, "clue_to", false, "", ""),
                ("#answer.q3.nowhere", AnswerOutcome.Wrong, "", false, "", ""),
                ("#answer.q3.stone_epitaph", AnswerOutcome.Correct, "read_last_will", true, "answered_with_epitaph", "#voice.N12_REACT_KARAKONCOLOS_EPITAPH")
            })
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
                o.FindPropertyRelative("HideWhenLocked").boolValue = qs[i].options[k].hideWhenLocked;
                o.FindPropertyRelative("FlagOnChoose").stringValue = qs[i].options[k].flagOnChoose;
                o.FindPropertyRelative("ReactionLineKey").stringValue = qs[i].options[k].reaction;
            }
        }
        SetEnding(so, "_good", "#end.good.title", "#end.good.body");
        SetEnding(so, "_goodTrue", "#end.good_true.title", "#end.good_true.body");
        SetEnding(so, "_goodWill", "#end.good_will.title", "#end.good_will.body");
        SetEnding(so, "_self", "#end.deniz.title", "#end.deniz.body");
        SetEnding(so, "_brother", "#end.yusuf.title", "#end.yusuf.body");
        SetEnding(so, "_brotherTruth", "#end.yusuf_truth.title", "#end.yusuf_truth.body");
        SetEnding(so, "_comb", "#end.comb.title", "#end.comb.body");
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(data);

        // UI panel with clean non-overlapping framed layout and VerticalLayoutGroup for options
        GameObject hudGo = GameObject.Find("HUD");
        GameObject panel = new GameObject("Interrogation");
        panel.transform.SetParent(hudGo.transform, false);
        RectTransform prt = panel.AddComponent<RectTransform>();
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
        // Transparent upper viewport so player watches Karakoncolos live in the snow through the open Front Door!
        UnityEngine.UI.Image dim = Phase2Builder.MakeFullImage(panel.transform, "Dim", new Color(0.01f, 0.01f, 0.02f, 0.24f));
        dim.raycastTarget = true;

        TextMeshProUGUI speaker = Phase2Builder.MakeHudText(panel.transform, "Speaker", 28f, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(1200f, 46f));
        speaker.color = new Color(0.75f, 0.84f, 1f, 0.94f);

        TextMeshProUGUI question = Phase2Builder.MakeHudText(panel.transform, "Question", 40f, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(1440f, 100f));
        question.enableAutoSizing = true; question.fontSizeMin = 24f; question.fontSizeMax = 40f;

        GameObject optGroup = new GameObject("OptionsGroup", typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup));
        optGroup.transform.SetParent(panel.transform, false);
        RectTransform ogrt = optGroup.GetComponent<RectTransform>();
        ogrt.anchorMin = new Vector2(0.5f, 0f); ogrt.anchorMax = new Vector2(0.5f, 0f);
        ogrt.pivot = new Vector2(0.5f, 0f);
        ogrt.anchoredPosition = new Vector2(0f, 160f);
        ogrt.sizeDelta = new Vector2(1080f, 290f);
        UnityEngine.UI.VerticalLayoutGroup vlg = optGroup.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
        vlg.spacing = 14f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        TextMeshProUGUI[] opts4 = new TextMeshProUGUI[4];
        for (int i = 0; i < 4; i++)
        {
            GameObject row = new GameObject("OptionRow_" + i, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(UnityEngine.UI.LayoutElement));
            row.transform.SetParent(optGroup.transform, false);
            row.GetComponent<UnityEngine.UI.Image>().color = new Color(0.09f, 0.08f, 0.08f, 0.72f);
            UnityEngine.UI.LayoutElement le = row.GetComponent<UnityEngine.UI.LayoutElement>();
            le.preferredHeight = 64f; le.minHeight = 54f;

            opts4[i] = Phase2Builder.MakeHudText(row.transform, "Option" + i, 28f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform ort = opts4[i].rectTransform;
            ort.anchorMin = Vector2.zero; ort.anchorMax = Vector2.one;
            ort.offsetMin = new Vector2(22f, 4f); ort.offsetMax = new Vector2(-22f, -4f);
            opts4[i].enableAutoSizing = true;
            opts4[i].fontSizeMin = 18f;
            opts4[i].fontSizeMax = 28f;
            opts4[i].raycastTarget = false;
        }
        TextMeshProUGUI hint = Phase2Builder.MakeHudText(panel.transform, "Hint", 22f, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 95f), new Vector2(1380f, 110f));
        hint.color = new Color(1f, 1f, 1f, 0.72f);
        hint.enableAutoSizing = true; hint.fontSizeMin = 16f; hint.fontSizeMax = 22f;
        panel.SetActive(false);

        InterrogationSystem sys = horror.AddComponent<InterrogationSystem>();
        P(sys, "_data", data);
        P(sys, "_input", GameObject.Find("Player").GetComponent<PlayerInputReader>());
        P(sys, "_director", director);
        P(sys, "_ending", horror.GetComponent<EndingController>());
        P(sys, "_panel", panel); P(sys, "_speaker", speaker); P(sys, "_question", question); P(sys, "_hint", hint);
        P(sys, "_lungeStingClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/monster_sting_dark.wav"));
        P(sys, "_dawnCalmClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/dawn_wind_calm.wav"));
        SerializedObject sysSo = new SerializedObject(sys);
        SerializedProperty labels = sysSo.FindProperty("_optionLabels");
        labels.arraySize = 4;
        for (int i = 0; i < 4; i++) labels.GetArrayElementAtIndex(i).objectReferenceValue = opts4[i];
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
