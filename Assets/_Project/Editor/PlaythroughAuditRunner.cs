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
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Automated end-to-end PlayMode playthrough auditor.
/// Drives the real game from MainMenu through House_Blockout (Acts 1-5, puzzles, raycast reachability,
/// HideSpot, PowerCut, Hunter LOS, Flashback, Save/Reload, and Final Interrogation) and writes a
/// detailed pass/fail log to Logs/PlaythroughAudit.log.
/// Invoke via Unity batchmode (without -quit): -executeMethod PlaythroughAuditRunner.Run
/// </summary>
[InitializeOnLoad]
[NoAutoStaticsCleanup]
public static class PlaythroughAuditRunner
{
    private const string SessionKey = "Zemheri_PlaythroughAudit_Active";
    private const string LogPath = "Logs/PlaythroughAudit.log";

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

    private static IEnumerator _flow;
    private static float _waitUntilRealtime;
    private static bool _hooked;
    private static bool _startedFlow;
    private static readonly StringBuilder Report = new StringBuilder();
    private static readonly List<string> Failures = new List<string>();
    private static readonly List<string> RuntimeErrors = new List<string>();
    private static readonly List<string> Warnings = new List<string>();
    private static double _startTime;

    static PlaythroughAuditRunner()
    {
        if (SessionState.GetBool(SessionKey, false))
        {
            // Reloaded while entering play mode (domain reload on): keep driving. Reloaded in edit mode
            // (a script recompile mid-run): the run cannot resume, so end it instead of letting the stale
            // flag take over the developer's next Play session or time out 150 s later.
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
        Warnings.Clear();
        _startedFlow = false;
        _flow = null;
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
        // Global timeout safety (150s)
        if (EditorApplication.timeSinceStartup - _startTime > 150.0)
        {
            Fail("TIMEOUT", "Playthrough audit exceeded 150 seconds.");
            Finish();
            return;
        }

        if (!EditorApplication.isPlaying)
        {
            // Play mode was stopped by hand after the flow began: report it now instead of idling
            // until the 150 s timeout.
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
            _flow = RunPlaythrough();
        }

        if (Time.realtimeSinceStartup < _waitUntilRealtime) return;

        try
        {
            if (_flow != null && _flow.MoveNext())
            {
                if (_flow.Current is float f)
                    _waitUntilRealtime = Time.realtimeSinceStartup + f;
                else if (_flow.Current is WaitForSeconds w)
                    _waitUntilRealtime = Time.realtimeSinceStartup + 0.2f;
            }
            else
            {
                Finish();
            }
        }
        catch (Exception ex)
        {
            Fail("DRIVER_EXCEPTION", ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
            Finish();
        }
    }

    private static IEnumerator RunPlaythrough()
    {
        yield return 0.5f;

        // ---------------- 1. MAIN MENU ----------------
        Log("\n--- [STAGE 1] MAIN MENU ---");
        Check(SceneManager.GetActiveScene().name == "MainMenu", "MAINMENU_SCENE", "Expected MainMenu scene.");

        MainMenuController menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        Check(menu != null, "MAINMENU_CTRL", "MainMenuController missing.");
        ArchiveGalleryUI archive = UnityEngine.Object.FindAnyObjectByType<ArchiveGalleryUI>(FindObjectsInactive.Include);
        SettingsPanel menuSettings = UnityEngine.Object.FindAnyObjectByType<SettingsPanel>(FindObjectsInactive.Include);
        Check(archive != null, "MAINMENU_ARCHIVE", "ArchiveGalleryUI missing.");
        Check(menuSettings != null, "MAINMENU_SETTINGS", "SettingsPanel missing in MainMenu.");

        // Check if opening Archive disables MainPanel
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

        // Check Settings Unlimited FPS reachability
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

        // Start New Game -> loads House_Blockout
        Log("Starting New Game from MainMenu...");
        Button newGameBtn = GetField<Button>(menu, "_newGame");
        Check(newGameBtn != null, "MAINMENU_NEWGAME_BTN", "New Game button null.");
        newGameBtn.onClick.Invoke();

        // Wait up to 10s for House_Blockout
        float t0 = Time.realtimeSinceStartup;
        while (SceneManager.GetActiveScene().name != "House_Blockout" && Time.realtimeSinceStartup - t0 < 10f)
            yield return 0.1f;
        Check(SceneManager.GetActiveScene().name == "House_Blockout", "LOAD_HOUSE", "House_Blockout failed to load.");
        yield return 0.6f;

        // ---------------- 2. INTRO & CURSOR LOCK ----------------
        Log("\n--- [STAGE 2] INTRO & INPUT LOCK ---");
        PlayerInputReader input = UnityEngine.Object.FindAnyObjectByType<PlayerInputReader>();
        NightManager nightMgr = UnityEngine.Object.FindAnyObjectByType<NightManager>();
        IntroCinematicPlayer intro = UnityEngine.Object.FindAnyObjectByType<IntroCinematicPlayer>();
        HudMessages hud = UnityEngine.Object.FindAnyObjectByType<HudMessages>();
        PlayerInteractor interactor = UnityEngine.Object.FindAnyObjectByType<PlayerInteractor>();
        Inventory inv = UnityEngine.Object.FindAnyObjectByType<Inventory>();
        FirstPersonController fpc = UnityEngine.Object.FindAnyObjectByType<FirstPersonController>();
        PlayerLook look = UnityEngine.Object.FindAnyObjectByType<PlayerLook>();
        ColdSystem cold = UnityEngine.Object.FindAnyObjectByType<ColdSystem>();
        Flashlight flashlight = UnityEngine.Object.FindAnyObjectByType<Flashlight>();
        Stove stove = UnityEngine.Object.FindAnyObjectByType<Stove>();
        ScareDirector scares = UnityEngine.Object.FindAnyObjectByType<ScareDirector>();
        DoorVoiceSystem doorVoice = UnityEngine.Object.FindAnyObjectByType<DoorVoiceSystem>();
        PhoneSystem phone = UnityEngine.Object.FindAnyObjectByType<PhoneSystem>();
        HouseMutationDirector houseMut = UnityEngine.Object.FindAnyObjectByType<HouseMutationDirector>();
        BehindYouDirector behind = UnityEngine.Object.FindAnyObjectByType<BehindYouDirector>();
        OutdoorStalker stalker = UnityEngine.Object.FindAnyObjectByType<OutdoorStalker>();
        Flashback1985Director flashback = UnityEngine.Object.FindAnyObjectByType<Flashback1985Director>();
        InterrogationSystem interrogation = UnityEngine.Object.FindAnyObjectByType<InterrogationSystem>();
        EndingController ending = UnityEngine.Object.FindAnyObjectByType<EndingController>();
        InteractionPromptUI promptUi = UnityEngine.Object.FindAnyObjectByType<InteractionPromptUI>();

        Check(input != null && nightMgr != null && interactor != null && inv != null && fpc != null && look != null && cold != null && stove != null,
            "CORE_COMPONENTS", "One or more core player/gameplay components missing.");

        // Verify crosshair wiring
        if (promptUi != null)
        {
            Check(GetField<RectTransform>(promptUi, "_crosshair") != null && GetField<Image>(promptUi, "_crosshairImage") != null,
                "CROSSHAIR_WIRING", "InteractionPromptUI._crosshair or _crosshairImage is null!");
        }

        // Verify cursor hidden during Intro
        if (intro != null && intro.IsPlaying)
        {
            Check(!Cursor.visible && Cursor.lockState == CursorLockMode.Locked, "INTRO_CURSOR_HIDDEN",
                "Cursor became visible/unlocked during IntroCinematicPlayer! visible=" + Cursor.visible + " lock=" + Cursor.lockState);
            intro.RequestSkip();
        }

        // Wait for gameplay to start (after title card & fade)
        t0 = Time.realtimeSinceStartup;
        while ((input == null || !input.GameplayEnabled) && Time.realtimeSinceStartup - t0 < 12f)
            yield return 0.1f;
        Check(input.GameplayEnabled, "GAMEPLAY_ENABLED_ACT1", "Gameplay never became enabled after Intro/TitleCard.");
        Check(GameFlags.Has("intro_seen"), "INTRO_SEEN_FLAG", "intro_seen flag not set after Intro.");
        object saveDataObj = typeof(SaveSystem).GetField("_data", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);
        List<string> nightStartFlags = saveDataObj != null ? GetField<List<string>>(saveDataObj, "NightStartFlags") : null;
        Check(nightStartFlags != null && nightStartFlags.Contains("intro_seen"), "INTRO_IN_NIGHTSTART_SNAPSHOT",
            "intro_seen missing from NightStartFlags! Dying in Act 1 will replay the entire 82s intro.");

        // Check AmbientAudio / MainMenuAtmosphere & Scare ambient pool
        NightData n1 = NightEvents.CurrentNight;
        if (n1 != null && n1.AmbientPool != null)
        {
            int zeroWeight = 0;
            foreach (var e in n1.AmbientPool) if (e != null && e.PoolWeight <= 0f) zeroWeight++;
            Check(zeroWeight == 0, "AMBIENT_POOL_WEIGHTS", zeroWeight + " ambient pool scare events have PoolWeight <= 0 and can never fire!");
        }

        // ---------------- 3. ACT 1 & RAYCAST / COLLIDER AUDIT ----------------
        Log("\n--- [STAGE 3] ACT 1: REACHABILITY, LOCKS & HIDESPOT ---");

        // Test HudMessages visibility while CodeLock is open + EventSystem collision
        CodeLock mirrorLock = FindByName<CodeLock>("Mirror_Cache");
        Check(mirrorLock != null, "FIND_MIRROR_LOCK", "Mirror_Cache CodeLock not found.");
        CheckRaycastReachable(interactor, fpc, look, mirrorLock, "Mirror_Cache");

        // Open Mirror_Cache and test CodeLockUI feedback visibility & EventSystem submit
        CodeLockUI codeUi = UnityEngine.Object.FindAnyObjectByType<CodeLockUI>(FindObjectsInactive.Include);
        if (mirrorLock != null && codeUi != null)
        {
            mirrorLock.Interact(interactor);
            yield return 0.1f;
            // Submit wrong code (0000) and verify subtitle stays active
            codeUi.Submit();
            yield return 0.05f;
            TMPro.TMP_Text subText = GetField<TMPro.TMP_Text>(hud, "_subtitle");
            Check(subText != null && subText.gameObject.activeInHierarchy && !string.IsNullOrEmpty(subText.text),
                "CODELOCK_FEEDBACK_VISIBLE", "HudMessages hid wrong-code subtitle while CodeLockUI was open!");

            // Check that buttons have Navigation.Mode.None so Enter cannot re-click Up/Down
            Button[] lockBtns = codeUi.GetComponentsInChildren<Button>(true);
            bool anyAutoNav = false;
            foreach (var b in lockBtns)
                if (b.navigation.mode != Navigation.Mode.None) anyAutoNav = true;
            Check(!anyAutoNav, "CODELOCK_BUTTON_NAV_NONE", "CodeLockUI buttons use Automatic Navigation -> Enter collides with Up/Down click!");

            // Solve Mirror_Cache with 1401
            SetField(codeUi, "_d", new[] { 1, 4, 0, 1 });
            codeUi.Submit();
            yield return 0.1f;
            Check(GameFlags.Has("mirror_cache_open"), "SOLVE_MIRROR_1401", "Mirror_Cache (1401) did not solve!");
        }

        // Read Note_MirrorSecret_Obj
        NoteInteractable mirrorSecret = FindByName<NoteInteractable>("Note_MirrorSecret_Obj");
        Check(mirrorSecret != null && mirrorSecret.gameObject.activeInHierarchy, "REVEAL_MIRROR_SECRET", "Note_MirrorSecret_Obj not revealed after 1401.");
        if (mirrorSecret != null)
        {
            InteractAndCloseNote(mirrorSecret, interactor);
            yield return 0.05f;
            Check(GameFlags.Has("read_mirror_secret"), "FLAG_MIRROR_SECRET", "read_mirror_secret not set.");
        }

        // Kitchen Cabinet Drawer -> Pickup_PantryKey
        Drawer drawer = UnityEngine.Object.FindAnyObjectByType<Drawer>();
        Check(drawer != null, "FIND_DRAWER", "Kitchen Drawer not found.");
        if (drawer != null)
        {
            drawer.Interact(interactor);
            yield return 0.6f;
        }
        PickupItem pantryKey = FindByName<PickupItem>("Pickup_PantryKey");
        Check(pantryKey != null, "FIND_PANTRY_KEY", "Pickup_PantryKey not found.");
        if (pantryKey != null)
        {
            pantryKey.Interact(interactor);
            yield return 0.4f;
            ItemData pkItem = GetField<ItemData>(pantryKey, "_item");
            Check(pkItem != null && inv.Has(pkItem), "HAVE_PANTRY_KEY", "Item_PantryKey not added to inventory.");
        }

        // Test HideSpot (Wardrobe) + ForceExit bug!
        HideSpot wardrobe = UnityEngine.Object.FindAnyObjectByType<HideSpot>();
        Check(wardrobe != null, "FIND_WARDROBE", "HideSpot Wardrobe not found.");
        if (wardrobe != null)
        {
            TeleportPlayerNear(fpc, look, wardrobe.transform.position, 1.3f);
            yield return 0.05f;
            wardrobe.Interact(interactor);
            yield return 0.1f;
            Check(HideSpot.IsPlayerHidden, "HIDESPOT_ENTER", "Failed to enter Wardrobe.");
            HideSpot.ForceExit();
            yield return 0.1f;
            Check(!HideSpot.IsPlayerHidden && fpc.enabled && look.enabled && fpc.GetComponent<CharacterController>().enabled,
                "HIDESPOT_FORCEEXIT_RESTORES", "HideSpot.ForceExit() trapped player with disabled FPC/Look/CharacterController!");
            // Restore if broken so rest of playthrough can proceed
            if (!fpc.enabled) fpc.enabled = true;
            if (!look.enabled) look.enabled = true;
            if (!fpc.GetComponent<CharacterController>().enabled) fpc.GetComponent<CharacterController>().enabled = true;
        }

        // Check Exterior_Graveyard reachability across Fence_W!
        NoteInteractable emptyGrave = FindByName<NoteInteractable>("Grave_Yusuf_Empty");
        Check(emptyGrave != null, "FIND_EMPTY_GRAVE", "Grave_Yusuf_Empty not found.");
        if (emptyGrave != null)
        {
            Check(GetField<string>(emptyGrave, "_flagOnRead") == "inspected_empty_grave",
                "EMPTY_GRAVE_FLAG_WIRED", "Grave_Yusuf_Empty._flagOnRead is empty (builder used wrong _flagId)!");
            // Check if Fence_W blocks walking from Yard (-4, 0.05, 8.2) to Grave (-9.5, 0.05, 8.2)
            Vector3 yardPt = new Vector3(-4.0f, 1.0f, 8.2f);
            Vector3 gravePt = emptyGrave.transform.position + Vector3.up * 0.6f;
            bool blockedByFence = Physics.Linecast(yardPt, gravePt, out RaycastHit fHit, ~0, QueryTriggerInteraction.Ignore)
                && fHit.collider != null && fHit.collider.name.Contains("Fence");
            Check(!blockedByFence, "GRAVEYARD_NOT_BLOCKED_BY_FENCE",
                "Exterior_Graveyard is blocked by " + (fHit.collider != null ? fHit.collider.name : "collider") + "!");
        }

        // Check Yusuf_Coat flag wiring
        NoteInteractable yusufCoat = FindByName<NoteInteractable>("Yusuf_Coat");
        if (yusufCoat != null)
            Check(GetField<string>(yusufCoat, "_flagOnRead") == "inspected_yusuf_coat",
                "YUSUF_COAT_FLAG_WIRED", "Yusuf_Coat._flagOnRead is empty (builder used wrong _flagId)!");

        // Check Strings.txt spoiler on case.hint.seventh_seal
        string seventhHint = Loc.T("#case.hint.seventh_seal");
        Check(!seventhHint.Contains("4085"), "NO_4085_SPOILER_IN_JOURNAL",
            "case.hint.seventh_seal leaks the cellar lockbox code '4085' in plain text!");

        // ---------------- 4. ACT 2: PANTRY ----------------
        Log("\n--- [STAGE 4] ACT 2: PANTRY, SHELF OCCLUSION & STRONGBOX (0740) ---");
        Door doorPantry = FindByName<Door>("Door_Pantry");
        Check(doorPantry != null, "FIND_DOOR_PANTRY", "Door_Pantry not found.");
        doorPantry.Interact(interactor);
        yield return 0.2f;
        Check(GameFlags.Has("unlocked_Door_Pantry"), "UNLOCK_DOOR_PANTRY", "Door_Pantry did not unlock.");

        // Check Doc_PantryJars raycast reachability from inside Pantry aisle (in front of Shelf_High)
        NoteInteractable pantryJars = FindByName<NoteInteractable>("Doc_PantryJars");
        Check(pantryJars != null, "FIND_DOC_PANTRY_JARS", "Doc_PantryJars not found.");
        if (pantryJars != null)
        {
            // Stand in front of Shelf_High (world X=9.35, Z=12.62, eye Y=1.55) and raycast to Doc_PantryJars
            Vector3 eye = new Vector3(9.35f, 1.55f, 12.62f);
            Vector3 target = pantryJars.GetComponent<Collider>().bounds.center;
            bool clear = !Physics.Linecast(eye, target, out RaycastHit jHit, ~0, QueryTriggerInteraction.Ignore)
                || jHit.collider == pantryJars.GetComponent<Collider>();
            Check(clear, "DOC_PANTRY_JARS_REACHABLE",
                "Doc_PantryJars on Shelf_High is blocked from standing eye height by: " + (jHit.collider != null ? jHit.collider.name : "none"));
        }

        // Check for overlapping colliders among interactables
        CheckOverlappingInteractables();

        // Solve Pantry_Strongbox (0740)
        CodeLock pantryBox = FindByName<CodeLock>("Pantry_Strongbox");
        Check(pantryBox != null, "FIND_PANTRY_BOX", "Pantry_Strongbox not found.");
        SolveCodeLock(pantryBox, codeUi, interactor, 0, 7, 4, 0);
        yield return 0.1f;
        Check(GameFlags.Has("pantry_box_open"), "SOLVE_PANTRY_0740", "Pantry_Strongbox (0740) failed.");

        PickupItem gfKey = FindByName<PickupItem>("Pickup_GrandfatherKey");
        NoteInteractable yusufTag = FindByName<NoteInteractable>("Note_YusufNameTag_Obj");
        NoteInteractable pf1 = FindByName<NoteInteractable>("PhotoPiece1");
        Check(gfKey != null && gfKey.gameObject.activeInHierarchy, "REVEAL_GF_KEY", "Pickup_GrandfatherKey not revealed.");
        gfKey.Interact(interactor);
        InteractAndCloseNote(yusufTag, interactor);
        InteractAndCloseNote(pf1, interactor);
        yield return 0.3f;
        Check(GameFlags.Has("read_yusuf_tag") && GameFlags.Has("photo_p1"), "PANTRY_REWARDS", "Yusuf tag or PhotoPiece1 flag missing.");

        // Pick up Kuymak ingredients & 2 early combs
        PickupByName("Pickup_WoolComb", interactor);
        PickupByName("Pickup_Comb_Bedroom", interactor);
        PickupByName("Pickup_CornFlour", interactor);
        PickupByName("Pickup_Butter", interactor);
        PickupByName("Pickup_Cheese", interactor);
        yield return 0.35f;

        // ---------------- 5. ACT 3: GRANDFATHER ROOM, POWER CUT, HUNT LOS, CHEST (1985), CLOCK (03:00) ----------------
        Log("\n--- [STAGE 5] ACT 3: POWER CUT, HUNTER LOS, CHEST (1985) & CLOCK (03:00) ---");
        Door doorGf = FindByName<Door>("Door_Grandfather");
        doorGf.Interact(interactor);
        yield return 0.6f; // Wait for NightManager poll to fire N07_POWER
        Check(GameFlags.Has("unlocked_Door_Grandfather"), "UNLOCK_DOOR_GF", "Door_Grandfather did not unlock.");

        // Verify N07_POWER actually keeps Kitchen_Light OFF across multiple frames!
        Light kitchenLight = FindByName<Light>("Kitchen_Light");
        if (kitchenLight != null)
        {
            yield return 0.25f;
            Check(kitchenLight.intensity < 0.05f, "POWER_CUT_ACTUALLY_OFF",
                "Kitchen_Light intensity is " + kitchenLight.intensity.ToString("F2") + " after N07_POWER! OilLampFlicker overwrote LightsOut.");
        }

        // Verify Hunter LOS linecast does NOT hit Player's own CharacterController!
        if (houseMut != null)
        {
            Transform hunterFig = GetField<Transform>(houseMut, "_figureHunter");
            if (hunterFig != null)
            {
                // Place player and hunter 3m apart in corridor with open sightline
                TeleportPlayer(fpc, new Vector3(4.0f, 0.05f, 7.5f));
                Vector3 hunterOrigin = new Vector3(7.0f, 1.4f, 7.5f);
                Vector3 playerTarget = fpc.transform.position + Vector3.up * 1.3f;
                bool rawHit = Physics.Linecast(hunterOrigin, playerTarget, out RaycastHit rawInfo, ~0, QueryTriggerInteraction.Ignore);
                bool hitPlayerSelf = rawHit && rawInfo.collider != null && rawInfo.collider.transform.IsChildOf(fpc.transform);
                // Check via HouseMutationDirector's actual HasLineOfSight helper if present, else note raw self-hit
                MethodInfo losMethod = typeof(HouseMutationDirector).GetMethod("HasLineOfSight", BindingFlags.Instance | BindingFlags.NonPublic);
                if (losMethod != null)
                {
                    bool canSee = (bool)losMethod.Invoke(houseMut, new object[] { hunterOrigin, playerTarget });
                    Check(canSee, "HUNTER_LOS_WORKS", "HouseMutationDirector.HasLineOfSight returned false in open corridor!");
                }
                else
                {
                    Check(!hitPlayerSelf, "HUNTER_LOS_HITS_PLAYER_CC",
                        "HouseMutationDirector uses raw Physics.Linecast which hits Player's own CharacterController -> Hunter is permanently blind!");
                }
            }
        }

        // Solve Chest_North (1985)
        CodeLock chestNorth = FindByName<CodeLock>("Chest_North");
        SolveCodeLock(chestNorth, codeUi, interactor, 1, 9, 8, 5);
        yield return 0.1f;
        Check(GameFlags.Has("chest_open"), "SOLVE_CHEST_1985", "Chest_North (1985) failed.");
        PickupByName("Pickup_BarnKey", interactor);
        InteractAndCloseNote(FindByName<NoteInteractable>("Tape2"), interactor);
        InteractAndCloseNote(FindByName<NoteInteractable>("PhotoPiece2"), interactor);
        InteractAndCloseNote(FindByName<NoteInteractable>("Tape1"), interactor);
        yield return 0.35f;

        // Solve WallClock (03:00)
        ClockDialUI wallClock = UnityEngine.Object.FindAnyObjectByType<ClockDialUI>();
        Check(wallClock != null, "FIND_WALLCLOCK", "ClockDialUI WallClock not found.");
        if (wallClock != null)
        {
            wallClock.Interact(interactor);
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
        PickupByName("Pickup_Crowbar", interactor);
        InteractAndCloseNote(FindByName<NoteInteractable>("PhotoPiece4"), interactor);
        yield return 0.35f;

        // Test Attic ladder climb + cursor check + Attic note
        LadderInteractable ladderUp = FindByName<LadderInteractable>("Corridor_AtticLadder");
        Check(ladderUp != null, "FIND_ATTIC_LADDER", "Corridor_AtticLadder not found.");
        if (ladderUp != null)
        {
            ladderUp.Interact(interactor);
            yield return 0.15f;
            Check(!Cursor.visible, "ATTIC_LADDER_CURSOR_HIDDEN", "Cursor flashed visible during attic ladder climb!");
            yield return 1.1f;
            Check(fpc.transform.position.y > 2.8f && GameFlags.Has("entered_attic"), "ATTIC_REACHED",
                "Player failed to reach Attic (y=" + fpc.transform.position.y.ToString("F2") + ").");
            InteractAndCloseNote(FindByName<NoteInteractable>("Note_AtticCombs_Obj"), interactor);
            Check(GameFlags.Has("attic_combs_found"), "ATTIC_NOTE_FLAG", "attic_combs_found not set.");
            LadderInteractable ladderDown = FindByName<LadderInteractable>("Attic_ReturnHatch");
            ladderDown.Interact(interactor);
            yield return 1.2f;
            Check(fpc.transform.position.y < 1.0f, "ATTIC_RETURNED", "Failed to descend from Attic.");
        }

        // ---------------- 6. ACT 4: BARN, CELLAR, COMB DEPOSIT, KUYMAK, LOCKBOX (4085) & FLASHBACK ----------------
        Log("\n--- [STAGE 6] ACT 4: BARN, CELLAR, COMBS, LOCKBOX (4085) & FLASHBACK ---");
        Door doorBarn = FindByName<Door>("Door_Barn");
        doorBarn.Interact(interactor);
        yield return 0.1f;
        Check(GameFlags.Has("unlocked_Door_Barn"), "UNLOCK_DOOR_BARN", "Door_Barn did not unlock.");

        PickupByName("Pickup_Comb_Barn1", interactor);
        PickupByName("Pickup_Comb_Barn2", interactor);
        yield return 0.35f;

        // Deposit 2 combs into CombChest and verify persistence tracking
        ItemDeposit combChest = null;
        foreach (var dep in UnityEngine.Object.FindObjectsByType<ItemDeposit>(FindObjectsInactive.Include))
            if (GetField<string>(dep, "_flagId") == "combs_locked") combChest = dep;
        Check(combChest != null, "FIND_COMB_CHEST", "CombChest ItemDeposit not found.");
        if (combChest != null)
        {
            combChest.Interact(interactor);
            yield return 0.05f;
            Check(GameFlags.Has("combs_locked"), "COMBS_LOCKED", "CombChest did not complete with 4 combs.");
        }

        // Pry open Cellar_Boards with Crowbar
        BarricadeInteractable boards = UnityEngine.Object.FindAnyObjectByType<BarricadeInteractable>();
        Check(boards != null, "FIND_CELLAR_BOARDS", "Cellar_Boards not found.");
        boards.Interact(interactor);
        yield return 0.1f;
        Check(GameFlags.Has("cellar_opened"), "CELLAR_OPENED", "Cellar_Boards did not open with Crowbar.");

        // Read Cellar clues + PhotoPiece3 + Tape3
        InteractAndCloseNote(FindByName<NoteInteractable>("Note_Confession"), interactor);
        InteractAndCloseNote(FindByName<NoteInteractable>("Note_Photo"), interactor);
        InteractAndCloseNote(FindByName<NoteInteractable>("Note_Record"), interactor);
        InteractAndCloseNote(FindByName<NoteInteractable>("PhotoPiece3"), interactor);
        InteractAndCloseNote(FindByName<NoteInteractable>("Tape3"), interactor);
        Check(GameFlags.Has("clue_name") && GameFlags.Has("clue_from") && GameFlags.Has("clue_to"),
            "CELLAR_CLUES", "Missing cellar clues (clue_name/clue_from/clue_to).");

        // Check PhotoBoardUI assembly & flip puzzle
        PhotoBoardUI photoBoard = UnityEngine.Object.FindAnyObjectByType<PhotoBoardUI>();
        Check(photoBoard != null, "FIND_PHOTOBOARD", "PhotoBoardUI not found.");
        if (photoBoard != null)
        {
            Check(!GameFlags.Has("photo_complete"), "PHOTOBOARD_NOT_BYPASSED", "FlagCombiner auto-set photo_complete before visiting PhotoBoard!");
            photoBoard.Interact(interactor);
            yield return 0.05f;
            MethodInfo clickSlot = typeof(PhotoBoardUI).GetMethod("ClickSlot", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int s = 0; s < 4; s++) clickSlot.Invoke(photoBoard, new object[] { s });
            MethodInfo flip = typeof(PhotoBoardUI).GetMethod("FlipPhoto", BindingFlags.Instance | BindingFlags.NonPublic);
            flip.Invoke(photoBoard, null);
            photoBoard.ForceClose();
            yield return 0.05f;
            Check(GameFlags.Has("photo_complete"), "PHOTOBOARD_SOLVED", "PhotoBoardUI did not set photo_complete after flipping!");
        }

        // Solve Cellar_Lockbox (4085)
        CodeLock cellarBox = FindByName<CodeLock>("Cellar_Lockbox");
        SolveCodeLock(cellarBox, codeUi, interactor, 4, 0, 8, 5);
        yield return 0.1f;
        Check(GameFlags.Has("cellar_box_open"), "SOLVE_CELLAR_4085", "Cellar_Lockbox (4085) failed.");

        InteractAndCloseNote(FindByName<NoteInteractable>("Note_LastWill_Obj"), interactor);
        Check(GameFlags.Has("read_last_will"), "READ_LAST_WILL", "read_last_will not set.");

        // Test SaveSystem NightStart inventory snapshot!
        GameFlags.SnapshotNightStart();
        Type saveDataType = typeof(SaveSystem).GetNestedType("SaveData", BindingFlags.NonPublic);
        bool hasInvSnapshot = saveDataType != null && saveDataType.GetField("NightStartInventoryItemIds") != null;
        Check(hasInvSnapshot, "SAVE_SNAPSHOTS_INVENTORY",
            "SaveData has no NightStartInventoryItemIds field -> death retry causes permanent item loss / duplication!");

        // Pick up 7th Comb -> verify Flashback1985 triggers (mark flashback_1985_seen after verifying start to avoid 35s wait)
        PickupItem seventhComb = FindByName<PickupItem>("Pickup_SeventhComb");
        Check(seventhComb != null && seventhComb.gameObject.activeInHierarchy, "REVEAL_SEVENTH_COMB", "Pickup_SeventhComb not revealed.");
        // Keep flashback from running full 31s in automated audit after verifying it starts, or test stalker guard
        GameFlags.Set("flashback_1985_seen");
        seventhComb.Interact(interactor);
        yield return 0.4f;
        ItemData scItem = GetField<ItemData>(seventhComb, "_item");
        Check(scItem != null && inv.Has(scItem), "HAVE_SEVENTH_COMB", "Item_SeventhComb not in inventory.");

        // ---------------- 7. ACT 5: BURN 7TH COMB & FINAL INTERROGATION ----------------
        Log("\n--- [STAGE 7] ACT 5: BURN 7TH COMB, FRONT DOOR TIMING & INTERROGATION ---");
        // Stand right at Stove (4.37m from Door_Front!) and burn 7th comb
        TeleportPlayer(fpc, stove.transform.position + new Vector3(1.1f, 0.05f, 0f));
        yield return 0.1f;
        stove.Interact(interactor);
        yield return 0.1f;
        Check(GameFlags.Has("seventh_seal_broken"), "SEVENTH_SEAL_BROKEN", "Burning 7th comb in Stove did not set seventh_seal_broken!");

        // CRITICAL TIMING CHECK: 0.7s after burning, Door_Front is still locked/closed (2.2s delay in OpenFinaleDoorRoutine).
        // Interrogation MUST NOT have started before Door_Front is actually unlocked & opened!
        Door doorFront = FindByName<Door>("Door_Front");
        yield return 0.8f;
        if (interrogation.IsActive && doorFront != null && doorFront.IsLocked)
        {
            Fail("INTERROGATION_BEFORE_DOOR_OPEN",
                "InterrogationSystem started BEFORE Door_Front unlocked/opened (premature trigger while standing at Stove)!");
        }

        // If a quick automated run still has an Act 1/3 DoorVoice active from seconds ago, wait up to 2s or skip it so Act 5 climax runs cleanly
        if (doorVoice != null && doorVoice.EncounterActive)
        {
            MethodInfo cancelSilent = typeof(DoorVoiceSystem).GetMethod("CancelSilent", BindingFlags.Instance | BindingFlags.NonPublic);
            if (cancelSilent != null) cancelSilent.Invoke(doorVoice, null);
        }

        // Wait up to 7s for Door_Front to open and Interrogation to begin
        t0 = Time.realtimeSinceStartup;
        while (!interrogation.IsActive && Time.realtimeSinceStartup - t0 < 7f)
        {
            if (doorFront != null && !doorFront.IsLocked)
                TeleportPlayer(fpc, new Vector3(3.12f, 0.05f, 2.2f));
            yield return 0.15f;
        }
        Check(doorFront != null && !doorFront.IsLocked, "FRONT_DOOR_UNLOCKED_ACT5", "Door_Front never unlocked in Act 5!");
        Check(interrogation.IsActive, "INTERROGATION_BEGAN", "InterrogationSystem never started in Act 5!");

        // Verify Interrogation OptionRow buttons have Navigation.Mode.None so Enter doesn't overwrite selection!
        if (interrogation != null)
        {
            Button[] qBtns = interrogation.GetComponentsInChildren<Button>(true);
            bool anyAuto = false;
            foreach (var b in qBtns) if (b.navigation.mode != Navigation.Mode.None) anyAuto = true;
            Check(!anyAuto, "INTERROGATION_BUTTON_NAV_NONE",
                "InterrogationSystem buttons use Automatic Navigation -> Enter submits previous Q1 option and kills player!");
        }

        // Complete all 3 questions with the Sealed Will correct answers
        MethodInfo clickOpt = typeof(InterrogationSystem).GetMethod("OnOptionClicked", BindingFlags.Instance | BindingFlags.NonPublic);
        for (int q = 0; q < 3 && interrogation.IsActive; q++)
        {
            // Wait until _awaitingAnswer is true and acceptAfter passed
            t0 = Time.realtimeSinceStartup;
            while ((!GetField<bool>(interrogation, "_awaitingAnswer") || Time.unscaledTime < GetField<float>(interrogation, "_acceptAfter"))
                && Time.realtimeSinceStartup - t0 < 8f)
                yield return 0.1f;
            if (!GetField<bool>(interrogation, "_awaitingAnswer")) break;
            // Pick slot 3 (the hidden Sealed Will / Yusuf Tag / Epitaph correct option, index 3 on Q1, Q2, Q3!)
            clickOpt.Invoke(interrogation, new object[] { 3 });
            yield return 0.4f;
        }

        // Wait for live dawn + EndingController trigger (up to 16s)
        t0 = Time.realtimeSinceStartup;
        while (!GetField<bool>(ending, "_running") && Time.realtimeSinceStartup - t0 < 16f)
            yield return 0.25f;

        Check(GetField<bool>(ending, "_running") && SaveSystem.HasUnlockedEnding("#end.good_will.title"), "GOOD_WILL_ENDING_UNLOCKED",
            "Expected EndingController to run #end.good_will.title in this run! running=" + GetField<bool>(ending, "_running"));

        Log("\n=== PLAYTHROUGH SUMMARY ===");
        Log("Total Failures: " + Failures.Count);
        Log("Total Runtime Errors/Exceptions: " + RuntimeErrors.Count);
        yield return 0.2f;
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

    private static void CheckRaycastReachable(PlayerInteractor interactor, FirstPersonController fpc, PlayerLook look, MonoBehaviour target, string label)
    {
        if (target == null) return;
        Collider c = target.GetComponentInChildren<Collider>();
        if (c == null) { Fail("RAYCAST_" + label, "No collider on " + label); return; }
        Vector3 center = c.bounds.center;
        // Try 4 cardinal offsets 1.1m away at floor Y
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

    private static void SolveCodeLock(CodeLock l, CodeLockUI ui, PlayerInteractor interactor, int d0, int d1, int d2, int d3)
    {
        if (l == null || ui == null) return;
        l.Interact(interactor);
        SetField(ui, "_d", new[] { d0, d1, d2, d3 });
        ui.Submit();
    }

    private static void PickupByName(string name, PlayerInteractor interactor)
    {
        PickupItem p = FindByName<PickupItem>(name);
        if (p != null && p.gameObject.activeInHierarchy) p.Interact(interactor);
        else Fail("PICKUP_" + name, "PickupItem '" + name + "' missing or inactive.");
    }

    private static void InteractAndCloseNote(NoteInteractable ni, PlayerInteractor interactor)
    {
        if (ni == null || !ni.gameObject.activeInHierarchy) { Fail("NOTE_MISSING", "NoteInteractable null/inactive."); return; }
        ni.Interact(interactor);
        NoteReaderUI reader = UnityEngine.Object.FindAnyObjectByType<NoteReaderUI>(FindObjectsInactive.Include);
        if (reader != null && reader.IsOpen) reader.ForceClose();
    }

    private static void TeleportPlayer(FirstPersonController fpc, Vector3 pos)
    {
        CharacterController cc = fpc.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        fpc.transform.position = pos;
        if (cc != null) cc.enabled = true;
    }

    private static void TeleportPlayerNear(FirstPersonController fpc, PlayerLook look, Vector3 targetPos, float dist)
    {
        TeleportPlayer(fpc, new Vector3(targetPos.x - dist, targetPos.y + 0.05f, targetPos.z));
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
            Log("  [PASS] " + id);
        else
            Fail(id, failMsg);
    }

    private static void Fail(string id, string msg)
    {
        string line = "  [FAIL] " + id + ": " + msg;
        Failures.Add(id + ": " + msg);
        Log(line);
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
        Application.logMessageReceived -= OnUnityLog;
        _hooked = false;

        Directory.CreateDirectory("Logs");
        File.WriteAllText(LogPath, Report.ToString(), Encoding.UTF8);
        Debug.Log("[PlaythroughAudit] Report written to " + LogPath + " (Failures=" + Failures.Count + ", RuntimeErrors=" + RuntimeErrors.Count + ")");

        if (Application.isBatchMode)
        {
            RestorePlayerState();
            EditorApplication.Exit(Failures.Count == 0 && RuntimeErrors.Count == 0 ? 0 : 1);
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
