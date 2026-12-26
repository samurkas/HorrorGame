using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Final interrogation ScriptableObject and HUD panel setup for Phase3Builder. Also called by
/// FinaleBuilder, so it can be run again on a built scene.
/// </summary>
public static partial class Phase3Builder
{
    private const string VoiceDir = "Assets/_Project/Audio/Voice/";

    internal static void BuildInterrogation(GameObject horror, ScareDirector director)
    {
        InterrogationData data = BuildInterrogationData();

        // UI panel with clean non-overlapping framed layout and VerticalLayoutGroup for options
        GameObject hudGo = GameObject.Find("HUD");
        int siblingIndex = -1;
        for (Transform old = hudGo.transform.Find("Interrogation"); old != null; old = hudGo.transform.Find("Interrogation"))
        {
            siblingIndex = old.GetSiblingIndex();
            Object.DestroyImmediate(old.gameObject);
        }
        GameObject panel = new GameObject("Interrogation");
        panel.transform.SetParent(hudGo.transform, false);
        if (siblingIndex >= 0) panel.transform.SetSiblingIndex(siblingIndex);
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
        TextMeshProUGUI hint = Phase2Builder.MakeHudText(panel.transform, "Hint", 22f, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 66f), new Vector2(1380f, 110f));   // clear of the fourth answer
        hint.color = new Color(1f, 1f, 1f, 0.72f);
        hint.enableAutoSizing = true; hint.fontSizeMin = 16f; hint.fontSizeMax = 22f;
        panel.SetActive(false);

