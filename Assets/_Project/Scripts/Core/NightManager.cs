using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Unified Single-Chapter Story & Pacing Director.
/// Runs the entire ZEMHERI experience as ONE continuous, uninterrupted night (23:00 -> 03:00)
/// with 5 organically escalating Acts driven by the player's detective discoveries, locked rooms,
/// puzzle deductions, and survival actions — no artificial timers, no dawn-wait skips, and no scene reloads.
/// </summary>
public class NightManager : MonoBehaviour
{
    public const string NightIndexKey = SaveSystem.NightIndexKey;
    public static bool SingleChapterMode => true;

    [SerializeField] private List<NightData> _nights = new List<NightData>();
    [SerializeField] private HudMessages _hud;
    [SerializeField] private IntroCinematicPlayer _introCinematic;
    [SerializeField] private float _titleSeconds = 3.2f;

    [Header("Single-Chapter Organic Beats")]
    [SerializeField] private PhoneCallData _callMother;
    [SerializeField] private PhoneCallData _callMuhtar;
    [SerializeField] private PhoneCallData _callFakeMother;
    [SerializeField] private PhoneCallData _callUnknown;
    [SerializeField] private DoorVoiceData _doorMother;
    [SerializeField] private DoorVoiceData _doorGrandfather;

    private NightData _night;
    private ScareDirector _director;
    private PhoneSystem _phone;
    private DoorVoiceSystem _doorVoice;
    private InterrogationSystem _interrogation;
    private HouseMutationDirector _houseMutation;
    private PlayerInputReader _input;
    private Transform _player;
    private Door _frontDoor;
    private NightOnly[] _gatedObjects;

    private float _clock;
    private float _displayProgress;
    private float _targetProgress;
    private float _pollTimer;
    private int _act = 1;
    private bool _running;
    private bool _finaleTriggered;
    private bool _finaleDoorOpening;
    private bool _finaleDoorOpened;

    public NightData CurrentNight => _night;
    public float NightSeconds => _clock;
    public bool IsRunning => _running;
    public float NightProgress => _displayProgress;
    public int CurrentAct => _act;

    private void Start()
    {
        GameSettings.Apply();
        _director = FindAnyObjectByType<ScareDirector>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _interrogation = FindAnyObjectByType<InterrogationSystem>();
        _houseMutation = FindAnyObjectByType<HouseMutationDirector>();
        _input = FindAnyObjectByType<PlayerInputReader>();
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) _player = fpc.transform;
        Door[] doors = FindObjectsByType<Door>(FindObjectsInactive.Include);
        for (int i = 0; i < doors.Length; i++)
            if (doors[i].name == "Door_Front") { _frontDoor = doors[i]; break; }

        if (_nights != null && _nights.Count > 0)
        {
            SaveSystem.RegisterNightNumbers(_nights);
            _night = _nights[0];
        }

        _gatedObjects = FindObjectsByType<NightOnly>(FindObjectsInactive.Include);

        _act = ComputeActFromFlags();
        _displayProgress = ActToProgress(_act);
        _targetProgress = _displayProgress;
        SaveSystem.SetNightIndex(_act - 1);

