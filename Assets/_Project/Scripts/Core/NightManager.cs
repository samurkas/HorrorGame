using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Unified Single-Chapter Story &amp; Pacing Director.
/// Runs the entire ZEMHERI experience as ONE continuous, uninterrupted night (23:00 -> 03:00).
/// Each of the five acts is one of Grandfather's rules, and the player enters the next act by breaking it:
/// pantry (2), Grandfather's room (3), barn (4), the first memory (5). No scene reloads, no dawn wait.
/// </summary>
public class NightManager : MonoBehaviour
{
    public static bool SingleChapterMode => true;

    private const string FirstMemoryFlag = "first_memory_seen";
    private const string StoveSitterFlag = "beat_stove_sitter";
    private const string RuleFiveFlag = "read_rule_five";
    private const string StoveOutFlag = "beat_stove_out";
    private const string FrozenEntersFlag = "beat_frozen_enters";
    private const string PowerCutFlag = "beat_power_cut";
    private const string GrandfatherDoorFlag = "beat_door_grandfather";
    private const string LastTapeFoundFlag = "tape_5";
    private const string LastTapePlayedFlag = "tape_5_played";
    private const float MemoryStallLimit = 45f;
    private const float StoveSitterPatience = 180f;

    /// <summary>
    /// Set by the covered-mirror set piece while it runs. The voice at the door, the power cut and the Frozen's
    /// entry then wait to be asked for (see the Request methods). Cleared when the scene is left.
    /// </summary>
    public static bool MirrorPieceOwnsAct3 { get; set; }

    /// <summary>
    /// Set by the well set piece while it runs. The stove is then not blown out, and nobody is put in front of
    /// it, unless asked for. Cleared when the scene is left.
    /// </summary>
    public static bool WellPieceOwnsReturn { get; set; }

    /// <summary>One of the staged scenes plays: calls, small scares and the television wait until it is over.</summary>
    public static bool StagedScene =>
        MirrorPieceOwnsAct3 || WellPieceOwnsReturn || CellarChild.IsTalking || CellarSetPiece.IsLeadingIn;

    [SerializeField] private List<NightData> _nights = new List<NightData>();
    [SerializeField] private HudMessages _hud;
    [SerializeField] private IntroCinematicPlayer _introCinematic;
    [SerializeField] private float _titleSeconds = 3.2f;

    [Header("Single-Chapter Organic Beats")]
    [SerializeField] private PhoneCallData _callMother;
    [SerializeField] private PhoneCallData _callMuhtar;
    [SerializeField] private PhoneCallData _callFakeMother;
    [SerializeField] private PhoneCallData _callUnknown;
    [SerializeField] private PhoneCallData _callMotherLast;
    [SerializeField] private DoorVoiceData _doorMother;
    [SerializeField] private DoorVoiceData _doorGrandfather;
    [SerializeField] private AudioClip _candlePuff;

    private NightData _night;
    private ScareDirector _director;
    private PhoneSystem _phone;
    private DoorVoiceSystem _doorVoice;
    private InterrogationSystem _interrogation;
    private EncounterDirector _encounters;
    private HuntDirector _hunt;
    private Stove _stove;
    private CassettePlayer _tapes;
    private PlayerInputReader _input;
    private Transform _player;
    private Door _frontDoor;
    private NightOnly[] _gatedObjects;
    private Camera _cam;

    // Calls and door voices still waiting for their moment. Their beat flag is saved only when they really start,
    // so quitting during the wait does not lose them.
    private readonly HashSet<string> _queuedBeats = new HashSet<string>();

    private float _clock;
    private float _displayProgress;
    private float _targetProgress;
    private float _pollTimer;
    private float _frozenHuntAt = -1f;
    private float _relightLeadUntil = -1f;
    private float _memoryStall;
    private bool _actReachedBeforeQuit;

    // After Continue the player may wake right by the front door: let them look around before it opens.
    private const float FinaleSettleSeconds = 8f;
    private int _act = 1;
    private bool _running;
    private bool _stoveOutPending;
    private bool _snuffingStove;
    private bool _grandfatherVoicePending;
    private bool _voiceHeardThisSession;
    private bool _beenOutsideLiving;
    private bool _finaleTriggered;
    private bool _finaleDoorOpening;
    private bool _finaleDoorOpened;