        // Reused when present: PauseMenu, ScareDirector and others hold references to it.
        InterrogationSystem sys = horror.GetComponent<InterrogationSystem>();
        if (sys == null) sys = horror.AddComponent<InterrogationSystem>();
        P(sys, "_data", data);
        P(sys, "_input", GameObject.Find("Player").GetComponent<PlayerInputReader>());
        P(sys, "_director", director);
        P(sys, "_ending", horror.GetComponent<EndingController>());
        P(sys, "_panel", panel); P(sys, "_speaker", speaker); P(sys, "_question", question); P(sys, "_hint", hint);
        P(sys, "_dim", dim);
        P(sys, "_breathClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/monster_breath_close.wav"));
        P(sys, "_lungeStingClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/monster_sting_dark.wav"));
        P(sys, "_ironStrikeClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/iron_strike_1.mp3"));
        SerializedObject sysSo = new SerializedObject(sys);
        SerializedProperty labels = sysSo.FindProperty("_optionLabels");
        labels.arraySize = 4;
        for (int i = 0; i < 4; i++) labels.GetArrayElementAtIndex(i).objectReferenceValue = opts4[i];
        sysSo.ApplyModifiedProperties();
        P(director, "_interrogation", sys);
    }

    private static InterrogationData BuildInterrogationData()
    {
        InterrogationData data = Phase2Builder.LoadOrCreate<InterrogationData>(SoDir + "Interrogation_Night12.asset");
        SerializedObject so = new SerializedObject(data);
        so.FindProperty("_speakerKey").stringValue = "#speaker.karakoncolos";

        (string prompt, (string text, AnswerOutcome outcome, string flag, string reaction)[] options)[] qs =
        {
            ("#karakoncolos.q1", new[]
            {
                ("#answer.q1.deniz", AnswerOutcome.Self, "", "N12_REACT_DENIZ"),
                ("#answer.q1.husrev", AnswerOutcome.Husrev, "", "N12_REACT_HUSREV"),
                ("#answer.q1.yusuf", AnswerOutcome.Yusuf, "", "N12_REACT_YUSUF"),
                ("#answer.q1.noname", AnswerOutcome.Correct, "read_rule_five", "N12_REACT_NONAME")
            }),
            ("#karakoncolos.q2", new[]
            {
                ("#answer.q2.istanbul", AnswerOutcome.Wrong, "", ""),
                ("#answer.q2.house", AnswerOutcome.Wrong, "", ""),
                ("#answer.q2.fromsnow", AnswerOutcome.Correct, "first_memory_seen", "")
            }),
            ("#karakoncolos.q3", new[]
            {
                ("#answer.q3.stove", AnswerOutcome.Wrong, "", ""),
                ("#answer.q3.nowhere", AnswerOutcome.Wrong, "", ""),
                ("#answer.q3.kara", AnswerOutcome.Correct, "read_rule_five", "N12_REACT_KARA")
            })
        };
        SerializedProperty list = so.FindProperty("_questions");
        list.arraySize = qs.Length;
        for (int i = 0; i < qs.Length; i++)
        {
            SerializedProperty q = list.GetArrayElementAtIndex(i);
            string questionId = "N12_QUESTION_KARAKONCOLOS_0" + (i + 1);
            q.FindPropertyRelative("PromptKey").stringValue = qs[i].prompt;
            q.FindPropertyRelative("Voice").objectReferenceValue = VoiceClip("tr", questionId);
            SetOverrides(q.FindPropertyRelative("LocalizedVoice"), VoiceClip("en", questionId));
            SerializedProperty opts = q.FindPropertyRelative("Options");
            opts.arraySize = qs[i].options.Length;
            for (int k = 0; k < qs[i].options.Length; k++)
            {
                SerializedProperty o = opts.GetArrayElementAtIndex(k);
                string reaction = qs[i].options[k].reaction;
                o.FindPropertyRelative("TextKey").stringValue = qs[i].options[k].text;
                o.FindPropertyRelative("Outcome").enumValueIndex = (int)qs[i].options[k].outcome;
                o.FindPropertyRelative("RequiredFlag").stringValue = qs[i].options[k].flag;
                o.FindPropertyRelative("HideWhenLocked").boolValue = false;
                o.FindPropertyRelative("FlagOnChoose").stringValue = "";
                o.FindPropertyRelative("ReactionLineKey").stringValue = reaction.Length > 0 ? "#voice." + reaction : "";
                SetFinaleVoice(o.FindPropertyRelative("ReactionVoice"), reaction);
            }
        }
        SetEnding(so, "_kara", "#end.kara.title", "#end.kara.body");
        SetEnding(so, "_stay", "#end.stay.title", "#end.stay.body");
        SetEnding(so, "_brother", "#end.brother.title", "#end.brother.body");
        SetEnding(so, "_comb", "#end.comb.title", "#end.comb.body");
        SetEnding(so, "_yusuf", "#end.yusuf.title", "#end.yusuf.body");
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(data);
        return data;
    }

    private static void SetEnding(SerializedObject so, string field, string title, string body)
    {
        SerializedProperty e = so.FindProperty(field);
        e.FindPropertyRelative("TitleKey").stringValue = title;
        e.FindPropertyRelative("BodyKey").stringValue = body;
    }

    /// <summary>Fills a FinaleVoice field with the clips of a line id; an empty id clears it.</summary>
    internal static void SetFinaleVoice(SerializedProperty voice, string id)
    {
        AudioClip turkish = null;
        AudioClip english = null;
        if (!string.IsNullOrEmpty(id))
        {
            turkish = VoiceClip("tr", id);
            english = VoiceClip("en", id);
            if (turkish == null || english == null)
                Debug.LogWarning("[Zemheri] Voice clip missing for " + id + " (tr: " + (turkish != null) + ", en: " + (english != null) + "). Run this builder again once it exists.");
        }
        voice.FindPropertyRelative("Clip").objectReferenceValue = turkish;
        SetOverrides(voice.FindPropertyRelative("Localized"), english);
    }

    private static AudioClip VoiceClip(string locale, string id) =>
        AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceDir + locale + "/" + id + ".mp3");

    private static void SetOverrides(SerializedProperty localized, AudioClip english)
    {
        SerializedProperty list = localized.FindPropertyRelative("_overrides");
        list.arraySize = english != null ? 1 : 0;
        if (english == null) return;
        SerializedProperty entry = list.GetArrayElementAtIndex(0);
        entry.FindPropertyRelative("LocaleCode").stringValue = "en";
        entry.FindPropertyRelative("Clip").objectReferenceValue = english;
    }
}
