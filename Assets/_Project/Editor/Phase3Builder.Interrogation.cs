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