    public NightData CurrentNight => _night;
    public float NightSeconds => _clock;
    public bool IsRunning => _running;
    public float NightProgress => _displayProgress;
    public int CurrentAct => _act;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain() => ReleaseSetPieces();

    private static void ReleaseSetPieces()
    {
        MirrorPieceOwnsAct3 = false;
        WellPieceOwnsReturn = false;
    }

    private void Start()
    {
        GameSettings.Apply();
        _director = FindAnyObjectByType<ScareDirector>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _interrogation = FindAnyObjectByType<InterrogationSystem>();
        _encounters = FindAnyObjectByType<EncounterDirector>();
        _hunt = FindAnyObjectByType<HuntDirector>();
        _stove = FindAnyObjectByType<Stove>();
        _tapes = FindAnyObjectByType<CassettePlayer>();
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
        _actReachedBeforeQuit = SaveSystem.NightIndex != _act - 1;
        SaveSystem.SetNightIndex(_act - 1);

        PlaytestLog.Write("chapter_start", _act, 0f);
        SteamService.SetRichPresence(Loc.T("#chapter.title") + " - " + Loc.T("#chapter.subtitle"));
        NightEvents.PublishNightLoaded(_night);
        NightEvents.PublishActChanged(_act);
        UnlockActAchievements(_act);   // also grants earlier acts for saves made before Steam was in
        RefreshGatedObjects();   // after the act is published: NightOnly maps legacy night ranges onto acts
        UpdateObjectiveLead();
        if (GetComponent<DoorVisitDirector>() == null) gameObject.AddComponent<DoorVisitDirector>();
        StartCoroutine(Intro());
    }

