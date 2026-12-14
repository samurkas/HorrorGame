using UnityEditor;
using UnityEngine;

/// <summary>
/// ScriptableObject data asset builders for Phase 2 (Night 1 events, door voice, and night assets).
/// </summary>
public static partial class Phase2Builder
{
    public static void BuildNightData(NightManager nights, HudMessages hud)
    {
        // Door voice: the mother (voice clips are added after ElevenLabs generation; see Diyaloglar.md)
        DoorVoiceData mother = LoadOrCreate<DoorVoiceData>(SoDir + "Voices/DoorVoice_Mother_N01.asset");
        SerializedObject vo = new SerializedObject(mother);
        vo.FindProperty("_speaker").stringValue = "#speaker.mother";
        vo.FindProperty("_knockCount").intValue = 3;
        vo.FindProperty("_patienceSeconds").floatValue = 9f;
        SerializedProperty lines = vo.FindProperty("_lines");
        string[,] data =
        {
            { "N01_DOOR_MOTHER_01" },
            { "N01_DOOR_MOTHER_02" },
            { "N01_DOOR_MOTHER_03" }
        };
        lines.arraySize = data.GetLength(0);
        for (int i = 0; i < data.GetLength(0); i++)
        {
            SerializedProperty l = lines.GetArrayElementAtIndex(i);
            l.FindPropertyRelative("Id").stringValue = data[i, 0];
            l.FindPropertyRelative("Text").stringValue = "#voice." + data[i, 0];
            l.FindPropertyRelative("FallbackSeconds").floatValue = 3.6f;
            l.FindPropertyRelative("PauseAfter").floatValue = 2.2f;
            AudioClip trClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Voice/tr/" + data[i, 0] + ".mp3");
            l.FindPropertyRelative("Clip").objectReferenceValue = trClip;
        }
        vo.FindProperty("_fearOnAnswer").floatValue = 0.65f;
        vo.FindProperty("_fearSeconds").floatValue = 40f;
        vo.FindProperty("_answeredSubtitle").stringValue = "#sys.answered";
        vo.FindProperty("_endingTitle").stringValue = "#end.door.title";
        vo.FindProperty("_endingBody").stringValue = "#end.door.body";
        vo.FindProperty("_resolvedSubtitle").stringValue = "#sys.resolved";
        vo.ApplyModifiedProperties();
        EditorUtility.SetDirty(mother);

        // Events
        ScareEventData creak = MakeScare("N01_CREAK_BEDROOM", ScareTrigger.NightTime, 75f, "", StoveCondition.Any, true, false,
            A(ScareActionType.PlaySound, 0f, "Bedroom", ProceduralSound.Creak, 0.8f));
        ScareEventData flicker = MakeScare("N01_FLICKER", ScareTrigger.NightTime, 150f, "", StoveCondition.Any, true, false,
            A(ScareActionType.FlickerFlashlight, 0f, "", ProceduralSound.None, 1f, 4f, 0.8f),
            A(ScareActionType.FlickerLights, 0.5f, "Kitchen", ProceduralSound.None, 1f, 3f));
        ScareEventData pantry = MakeScare("N01_PANTRY_SCRATCH", ScareTrigger.Zone, 0f, "Pantry", StoveCondition.Any, true, false,
            A(ScareActionType.PlaySound, 1.0f, "Pantry", ProceduralSound.Scratch, 0.9f),
            A(ScareActionType.Subtitle, 0.5f, "", ProceduralSound.None, 1f, 4f, 0.5f, "#sys.pantry_scratch"));
        ScareEventData afterAnswer = MakeScare("N01_AFTER_ANSWER", ScareTrigger.Manual, 0f, "", StoveCondition.Any, true, true,
            A(ScareActionType.DoorSlam, 1.0f, "Door_Bedroom", ProceduralSound.Thump, 1f),
            A(ScareActionType.LightsOut, 0.4f, "Kitchen", ProceduralSound.None, 1f, 8f),
            A(ScareActionType.PlaySound, 0.8f, "Grandfather", ProceduralSound.Thump, 0.9f));
        ScareEventData doorMother = MakeScare("N01_DOOR_MOTHER", ScareTrigger.NightTime, 240f, "", StoveCondition.Any, true, false,
            A(ScareActionType.StartDoorVoice, 0f, "", ProceduralSound.None, 1f, 0f, 0f, "", mother));
        ScareEventData lateKnock = MakeScare("N01_LATE_KNOCK", ScareTrigger.NightTime, 330f, "", StoveCondition.Out, true, false,
            A(ScareActionType.Knock, 0f, "Door_Front", ProceduralSound.None, 1f, 0f, 5f),
            A(ScareActionType.Subtitle, 0.5f, "", ProceduralSound.None, 1f, 5f, 0.5f, "#sys.stove_out"));
        SetObjectRef(mother, "_onAnswer", afterAnswer);

        NightData n1 = MakeNight("Night_01", 1, "#night.01.title", "#night.01.subtitle", "#night.01.done", 420f, 0.3f, 0.85f, 1f, 1f, 1,
            new Object[] { creak, flicker, pantry, doorMother, lateKnock });
        NightData n3 = MakeNight("Night_03", 3, "#night.03.title", "#night.03.subtitle", "#night.03.done", 300f, 0.5f, 0.9f, 1.1f, 1.1f, 1, new Object[0]);
        NightData n7 = MakeNight("Night_07", 7, "#night.07.title", "#night.07.subtitle", "#night.07.done", 300f, 0.6f, 1f, 1.2f, 1.2f, 2, new Object[0]);
        NightData n11 = MakeNight("Night_11", 11, "#night.11.title", "#night.11.subtitle", "#night.11.done", 300f, 0.7f, 1f, 1.3f, 1.3f, 2, new Object[0]);
        NightData n12 = MakeNight("Night_12", 12, "#night.12.title", "#night.12.subtitle", "#night.12.done", 300f, 0.9f, 1f, 1.3f, 1.4f, 2, new Object[0]);

        SerializedObject so = new SerializedObject(nights);
        SerializedProperty list = so.FindProperty("_nights");
        Object[] all = { n1, n3, n7, n11, n12 };
        list.arraySize = all.Length;
        for (int i = 0; i < all.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
        so.ApplyModifiedProperties();
        P(nights, "_hud", hud);

        AssetDatabase.SaveAssets();
    }

    public struct Act
    {
        public ScareActionType Type; public float Delay; public string Anchor; public ProceduralSound Placeholder;
        public float Volume, Duration, Intensity; public string Text; public DoorVoiceData Voice;
    }

    public static Act A(ScareActionType type, float delay, string anchor, ProceduralSound ph, float vol, float dur = 3f, float intensity = 0.5f, string text = "", DoorVoiceData voice = null)
    {
        return new Act { Type = type, Delay = delay, Anchor = anchor, Placeholder = ph, Volume = vol, Duration = dur, Intensity = intensity, Text = text, Voice = voice };
    }

    public static ScareEventData MakeScare(string id, ScareTrigger trigger, float time, string zone, StoveCondition cond, bool once, bool jump, params Act[] actions)
    {
        ScareEventData e = LoadOrCreate<ScareEventData>(SoDir + "Scares/Scare_" + id + ".asset");
        SerializedObject so = new SerializedObject(e);
        so.FindProperty("_id").stringValue = id;
        so.FindProperty("_trigger").enumValueIndex = (int)trigger;
        so.FindProperty("_triggerTime").floatValue = time;
        so.FindProperty("_zoneId").stringValue = zone;
        so.FindProperty("_stoveCondition").enumValueIndex = (int)cond;
        so.FindProperty("_once").boolValue = once;
        so.FindProperty("_isJumpScare").boolValue = jump;
        SerializedProperty arr = so.FindProperty("_actions");
        arr.arraySize = actions.Length;
        for (int i = 0; i < actions.Length; i++)
        {
            SerializedProperty p = arr.GetArrayElementAtIndex(i);
            p.FindPropertyRelative("Type").enumValueIndex = (int)actions[i].Type;
            p.FindPropertyRelative("Delay").floatValue = actions[i].Delay;
            p.FindPropertyRelative("AnchorId").stringValue = actions[i].Anchor;
            p.FindPropertyRelative("Placeholder").enumValueIndex = (int)actions[i].Placeholder;
            p.FindPropertyRelative("Volume").floatValue = actions[i].Volume;
            p.FindPropertyRelative("Duration").floatValue = actions[i].Duration;
            p.FindPropertyRelative("Intensity").floatValue = actions[i].Intensity;
            p.FindPropertyRelative("Text").stringValue = actions[i].Text;
            p.FindPropertyRelative("Voice").objectReferenceValue = actions[i].Voice;
        }
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(e);
        return e;
    }

    public static NightData MakeNight(string file, int number, string title, string subtitle, string done, float duration, float stormStart, float stormEnd, float burn, float coldMul, int jumpBudget, Object[] events)
    {
        NightData n = LoadOrCreate<NightData>(SoDir + "Nights/" + file + ".asset");
        SerializedObject so = new SerializedObject(n);
        so.FindProperty("_nightNumber").intValue = number;
        so.FindProperty("_title").stringValue = title;
        so.FindProperty("_subtitle").stringValue = subtitle;
        so.FindProperty("_completedText").stringValue = done;
        so.FindProperty("_durationSeconds").floatValue = duration;
        so.FindProperty("_stormStart").floatValue = stormStart;
        so.FindProperty("_stormEnd").floatValue = stormEnd;
        so.FindProperty("_stoveBurnMultiplier").floatValue = burn;
        so.FindProperty("_coldMultiplier").floatValue = coldMul;
        so.FindProperty("_maxJumpScares").intValue = jumpBudget;
        SerializedProperty arr = so.FindProperty("_events");
        arr.arraySize = events.Length;
        for (int i = 0; i < events.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = events[i];
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(n);
        return n;
    }

    public static void SetObjectRef(Object target, string prop, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        so.FindProperty(prop).objectReferenceValue = value;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(target);
    }

    public static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        T a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null)
        {
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
        }
        return a;
    }
}