        PlaytestLog.Write("chapter_start", _act, 0f);
        SteamService.SetRichPresence(Loc.T("#chapter.title") + " - " + Loc.T("#chapter.subtitle"));
        NightEvents.PublishNightLoaded(_night);
        NightEvents.PublishActChanged(_act);
        UnlockActAchievements(_act);   // also grants earlier acts for saves made before Steam was in
        RefreshGatedObjects();   // after the act is published: NightOnly maps legacy night ranges onto acts
        UpdateObjectiveLead();
        StartCoroutine(Intro());
    }

    private void OnDestroy()
    {
        NightEvents.ClearState();
    }

    private IEnumerator Intro()
    {
        NightEvents.PublishGameplayEnabled(false);
        if (_hud != null) _hud.SetFade(1f);
        RestoreLastingStoryEffects();   // while the screen is still black, so restored lights never flash on

        bool playedIntro = false;
        if (_introCinematic != null && _introCinematic.ShouldPlay())
        {
            playedIntro = true;
            yield return StartCoroutine(_introCinematic.Play());
        }

        // Snapshot AFTER Intro so "intro_seen" is captured and Act 1 death retries never replay the intro.
        GameFlags.SnapshotNightStart();

        if (_hud != null)
        {
            _hud.SetCard("#chapter.title", "#chapter.subtitle");
            yield return new WaitForSeconds(playedIntro ? Mathf.Min(2.2f, _titleSeconds) : _titleSeconds);
            _hud.SetCard(string.Empty, string.Empty);
            yield return _hud.FadeTo(0f, 1.8f);
        }

        NightEvents.PublishGameplayEnabled(true);
        _clock = 0f;
        _running = true;
        NightEvents.PublishNightStarted(_night);
        RestoreLastingStoryEffects();   // ScareDirector.Begin() just reset its state: register the cut lights again
        UpdateObjectiveLead();

        // Immediate narrative hook: Mother calls on the corridor landline 10 seconds in (if not already answered).
        if (!GameFlags.Has("beat_call_mother") && !GameFlags.Has("call_mother_1"))
        {
            StartCoroutine(DelayedCall("beat_call_mother", _callMother, 10f));
        }
    }

    private void Update()
    {
        if (!_running || !NightEvents.IsRunning) return;

        _clock += Time.deltaTime;
        _displayProgress = Mathf.MoveTowards(_displayProgress, _targetProgress, Time.deltaTime * 0.04f);
        float storm = Mathf.Lerp(0.35f, 1f, _displayProgress);
        NightEvents.PublishTick(_clock, _displayProgress, storm);

        _pollTimer -= Time.deltaTime;
        if (_pollTimer > 0f) return;
        _pollTimer = 0.45f;

        EvaluateStoryProgression();
    }

    private void EvaluateStoryProgression()
    {
        RefreshGatedObjects();
        UpdateObjectiveLead();

        int nextAct = ComputeActFromFlags();
        if (nextAct > _act)
        {
            _act = nextAct;
            _targetProgress = ActToProgress(_act);
            SaveSystem.SetNightIndex(_act - 1);
            GameFlags.SnapshotNightStart();
            NightEvents.PublishActChanged(_act);
            UnlockActAchievements(_act);
            PlaytestLog.Write("act_advance", _act, _clock);
        }

        bool busy = (_doorVoice != null && _doorVoice.EncounterActive)
            || (_phone != null && _phone.Busy)
            || (_interrogation != null && _interrogation.IsActive)
            || HuntActive;

        // --- ACT 1 BEAT: After opening Pantry OR solving Mirror (1401), Mother's mimicked voice knocks on Door_Front ---
        if (!busy && !GameFlags.Has("beat_door_mother")
            && (GameFlags.Has("unlocked_Door_Pantry") || GameFlags.Has("mirror_cache_open")))
        {
            GameFlags.Set("beat_door_mother");
            StartCoroutine(FireDoorVoiceAfterDelay(_doorMother, 4f));
            return;
        }

        // --- ACT 1/2 BEAT: Baby cry from behind Pantry/Walls after reading Notebook 1 or entering Pantry ---
        if (!busy && !GameFlags.Has("beat_baby_cry_1")
            && GameFlags.Has("unlocked_Door_Pantry") && _clock > 35f)
        {
            GameFlags.Set("beat_baby_cry_1");
            if (_director != null) _director.FireById("N01_BABY");
        }

        // --- ACT 2 BEAT: Muhtar warning call after solving Pantry Strongbox (0740) or reading Wall Marks ---
        if (!busy && !GameFlags.Has("beat_call_muhtar") && !GameFlags.Has("call_muhtar_3")
            && (GameFlags.Has("pantry_box_open") || GameFlags.Has("note_Note_WallMarks"))
            && GameFlags.Has("beat_door_mother"))
        {
            StartCoroutine(DelayedCall("beat_call_muhtar", _callMuhtar, 6f));
            return;
        }

        // --- ACT 3 BEAT: Power surge + Kitchen light dies when unlocking Grandfather's Room ---
        if (!busy && !GameFlags.Has("beat_power_cut") && GameFlags.Has("unlocked_Door_Grandfather"))
        {
            GameFlags.Set("beat_power_cut");
            if (_director != null) _director.FireById("N07_POWER");
            return;
        }

        // --- ACT 3 BEAT: Fake Mother phone call (when lines are dead!) after opening Chest (1985) or Clock (0300) ---
        if (!busy && !GameFlags.Has("beat_call_fake") && !GameFlags.Has("call_fake_7")
            && (GameFlags.Has("chest_open") || GameFlags.Has("clock_solved")))
        {
            StartCoroutine(DelayedCall("beat_call_fake", _callFakeMother, 5f));
            return;
        }

        // --- ACT 3 BEAT: Grandfather's voice at Door_Front after Fake Call or cooking Kuymak ---
        if (!busy && !GameFlags.Has("beat_door_grandfather")
            && (GameFlags.Has("call_fake_7") || GameFlags.Has("kuymak_left") || (GameFlags.Has("chest_open") && GameFlags.Has("clock_solved"))))
        {
            GameFlags.Set("beat_door_grandfather");
            StartCoroutine(FireDoorVoiceAfterDelay(_doorGrandfather, 6f));
            return;
        }

        // --- ACT 4 BEAT: Barn door slams & eerie breathing/comb call once Cellar is pried open ---
        if (!busy && !GameFlags.Has("beat_cellar_scare") && GameFlags.Has("cellar_opened"))
        {
            GameFlags.Set("beat_cellar_scare");
            if (_director != null) _director.FireById("N11_TRAPDOOR");
            StartCoroutine(DelayedCall("beat_call_unknown", _callUnknown, 14f));
            return;
        }

        // --- ACT 4 BEAT: Window apparition + Behind scare as truth pieces come together ---
        if (!busy && !GameFlags.Has("beat_apparition_window")
            && GameFlags.Has("cellar_opened") && (GameFlags.Has("clue_from") || GameFlags.Has("clue_to")))
        {
            GameFlags.Set("beat_apparition_window");
            if (_director != null) _director.FireById("N07_WINDOW");
        }

        // Figure_Behind is shared with the behind-you director: firing while it is in use (or while the
        // player hides) would make AppearBehind bail out silently and the one-shot beat would be lost.
        if (!busy && !GameFlags.Has("beat_behind_scare")
            && GameFlags.Has("cellar_box_open")
            && (_director == null || !_director.FigureBusy))
        {
            GameFlags.Set("beat_behind_scare");
            if (_director != null) _director.FireById("N07_BEHIND");
        }

        // --- PROTECTIVE RITUAL REWARDS: Make Combs & Kuymak genuinely impact the house & finale! ---
        if (!GameFlags.Has("house_warded_combs") && GameFlags.Has("combs_locked"))
        {
            GameFlags.Set("house_warded_combs");
            if (_hud != null) _hud.ShowSystemMessage("#sys.combs_ward", 5.0f, true);
        }
        if (!GameFlags.Has("house_warded_kuymak") && GameFlags.Has("kuymak_left"))
        {
            GameFlags.Set("house_warded_kuymak");
            ColdSystem cold = FindAnyObjectByType<ColdSystem>();
            if (cold != null) cold.Comfort(0.35f);
            if (_hud != null) _hud.ShowSystemMessage("#sys.kuymak_ward", 5.0f, true);
        }

        // --- ACT 5 CLIMAX: Once the player has uncovered the Cellar truth (and broken the 7th seal in the stove if holding the relic),
        // open the Front Door and summon Karakoncolos when the player returns to the Living Room! ---
        bool truthUncovered = HasFinalTruth();
        bool holdingUnburnedRelic = GameFlags.Has("picked_Pickup_SeventhComb") && !GameFlags.Has("seventh_seal_broken");
        if (truthUncovered && !holdingUnburnedRelic && !_finaleDoorOpening && !_finaleDoorOpened && !Flashback1985Director.IsRunning)
        {
            // Never let an unanswered ringing landline stall the Act 5 front-door climax.
            if (_phone != null && _phone.State == PhoneState.Ringing) _phone.CancelRinging();
            bool climaxBlocked = (_doorVoice != null && _doorVoice.EncounterActive)
                || (_phone != null && _phone.State == PhoneState.Talking)
                || (_interrogation != null && _interrogation.IsActive)
                || HuntActive;
            if (!climaxBlocked)
            {
                _finaleDoorOpening = true;
                GameFlags.Set("finale_ready");
                StartCoroutine(OpenFinaleDoorRoutine());
            }
        }

        // Start Interrogation only AFTER Front Door has actually unlocked & opened and the player is in gameplay near it
        if (_finaleDoorOpened && !_finaleTriggered && _player != null && _frontDoor != null
            && !Flashback1985Director.IsRunning && (_input == null || _input.GameplayEnabled))
        {
            float distToFront = Vector3.Distance(_player.position, _frontDoor.transform.position);
            if (distToFront < 4.5f && _player.position.y > -0.5f)
            {
                _finaleTriggered = true;
                if (_interrogation != null) _interrogation.Begin();
            }
        }
    }

    private bool HasFinalTruth()
    {
        if (GameFlags.Has("seventh_seal_broken")) return true;
        bool hasName = GameFlags.Has("clue_name") || GameFlags.Has("read_last_will") || GameFlags.Has("note_Note_LastWill") || GameFlags.Has("tapes_played");
        bool hasFrom = GameFlags.Has("clue_from") || GameFlags.Has("photo_complete");
        bool hasTo = GameFlags.Has("clue_to");
        return hasName && hasFrom && hasTo;
    }

    // The Steam achievement ids keep the five-night names (Docs/Design/Steam_Sayfasi.md). In single-chapter
    // mode each of those nights is one act (same mapping as NightOnly.NightToAct), so surviving night N means
    // reaching the following act. Without this the four NIGHT_* achievements could never be earned.
    private static readonly string[] ActSurvivedAchievements = { "NIGHT_1", "NIGHT_3", "NIGHT_7", "NIGHT_11" };

    private static void UnlockActAchievements(int act)
    {
        for (int i = 0; i < ActSurvivedAchievements.Length && i < act - 1; i++)
            SteamService.Unlock(ActSurvivedAchievements[i]);
    }

    private int ComputeActFromFlags()
    {
        if (HasFinalTruth()) return 5;
        if (GameFlags.Has("cellar_opened") || GameFlags.Has("unlocked_Door_Barn")) return 4;
        if (GameFlags.Has("unlocked_Door_Grandfather") || GameFlags.Has("chest_open") || GameFlags.Has("clock_solved")) return 3;
        if (GameFlags.Has("unlocked_Door_Pantry") || GameFlags.Has("pantry_box_open")) return 2;
        return 1;
    }

    private static float ActToProgress(int act)
    {
        // Maps smoothly onto PhoneUI clock (23:00 -> 03:00)
        switch (act)
        {
            case 1: return 0.0f;   // 23:00
            case 2: return 0.25f;  // 00:00
            case 3: return 0.50f;  // 01:00
            case 4: return 0.78f;  // 02:10
            default: return 1.0f;  // 03:00
        }
    }

    private void UpdateObjectiveLead()
    {
        string key;
        if (_finaleDoorOpened) key = "#lead.finale";
        else if (GameFlags.Has("picked_Pickup_SeventhComb") && !GameFlags.Has("seventh_seal_broken")) key = "#lead.burn_relic";
        else if (HasFinalTruth()) key = "#lead.return_front";
        else if (GameFlags.Has("cellar_opened")) key = "#lead.cellar_truth";
        else if (GameFlags.Has("unlocked_Door_Barn"))
            key = GameFlags.Has("clock_solved") ? "#lead.pry_cellar" : "#lead.solve_clock";
        else if (GameFlags.Has("unlocked_Door_Grandfather"))
            key = !GameFlags.Has("chest_open") ? "#lead.grandfather_chest" : "#lead.solve_clock";
        else if (GameFlags.Has("unlocked_Door_Pantry"))
            key = !GameFlags.Has("pantry_box_open") ? "#lead.pantry_mystery" : "#lead.enter_grandfather";
        else if (!GameFlags.Has("note_Note_Journal_01"))
            key = "#lead.read_journal";
        else
            key = "#lead.open_pantry";

        NightEvents.PublishObjective(key);
    }

    private void RefreshGatedObjects()
    {
        if (_gatedObjects == null) return;
        for (int i = 0; i < _gatedObjects.Length; i++)
            if (_gatedObjects[i] != null) _gatedObjects[i].ApplyFlags();
    }

    private IEnumerator DelayedCall(string beatFlag, PhoneCallData call, float delay)
    {
        if (call == null || GameFlags.Has(beatFlag)) yield break;
        GameFlags.Set(beatFlag);
        yield return new WaitForSeconds(delay);
        while (NightEvents.IsRunning && ((_doorVoice != null && _doorVoice.EncounterActive)
            || (_interrogation != null && _interrogation.IsActive)
            || Flashback1985Director.IsRunning
            || HuntActive))
            yield return new WaitForSeconds(1f);
        if (NightEvents.IsRunning && _phone != null) _phone.Ring(call);
    }

    private IEnumerator FireDoorVoiceAfterDelay(DoorVoiceData voice, float delay)
    {
        if (voice == null) yield break;
        yield return new WaitForSeconds(delay);
        while (NightEvents.IsRunning && ((_phone != null && _phone.Busy)
            || (_interrogation != null && _interrogation.IsActive)
            || Flashback1985Director.IsRunning
            || HuntActive))
            yield return new WaitForSeconds(1f);
        if (NightEvents.IsRunning && _doorVoice != null) _doorVoice.Begin(voice);
    }

    /// <summary>The indoor hunt needs the player's full attention: calls and door voices wait for it to end.</summary>
    private bool HuntActive => _houseMutation != null && _houseMutation.IsHunting;

    /// <summary>
    /// A death retry reloads the scene and restores the flags saved at the start of the act, but one-shot
    /// story events do not replay. Re-apply what must stay changed (the kitchen power cut), silently.
    /// </summary>
    private void RestoreLastingStoryEffects()
    {
        if (_director != null && GameFlags.Has("beat_power_cut")) _director.RestoreLastingEffects("N07_POWER");
    }

    private IEnumerator OpenFinaleDoorRoutine()
    {
        if (_director != null)
        {
            _director.PlayAt("Door_Front", ProceduralAudio.Knock(3, 0.55f), ProceduralSound.None, 1f);
            _director.FireById("N12_FLICKER");
        }
        yield return new WaitForSeconds(2.2f);
        if (!NightEvents.IsRunning)
        {
            _finaleDoorOpening = false;
            yield break;
        }
        if (_hud != null) _hud.ShowSystemMessage("#sys.n12_door", 5.5f, true);
        if (_frontDoor != null)
        {
            _frontDoor.Unlock();
            _frontDoor.SetOpen(true);
        }
        // Show Figure_Door silhouette waiting in the snow outside the open front door
        if (_director != null) _director.FireById("N12_SUMMON");
        yield return new WaitForSeconds(0.65f);
        _finaleDoorOpening = false;
        _finaleDoorOpened = true;
        UpdateObjectiveLead();
    }

    /// <summary>Editor / debug helper: reset run progress.</summary>
    public static void ResetProgress() => SaveSystem.NewGame();
}