    private void OnDestroy()
    {
        ReleaseSetPieces();   // before the next scene wakes, so a set piece may claim its part again there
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
        // Continue keeps the snapshot from the start of the act: a new one would make this act's mistakes permanent.
        if (playedIntro || _actReachedBeforeQuit || !SaveSystem.HasNightStart) GameFlags.SnapshotNightStart();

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

        ResumeStoveSitter();

        // First hook: Mother calls on the corridor landline. Not at once: the player should reach the table laid for
        // two in silence, with the act card and the first hint already gone.
        if (BeatOpen("beat_call_mother") && !GameFlags.Has("call_mother_1"))
        {
            StartCoroutine(DelayedCall("beat_call_mother", _callMother, 24f));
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

        // The finale is evaluated on its own, so no story beat below can ever hold it back.
        WatchFirstMemory();
        EvaluateFinale();
        EvaluateBeats();
    }

    private bool StoryBusy => (_doorVoice != null && _doorVoice.EncounterActive)
        || (_phone != null && _phone.Busy)
        || (_interrogation != null && _interrogation.IsActive)
        || Flashback1985Director.IsRunning
        || CellarChild.IsPresent || CellarChild.IsTalking || CellarSetPiece.IsLeadingIn
        || HuntActive;

    private bool PlayerIsFree => _input == null || _input.GameplayEnabled || HideSpot.IsPlayerHidden;

    private bool BeatOpen(string beatFlag) => !GameFlags.Has(beatFlag) && !_queuedBeats.Contains(beatFlag);

    private void EvaluateBeats()
    {
        // --- ACT 1 -> 2: the pantry is open, so somebody blows the stove out (rule one) ---
        if (!WellPieceOwnsReturn && !_stoveOutPending && !GameFlags.Has(StoveOutFlag) && GameFlags.Has("unlocked_Door_Pantry"))
            StartCoroutine(BlowOutStoveRoutine());

        bool busy = StoryBusy;
        UpdateFrozenEntry(busy);
        if (!busy) EvaluateStoryBeats();
        EvaluateRitualRewards();
    }

    // One beat per poll at most for the big ones (each returns), so two voices never start on the same tick.
    private void EvaluateStoryBeats()
    {
        // --- ACT 3 PIVOT: the sheet is off the mirror, and Grandfather's voice is at Door_Front at once ---
        if (!MirrorPieceOwnsAct3 && !_grandfatherVoicePending && BeatOpen(GrandfatherDoorFlag)
            && GameFlags.Has(CoveredMirror.UncoveredFlag))
        {
            // Right after Continue the player gets a moment to find their feet first.
            StartCoroutine(GrandfatherVoiceRoutine(_clock > 5f ? 2.5f : 9f));
            return;
        }

        // --- ACT 1 BEAT: Mother's mimicked voice knocks on Door_Front, after her phone call ---
        bool motherCalled = _callMother != null
            && (GameFlags.Has(_callMother.DoneFlag) || GameFlags.Has("missed_" + _callMother.Id));
        bool stoveRelit = GameFlags.Has(StoveOutFlag) && !_stoveOutPending && _stove != null && _stove.IsLit;
        if (BeatOpen("beat_door_mother")
            && ((motherCalled && GameFlags.Has("note_Note_Journal_01")) || GameFlags.Has("mirror_cache_open") || stoveRelit))
        {
            StartCoroutine(FireDoorVoiceAfterDelay("beat_door_mother", _doorMother, Random.Range(8f, 20f)));
            return;
        }

        // --- ACT 2 BEAT: Baby cry from behind Pantry/Walls once the stove has been dealt with ---
        if (!GameFlags.Has("beat_baby_cry_1") && GameFlags.Has(StoveOutFlag) && !_stoveOutPending && _clock > 35f)
        {
            GameFlags.Set("beat_baby_cry_1");
            if (_director != null) _director.FireById("N01_BABY", false);
        }

        // --- ACT 2 BEAT: Muhtar warning call after solving Pantry Strongbox (0740) or reading Wall Marks ---
        if (_callMuhtar != null && BeatOpen("beat_call_muhtar") && !GameFlags.Has("call_muhtar_3")
            && (GameFlags.Has("pantry_box_open") || GameFlags.Has("note_Note_WallMarks"))
            && GameFlags.Has("beat_door_mother"))
        {
            StartCoroutine(DelayedCall("beat_call_muhtar", _callMuhtar, 6f));
            return;
        }

        // --- ACT 3 BEAT: the electric light dies once the sheet is off the mirror. The mirror set piece asks for this
        // itself as the player walks out; this is the way without it (skipped, or cut short by a reload) ---
        if (!MirrorPieceOwnsAct3 && !GameFlags.Has(PowerCutFlag) && GameFlags.Has(CoveredMirror.UncoveredFlag))
        {
            RequestPowerCut();
            return;
        }

        // --- ACT 3 BEAT: Fake Mother phone call (when lines are dead!) after the Clock (0300), or after the Chest ---
        // Once the chest is open the sheet may come off at any moment, and a ringing phone would hold the voice at
        // the door back: after the chest the line rings only when that voice has been heard.
        bool fakeCallDue = _act >= 3 && (GameFlags.Has(GrandfatherDoorFlag)
            || (GameFlags.Has("clock_solved") && !GameFlags.Has("chest_open")));
        if (_callFakeMother != null && BeatOpen("beat_call_fake") && !GameFlags.Has("call_fake_7") && fakeCallDue)
        {
            StartCoroutine(DelayedCall("beat_call_fake", _callFakeMother, 5f));
            return;
        }

        // --- ACT 4 BEAT: the real Mother's last call, once the barn is open ---
        if (_callMotherLast != null && BeatOpen("beat_call_mother_last") && !GameFlags.Has("call_mother_11")
            && GameFlags.Has("unlocked_Door_Barn") && !GameFlags.Has(FirstMemoryFlag))
        {
            StartCoroutine(DelayedCall("beat_call_mother_last", _callMotherLast, 5f));
            return;
        }

        // --- ACT 4 BEAT: Barn door slams & eerie breathing/comb call once Cellar is pried open ---
        if (!GameFlags.Has("beat_cellar_scare") && GameFlags.Has("cellar_opened"))
        {
            GameFlags.Set("beat_cellar_scare");
            if (_director != null) _director.FireById("N11_TRAPDOOR", false);
            return;
        }

        // The unknown caller follows the cellar scare. Checked on its own, so a quit during the wait keeps the call.
        if (_callUnknown != null && BeatOpen("beat_call_unknown")
            && GameFlags.Has("beat_cellar_scare") && !GameFlags.Has(FirstMemoryFlag))
        {
            StartCoroutine(DelayedCall("beat_call_unknown", _callUnknown, 14f));
            return;
        }

        // --- ACT 4 BEAT: Window apparition as truth pieces come together, only where its window can be seen ---
        if (!GameFlags.Has("beat_apparition_window")
            && GameFlags.Has("cellar_opened") && (GameFlags.Has("clue_from") || GameFlags.Has("clue_to"))
            && !_finaleDoorOpening && !_finaleDoorOpened
            && _player != null && HouseMap.RoomAt(_player.position) == HouseRoom.Living)
        {
            GameFlags.Set("beat_apparition_window");
            if (_director != null) _director.FireById("N07_WINDOW");
        }

        // Figure_Behind is shared with the behind-you director: firing while it is in use (or while the
        // player hides) would make AppearBehind bail out silently and the one-shot beat would be lost.
        if (!GameFlags.Has("beat_behind_scare")
            && GameFlags.Has("cellar_box_open")
            && (_director == null || !_director.FigureBusy))
        {
            GameFlags.Set("beat_behind_scare");
            if (_director != null) _director.FireById("N07_BEHIND");
        }
    }

    // --- PROTECTIVE RITUAL REWARDS: Make Combs & Kuymak genuinely impact the house ---
    private void EvaluateRitualRewards()
    {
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
    }

    // ---------- Callers at the door ----------

    /// <summary>
    /// Nobody else has the stage or is waiting for it, and the player is up and about on the main floor: somebody may
    /// knock at the front door.
    /// </summary>
    public bool DoorIsFree => _running && NightEvents.IsRunning && !StoryBusy && !StagedScene && !EncounterDirector.Busy
        && _queuedBeats.Count == 0 && !_grandfatherVoicePending && !_stoveOutPending && !_snuffingStove
        && !_finaleDoorOpening && !_finaleDoorOpened
        && PlayerIsFree && !HideSpot.IsPlayerHidden && PlayerOnMainFloor();

    /// <summary>Starts a visit now. Its flag is saved once it was heard to the end, as with the other voices.</summary>
    public bool RequestDoorVisit(string beatFlag, DoorVoiceData voice)
    {
        if (voice == null || !DoorIsFree || !BeatOpen(beatFlag)) return false;
        StartCoroutine(FireDoorVoiceAfterDelay(beatFlag, voice, 0f));
        return true;
    }

    // ---------- Requests from the set pieces ----------

    /// <summary>Starts Grandfather's voice at the front door now (or as soon as the line is free), once.</summary>
    public void RequestGrandfatherVoice()
    {
        if (!NightEvents.IsRunning || _grandfatherVoicePending || !BeatOpen(GrandfatherDoorFlag)) return;
        StartCoroutine(GrandfatherVoiceRoutine(0f));
    }

    /// <summary>The act 3 power cut, once.</summary>
    public void RequestPowerCut()
    {
        if (GameFlags.Has(PowerCutFlag)) return;
        GameFlags.Set(PowerCutFlag);
        if (_director != null) _director.FireById("N07_POWER", false);
    }

    /// <summary>The Frozen is in the house from now on. No hunt is started.</summary>
    public void RequestFrozenEntry()
    {
        if (GameFlags.Has(FrozenEntersFlag)) return;
        GameFlags.Set(FrozenEntersFlag);
        PlaytestLog.Write("frozen_entered", _act, _clock);
    }

    /// <summary>A breath takes the fire, with its usual sound. Does nothing while one is already doing so.</summary>
    public void RequestStoveOut()
    {
        if (!NightEvents.IsRunning || _snuffingStove) return;
        StartCoroutine(SnuffStoveRoutine());
    }

    // A draught takes the fire: a short wait after the pantry opens, never over a story scene or a modal.
    private IEnumerator BlowOutStoveRoutine()
    {
        _stoveOutPending = true;
        yield return new WaitForSeconds(Random.Range(2f, 4f));
        // Not while they are still in the pantry: the breath that takes the fire has to be heard from the corridor.
        float patience = _clock + 80f;
        while (NightEvents.IsRunning && (StoryBusy || !PlayerIsFree
            || (_clock < patience && _player != null && HouseMap.RoomAt(_player.position) == HouseRoom.Pantry)))
            yield return new WaitForSeconds(0.5f);

        if (NightEvents.IsRunning && !WellPieceOwnsReturn && !_snuffingStove && !GameFlags.Has(StoveOutFlag))
        {
            yield return SnuffStoveRoutine();
            if (_stove != null) StartCoroutine(StoveSitterRoutine());
        }
        _stoveOutPending = false;
    }

    private IEnumerator SnuffStoveRoutine()
    {
        _snuffingStove = true;
        GameFlags.Set(StoveOutFlag);
        if (_stove != null)
        {
            SaveSystem.SetStoveFuel(0f);      // flag and fire go together, whenever the player quits
            AudioClip gust = FoleyBank.Get(Foley.StoveBlownOut);
            AudioRouting.PlayOneShotAt(gust != null ? gust : _candlePuff, _stove.transform.position, AudioRouting.Bus.Sfx, 1f, 4f, 30f);
            _relightLeadUntil = _clock + 100f;
            float burn = _stove.BurnMultiplier;
            _stove.DrainFuel(1f);             // DrainFuel stops at a last faint ember...
            _stove.BurnMultiplier = 400f;     // ...which the same draught takes within a moment
            float until = Time.time + 1f;
            while (_stove.Fuel > 0f && Time.time < until) yield return null;
            _stove.BurnMultiplier = burn;
        }
        _snuffingStove = false;
    }

    // Someone sits down in front of the dead stove, but only once the player is back in the living room and
    // not looking at the spot. Given up quietly if that moment does not come.
    private IEnumerator StoveSitterRoutine()
    {
        if (_encounters == null) yield break;
        WaitForSeconds poll = new WaitForSeconds(0.25f);
        float until = Time.time + StoveSitterPatience;
        while (NightEvents.IsRunning && Time.time < until && !GameFlags.Has(FirstMemoryFlag))
        {
            yield return poll;
            if (WellPieceOwnsReturn || !StoveSitterMayAppear() || !_encounters.Force("StoveSitter")) continue;
            // The encounter backs out at once when the spot is in view after all: then try again later.
            yield return new WaitForSeconds(0.8f);
            if (!(_encounters.Running is StoveSitter)) continue;
            GameFlags.Set(StoveSitterFlag);
            yield break;
        }
    }

    private bool StoveSitterMayAppear()
    {
        if (_player == null || _stove == null || StoryBusy || EncounterDirector.Busy) return false;
        if (!PlayerIsFree || HideSpot.IsPlayerHidden || HouseMap.RoomAt(_player.position) != HouseRoom.Living) return false;

        // Where StoveSitter puts the figure: about a metre in front of the stove.
        Vector3 seat = _stove.transform.position + Vector3.right * 1.05f;
        seat.y = HouseMap.FloorY(HouseRoom.Living);
        return !InFrame(seat + Vector3.up * 0.85f) && !InFrame(seat + Vector3.up * 0.35f);
    }

    private bool InFrame(Vector3 point)
    {
        if (_cam == null) _cam = Camera.main;
        if (_cam == null) return false;
        Vector3 v = _cam.WorldToViewportPoint(point);
        return v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
    }

    private IEnumerator GrandfatherVoiceRoutine(float delay)
    {
        _grandfatherVoicePending = true;
        yield return FireDoorVoiceAfterDelay(GrandfatherDoorFlag, _doorGrandfather, delay);
        while (NightEvents.IsRunning && _doorVoice != null && _doorVoice.EncounterActive)
            yield return new WaitForSeconds(0.5f);
        _voiceHeardThisSession = true;
        _grandfatherVoicePending = false;
    }

    // Once the voice at the door has gone, the real Hüsrev comes in. Also picks up after a reload.
    private void UpdateFrozenEntry(bool busy)
    {
        if (MirrorPieceOwnsAct3) { _frozenHuntAt = -1f; return; }
        if (_grandfatherVoicePending || GameFlags.Has(FrozenEntersFlag) || !GameFlags.Has(GrandfatherDoorFlag)) return;
        if (GameFlags.Has(FirstMemoryFlag)) return;
        if (_frozenHuntAt < 0f)
        {
            // Straight after the voice. A loaded game has not just heard it, and gets time to settle.
            _frozenHuntAt = _clock + (_voiceHeardThisSession ? Random.Range(2f, 5f) : Random.Range(20f, 40f));
            return;
        }
        if (_clock < _frozenHuntAt || busy || _hunt == null || !PlayerIsFree || !PlayerOnMainFloor()) return;
        // Asked again on later polls until he is really in: HuntDirector sets the beat flag when he appears.
        _hunt.StartHunt(EncounterActorId.Frozen, HouseRoom.Corridor);
    }

    // The memory is played by Flashback1985Director. If it was cut short (quit, reload) the night must still end.
    private void WatchFirstMemory()
    {
        if (!GameFlags.Has("picked_Pickup_Mitten") || !GameFlags.Has(RuleFiveFlag) || GameFlags.Has(FirstMemoryFlag)
            || Flashback1985Director.IsRunning || (_input != null && !_input.GameplayEnabled)
            || (_doorVoice != null && _doorVoice.EncounterActive)
            || (_phone != null && _phone.State == PhoneState.Talking))
        {
            _memoryStall = 0f;
            return;
        }
        _memoryStall += 0.45f;
        if (_memoryStall >= MemoryStallLimit) GameFlags.Set(FirstMemoryFlag);
    }

    private bool PlayerOnMainFloor()
    {
        if (_player == null) return false;
        HouseRoom room = HouseMap.RoomAt(_player.position);
        return room != HouseRoom.None && room != HouseRoom.Yard && room != HouseRoom.Cellar && room != HouseRoom.Attic;
    }

    private void EvaluateFinale()
    {
        bool inLiving = _player != null && HouseMap.RoomAt(_player.position) == HouseRoom.Living;
        if (_player != null && !inLiving) _beenOutsideLiving = true;

        // --- ACT 5 CLIMAX: after the first memory, the front door opens by itself ---
        // Tape 5 lies in the same box as the glove and must not be cut off: the door waits until the player
        // walks into the living room, or has heard that tape out and is on the main floor.
        if (!_finaleDoorOpening && !_finaleDoorOpened && GameFlags.Has(FirstMemoryFlag)
            && !Flashback1985Director.IsRunning && PlayerOnMainFloor() && _clock > FinaleSettleSeconds
            && (GameFlags.Has(LastTapePlayedFlag) || (inLiving && _beenOutsideLiving)))
        {
            // Never let an unanswered ringing landline stall the Act 5 front-door climax.
            if (_phone != null && _phone.State == PhoneState.Ringing) _phone.CancelRinging();
            bool climaxBlocked = (_doorVoice != null && _doorVoice.EncounterActive)
                || (_phone != null && _phone.State == PhoneState.Talking)
                || (_interrogation != null && _interrogation.IsActive)
                || (_tapes != null && _tapes.IsPlaying)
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
            if (distToFront < 4.5f && _player.position.y > -0.5f && inLiving)
            {
                _finaleTriggered = true;
                if (_interrogation != null) _interrogation.Begin();
            }
        }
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
        if (GameFlags.Has(FirstMemoryFlag)) return 5;
        if (GameFlags.Has("unlocked_Door_Barn")) return 4;
        if (GameFlags.Has("unlocked_Door_Grandfather")) return 3;
        if (GameFlags.Has("unlocked_Door_Pantry")) return 2;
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
        else if (GameFlags.Has(FirstMemoryFlag))
        {
            // The last tape first (the player in the kitchen), then the front door.
            if (GameFlags.Has(LastTapePlayedFlag)) key = "#lead.return_front";
            else key = GameFlags.Has(LastTapeFoundFlag) ? "#lead.last_tape" : "#lead.take_last_tape";
        }
        else if (GameFlags.Has("unlocked_Door_Barn"))
        {
            if (!GameFlags.Has("cellar_opened"))
                key = GameFlags.Has("picked_Pickup_Crowbar") ? "#lead.pry_cellar"
                    : GameFlags.Has("clock_solved") ? "#lead.take_crowbar" : "#lead.solve_clock";
            else if (!GameFlags.Has("talked_to_child") && GameFlags.Has("child_asked"))
                key = "#lead.answer_child";
            else if (GameFlags.Has("cellar_box_open"))
                key = GameFlags.Has(RuleFiveFlag) ? "#lead.take_mitten" : "#lead.read_rule_five";
            else key = GameFlags.Has("talked_to_child") ? "#lead.open_cellar_box" : "#lead.cellar_truth";
        }
        else if (GameFlags.Has("unlocked_Door_Grandfather"))
        {
            // Chest first: the sheet stays nailed down until it has been opened (CoveredMirror).
            if (!GameFlags.Has(CoveredMirror.UncoveredFlag))
                key = GameFlags.Has("chest_open") ? "#lead.uncover_mirror" : "#lead.grandfather_chest";
            else if (!GameFlags.Has("picked_Pickup_BarnKey")) key = "#lead.take_barn_key";
            else key = "#lead.open_barn";
        }
        else if (GameFlags.Has("unlocked_Door_Pantry"))
        {
            // For a while only: with no wood left in the house the story must still name its next step.
            if (_clock < _relightLeadUntil && _stove != null && !_stove.IsLit) key = "#lead.relight_stove";
            else if (GameFlags.Has("picked_Pickup_GrandfatherKey")) key = "#lead.enter_grandfather";
            else key = GameFlags.Has("read_well_key") ? "#lead.fetch_well_key" : "#lead.pantry_mystery";
        }
        else if (!GameFlags.Has("note_Note_Journal_01"))
            key = "#lead.read_journal";
        else if (!HandMirror.Owned)
            key = "#lead.take_mirror";
        else
            key = GameFlags.Has("picked_Pickup_PantryKey") ? "#lead.unlock_pantry" : "#lead.open_pantry";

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
        if (call == null || GameFlags.Has(beatFlag) || !_queuedBeats.Add(beatFlag)) yield break;
        yield return new WaitForSeconds(delay);
        while (NightEvents.IsRunning && StoryBusy) yield return new WaitForSeconds(1f);
        if (!NightEvents.IsRunning || _phone == null) yield break;
        // The flag is saved only when the call is over: quitting while it rings must not lose the call for good.
        if (!CallSettled(call) && !GameFlags.Has(FirstMemoryFlag))
        {
            _phone.Ring(call);
            while (NightEvents.IsRunning && !CallSettled(call) && !GameFlags.Has(FirstMemoryFlag))
                yield return new WaitForSeconds(0.5f);
            if (!NightEvents.IsRunning) yield break;
        }
        GameFlags.Set(beatFlag);
        _queuedBeats.Remove(beatFlag);
    }

    private static bool CallSettled(PhoneCallData call) => string.IsNullOrEmpty(call.DoneFlag)
        ? GameFlags.Has("missed_" + call.Id)
        : GameFlags.Has(call.DoneFlag) || GameFlags.Has("missed_" + call.Id);

    // The act began with the stove already blown out and nobody seen in front of it yet (quit and continue).
    private void ResumeStoveSitter()
    {
        if (_act != 2 || !GameFlags.Has(StoveOutFlag) || GameFlags.Has(StoveSitterFlag) || _stove == null || _stove.IsLit) return;
        _relightLeadUntil = 100f;
        StartCoroutine(StoveSitterRoutine());
    }

    private IEnumerator FireDoorVoiceAfterDelay(string beatFlag, DoorVoiceData voice, float delay)
    {
        // A missing voice stays "queued", so the poll does not ask for it again and again.
        if (!_queuedBeats.Add(beatFlag) || voice == null) yield break;
        yield return new WaitForSeconds(delay);
        while (NightEvents.IsRunning && StoryBusy) yield return new WaitForSeconds(1f);
        if (!NightEvents.IsRunning || _doorVoice == null) yield break;
        _doorVoice.Begin(voice);
        // As with the calls: heard to the end, or it knocks again after a reload.
        while (NightEvents.IsRunning && _doorVoice.EncounterActive) yield return new WaitForSeconds(0.5f);
        if (!NightEvents.IsRunning) yield break;
        GameFlags.Set(beatFlag);
        _queuedBeats.Remove(beatFlag);
    }

    /// <summary>The indoor hunt needs the player's full attention: calls and door voices wait for it to end.</summary>
    private static bool HuntActive => HuntDirector.IsHunting;

    /// <summary>
    /// A death retry reloads the scene and restores the flags saved at the start of the act, but one-shot
    /// story events do not replay. Re-apply what must stay changed (the kitchen power cut), silently.
    /// </summary>
    private void RestoreLastingStoryEffects()
    {
        if (_director != null && GameFlags.Has(PowerCutFlag)) _director.RestoreLastingEffects("N07_POWER");
    }

    private IEnumerator OpenFinaleDoorRoutine()
    {
        if (_director != null)
        {
            AudioClip knock = FoleyBank.Get(Foley.KnockSlowHeavy);
            _director.PlayAt("Door_Front", knock != null ? knock : ProceduralAudio.Knock(3, 0.55f), ProceduralSound.None, 1f);
            _director.FireById("N12_FLICKER");
        }
        yield return new WaitForSeconds(2.2f);
        if (!NightEvents.IsRunning)
        {
            _finaleDoorOpening = false;
            yield break;
        }
        if (_frontDoor != null)
        {
            _frontDoor.Unlock(remember: false);   // after Continue it is locked again until this scene replays
            _frontDoor.SetOpen(true);
            _frontDoor.HoldOpen = true;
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
