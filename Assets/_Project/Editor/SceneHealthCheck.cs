using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Comprehensive scene and data integrity auditor:
/// 1. Singleton system counts, duplicate figures, missing scripts, door sounds.
/// 2. Build Settings verification (MainMenu + GameScene present & enabled).
/// 3. ScareEventData anchor / door / lightGroup ID validation against ScareDirector.
/// 4. RequiredFlags and CaseJournalUI.CaseEntry.Flag reachability check.
/// 5. #localization key verification against Assets/_Project/Localization/Strings.txt.
/// 6. Doors, drawers and pickups whose save flags (built from the GameObject name) collide.
/// 7. Story wiring: the well key, the finale scenes, the hand mirror and the encounter library.
/// 8. Voice lines without an English override (warning only).
/// Run via: Zemheri/Tools/Scene Health Check.
/// </summary>
public static class SceneHealthCheck
{
    private const string StringsPath = "Assets/_Project/Localization/Strings.txt";

    [MenuItem("Zemheri/Tools/Scene Health Check")]
    public static void Run()
    {
        var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(active.path) || !active.path.EndsWith("House_Blockout.unity", StringComparison.OrdinalIgnoreCase))
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/House_Blockout.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);

        List<string> problems = new List<string>();

        CheckSingletonsAndSceneObjects(problems);
        CheckBuildSettings(problems);
        CheckScareDirectorReferences(problems);
        CheckFlagReachability(problems);
        CheckLocalizationKeys(problems);
        CheckNameDerivedFlags(problems);
        CheckStoryWiring(problems);
        CheckLightmapUvs(problems);

        if (problems.Count == 0)
            Debug.Log("[Zemheri] Scene health check: OK (0 problems).");
        else
            Debug.LogWarning("[Zemheri] Scene health check found " + problems.Count + " problem(s):\n- " + string.Join("\n- ", problems));

        WarnMissingEnglishVoices();
    }

    private static void CheckStoryWiring(List<string> problems)
    {
        WellInteractable keyWell = null;
        foreach (WellInteractable well in UnityEngine.Object.FindObjectsByType<WellInteractable>(FindObjectsInactive.Include))
            if (well.name == "Well_Base") keyWell = well;
        if (keyWell == null) problems.Add("Well_Base has no WellInteractable: grandfather's key cannot be obtained");
        else RequireReferences(keyWell, problems, "_keyItem");

        // Missing singletons are already reported by the count check.
        Flashback1985Director memory = UnityEngine.Object.FindAnyObjectByType<Flashback1985Director>(FindObjectsInactive.Include);
        if (memory != null) RequireReferences(memory, problems, "_set", "_doorHinge", "_winters");

        EndingEpilogue epilogue = UnityEngine.Object.FindAnyObjectByType<EndingEpilogue>(FindObjectsInactive.Include);
        if (epilogue != null) RequireReferences(epilogue, problems, "_frontDoor", "_doorSpill", "_bowl", "_scratchLine");

        InterrogationSystem interrogation = UnityEngine.Object.FindAnyObjectByType<InterrogationSystem>(FindObjectsInactive.Include);
        if (interrogation != null) RequireReferences(interrogation, problems, "_data", "_ending");

        FirstPersonController player = UnityEngine.Object.FindAnyObjectByType<FirstPersonController>(FindObjectsInactive.Include);
        if (player == null || player.GetComponent<HandMirror>() == null)
            problems.Add("The Player has no HandMirror component (run the hand mirror builder)");

        EncounterDirector encounters = UnityEngine.Object.FindAnyObjectByType<EncounterDirector>(FindObjectsInactive.Include);
        if (encounters == null || encounters.GetComponentsInChildren<Encounter>(true).Length == 0)
            problems.Add("EncounterDirector is missing or has no encounters under it");
    }

    // A broken layout here hangs the light bake, and with it the editor.
    private static void CheckLightmapUvs(List<string> problems)
    {
        foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            if ((GameObjectUtility.GetStaticEditorFlags(r.gameObject) & StaticEditorFlags.ContributeGI) == 0) continue;
            MeshFilter filter = r.GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            if (mesh != null && mesh.isReadable && r.receiveGI == ReceiveGI.Lightmaps && !LightingBuilder.UsableLightmapUv(mesh))
                problems.Add("Broken lightmap UVs on " + GetPath(r.transform) + ": baking would hang (run Baked Lighting)");
        }
    }

    private static void RequireReferences(Component owner, List<string> problems, params string[] fields)
    {
        SerializedObject so = new SerializedObject(owner);
        foreach (string field in fields)
        {
            SerializedProperty property = so.FindProperty(field);
            if (property == null || property.objectReferenceValue == null)
                problems.Add(owner.GetType().Name + " on '" + owner.name + "' has no " + field);
        }
    }

    private static void WarnMissingEnglishVoices()
    {
        List<string> missing = new List<string>();
        foreach (ScriptableObject asset in LoadAssets<ScriptableObject>())
            CollectMissingEnglish(asset, asset.name, missing);
        foreach (MonoBehaviour behaviour in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            if (behaviour != null) CollectMissingEnglish(behaviour, behaviour.name, missing);

        if (missing.Count > 0)
            Debug.LogWarning("[Zemheri] " + missing.Count + " voice line(s) have no 'en' override (warning only, run Zemheri/Build/Bind English Voices):\n- "
                + string.Join("\n- ", missing));
    }

    private static void CollectMissingEnglish(UnityEngine.Object target, string owner, List<string> missing)
    {
        SerializedObject so = new SerializedObject(target);
        List<string> paths = new List<string>();
        SerializedProperty it = so.GetIterator();
        while (it.Next(true))
            if (it.propertyType == SerializedPropertyType.Generic && !it.isArray && it.type == nameof(LocalizedVoiceClip)) paths.Add(it.propertyPath);

        foreach (string path in paths)
        {
            if (!HasTurkishClip(so, path)) continue;   // nothing is spoken here
            SerializedProperty overrides = so.FindProperty(path + "._overrides");
            bool english = false;
            for (int i = 0; overrides != null && i < overrides.arraySize; i++)
            {
                SerializedProperty entry = overrides.GetArrayElementAtIndex(i);
                if (string.Equals(entry.FindPropertyRelative("LocaleCode").stringValue, "en", StringComparison.OrdinalIgnoreCase)
                    && entry.FindPropertyRelative("Clip").objectReferenceValue != null) english = true;
            }
            if (!english) missing.Add(owner + "." + path);
        }
    }

    // The source clip sits beside the LocalizedVoiceClip: in the same object, or at the same index of
    // CassettePlayer's parallel array.
    private static bool HasTurkishClip(SerializedObject so, string path)
    {
        const string ElementMark = ".Array.data[";
        int array = path.LastIndexOf(ElementMark, StringComparison.Ordinal);
        if (array >= 0 && path.IndexOf('.', array + ElementMark.Length) < 0)
        {
            SerializedProperty twin = so.FindProperty(path.Replace("_localizedClips", "_clips"));
            return twin != null && twin.propertyType == SerializedPropertyType.ObjectReference && twin.objectReferenceValue != null;
        }

        int dot = path.LastIndexOf('.');
        SerializedProperty it = dot >= 0 ? so.FindProperty(path.Substring(0, dot)) : so.GetIterator();
        SerializedProperty end = dot >= 0 ? it.GetEndProperty() : null;
        if (!it.Next(true)) return false;
        do
        {
            if (end != null && SerializedProperty.EqualContents(it, end)) break;
            if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue is AudioClip) return true;
        }
        while (it.Next(false));
        return false;
    }

    // Door, Drawer and PickupItem save their state under a flag made from the GameObject name
    // ("unlocked_<name>", "unlocked_drawer_<name>", "picked_<name>"). A duplicated object that keeps the
    // same name would share the flag: picking up one copy would remove the other after a reload, and
    // unlocking one door would unlock its twin. The flags are read from the components themselves so
    // this check follows any change to how they are built.
    private static void CheckNameDerivedFlags(List<string> problems)
    {
        var owners = new Dictionary<string, string>();
        void Register(string flag, Component c)
        {
            if (string.IsNullOrEmpty(flag)) return;
            string who = c.GetType().Name + " '" + GetPath(c.transform) + "'";
            if (owners.TryGetValue(flag, out string first))
                problems.Add("Save flag '" + flag + "' is shared by " + first + " and " + who + ": give one of them a unique name");
            else
                owners[flag] = who;
        }

        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        System.Reflection.PropertyInfo drawerFlag = typeof(Drawer).GetProperty("UnlockFlag", Any);
        System.Reflection.PropertyInfo pickupFlag = typeof(PickupItem).GetProperty("TakenFlag", Any);
        if (drawerFlag == null || pickupFlag == null)
        {
            problems.Add("SceneHealthCheck: Drawer.UnlockFlag or PickupItem.TakenFlag was renamed; update CheckNameDerivedFlags");
            return;
        }

        foreach (Door d in UnityEngine.Object.FindObjectsByType<Door>(FindObjectsInactive.Include)) Register(d.UnlockFlag, d);
        foreach (Drawer d in UnityEngine.Object.FindObjectsByType<Drawer>(FindObjectsInactive.Include)) Register(drawerFlag.GetValue(d) as string, d);
        foreach (PickupItem p in UnityEngine.Object.FindObjectsByType<PickupItem>(FindObjectsInactive.Include)) Register(pickupFlag.GetValue(p) as string, p);
    }

    private static string GetPath(Transform t)
    {
        string path = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
        return path;
    }

    private static void CheckSingletonsAndSceneObjects(List<string> problems)
    {
        Type[] singletons =
        {
            typeof(PhoneSystem), typeof(TensionDirector), typeof(OutdoorStalker), typeof(BehindYouDirector), typeof(NightManager), typeof(ScareDirector),
            typeof(DoorVoiceSystem), typeof(ColdSystem), typeof(Stove), typeof(HudMessages), typeof(PlayerInputReader),
            typeof(AmbientAudio), typeof(EndingController), typeof(InterrogationSystem), typeof(PauseMenu),
            typeof(HouseMutationDirector), typeof(SanityHallucinationDirector), typeof(Flashback1985Director),
            typeof(EndingEpilogue), typeof(EncounterDirector), typeof(HuntDirector),
        };
        foreach (Type t in singletons)
        {
            int n = UnityEngine.Object.FindObjectsByType(t, FindObjectsInactive.Include).Length;
            if (n != 1) problems.Add(t.Name + " count = " + n + " (expected 1)");
        }

        foreach (string figure in new[] { "Figure_Window", "Figure_Door", "Figure_Behind", "Figure_Peeker", "Figure_Stalker" })
        {
            int n = 0;
            foreach (Transform tr in Resources.FindObjectsOfTypeAll<Transform>())
                if (tr.gameObject.scene.IsValid() && tr.name == figure) n++;
            if (n > 1) problems.Add(figure + " exists " + n + " times (hidden duplicates)");
        }

        foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if (!go.scene.IsValid()) continue;
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) > 0)
                problems.Add("Missing script on " + go.name);
        }

        foreach (Door d in UnityEngine.Object.FindObjectsByType<Door>(FindObjectsInactive.Include))
            if (new SerializedObject(d).FindProperty("_openClip").objectReferenceValue == null)
                problems.Add("Door without sound: " + d.name + " (run Audio Fixes)");
    }

    private static void CheckBuildSettings(List<string> problems)
    {
        bool hasMenu = false, hasGame = false;
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
        {
            if (!s.enabled) continue;
            string name = Path.GetFileNameWithoutExtension(s.path);
            if (name == SaveSystem.MenuScene) hasMenu = true;
            if (name == SaveSystem.GameScene) hasGame = true;
        }
        if (!hasMenu) problems.Add("Build Settings missing enabled menu scene: " + SaveSystem.MenuScene);
        if (!hasGame) problems.Add("Build Settings missing enabled game scene: " + SaveSystem.GameScene);
    }

    private static void CheckScareDirectorReferences(List<string> problems)
    {
        ScareDirector director = UnityEngine.Object.FindAnyObjectByType<ScareDirector>(FindObjectsInactive.Include);
        if (director == null) return;

        SerializedObject dso = new SerializedObject(director);
        HashSet<string> anchors = ReadIdSet(dso.FindProperty("_anchors"), "Id", "Target", problems, "ScareDirector anchor");
        HashSet<string> doors = ReadIdSet(dso.FindProperty("_doors"), "Id", "Door", problems, "ScareDirector door");
        HashSet<string> lightGroups = ReadIdSet(dso.FindProperty("_lightGroups"), "Id", null, problems, "ScareDirector lightGroup");

        foreach (ScareEventData ev in LoadAssets<ScareEventData>())
        {
            if (ev.Actions == null) continue;
            for (int i = 0; i < ev.Actions.Count; i++)
            {
                ScareAction a = ev.Actions[i];
                if (string.IsNullOrEmpty(a.AnchorId)) continue;
                switch (a.Type)
                {
                    case ScareActionType.PlaySound:
                    case ScareActionType.Knock:
                    case ScareActionType.Apparition:
                    case ScareActionType.AppearBehind:
                    case ScareActionType.Touch:
                    case ScareActionType.ExtinguishCandle:
                    case ScareActionType.ShiftProp:
                    case ScareActionType.DistantFootsteps:
                        if (!anchors.Contains(a.AnchorId))
                            problems.Add("ScareEvent " + ev.name + " references unknown anchor '" + a.AnchorId + "'");
                        break;
                    case ScareActionType.OpenDoor:
                    case ScareActionType.DoorSlam:
                        if (!doors.Contains(a.AnchorId))
                            problems.Add("ScareEvent " + ev.name + " references unknown door '" + a.AnchorId + "'");
                        break;
                    case ScareActionType.FlickerLights:
                    case ScareActionType.LightsOut:
                        if (!lightGroups.Contains(a.AnchorId))
                            problems.Add("ScareEvent " + ev.name + " references unknown lightGroup '" + a.AnchorId + "'");
                        break;
                }
            }
        }
    }

    private static HashSet<string> ReadIdSet(SerializedProperty list, string idField, string objField, List<string> problems, string label)
    {
        HashSet<string> set = new HashSet<string>();
        if (list == null) return set;
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty el = list.GetArrayElementAtIndex(i);
            string id = el.FindPropertyRelative(idField).stringValue;
            if (string.IsNullOrEmpty(id)) continue;
            set.Add(id);
            if (!string.IsNullOrEmpty(objField) && el.FindPropertyRelative(objField).objectReferenceValue == null)
                problems.Add(label + " '" + id + "' has a null target reference");
        }
        return set;
    }

    private static void CheckFlagReachability(List<string> problems)
    {
        HashSet<string> producible = CollectProducibleFlags();

        foreach (NightData night in LoadAssets<NightData>())
        {
            if (night.RequiredFlags == null) continue;
            for (int i = 0; i < night.RequiredFlags.Count; i++)
            {
                string flag = night.RequiredFlags[i];
                if (!string.IsNullOrEmpty(flag) && !producible.Contains(flag))
                    problems.Add("NightData " + night.name + " requires unreachable flag '" + flag + "'");
            }
        }

        CaseJournalUI journal = UnityEngine.Object.FindAnyObjectByType<CaseJournalUI>(FindObjectsInactive.Include);
        if (journal != null)
        {
            SerializedProperty entries = new SerializedObject(journal).FindProperty("_entries");
            for (int i = 0; i < entries.arraySize; i++)
            {
                string flag = entries.GetArrayElementAtIndex(i).FindPropertyRelative("Flag").stringValue;
                if (!string.IsNullOrEmpty(flag) && !producible.Contains(flag))
                    problems.Add("CaseJournalUI entry references unreachable flag '" + flag + "'");
            }
        }

        foreach (InterrogationData idata in LoadAssets<InterrogationData>())
            foreach (InterrogationQuestion q in idata.Questions)
                foreach (InterrogationOption o in q.Options)
                    if (!string.IsNullOrEmpty(o.RequiredFlag) && !producible.Contains(o.RequiredFlag))
                        problems.Add("Interrogation answer " + o.TextKey + " requires unreachable flag '" + o.RequiredFlag + "'");
    }

    private static HashSet<string> CollectProducibleFlags()
    {
        HashSet<string> flags = new HashSet<string>
        {
            "answered_door_any", "answered_door_n1", "answered_door_n3", "answered_door_n7", "answered_door_n11",
            "silent_door_n1", "silent_door_n3", "silent_door_n7", "silent_door_n11",
            "answered_fake_call", "mystery_mastered", "sealed_truth_found", "all_cards_collected", "intro_seen", "finale_ready",
            DoorVisitDirector.YardDoorOpenedFlag
        };
        foreach (DoorVoiceData voice in LoadAssets<DoorVoiceData>())
        {
            if (string.IsNullOrEmpty(voice.VisitId)) continue;
            flags.Add("answered_door_" + voice.VisitId);
            flags.Add("silent_door_" + voice.VisitId);
        }
        foreach (DoorVisitData visit in LoadAssets<DoorVisitData>()) flags.Add(visit.BeatFlag);

        foreach (Door d in UnityEngine.Object.FindObjectsByType<Door>(FindObjectsInactive.Include))
            flags.Add(d.UnlockFlag);

        foreach (BarricadeInteractable bar in UnityEngine.Object.FindObjectsByType<BarricadeInteractable>(FindObjectsInactive.Include))
        {
            string f = new SerializedObject(bar).FindProperty("_clearedFlag").stringValue;
            if (!string.IsNullOrEmpty(f)) flags.Add(f);
        }

        foreach (NoteInteractable ni in UnityEngine.Object.FindObjectsByType<NoteInteractable>(FindObjectsInactive.Include))
        {
            SerializedObject so = new SerializedObject(ni);
            string explicitFlag = so.FindProperty("_flagOnRead").stringValue;
            if (!string.IsNullOrEmpty(explicitFlag)) flags.Add(explicitFlag);
            UnityEngine.Object noteObj = so.FindProperty("_note").objectReferenceValue;
            if (noteObj != null) flags.Add("note_" + noteObj.name);
        }

        foreach (ItemDeposit dep in UnityEngine.Object.FindObjectsByType<ItemDeposit>(FindObjectsInactive.Include))
        {
            string f = new SerializedObject(dep).FindProperty("_flagId").stringValue;
            if (!string.IsNullOrEmpty(f)) flags.Add(f);
        }

        foreach (CodeLock cl in UnityEngine.Object.FindObjectsByType<CodeLock>(FindObjectsInactive.Include))
        {
            string f = new SerializedObject(cl).FindProperty("_solvedFlag").stringValue;
            if (!string.IsNullOrEmpty(f)) flags.Add(f);
        }

        foreach (ClockDialUI cd in UnityEngine.Object.FindObjectsByType<ClockDialUI>(FindObjectsInactive.Include))
        {
            string f = new SerializedObject(cd).FindProperty("_solvedFlag").stringValue;
            if (!string.IsNullOrEmpty(f)) flags.Add(f);
        }

        foreach (PickupItem p in UnityEngine.Object.FindObjectsByType<PickupItem>(FindObjectsInactive.Include))
            flags.Add("picked_" + p.name);

        foreach (WellInteractable well in UnityEngine.Object.FindObjectsByType<WellInteractable>(FindObjectsInactive.Include))
        {
            flags.Add("inspected_well_shaft");
            flags.Add("well_eyes_seen");
            // The well hands out the key under the flag a pickup of that name would set.
            if (new SerializedObject(well).FindProperty("_keyItem").objectReferenceValue != null)
                flags.Add("picked_Pickup_GrandfatherKey");
        }

        if (UnityEngine.Object.FindAnyObjectByType<CoveredMirror>(FindObjectsInactive.Include) != null)
            flags.Add(CoveredMirror.UncoveredFlag);

        if (UnityEngine.Object.FindAnyObjectByType<CellarChild>(FindObjectsInactive.Include) != null)
        {
            flags.Add(CellarChild.TalkedFlag);
            flags.Add("child_asked");
        }

        if (UnityEngine.Object.FindAnyObjectByType<NightManager>(FindObjectsInactive.Include) != null)
        {
            flags.Add("beat_stove_out");
            flags.Add("beat_frozen_enters");
        }

        if (UnityEngine.Object.FindAnyObjectByType<PhotoBoardUI>(FindObjectsInactive.Include) != null)
        {
            flags.Add("photo_complete");
            flags.Add("clue_from");
        }

        if (UnityEngine.Object.FindAnyObjectByType<LadderInteractable>(FindObjectsInactive.Include) != null)
            flags.Add("entered_attic");

        if (UnityEngine.Object.FindAnyObjectByType<Flashback1985Director>(FindObjectsInactive.Include) != null)
            flags.Add("first_memory_seen");

        foreach (CassettePlayer cp in UnityEngine.Object.FindObjectsByType<CassettePlayer>(FindObjectsInactive.Include))
        {
            SerializedObject so = new SerializedObject(cp);
            string f = so.FindProperty("_doneFlag").stringValue;
            if (!string.IsNullOrEmpty(f)) flags.Add(f);
            SerializedProperty arr = so.FindProperty("_tapeFlags");
            for (int i = 0; i < arr.arraySize; i++)
            {
                string tf = arr.GetArrayElementAtIndex(i).stringValue;
                if (!string.IsNullOrEmpty(tf)) flags.Add(tf + "_played");
            }
        }

        foreach (FlagCombiner fc in UnityEngine.Object.FindObjectsByType<FlagCombiner>(FindObjectsInactive.Include))
        {
            SerializedProperty rules = new SerializedObject(fc).FindProperty("_rules");
            for (int i = 0; i < rules.arraySize; i++)
            {
                string res = rules.GetArrayElementAtIndex(i).FindPropertyRelative("Result").stringValue;
                if (!string.IsNullOrEmpty(res)) flags.Add(res);
            }
        }

        foreach (PhoneCallData call in LoadAssets<PhoneCallData>())
        {
            if (!string.IsNullOrEmpty(call.DoneFlag)) flags.Add(call.DoneFlag);
            flags.Add("missed_" + call.Id);
        }

        foreach (InterrogationData idata in LoadAssets<InterrogationData>())
        {
            if (idata.Questions == null) continue;
            foreach (InterrogationQuestion q in idata.Questions)
            {
                if (q.Options == null) continue;
                foreach (InterrogationOption o in q.Options)
                    if (!string.IsNullOrEmpty(o.FlagOnChoose)) flags.Add(o.FlagOnChoose);
            }
        }

        return flags;
    }

    private static void CheckLocalizationKeys(List<string> problems)
    {
        if (!File.Exists(StringsPath))
        {
            problems.Add("Localization file not found: " + StringsPath);
            return;
        }

        HashSet<string> defined = new HashSet<string>();
        foreach (string rawLine in File.ReadAllLines(StringsPath))
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
            int bar = line.IndexOf('|');
            if (bar > 0) defined.Add(line.Substring(0, bar).Trim());
        }

        void Verify(string value, string owner)
        {
            if (string.IsNullOrEmpty(value) || value[0] != '#') return;
            string key = value.Substring(1);
            if (!defined.Contains(key))
                problems.Add("Missing localization key '" + value + "' referenced by " + owner);
        }

        void VerifyEnding(InterrogationEndingText ending, string owner)
        {
            if (ending == null || string.IsNullOrEmpty(ending.TitleKey)) { problems.Add("Ending text missing: " + owner); return; }
            Verify(ending.TitleKey, owner);
            Verify(ending.BodyKey, owner);
        }

        foreach (NightData n in LoadAssets<NightData>())
        {
            Verify(n.Title, n.name + ".Title");
            Verify(n.Subtitle, n.name + ".Subtitle");
            Verify(n.CompletedText, n.name + ".CompletedText");
            Verify(n.ObjectiveHint, n.name + ".ObjectiveHint");
            Verify(n.FailTitle, n.name + ".FailTitle");
            Verify(n.FailBody, n.name + ".FailBody");
        }

        foreach (NoteData note in LoadAssets<NoteData>())
        {
            Verify(note.Title, note.name + ".Title");
            Verify(note.Body, note.name + ".Body");
        }

        foreach (ItemData item in LoadAssets<ItemData>())
        {
            Verify(item.DisplayName, item.name + ".DisplayName");
            Verify(item.Description, item.name + ".Description");
        }

        foreach (DoorVoiceData dv in LoadAssets<DoorVoiceData>())
        {
            Verify(dv.Speaker, dv.name + ".Speaker");
            Verify(dv.AnsweredSubtitle, dv.name + ".AnsweredSubtitle");
            Verify(dv.EndingTitle, dv.name + ".EndingTitle");
            Verify(dv.EndingBody, dv.name + ".EndingBody");
            Verify(dv.ResolvedSubtitle, dv.name + ".ResolvedSubtitle");
            if (dv.Lines != null)
                foreach (DoorVoiceLine l in dv.Lines) Verify(l.Text, dv.name + "." + l.Id);
            foreach (DoorVoiceLine l in dv.AnsweredLines) Verify(l.Text, dv.name + "." + l.Id);
            foreach (DoorVoiceLine l in dv.SilentLines) Verify(l.Text, dv.name + "." + l.Id);
        }

        foreach (PhoneCallData call in LoadAssets<PhoneCallData>())
        {
            Verify(call.Caller, call.name + ".Caller");
            Verify(call.MissedText, call.name + ".MissedText");
            if (call.Lines != null)
                foreach (PhoneLine l in call.Lines) Verify(l.Text, call.name + "." + l.Id);
        }

        foreach (ScareEventData ev in LoadAssets<ScareEventData>())
        {
            if (ev.Actions == null) continue;
            for (int i = 0; i < ev.Actions.Count; i++)
                Verify(ev.Actions[i].Text, ev.name + ".Action[" + i + "]");
        }

        foreach (IntroSequenceData intro in LoadAssets<IntroSequenceData>())
        {
            Verify(intro.SkipHintKey, intro.name + ".SkipHintKey");
            if (intro.Beats == null) continue;
            for (int i = 0; i < intro.Beats.Count; i++)
            {
                IntroBeat b = intro.Beats[i];
                if (b == null) continue;
                Verify(b.TitleKey, intro.name + ".Beat[" + i + "].TitleKey");
                Verify(b.BodyKey, intro.name + ".Beat[" + i + "].BodyKey");
                Verify(b.SubtitleKey, intro.name + ".Beat[" + i + "].SubtitleKey");
            }
        }

        foreach (InterrogationData idata in LoadAssets<InterrogationData>())
        {
            Verify(idata.SpeakerKey, idata.name + ".SpeakerKey");
            VerifyEnding(idata.Kara, idata.name + ".Kara");
            VerifyEnding(idata.Stay, idata.name + ".Stay");
            VerifyEnding(idata.Brother, idata.name + ".Brother");
            VerifyEnding(idata.Comb, idata.name + ".Comb");
            VerifyEnding(idata.Yusuf, idata.name + ".Yusuf");
            Verify(idata.KnowsVoice.LineKey, idata.name + ".KnowsVoice");
            Verify(idata.SilentNight.LineKey, idata.name + ".SilentNight");
            if (idata.Questions != null)
            {
                foreach (InterrogationQuestion q in idata.Questions)
                {
                    Verify(q.PromptKey, idata.name + ".Question");
                    if (q.Options != null)
                    {
                        foreach (InterrogationOption o in q.Options)
                        {
                            Verify(o.TextKey, idata.name + ".Option");
                            Verify(o.ReactionLineKey, idata.name + ".Option.Reaction");
                        }
                    }
                }
            }
        }

        CaseJournalUI journal = UnityEngine.Object.FindAnyObjectByType<CaseJournalUI>(FindObjectsInactive.Include);
        if (journal != null)
        {
            SerializedProperty entries = new SerializedObject(journal).FindProperty("_entries");
            for (int i = 0; i < entries.arraySize; i++)
            {
                SerializedProperty e = entries.GetArrayElementAtIndex(i);
                Verify(e.FindPropertyRelative("TitleKey").stringValue, "CaseJournalUI[" + i + "].TitleKey");
                Verify(e.FindPropertyRelative("BodyKey").stringValue, "CaseJournalUI[" + i + "].BodyKey");
                SerializedProperty hintProp = e.FindPropertyRelative("HintKey");
                if (hintProp != null) Verify(hintProp.stringValue, "CaseJournalUI[" + i + "].HintKey");
            }
        }

        foreach (CodeLock cl in UnityEngine.Object.FindObjectsByType<CodeLock>(FindObjectsInactive.Include))
        {
            Verify(cl.TitleKey, cl.name + ".TitleKey");
            Verify(cl.HintKey, cl.name + ".HintKey");
        }

        foreach (LocText lt in UnityEngine.Object.FindObjectsByType<LocText>(FindObjectsInactive.Include))
        {
            string k = new SerializedObject(lt).FindProperty("_key").stringValue;
            if (!string.IsNullOrEmpty(k) && !defined.Contains(k.TrimStart('#')))
                problems.Add("Missing localization key '" + k + "' on LocText " + lt.name);
        }
    }

    private static List<T> LoadAssets<T>() where T : UnityEngine.Object
    {
        List<T> result = new List<T>();
        string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/_Project" });
        for (int i = 0; i < guids.Length; i++)
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[i]));
            if (asset != null) result.Add(asset);
        }
        return result;
    }
}
