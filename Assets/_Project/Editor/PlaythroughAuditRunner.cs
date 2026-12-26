using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Automated end-to-end PlayMode playthrough auditor.
/// Drives the real game from MainMenu through the whole story chain (mirror cache, pantry strongbox, well,
/// chest, covered mirror, barn, cellar child, lockbox, first memory, the three questions and the Kara ending)
/// and writes a pass/fail log to Logs/PlaythroughAudit.log. Each stage is guarded and every wait has a
/// timeout, so the run always ends with a "[Audit] PASS n / FAIL m" summary.
/// Invoke via Unity batchmode (without -quit): -executeMethod PlaythroughAuditRunner.Run
/// </summary>
[InitializeOnLoad]
[NoAutoStaticsCleanup]
public static class PlaythroughAuditRunner
{
    private const string SessionKey = "Zemheri_PlaythroughAudit_Active";
    private const string LogPath = "Logs/PlaythroughAudit.log";
    private const double GlobalTimeoutSeconds = 180.0;
    private const string KaraTitleKey = "#end.kara.title";

    // The audit plays a fresh game, so it parks the developer's own save and settings first and puts
    // them back afterwards. SessionState survives domain reloads, so an interrupted run still restores.
    private const string RestorePendingKey = "Zemheri_PlaythroughAudit_RestorePending";
    private const string HadSaveKey = "Zemheri_PlaythroughAudit_HadSave";
    private const string HadLocaleKey = "Zemheri_PlaythroughAudit_HadLocale";
    private const string LocaleValueKey = "Zemheri_PlaythroughAudit_Locale";
    private const string VSyncValueKey = "Zemheri_PlaythroughAudit_VSync";
    private const string FpsLimitValueKey = "Zemheri_PlaythroughAudit_FpsLimit";
    private const string FirstRunValueKey = "Zemheri_PlaythroughAudit_FirstRun";
    private static string BackupPath => Path.Combine(Application.persistentDataPath, "save.audit-backup.json");

    // Running coroutines, innermost on top. The bottom one is RunPlaythrough.
    private static readonly Stack<IEnumerator> Flow = new Stack<IEnumerator>();
    private static float _waitUntilRealtime;
    private static bool _hooked;
    private static bool _startedFlow;
    private static readonly StringBuilder Report = new StringBuilder();
    private static readonly List<string> Failures = new List<string>();
    private static readonly List<string> RuntimeErrors = new List<string>();
    private static int _passes;
    private static double _startTime;

    // Scene objects shared between stages.
    private static PlayerInputReader _input;
    private static NightManager _nightManager;
    private static PlayerInteractor _interactor;
    private static Inventory _inventory;
    private static FirstPersonController _fpc;
    private static PlayerLook _look;
    private static HudMessages _hud;
    private static ColdSystem _cold;
    private static DoorVoiceSystem _doorVoice;
    private static PhoneSystem _phone;
    private static InterrogationSystem _interrogation;
    private static EndingController _ending;
    private static CodeLockUI _codeUi;
    private static EncounterDirector _encounters;
    private static HuntDirector _hunt;

    static PlaythroughAuditRunner()
    {
        if (SessionState.GetBool(SessionKey, false))
        {
            // Reloaded while entering play mode (domain reload on): keep driving. Reloaded in edit mode
            // (a script recompile mid-run): the run cannot resume, so end it instead of letting the stale
            // flag take over the developer's next Play session or time out later.
            if (EditorApplication.isPlayingOrWillChangePlaymode) AttachLoop();
            else EditorApplication.delayCall += AbortInterruptedRun;
        }
        else if (SessionState.GetBool(RestorePendingKey, false))
        {
            EditorApplication.delayCall += RestoreWhenInEditMode;
        }
    }

    [MenuItem("Zemheri/Debug/Run Full Playthrough Audit")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[PlaythroughAudit] Stop Play mode first.");
            return;
        }
        // OpenScene(Single) below would silently throw away unsaved scene edits.
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Report.Clear();
        Failures.Clear();
        RuntimeErrors.Clear();
        Flow.Clear();
        _passes = 0;
        _startedFlow = false;
        _waitUntilRealtime = 0f;
        _startTime = EditorApplication.timeSinceStartup;

        Log("=== ZEMHERI AUTOMATED END-TO-END PLAYTHROUGH AUDIT ===");
        Log("Timestamp: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

        // A pending restore means the last run never put the real save back: do that first, or the
        // backup taken below would overwrite it with the previous audit's progress.
        if (SessionState.GetBool(RestorePendingKey, false)) RestorePlayerState();
        BackupPlayerState();

        SaveSystem.NewGame();
        PlayerPrefs.SetString(GameSettings.LocaleKey, "tr"); // was "zemheri_lang", a key nothing reads
        PlayerPrefs.Save();

        EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainMenu.unity", OpenSceneMode.Single);
        SessionState.SetBool(SessionKey, true);
        AttachLoop();
        EditorApplication.EnterPlaymode();
    }

    private static void AttachLoop()
    {
        if (_hooked) return;
        _hooked = true;
        Application.logMessageReceived -= OnUnityLog;
        Application.logMessageReceived += OnUnityLog;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    private static void OnUnityLog(string condition, string stackTrace, LogType type)
    {
        if (!SessionState.GetBool(SessionKey, false)) return;
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
        {
            string entry = "[" + type + "] " + condition;
            RuntimeErrors.Add(entry);
            Report.AppendLine("  RUNTIME " + entry);
        }
    }

    private static void Tick()
    {
        if (!SessionState.GetBool(SessionKey, false))
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnUnityLog;
            _hooked = false;
            return;
        }

        if (_startTime <= 0.0) _startTime = EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup - _startTime > GlobalTimeoutSeconds)
        {
            Fail("TIMEOUT", "Playthrough audit exceeded " + GlobalTimeoutSeconds + " seconds.");
            Finish();
            return;
        }

        if (!EditorApplication.isPlaying)
        {
            // Play mode was stopped by hand after the flow began: report it now instead of idling
            // until the timeout.
            if (_startedFlow && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Fail("ABORTED", "Play mode stopped before the audit finished.");
                Finish();
            }
            return;
        }

        if (!_startedFlow)
        {
            _startedFlow = true;
            Flow.Clear();
            Flow.Push(RunPlaythrough());
        }

        if (Time.realtimeSinceStartup < _waitUntilRealtime) return;

        if (Flow.Count == 0)
        {
            Finish();
            return;
        }

