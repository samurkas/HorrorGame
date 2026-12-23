using UnityEditor;
using UnityEngine;

/// <summary>
/// Night 3, 7, 11, and 12 scare event timelines, grandfather door voice data and the act 4 phone call for
/// Phase3Builder.
/// </summary>
public static partial class Phase3Builder
{
    // Story beats NightManager drives that Phase6Builder (which wires the other calls) does not know about.
    private static void WireStoryBeats()
    {
        NightManager nights = Object.FindAnyObjectByType<NightManager>();
        if (nights == null) { Debug.LogError("[Zemheri] NightManager not found: build Phase 2 first."); return; }
        P(nights, "_callMotherLast", BuildLastMotherCall());
        P(nights, "_candlePuff", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/candle_puff.wav"));
    }

    /// <summary>Act 4: the real Mother's last call, once the barn is open.</summary>
    private static PhoneCallData BuildLastMotherCall()
    {
        Phase2Builder.EnsureFolder(SoDir + "Calls");
        PhoneCallData call = Phase2Builder.LoadOrCreate<PhoneCallData>(SoDir + "Calls/Call_Mother_N11.asset");
        SerializedObject so = new SerializedObject(call);
        so.FindProperty("_id").stringValue = "N11_MOTHER";
        so.FindProperty("_caller").stringValue = "#speaker.mother";
        so.FindProperty("_doneFlag").stringValue = "call_mother_11";
        so.FindProperty("_isFake").boolValue = false;
        so.FindProperty("_fearOnAnswer").floatValue = 0f;
        so.FindProperty("_onAnswer").objectReferenceValue = null;
        string[] ids = { "N11_MOTHER_01", "N11_MOTHER_02" };
        float[] seconds = { 6f, 5.5f };   // used only while a voice file is missing
        SerializedProperty lines = so.FindProperty("_lines");
        lines.arraySize = ids.Length;
        for (int i = 0; i < ids.Length; i++)
        {
            SerializedProperty l = lines.GetArrayElementAtIndex(i);
            l.FindPropertyRelative("Id").stringValue = ids[i];
            l.FindPropertyRelative("Text").stringValue = "#phone." + ids[i];
            l.FindPropertyRelative("FallbackSeconds").floatValue = seconds[i];
            l.FindPropertyRelative("PauseAfter").floatValue = 1.1f;
            l.FindPropertyRelative("FromPlayer").boolValue = false;
            l.FindPropertyRelative("Clip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Voice/tr/" + ids[i] + ".mp3");
        }
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(call);
        return call;
    }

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
        ScareEventData n12Flicker = Phase2Builder.MakeScare("N12_FLICKER", ScareTrigger.Manual, 0f, "", StoveCondition.Any, true, false,
            A(ScareActionType.FlickerFlashlight, 0f, "", ProceduralSound.None, 1f, 5f, 1f),
            A(ScareActionType.FlickerLights, 0.2f, "Kitchen", ProceduralSound.None, 1f, 4f));
        ScareEventData n12Summon = Phase2Builder.MakeScare("N12_SUMMON", ScareTrigger.Manual, 0f, "", StoveCondition.Any, true, false,
            A(ScareActionType.Apparition, 0f, "Figure_Door", ProceduralSound.None, 1f, 900f),
            A(ScareActionType.Tremble, 0f, "", ProceduralSound.None, 1f, 900f, 0.75f));
        ScareEventData[] n12 =
        {
            n12Flicker,
            n12Summon,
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

        // Make key story-beat scares Manual so NightManager (Single-Chapter Director) fires them cleanly on story milestones
        ScareEventData n07Power = Phase2Builder.MakeScare("N07_POWER", ScareTrigger.Manual, 0f, "", StoveCondition.Any, true, false,
            A(ScareActionType.LightsOut, 0f, "Kitchen", ProceduralSound.None, 1f, 0f),
            A(ScareActionType.Subtitle, 0.4f, "", ProceduralSound.None, 1f, 5f, 0.5f, "#sys.n07_power"));
        ScareEventData n07Window = Phase2Builder.MakeScare("N07_WINDOW", ScareTrigger.Manual, 0f, "", StoveCondition.Any, true, true,
            A(ScareActionType.Apparition, 0f, "Figure_Window", ProceduralSound.None, 1f, 1.3f),
            A(ScareActionType.PlaySound, 0f, "Door_Front", ProceduralSound.Thump, 0.9f),
            A(ScareActionType.Tremble, 0.2f, "", ProceduralSound.None, 1f, 10f, 0.7f));
        ScareEventData n07Behind = Phase2Builder.MakeScare("N07_BEHIND", ScareTrigger.Manual, 0f, "", StoveCondition.Any, true, true,
            A(ScareActionType.AppearBehind, 0f, "Figure_Behind", ProceduralSound.Creak, 1f, 6f, 1.8f));
        ScareEventData n11Trapdoor = Phase2Builder.MakeScare("N11_TRAPDOOR", ScareTrigger.Manual, 0f, "", StoveCondition.Any, true, false,
            A(ScareActionType.PlaySound, 0f, "Cellar", ProceduralSound.Knock, 0.9f),
            A(ScareActionType.Subtitle, 0.4f, "", ProceduralSound.None, 1f, 5f, 0.5f, "#sys.n11_trapdoor"));
        ScareEventData pantryScratch = AssetDatabase.LoadAssetAtPath<ScareEventData>(SoDir + "Scares/Scare_N01_PANTRY_SCRATCH.asset");
        ScareEventData lateKnock = AssetDatabase.LoadAssetAtPath<ScareEventData>(SoDir + "Scares/Scare_N01_LATE_KNOCK.asset");
        ConfigureNight("Night_01", 3600f, 4, "#lead.read_journal", new string[0],
            new[] { pantryScratch, lateKnock, n07Power, n07Window, n07Behind, n11Trapdoor, n12Flicker, n12Summon });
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
}