        try
        {
            IEnumerator top = Flow.Peek();
            if (!top.MoveNext()) Flow.Pop();
            else if (top.Current is IEnumerator child) Flow.Push(child);
            else if (top.Current is float seconds) _waitUntilRealtime = Time.realtimeSinceStartup + seconds;
            else if (top.Current is WaitForSeconds) _waitUntilRealtime = Time.realtimeSinceStartup + 0.2f;
        }
        catch (Exception ex)
        {
            Time.timeScale = 1f;
            Exception cause = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
            IEnumerator stage = Flow.Peek();
            Fail("EXCEPTION", stage.GetType().Name + " threw " + cause.GetType().Name + ": " + cause.Message);
            Report.AppendLine(cause.StackTrace);
            // Drop the broken stage and go on with the next one. A broken root ends the run.
            if (Flow.Count == 1) Flow.Clear();
            while (Flow.Count > 1) Flow.Pop();
        }
    }

    private static IEnumerator RunPlaythrough()
    {
        yield return 0.5f;
        yield return MainMenuStage();
        yield return IntroStage();
        yield return ActOneStage();
        yield return ActTwoStage();
        yield return ActThreeStage();
        yield return ActFourStage();
        yield return FirstMemoryStage();
        yield return FinaleStage();
    }

    // ================================================================ stages

    private static IEnumerator MainMenuStage()
    {
        Log("\n--- [STAGE 1] MAIN MENU ---");
        Check(SceneManager.GetActiveScene().name == "MainMenu", "MAINMENU_SCENE", "Expected MainMenu scene.");

        MainMenuController menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        Check(menu != null, "MAINMENU_CTRL", "MainMenuController missing.");
        ArchiveGalleryUI archive = UnityEngine.Object.FindAnyObjectByType<ArchiveGalleryUI>(FindObjectsInactive.Include);
        SettingsPanel menuSettings = UnityEngine.Object.FindAnyObjectByType<SettingsPanel>(FindObjectsInactive.Include);
        Check(archive != null, "MAINMENU_ARCHIVE", "ArchiveGalleryUI missing.");
        Check(menuSettings != null, "MAINMENU_SETTINGS", "SettingsPanel missing in MainMenu.");

        // Opening the Archive must hide the main panel.
        if (menu != null && archive != null)
        {
            GameObject mainPanel = GetField<GameObject>(menu, "_mainPanel");
            Button archiveBtn = GetField<Button>(menu, "_archiveButton");
            if (archiveBtn != null && mainPanel != null)
            {
                archiveBtn.onClick.Invoke();
                yield return 0.1f;
                Check(!mainPanel.activeInHierarchy, "MAINMENU_ARCHIVE_HIDES_MAIN", "Opening ArchiveGalleryUI left _mainPanel active underneath!");
                archive.Close();
                yield return 0.1f;
                Check(mainPanel.activeInHierarchy, "MAINMENU_ARCHIVE_RESTORES_MAIN", "Closing ArchiveGalleryUI did not restore _mainPanel.");
            }
        }

        // Settings must be able to reach "unlimited FPS".
        if (menuSettings != null)
        {
            GameSettings.VSync = true;
            GameSettings.FpsLimit = 0;
            MethodInfo cycle = typeof(SettingsPanel).GetMethod("CycleVSyncAndFps", BindingFlags.Instance | BindingFlags.NonPublic);
            bool sawUnlimited = false;
            if (cycle != null)
            {
                for (int i = 0; i < 8; i++)
                {
                    cycle.Invoke(menuSettings, null);
                    if (!GameSettings.VSync && GameSettings.FpsLimit == 0) sawUnlimited = true;
                }
            }
            Check(sawUnlimited, "SETTINGS_UNLIMITED_FPS", "Unlimited FPS (VSync=false, FpsLimit=0) unreachable via CycleVSyncAndFps!");
        }

        Log("Starting New Game from MainMenu...");
        Button newGameBtn = GetField<Button>(menu, "_newGame");
        Check(newGameBtn != null, "MAINMENU_NEWGAME_BTN", "New Game button null.");
        newGameBtn.onClick.Invoke();

        // The first load after the computer was started takes over twenty seconds in the editor.
        yield return WaitFor("LOAD_HOUSE", () => SceneManager.GetActiveScene().name == "House_Blockout", 60f,
            "House_Blockout failed to load.");
        yield return 0.6f;
    }

    private static IEnumerator IntroStage()
    {
        Log("\n--- [STAGE 2] INTRO & INPUT LOCK ---");
        _input = UnityEngine.Object.FindAnyObjectByType<PlayerInputReader>();
        _nightManager = UnityEngine.Object.FindAnyObjectByType<NightManager>();
        _hud = UnityEngine.Object.FindAnyObjectByType<HudMessages>();
        _interactor = UnityEngine.Object.FindAnyObjectByType<PlayerInteractor>();
        _inventory = UnityEngine.Object.FindAnyObjectByType<Inventory>();
        _fpc = UnityEngine.Object.FindAnyObjectByType<FirstPersonController>();
        _look = UnityEngine.Object.FindAnyObjectByType<PlayerLook>();
        _cold = UnityEngine.Object.FindAnyObjectByType<ColdSystem>();
        _doorVoice = UnityEngine.Object.FindAnyObjectByType<DoorVoiceSystem>();
        _phone = UnityEngine.Object.FindAnyObjectByType<PhoneSystem>();
        _interrogation = UnityEngine.Object.FindAnyObjectByType<InterrogationSystem>();
        _ending = UnityEngine.Object.FindAnyObjectByType<EndingController>();
        _codeUi = UnityEngine.Object.FindAnyObjectByType<CodeLockUI>(FindObjectsInactive.Include);
        _encounters = UnityEngine.Object.FindAnyObjectByType<EncounterDirector>();
        _hunt = UnityEngine.Object.FindAnyObjectByType<HuntDirector>();
        IntroCinematicPlayer intro = UnityEngine.Object.FindAnyObjectByType<IntroCinematicPlayer>();
        InteractionPromptUI promptUi = UnityEngine.Object.FindAnyObjectByType<InteractionPromptUI>();
        Stove stove = UnityEngine.Object.FindAnyObjectByType<Stove>();

        Check(_input != null && _nightManager != null && _interactor != null && _inventory != null && _fpc != null
            && _look != null && _cold != null && stove != null,
            "CORE_COMPONENTS", "One or more core player/gameplay components missing.");
        Check(_encounters != null && _hunt != null, "DIRECTORS_PRESENT", "EncounterDirector or HuntDirector missing.");

        if (promptUi != null)
        {
            Check(GetField<RectTransform>(promptUi, "_crosshair") != null && GetField<Image>(promptUi, "_crosshairImage") != null,
                "CROSSHAIR_WIRING", "InteractionPromptUI._crosshair or _crosshairImage is null!");
        }

        if (intro != null && intro.IsPlaying)
        {
            Check(!Cursor.visible && Cursor.lockState == CursorLockMode.Locked, "INTRO_CURSOR_HIDDEN",
                "Cursor became visible/unlocked during IntroCinematicPlayer! visible=" + Cursor.visible + " lock=" + Cursor.lockState);
            intro.RequestSkip();
        }

        // Title card and fade follow the intro.
        yield return WaitFor("GAMEPLAY_ENABLED_ACT1", () => _input.GameplayEnabled, 12f,
            "Gameplay never became enabled after Intro/TitleCard.");
        Check(GameFlags.Has("intro_seen"), "INTRO_SEEN_FLAG", "intro_seen flag not set after Intro.");
        object saveDataObj = typeof(SaveSystem).GetField("_data", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);
        List<string> nightStartFlags = saveDataObj != null ? GetField<List<string>>(saveDataObj, "NightStartFlags") : null;
        Check(nightStartFlags != null && nightStartFlags.Contains("intro_seen"), "INTRO_IN_NIGHTSTART_SNAPSHOT",
            "intro_seen missing from NightStartFlags! Dying in Act 1 will replay the intro.");

        NightData night = NightEvents.CurrentNight;
        if (night != null && night.AmbientPool != null)
        {
            int zeroWeight = 0;
            foreach (var e in night.AmbientPool) if (e != null && e.PoolWeight <= 0f) zeroWeight++;
            Check(zeroWeight == 0, "AMBIENT_POOL_WEIGHTS", zeroWeight + " ambient pool scare events have PoolWeight <= 0 and can never fire!");
        }

        // Random encounters and hunts would make the scripted walk non-deterministic; restored in Finish.
        SetDirectorsEnabled(false);
    }

    private static IEnumerator ActOneStage()
    {
        Log("\n--- [STAGE 3] ACT 1: REACHABILITY, LOCKS & HIDESPOT ---");
        QuietHouse();

        CodeLock mirrorLock = FindByName<CodeLock>("Mirror_Cache");
        Check(mirrorLock != null, "FIND_MIRROR_LOCK", "Mirror_Cache CodeLock not found.");
        CheckRaycastReachable(mirrorLock, "Mirror_Cache");

        // Wrong code: feedback must stay visible, and the buttons must not take keyboard navigation.
        if (mirrorLock != null && _codeUi != null)
        {
            mirrorLock.Interact(_interactor);
            yield return 0.1f;
            _codeUi.Submit();
            yield return 0.05f;
            TMPro.TMP_Text subText = GetField<TMPro.TMP_Text>(_hud, "_subtitle");
            Check(subText != null && subText.gameObject.activeInHierarchy && !string.IsNullOrEmpty(subText.text),
                "CODELOCK_FEEDBACK_VISIBLE", "HudMessages hid wrong-code subtitle while CodeLockUI was open!");

            bool anyAutoNav = false;
            foreach (Button b in _codeUi.GetComponentsInChildren<Button>(true))
                if (b.navigation.mode != Navigation.Mode.None) anyAutoNav = true;
            Check(!anyAutoNav, "CODELOCK_BUTTON_NAV_NONE", "CodeLockUI buttons use Automatic Navigation -> Enter collides with Up/Down click!");

            SetField(_codeUi, "_d", new[] { 1, 4, 0, 1 });
            _codeUi.Submit();
            yield return 0.1f;
            Check(GameFlags.Has("mirror_cache_open"), "SOLVE_MIRROR_1401", "Mirror_Cache (1401) did not solve!");
        }

        NoteInteractable mirrorSecret = FindByName<NoteInteractable>("Note_MirrorSecret_Obj");
        Check(mirrorSecret != null && mirrorSecret.gameObject.activeInHierarchy, "REVEAL_MIRROR_SECRET", "Note_MirrorSecret_Obj not revealed after 1401.");
        if (mirrorSecret != null)
        {
            InteractAndCloseNote(mirrorSecret);
            yield return 0.05f;
            Check(GameFlags.Has("read_mirror_secret"), "FLAG_MIRROR_SECRET", "read_mirror_secret not set.");
        }

        // Kitchen cabinet drawer -> Pickup_PantryKey
        Drawer drawer = UnityEngine.Object.FindAnyObjectByType<Drawer>();
        Check(drawer != null, "FIND_DRAWER", "Kitchen Drawer not found.");
        if (drawer != null)
        {
            drawer.Interact(_interactor);
            yield return 0.6f;
        }
        PickupItem pantryKey = FindByName<PickupItem>("Pickup_PantryKey");
        Check(pantryKey != null, "FIND_PANTRY_KEY", "Pickup_PantryKey not found.");
        if (pantryKey != null)
        {
            ItemData keyItem = GetField<ItemData>(pantryKey, "_item");
            pantryKey.Interact(_interactor);
            yield return 0.4f;
            Check(keyItem != null && _inventory.Has(keyItem), "HAVE_PANTRY_KEY", "Item_PantryKey not added to inventory.");
        }

        // HideSpot.ForceExit must give control back.
        HideSpot[] hideSpots = UnityEngine.Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude);
        Check(hideSpots.Length >= 3, "HIDESPOT_COUNT", "Expected at least 3 HideSpots, found " + hideSpots.Length + ".");
        HideSpot wardrobe = null;
        for (int i = 0; i < hideSpots.Length; i++)
            if (hideSpots[i] != null && (hideSpots[i].HasDoors || hideSpots[i].name == "Wardrobe")) { wardrobe = hideSpots[i]; break; }
        Check(wardrobe != null, "FIND_WARDROBE", "HideSpot Wardrobe not found.");

        Transform camRoot = _fpc != null ? _fpc.transform.Find("CameraRoot") : null;
        CharacterController cc = _fpc != null ? _fpc.GetComponent<CharacterController>() : null;
        for (int i = 0; i < hideSpots.Length; i++)
        {
            HideSpot spot = hideSpots[i];
            if (spot == null) continue;
            bool isWardrobe = spot == wardrobe;
            string tag = isWardrobe ? string.Empty : "_" + spot.name.ToUpperInvariant();
            Vector3 front = spot.FrontPoint;
            float floorY = front.y;
            TeleportPlayer(new Vector3(front.x, floorY + 0.05f, front.z));
            yield return 0.05f;
            spot.Interact(_interactor);
            yield return 0.7f;

            Check(HideSpot.IsPlayerHidden && HideSpot.ActiveSpot == spot,
                isWardrobe ? "HIDESPOT_ENTER" : "HIDESPOT_ENTER" + tag,
                "Failed to enter " + spot.name + ".");

            float eyeHeight = GetField<float>(spot, "_eyeHeight");
            if (eyeHeight > 0f)
            {
                float targetY = floorY + eyeHeight;
                float camY = Camera.main != null ? Camera.main.transform.position.y : (camRoot != null ? camRoot.position.y : 0f);
                Check(Mathf.Abs(camY - targetY) <= 0.05f,
                    "HIDESPOT_EYE" + tag,
                    spot.name + " camera y=" + camY.ToString("F3") + " not within 5 cm of " + targetY.ToString("F3") + ".");
            }

            HideSpot.ForceExit();
            yield return 0.1f;
            Check(!HideSpot.IsPlayerHidden && _fpc.enabled && _look.enabled && cc != null && cc.enabled,
                isWardrobe ? "HIDESPOT_FORCEEXIT_RESTORES" : "HIDESPOT_FORCEEXIT_RESTORES" + tag,
                "HideSpot.ForceExit() on " + spot.name + " trapped player with disabled FPC/Look/CharacterController!");
            // Restore if broken so the rest of the playthrough can proceed.
            if (_fpc != null) _fpc.enabled = true;
            if (_look != null) _look.enabled = true;
            if (cc != null) cc.enabled = true;

            yield return 0.8f;
            float standY = Camera.main != null ? Camera.main.transform.position.y : (camRoot != null ? camRoot.position.y : 0f);
            Check(standY > 1.35f,
                "HIDESPOT_STAND" + tag,
                spot.name + " camera y=" + standY.ToString("F2") + " did not rise above 1.35 m after exit.");
        }

        NoteInteractable emptyGrave = FindByName<NoteInteractable>("Grave_Yusuf_Empty");
        Check(emptyGrave != null, "FIND_EMPTY_GRAVE", "Grave_Yusuf_Empty not found.");
        if (emptyGrave != null)
        {
            Check(GetField<string>(emptyGrave, "_flagOnRead") == "inspected_empty_grave",
                "EMPTY_GRAVE_FLAG_WIRED", "Grave_Yusuf_Empty._flagOnRead is empty (builder used wrong _flagId)!");
            Vector3 yardPt = new Vector3(-4.0f, 1.0f, 8.2f);
            Vector3 gravePt = emptyGrave.transform.position + Vector3.up * 0.6f;
            bool blockedByFence = Physics.Linecast(yardPt, gravePt, out RaycastHit fHit, ~0, QueryTriggerInteraction.Ignore)
                && fHit.collider != null && fHit.collider.name.Contains("Fence");
            Check(!blockedByFence, "GRAVEYARD_NOT_BLOCKED_BY_FENCE",
                "Exterior_Graveyard is blocked by " + (fHit.collider != null ? fHit.collider.name : "collider") + "!");
        }

        NoteInteractable yusufCoat = FindByName<NoteInteractable>("Yusuf_Coat");
        if (yusufCoat != null)
            Check(GetField<string>(yusufCoat, "_flagOnRead") == "inspected_yusuf_coat",
                "YUSUF_COAT_FLAG_WIRED", "Yusuf_Coat._flagOnRead is empty (builder used wrong _flagId)!");

        CheckNoHintLeaks("4085");
    }

    private static IEnumerator ActTwoStage()
    {
        Log("\n--- [STAGE 4] ACT 2: PANTRY, STRONGBOX (0740) & THE WELL ---");
        QuietHouse();
        Door doorPantry = FindByName<Door>("Door_Pantry");
        Check(doorPantry != null, "FIND_DOOR_PANTRY", "Door_Pantry not found.");
        doorPantry.Interact(_interactor);
        yield return 0.2f;
        Check(GameFlags.Has("unlocked_Door_Pantry"), "UNLOCK_DOOR_PANTRY", "Door_Pantry did not unlock.");

        // Doc_PantryJars must be reachable from the aisle in front of Shelf_High.
        NoteInteractable pantryJars = FindByName<NoteInteractable>("Doc_PantryJars");
        Check(pantryJars != null, "FIND_DOC_PANTRY_JARS", "Doc_PantryJars not found.");
        if (pantryJars != null)
        {
            Vector3 eye = new Vector3(9.35f, 1.55f, 12.62f);
            Vector3 target = pantryJars.GetComponent<Collider>().bounds.center;
            bool clear = !Physics.Linecast(eye, target, out RaycastHit jHit, ~0, QueryTriggerInteraction.Ignore)
                || jHit.collider == pantryJars.GetComponent<Collider>();
            Check(clear, "DOC_PANTRY_JARS_REACHABLE",
                "Doc_PantryJars on Shelf_High is blocked from standing eye height by: " + (jHit.collider != null ? jHit.collider.name : "none"));
        }

        CheckOverlappingInteractables();

        CodeLock pantryBox = FindByName<CodeLock>("Pantry_Strongbox");
        Check(pantryBox != null, "FIND_PANTRY_BOX", "Pantry_Strongbox not found.");
        SolveCodeLock(pantryBox, 0, 7, 4, 0);
        yield return 0.1f;
        Check(GameFlags.Has("pantry_box_open"), "SOLVE_PANTRY_0740", "Pantry_Strongbox (0740) failed.");

        InteractAndCloseNote(FindByName<NoteInteractable>("Note_WellKey_Obj"));
        InteractAndCloseNote(FindByName<NoteInteractable>("Note_YusufNameTag_Obj"));
        InteractAndCloseNote(FindByName<NoteInteractable>("PhotoPiece1"));
        yield return 0.3f;
        Check(GameFlags.Has("read_well_key"), "READ_WELL_KEY", "read_well_key not set by the strongbox slip.");
        Check(GameFlags.Has("read_yusuf_tag") && GameFlags.Has("photo_p1"), "PANTRY_REWARDS", "Yusuf tag or PhotoPiece1 flag missing.");

        // The well: the first look shows the eyes, the second takes the key.
        WellInteractable well = FindByName<WellInteractable>("Well_Base");
        Check(well != null, "FIND_WELL", "Well_Base WellInteractable not found.");
        ItemData grandfatherKey = GetField<ItemData>(well, "_keyItem");
        Check(grandfatherKey != null, "WELL_KEY_WIRED", "Well_Base has no _keyItem.");
        if (well != null)
        {
            well.Interact(_interactor);
            yield return WaitFor("WELL_FIRST_LOOK", () => GameFlags.Has("well_eyes_seen") && !GetField<bool>(well, "_busy"), 8f,
                "The first look down the well never finished.");
            Check(well.GetPrompt() == "#prompt.take_well_key", "WELL_KEY_PROMPT", "Well does not offer the key: " + well.GetPrompt());
            well.Interact(_interactor);
            yield return WaitFor("WELL_KEY_PULLED", () => GameFlags.Has("picked_Pickup_GrandfatherKey"), 16f,
                "The key never came up out of the well.");
            Check(GameFlags.Has("well_tugged") && !WellInteractable.AnyBusy, "WELL_ANSWERS", "Nothing pulled back at the string, or the well stayed busy.");
            Check(GameFlags.Has("picked_Pickup_GrandfatherKey") && grandfatherKey != null && _inventory.Has(grandfatherKey),
                "HAVE_GF_KEY", "Grandfather's key was not taken from the well.");
        }

        // Kuymak ingredients and the two early combs.
        InteractAndCloseNote(FindByName<NoteInteractable>("Tape1"));
        InteractAndCloseNote(FindByName<NoteInteractable>("Tape2"));
        PickupByName("Pickup_WoolComb");
        PickupByName("Pickup_Comb_Bedroom");
        PickupByName("Pickup_CornFlour");
        PickupByName("Pickup_Butter");
        PickupByName("Pickup_Cheese");
        yield return 0.35f;

        yield return WaitFor("STOVE_BLOWN_OUT", () => GameFlags.Has("beat_stove_out"), 8f,
            "Nothing blew the stove out after the pantry was opened.");
    }

    private static IEnumerator ActThreeStage()
    {
        Log("\n--- [STAGE 5] ACT 3: HUNT LOS, CHEST (1985), CLOCK (03:00), ATTIC, MIRROR & POWER CUT ---");
        QuietHouse();
        Door doorGf = FindByName<Door>("Door_Grandfather");
        doorGf.Interact(_interactor);
        yield return 0.1f;
        Check(GameFlags.Has("unlocked_Door_Grandfather"), "UNLOCK_DOOR_GF", "Door_Grandfather did not unlock.");

        // The hunter's sight line must not be stopped by the player's own CharacterController.
        MethodInfo lineClear = typeof(HuntDirector).GetMethod("LineClear", BindingFlags.Instance | BindingFlags.NonPublic);
        Check(lineClear != null, "HUNTER_LOS_API", "HuntDirector.LineClear was renamed; update the audit.");
        if (lineClear != null && _hunt != null)
        {
            TeleportPlayer(HouseMap.ToWorld(new Vector3(3.2f, 0f, 6f)) + Vector3.up * 0.05f);
            yield return 0.1f;
            Vector3 eye = HouseMap.ToWorld(new Vector3(5.6f, 1.2f, 6f));
            Vector3 chest = _fpc.transform.position + Vector3.up * 1.2f;
            Check((bool)lineClear.Invoke(_hunt, new object[] { eye, chest }), "HUNTER_LOS_WORKS",
                "HuntDirector.LineClear is blocked along the open corridor.");
        }

        CodeLock chestNorth = FindByName<CodeLock>("Chest_North");
        SolveCodeLock(chestNorth, 1, 9, 8, 5);
        yield return 0.1f;
        Check(GameFlags.Has("chest_open"), "SOLVE_CHEST_1985", "Chest_North (1985) failed.");
        InteractAndCloseNote(FindByName<NoteInteractable>("Note_BehindMirror_Obj"));
        Check(GameFlags.Has("read_behind_mirror"), "READ_CHEST_LETTER", "read_behind_mirror not set by the chest letter.");
        InteractAndCloseNote(FindByName<NoteInteractable>("Tape3"));
        Check(GameFlags.Has("tape_1") && GameFlags.Has("tape_2") && GameFlags.Has("tape_3"), "TAPES_IN_ORDER",
            "By the time the chest is open the first three tapes must have been within reach.");
        InteractAndCloseNote(FindByName<NoteInteractable>("PhotoPiece2"));
        yield return 0.35f;

        ClockDialUI wallClock = UnityEngine.Object.FindAnyObjectByType<ClockDialUI>();
        Check(wallClock != null, "FIND_WALLCLOCK", "ClockDialUI WallClock not found.");
        if (wallClock != null)
        {
            wallClock.Interact(_interactor);
            yield return 0.05f;
            GameObject clkPanel = GetField<GameObject>(wallClock, "_panel");
            Button[] clkBtns = clkPanel != null ? clkPanel.GetComponentsInChildren<Button>(true) : new Button[0];
            bool anyAuto = clkBtns.Length == 0;
            foreach (var b in clkBtns) if (b.navigation.mode != Navigation.Mode.None) anyAuto = true;
            Check(!anyAuto, "CLOCKDIAL_BUTTON_NAV_NONE", "ClockDialUI buttons missing or use Automatic Navigation -> Enter collides with +1Hr/-15m click!");

            SetField(wallClock, "_hour", 3);
            SetField(wallClock, "_minute", 0);
            wallClock.ConfirmTime();
            yield return 0.1f;
            Check(GameFlags.Has("clock_solved"), "SOLVE_CLOCK_0300", "WallClock (03:00) failed.");
        }
        PickupByName("Pickup_Crowbar");
        InteractAndCloseNote(FindByName<NoteInteractable>("PhotoPiece4"));
        yield return 0.35f;

        // Attic ladder up and down, and the note up there.
        LadderInteractable ladderUp = FindByName<LadderInteractable>("Corridor_AtticLadder");
        Check(ladderUp != null, "FIND_ATTIC_LADDER", "Corridor_AtticLadder not found.");
        if (ladderUp != null)
        {
            ladderUp.Interact(_interactor);
            yield return 0.15f;
            Check(!Cursor.visible, "ATTIC_LADDER_CURSOR_HIDDEN", "Cursor flashed visible during attic ladder climb!");
            yield return 1.1f;
            Check(_fpc.transform.position.y > 2.8f && GameFlags.Has("entered_attic"), "ATTIC_REACHED",
                "Player failed to reach Attic (y=" + _fpc.transform.position.y.ToString("F2") + ").");
            InteractAndCloseNote(FindByName<NoteInteractable>("Note_AtticCombs_Obj"));
            Check(GameFlags.Has("attic_combs_found"), "ATTIC_NOTE_FLAG", "attic_combs_found not set.");
            LadderInteractable ladderDown = FindByName<LadderInteractable>("Attic_ReturnHatch");
            ladderDown.Interact(_interactor);
            yield return 1.2f;
            Check(_fpc.transform.position.y < 1.0f, "ATTIC_RETURNED", "Failed to descend from Attic.");
        }

        // The covered mirror hides the barn key and Tape 4.
        CoveredMirror mirror = FindByName<CoveredMirror>("Covered_Mirror");
        Check(mirror != null, "FIND_COVERED_MIRROR", "Covered_Mirror not found.");
        PickupItem barnKey = FindByName<PickupItem>("Pickup_BarnKey");
        Check(barnKey != null && !barnKey.gameObject.activeInHierarchy, "BARN_KEY_HIDDEN",
            "Pickup_BarnKey is missing or available before the sheet is pulled.");
        if (mirror != null)
        {
            // Without the set piece: this checks the plain course that has to carry the night when it is skipped.
            GameFlags.Set("setpiece_mirror");
            mirror.Interact(_interactor);
            yield return 1f;
            yield return WaitFor("MIRROR_REVEALS", () => barnKey != null && barnKey.gameObject.activeInHierarchy, 3f,
                "Uncovering the mirror did not reveal the barn key.");
            Check(GameFlags.Has("mirror_uncovered"), "MIRROR_FLAG", "mirror_uncovered not set.");
        }
        yield return WaitFor("POWER_CUT_BEAT", () => GameFlags.Has("beat_power_cut"), 6f, "N07_POWER beat never fired.");
        yield return 0.6f;
        Light kitchenLight = FindByName<Light>("Kitchen_Light");
        if (kitchenLight != null)
            Check(kitchenLight.intensity < 0.05f, "POWER_CUT_ACTUALLY_OFF",
                "Kitchen_Light intensity is " + kitchenLight.intensity.ToString("F2") + " after N07_POWER! OilLampFlicker overwrote LightsOut.");
        PickupByName("Pickup_BarnKey");
        InteractAndCloseNote(FindByName<NoteInteractable>("Tape4"));
        Check(GameFlags.Has("tape_4"), "TAPE_4", "tape_4 not set.");
        yield return 0.35f;
    }

    private static IEnumerator ActFourStage()
    {
        Log("\n--- [STAGE 6] ACT 4: BARN, CELLAR, COMBS, THE CHILD & LOCKBOX (4085) ---");
        QuietHouse();
        Door doorBarn = FindByName<Door>("Door_Barn");
        doorBarn.Interact(_interactor);
        yield return 0.1f;
        Check(GameFlags.Has("unlocked_Door_Barn"), "UNLOCK_DOOR_BARN", "Door_Barn did not unlock.");

        PickupByName("Pickup_Comb_Barn1");
        PickupByName("Pickup_Comb_Barn2");
        yield return 0.35f;

        ItemDeposit combChest = null;
        foreach (var dep in UnityEngine.Object.FindObjectsByType<ItemDeposit>(FindObjectsInactive.Include))
            if (GetField<string>(dep, "_flagId") == "combs_locked") combChest = dep;
        Check(combChest != null, "FIND_COMB_CHEST", "CombChest ItemDeposit not found.");
        if (combChest != null)
        {
            combChest.Interact(_interactor);
            yield return 0.05f;
            Check(GameFlags.Has("combs_locked"), "COMBS_LOCKED", "CombChest did not complete with 4 combs.");
        }

        BarricadeInteractable boards = UnityEngine.Object.FindAnyObjectByType<BarricadeInteractable>();
        Check(boards != null, "FIND_CELLAR_BOARDS", "Cellar_Boards not found.");
        boards.Interact(_interactor);
        yield return 0.1f;
        Check(GameFlags.Has("cellar_opened"), "CELLAR_OPENED", "Cellar_Boards did not open with Crowbar.");

        InteractAndCloseNote(FindByName<NoteInteractable>("Note_Confession"));
        InteractAndCloseNote(FindByName<NoteInteractable>("Note_Photo"));
        InteractAndCloseNote(FindByName<NoteInteractable>("Note_Record"));
        InteractAndCloseNote(FindByName<NoteInteractable>("PhotoPiece3"));
        Check(GameFlags.Has("clue_name") && GameFlags.Has("clue_from") && GameFlags.Has("clue_to"),
            "CELLAR_CLUES", "Missing cellar clues (clue_name/clue_from/clue_to).");

        PhotoBoardUI photoBoard = UnityEngine.Object.FindAnyObjectByType<PhotoBoardUI>();
        Check(photoBoard != null, "FIND_PHOTOBOARD", "PhotoBoardUI not found.");
        if (photoBoard != null)
        {
            Check(!GameFlags.Has("photo_complete"), "PHOTOBOARD_NOT_BYPASSED", "FlagCombiner auto-set photo_complete before visiting PhotoBoard!");
            photoBoard.Interact(_interactor);
            yield return 0.05f;
            MethodInfo clickSlot = typeof(PhotoBoardUI).GetMethod("ClickSlot", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int s = 0; s < 4; s++) clickSlot.Invoke(photoBoard, new object[] { s });
            MethodInfo flip = typeof(PhotoBoardUI).GetMethod("FlipPhoto", BindingFlags.Instance | BindingFlags.NonPublic);
            flip.Invoke(photoBoard, null);
            photoBoard.ForceClose();
            yield return 0.05f;
            Check(GameFlags.Has("photo_complete"), "PHOTOBOARD_SOLVED", "PhotoBoardUI did not set photo_complete after flipping!");
        }

        // The child buries the lockbox until it is answered.
        CellarChild child = UnityEngine.Object.FindAnyObjectByType<CellarChild>(FindObjectsInactive.Include);
        CodeLock cellarBox = FindByName<CodeLock>("Cellar_Lockbox");
        Check(child != null, "FIND_CELLAR_CHILD", "CellarChild not found.");
        Check(cellarBox != null, "FIND_CELLAR_LOCKBOX", "Cellar_Lockbox not found.");
        Collider boxCollider = cellarBox != null ? cellarBox.GetComponentInChildren<Collider>(true) : null;
        Check(boxCollider != null && !boxCollider.enabled, "LOCKBOX_BURIED", "Cellar_Lockbox is reachable before the child is answered.");
        if (child != null)
        {
            TeleportPlayer(HouseMap.Centre(HouseRoom.Cellar) + Vector3.up * 0.05f);
            yield return WaitFor("CHILD_ASKS", () => GameFlags.Has("child_asked"), 10f, "The child never asked while the player was in the cellar.");
            MethodInfo answer = typeof(CellarChild).GetMethod("OnAnswer", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(answer != null, "CHILD_ANSWER_API", "CellarChild.OnAnswer was renamed; update the audit.");
            yield return 0.1f;
            answer?.Invoke(child, null);
            Time.timeScale = 3f;
            yield return WaitFor("TALKED_TO_CHILD", () => GameFlags.Has("talked_to_child"), 12f, "Answering did not set talked_to_child.");
            yield return WaitFor("STONES_FALL", () => boxCollider != null && boxCollider.enabled, 4f,
                "The stones did not free the lockbox.");
            Time.timeScale = 1f;
        }

        QuietHouse();
        SolveCodeLock(cellarBox, 4, 0, 8, 5);
        yield return 0.1f;
        Check(GameFlags.Has("cellar_box_open"), "SOLVE_CELLAR_4085", "Cellar_Lockbox (4085) failed.");

        InteractAndCloseNote(FindByName<NoteInteractable>("Tape5"));
        InteractAndCloseNote(FindByName<NoteInteractable>("Note_RuleFive_Obj"));
        Check(GameFlags.Has("tape_5"), "TAPE_5", "tape_5 not set.");
        Check(GameFlags.Has("read_rule_five"), "READ_RULE_FIVE", "read_rule_five not set.");

        // A death retry must restore the inventory as it was at the act start.
        GameFlags.SnapshotNightStart();
        Type saveDataType = typeof(SaveSystem).GetNestedType("SaveData", BindingFlags.NonPublic);
        bool hasInvSnapshot = saveDataType != null && saveDataType.GetField("NightStartInventoryItemIds") != null;
        Check(hasInvSnapshot, "SAVE_SNAPSHOTS_INVENTORY",
            "SaveData has no NightStartInventoryItemIds field -> death retry causes permanent item loss / duplication!");

        // Last: the mitten starts the first memory.
        PickupByName("Pickup_Mitten");
        Check(GameFlags.Has("picked_Pickup_Mitten"), "HAVE_MITTEN", "picked_Pickup_Mitten not set.");
    }

    private static IEnumerator FirstMemoryStage()
    {
        Log("\n--- [STAGE 7] THE FIRST MEMORY ---");
        Flashback1985Director flashback = UnityEngine.Object.FindAnyObjectByType<Flashback1985Director>();
        Check(flashback != null, "FIND_FLASHBACK", "Flashback1985Director not found.");

        Time.timeScale = 3f;
        yield return WaitFor("FIRST_MEMORY_STARTS",
            () => Flashback1985Director.IsRunning && GetField<bool>(flashback, "_inMemory"), 10f,
            "Picking up the mitten did not start the first memory.");

        // Skip the walk: stand the player just short of the door inside the set.
        Transform set = GetField<Transform>(flashback, "_set");
        if (Flashback1985Director.IsRunning && set != null)
            TeleportPlayer(set.TransformPoint(0f, 0.08f, GetField<float>(flashback, "_doorZ") - 2f));

        // The corridor carries a player who stands still from winter to winter, so it must reach its end by itself.
        WintersCorridor winters = UnityEngine.Object.FindAnyObjectByType<WintersCorridor>();
        Check(winters != null, "FIND_FIFTEEN_WINTERS", "WintersCorridor not found.");
        int furthest = -1;
        WintersCorridor.TestSpeed = 0.1f;
        if (winters != null)
        {
            yield return WaitFor("FIFTEEN_WINTERS_START", () => winters.IsPlaying, 30f, "The memory did not lead into the corridor.");
            yield return WaitFor("FIFTEEN_WINTERS_END", () =>
            {
                if (winters.IsPlaying) furthest = Mathf.Max(furthest, winters.Bay);
                return !winters.IsPlaying;
            }, 60f, "The corridor never ended (furthest part: " + furthest + ").");
            Check(furthest == 4, "FIFTEEN_WINTERS_MIRROR", "The corridor ended before its mirror (furthest part: " + furthest + ").");
        }

        yield return WaitFor("FIRST_MEMORY_SEEN",
            () => GameFlags.Has("first_memory_seen") && !Flashback1985Director.IsRunning, 30f,
            "The first memory never finished.");
        WintersCorridor.TestSpeed = 1f;
        Time.timeScale = 1f;

        // Let the finale still be audited after a failure here.
        if (!GameFlags.Has("first_memory_seen")) GameFlags.Set("first_memory_seen");
    }

    private static IEnumerator FinaleStage()
    {
        Log("\n--- [STAGE 8] ACT 5: FRONT DOOR, THE THREE QUESTIONS & KARA ---");
        QuietHouse();
        Door doorFront = FindByName<Door>("Door_Front");
        Check(doorFront != null, "FIND_DOOR_FRONT", "Door_Front not found.");
        TeleportPlayer(HouseMap.ToWorld(new Vector3(3f, 0f, 1.6f)) + Vector3.up * 0.05f);

        yield return 0.8f;
        Check(!(_interrogation.IsActive && doorFront.IsLocked), "INTERROGATION_AFTER_DOOR",
            "InterrogationSystem started before Door_Front was unlocked and opened.");
        yield return WaitFor("FRONT_DOOR_UNLOCKED_ACT5", () => !doorFront.IsLocked, 10f, "Door_Front never unlocked in Act 5!");
        yield return WaitFor("INTERROGATION_BEGAN", () => _interrogation.IsActive, 8f, "InterrogationSystem never started in Act 5!");

        bool anyAuto = false;
        foreach (Button b in _interrogation.GetComponentsInChildren<Button>(true))
            if (b.navigation.mode != Navigation.Mode.None) anyAuto = true;
        Check(!anyAuto, "INTERROGATION_BUTTON_NAV_NONE",
            "InterrogationSystem buttons use Automatic Navigation -> Enter submits the previous option.");

        InterrogationData data = GetField<InterrogationData>(_interrogation, "_data");
        Check(data != null && data.Questions.Count == 3, "INTERROGATION_DATA", "Interrogation data missing or not three questions.");
        Check(data != null && data.Kara != null && data.Kara.TitleKey == KaraTitleKey, "KARA_TITLE_KEY", "Kara ending title is not " + KaraTitleKey);

        // Forget an earlier unlock so the check below proves this run reached the card (the save is restored afterwards).
        object endingSet = typeof(SaveSystem).GetField("_endingSet", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);
        if (endingSet is HashSet<string> unlocked) unlocked.Remove(KaraTitleKey);

        // "I have no name" (needs read_rule_five), "from the snow", "into the snow".
        string[] answers = { "#answer.q1.noname", "#answer.q2.fromsnow", "#answer.q3.kara" };
        MethodInfo click = typeof(InterrogationSystem).GetMethod("OnOptionClicked", BindingFlags.Instance | BindingFlags.NonPublic);
        for (int q = 0; q < answers.Length && data != null && q < data.Questions.Count && _interrogation.IsActive; q++)
        {
            int question = q;
            string number = "Q" + (q + 1);
            yield return WaitFor(number + "_ASKED",
                () => _interrogation.QuestionIndex == question && GetField<bool>(_interrogation, "_awaitingAnswer")
                    && Time.unscaledTime >= GetField<float>(_interrogation, "_acceptAfter"), 20f,
                "Question " + (q + 1) + " never accepted an answer.");
            Time.timeScale = 1f;

            int option = -1;
            List<InterrogationOption> options = data.Questions[q].Options;
            for (int i = 0; i < options.Count; i++)
                if (options[i].Outcome == AnswerOutcome.Correct && options[i].TextKey == answers[q]) option = i;
            List<int> visible = GetField<List<int>>(_interrogation, "_visibleOptionIndices");
            int slot = option >= 0 && visible != null ? visible.IndexOf(option) : -1;
            Check(slot >= 0, number + "_ANSWER_OFFERED", answers[q] + " is missing, not marked Correct, or hidden.");
            if (slot < 0) break;

            click.Invoke(_interrogation, new object[] { slot });
            Check(!GetField<bool>(_interrogation, "_awaitingAnswer"), number + "_ANSWER_ACCEPTED", answers[q] + " is locked and could not be chosen.");
            Time.timeScale = 3f;
        }

        Time.timeScale = 4f;
        yield return WaitFor("KARA_EPILOGUE", () => InterrogationSystem.IsDawnPlaying, 15f, "The Kara epilogue never started.");
        yield return WaitFor("KARA_ENDING_CARD",
            () => GetField<bool>(_ending, "_running") && SaveSystem.HasUnlockedEnding(KaraTitleKey), 45f,
            "The ending card " + KaraTitleKey + " never appeared.");
        Time.timeScale = 1f;
    }

    // ================================================================ helpers

    private static IEnumerator WaitFor(string id, Func<bool> condition, float timeoutSeconds, string failMsg)
    {
        float until = Time.realtimeSinceStartup + timeoutSeconds;
        while (!condition() && Time.realtimeSinceStartup < until)
        {
            QuietHouse();
            yield return 0.1f;
        }
        Check(condition(), id, failMsg + " (waited " + timeoutSeconds + " s)");
    }

    // Story calls and door voices arrive on their own clock and would block the next scripted step.
    // The long run would also freeze the player beside a stove nobody feeds.
    private static void QuietHouse()
    {
        if (_doorVoice != null && _doorVoice.EncounterActive)
        {
            _doorVoice.enabled = false;
            _doorVoice.enabled = true;
        }
        if (_phone != null && _phone.State == PhoneState.Ringing) _phone.CancelRinging();
        if (_cold != null) _cold.Comfort(1f);
    }

    // NightManager can force encounters and hunts even on disabled directors, so its references go too.
    private static void SetDirectorsEnabled(bool enabled)
    {
        if (_encounters != null) _encounters.enabled = enabled;
        if (_hunt != null) _hunt.enabled = enabled;
        if (_nightManager == null) return;
        SetField(_nightManager, "_encounters", enabled ? _encounters : null);
        SetField(_nightManager, "_hunt", enabled ? _hunt : null);
    }

    // Hints and objective leads must never spell out the cellar code, in either language.
    private static void CheckNoHintLeaks(string code)
    {
        List<string> leaks = new List<string>();
        foreach (string line in File.ReadAllLines("Assets/_Project/Localization/Strings.txt"))
        {
            int bar = line.IndexOf('|');
            if (bar <= 0 || line.TrimStart().StartsWith("#")) continue;
            string key = line.Substring(0, bar).Trim();
            if ((key.Contains("hint") || key.StartsWith("lead.")) && line.Substring(bar).Contains(code)) leaks.Add(key);
        }
        Check(leaks.Count == 0, "NO_CODE_SPOILER_IN_HINTS", "Hint text leaks " + code + ": " + string.Join(", ", leaks));
    }

    private static void CheckOverlappingInteractables()
    {
        MonoBehaviour[] all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
        List<Collider> interactCols = new List<Collider>();
        foreach (var mb in all)
        {
            if (mb is IInteractable && !(mb is Door) && !(mb is HideSpot) && !(mb is Stove))
            {
                Collider c = mb.GetComponent<Collider>();
                if (c != null && c.enabled && !c.isTrigger && c.bounds.size.magnitude < 1.2f)
                    interactCols.Add(c);
            }
        }
        int overlaps = 0;
        for (int i = 0; i < interactCols.Count; i++)
        {
            for (int j = i + 1; j < interactCols.Count; j++)
            {
                if (interactCols[i].transform.IsChildOf(interactCols[j].transform) || interactCols[j].transform.IsChildOf(interactCols[i].transform))
                    continue;
                if (interactCols[i].bounds.Intersects(interactCols[j].bounds))
                {
                    overlaps++;
                    Log("  [OVERLAP] " + interactCols[i].name + " <-> " + interactCols[j].name);
                }
            }
        }
        Check(overlaps == 0, "NO_OVERLAPPING_INTERACTABLES", overlaps + " pairs of small interactables have intersecting colliders!");
    }

    private static void CheckRaycastReachable(MonoBehaviour target, string label)
    {
        if (target == null) return;
        Collider c = target.GetComponentInChildren<Collider>();
        if (c == null) { Fail("RAYCAST_" + label, "No collider on " + label); return; }
        Vector3 center = c.bounds.center;
        // Four cardinal offsets 1.1 m away at standing eye height.
        Vector3[] offsets = { new Vector3(0, 0, -1.1f), new Vector3(0, 0, 1.1f), new Vector3(-1.1f, 0, 0), new Vector3(1.1f, 0, 0) };
        bool hit = false;
        foreach (var off in offsets)
        {
            Vector3 eye = new Vector3(center.x + off.x, Mathf.Floor(center.y / 3f) * 3f + 1.55f, center.z + off.z);
            if (!Physics.Linecast(eye, center, out RaycastHit h, ~0, QueryTriggerInteraction.Ignore) || h.collider == c || h.collider.transform.IsChildOf(target.transform))
            {
                hit = true;
                break;
            }
        }
        Check(hit, "RAYCAST_" + label, label + " not reachable by raycast from any cardinal side.");
    }

    private static void SolveCodeLock(CodeLock l, int d0, int d1, int d2, int d3)
    {
        if (l == null || _codeUi == null) return;
        l.Interact(_interactor);
        SetField(_codeUi, "_d", new[] { d0, d1, d2, d3 });
        _codeUi.Submit();
    }

    private static void PickupByName(string name)
    {
        PickupItem p = FindByName<PickupItem>(name);
        if (p != null && p.gameObject.activeInHierarchy) p.Interact(_interactor);
        else Fail("PICKUP_" + name, "PickupItem '" + name + "' missing or inactive.");
    }

    private static void InteractAndCloseNote(NoteInteractable ni)
    {
        if (ni == null || !ni.gameObject.activeInHierarchy)
        {
            Fail("NOTE_MISSING", ni == null ? "A NoteInteractable is missing from the scene." : ni.name + " is inactive.");
            return;
        }
        ni.Interact(_interactor);
        NoteReaderUI reader = UnityEngine.Object.FindAnyObjectByType<NoteReaderUI>(FindObjectsInactive.Include);
        if (reader != null && reader.IsOpen) reader.ForceClose();
    }

    private static void TeleportPlayer(Vector3 pos)
    {
        CharacterController cc = _fpc.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        _fpc.transform.position = pos;
        if (cc != null) cc.enabled = true;
    }

    private static T FindByName<T>(string objName) where T : Component
    {
        foreach (T c in UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include))
            if (c.gameObject.name == objName) return c;
        return null;
    }

    private static T GetField<T>(object obj, string fieldName)
    {
        if (obj == null) return default;
        FieldInfo f = obj.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        return f != null ? (T)f.GetValue(obj) : default;
    }

    private static void SetField(object obj, string fieldName, object val)
    {
        if (obj == null) return;
        FieldInfo f = obj.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (f != null) f.SetValue(obj, val);
    }

    private static void Check(bool condition, string id, string failMsg)
    {
        if (condition)
        {
            _passes++;
            Log("  [PASS] " + id);
        }
        else
        {
            Fail(id, failMsg);
        }
    }

    private static void Fail(string id, string msg)
    {
        Failures.Add(id + ": " + msg);
        Log("  [FAIL] " + id + ": " + msg);
    }

    private static void Log(string msg)
    {
        Report.AppendLine(msg);
        Debug.Log("[PlaythroughAudit] " + msg);
    }

    private static void Finish()
    {
        SessionState.SetBool(SessionKey, false);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnUnityLog;   // before the summary, so it is not counted as an error
        _hooked = false;
        Flow.Clear();

        if (EditorApplication.isPlaying)
        {
            Time.timeScale = 1f;
            SetDirectorsEnabled(true);
        }

        foreach (string error in RuntimeErrors) Failures.Add("RUNTIME_ERROR: " + error);
        string summary = "[Audit] PASS " + _passes + " / FAIL " + Failures.Count;
        Report.AppendLine();
        Report.AppendLine(summary);
        foreach (string failure in Failures) Report.AppendLine("[Audit] FAIL " + failure);

        Directory.CreateDirectory("Logs");
        File.WriteAllText(LogPath, Report.ToString(), Encoding.UTF8);
        Debug.Log(summary + " (report: " + LogPath + ")");
        foreach (string failure in Failures) Debug.LogWarning("[Audit] FAIL " + failure);

        if (Application.isBatchMode)
        {
            RestorePlayerState();
            EditorApplication.Exit(Failures.Count == 0 ? 0 : 1);
            return;
        }
        if (EditorApplication.isPlaying)
        {
            // Restore only after play mode has fully ended: the game can still write save.json while
            // it shuts down, which would land on top of the restored file.
            EditorApplication.playModeStateChanged -= RestoreAfterPlayMode;
            EditorApplication.playModeStateChanged += RestoreAfterPlayMode;
            EditorApplication.ExitPlaymode();
        }
        else
        {
            RestorePlayerState();
        }
    }

    private static void BackupPlayerState()
    {
        SaveSystem.FinishWriting();
        string save = SaveSystem.SavePath;
        bool hadSave = File.Exists(save);
        if (hadSave) File.Copy(save, BackupPath, true);
        SessionState.SetBool(HadSaveKey, hadSave);

        bool hadLocale = PlayerPrefs.HasKey(GameSettings.LocaleKey);
        SessionState.SetBool(HadLocaleKey, hadLocale);
        SessionState.SetString(LocaleValueKey, hadLocale ? PlayerPrefs.GetString(GameSettings.LocaleKey) : string.Empty);
        // The audit flips these while it checks the "Unlimited FPS" option.
        SessionState.SetBool(VSyncValueKey, GameSettings.VSync);
        SessionState.SetInt(FpsLimitValueKey, GameSettings.FpsLimit);
        // The audit starts from the main menu: keep the one-time "Before you begin" overlay out of its way.
        SessionState.SetInt(FirstRunValueKey, PlayerPrefs.HasKey(GameSettings.FirstRunDoneKey) ? PlayerPrefs.GetInt(GameSettings.FirstRunDoneKey) : -1);
        GameSettings.FirstRunDone = true;

        SessionState.SetBool(RestorePendingKey, true);
        Log("Backed up the developer's save (" + (hadSave ? "save.json" : "none") + ") and settings; they are restored when the audit ends.");
    }

    private static void RestorePlayerState()
    {
        if (!SessionState.GetBool(RestorePendingKey, false)) return;
        try
        {
            SaveSystem.FinishWriting();   // or its last write would land on top of the restored file
            string save = SaveSystem.SavePath;
            string backup = BackupPath;
            if (SessionState.GetBool(HadSaveKey, false))
            {
                if (File.Exists(backup)) File.Copy(backup, save, true);
            }
            else
            {
                // There was no save before the audit: drop the one it created, and its .bak.
                if (File.Exists(save)) File.Delete(save);
                if (File.Exists(SaveSystem.BackupPath)) File.Delete(SaveSystem.BackupPath);
            }
            if (File.Exists(backup)) File.Delete(backup);
            SaveSystem.ReloadFromDisk();

            if (SessionState.GetBool(HadLocaleKey, false))
                PlayerPrefs.SetString(GameSettings.LocaleKey, SessionState.GetString(LocaleValueKey, "en"));
            else
                PlayerPrefs.DeleteKey(GameSettings.LocaleKey);
            GameSettings.VSync = SessionState.GetBool(VSyncValueKey, true);
            GameSettings.FpsLimit = SessionState.GetInt(FpsLimitValueKey, 0);
            int firstRun = SessionState.GetInt(FirstRunValueKey, -1);
            if (firstRun < 0) PlayerPrefs.DeleteKey(GameSettings.FirstRunDoneKey);
            else PlayerPrefs.SetInt(GameSettings.FirstRunDoneKey, firstRun);
            PlayerPrefs.Save();

            SessionState.EraseBool(RestorePendingKey);
            Debug.Log("[PlaythroughAudit] Restored the developer's save and settings.");
        }
        catch (Exception e)
        {
            // Keep the pending flag and the backup file so a later attempt (or a manual copy) can still recover.
            Debug.LogError("[PlaythroughAudit] Could not restore the save from " + BackupPath + ": " + e.Message);
        }
    }

    private static void RestoreAfterPlayMode(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= RestoreAfterPlayMode;
        RestorePlayerState();
    }

    private static void RestoreWhenInEditMode()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged -= RestoreAfterPlayMode;
            EditorApplication.playModeStateChanged += RestoreAfterPlayMode;
            return;
        }
        RestorePlayerState();
    }

    private static void AbortInterruptedRun()
    {
        if (!SessionState.GetBool(SessionKey, false) || EditorApplication.isPlayingOrWillChangePlaymode) return;
        SessionState.SetBool(SessionKey, false);
        Debug.LogWarning("[PlaythroughAudit] An earlier audit run was cut short by a domain reload; it was stopped and your save restored.");
        RestorePlayerState();
    }
}
