using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Pacing brain. Measures how tense the player is right now (cold, dark, stove out, outside, storm, a voice
/// at the door, recent scares) and decides when the night's ambient pool may play: sakin player gets
/// pressure, a player already on edge gets room to breathe. Story events (door voices, the interrogation,
/// scheduled scares) are never touched; it only adds small pool events and a heartbeat.
/// Cycle: Build (calm time accumulates) -> Peak (something just played) -> Relax (nothing from the pool).
/// After a relax phase the house sometimes falls into a hush: a stretch of near silence with no pool events,
/// a softer drone and no heartbeat, so the sounds that follow land harder.
/// </summary>
public class TensionDirector : MonoBehaviour
{
    public enum Phase { Build, Peak, Relax }

    [Header("Systems")]
    [SerializeField] private ScareDirector _director;
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private Stove _stove;
    [SerializeField] private Flashlight _flashlight;
    [SerializeField] private HandsRig _hands;
    [SerializeField] private DoorVoiceSystem _doorVoice;
    [SerializeField] private PhoneSystem _phone;
    [SerializeField] private PlayerInputReader _input;

    [Header("Pacing")]
    [Tooltip("Typical calm seconds before an ambient event at medium tension and pace 1.")]
    [SerializeField] private float _baseInterval = 32f;
    [SerializeField] private float _peakSeconds = 4.5f;
    [SerializeField] private float _relaxSeconds = 18f;

    [Header("Silence")]
    [SerializeField, Range(0f, 1f), Tooltip("Chance that a relax phase is followed by a hush.")]
    private float _hushChance = 0.45f;
    [SerializeField] private Vector2 _hushSeconds = new Vector2(25f, 45f);
    [SerializeField] private float _frightDecayPerSecond = 0.032f;

    [Header("Making room")]
    [SerializeField, Tooltip("No ambient event for this long after an encounter starts or ends.")]
    private float _afterEncounterSeconds = 6f;
    [SerializeField, Tooltip("No ambient event for this long after a hunt ends.")]
    private float _afterHuntSeconds = 8f;
    [SerializeField, Range(0.1f, 1f), Tooltip("Pacing speed while the encounter director rests; 0.5 halves how often ambient events come.")]
    private float _restRate = 0.5f;

    [Header("Heartbeat")]
    [SerializeField, Tooltip("Acute tension (without the act's baseline) at which the heartbeat starts.")]
    private float _heartbeatStart = 0.4f;
    [Tooltip("Optional real heartbeat SFX; falls back to cached procedural heartbeat.")]
    [SerializeField] private AudioClip _heartbeatClip;

    [Header("Debug (read only)")]
    [SerializeField, Range(0f, 1f)] private float _tension;
    [SerializeField] private Phase _phase = Phase.Build;

    private readonly Dictionary<ScareEventData, float> _lastPlayed = new Dictionary<ScareEventData, float>();
    private readonly List<ScareEventData> _candidates = new List<ScareEventData>();
    private IReadOnlyList<ScareEventData> _pool;
    private AudioSource _heart;
    private AudioClip _heartClip;
    private ScareEventData _poolPick;
    private float _fright;
    private float _acute;
    private float _hushUntil;
    private float _calm;
    private float _phaseTimer;
    private float _nextAt;
    private float _heartTimer;
    private float _holdUntil;
    private bool _wasEncounter;
    private bool _wasHunt;
    private ChromaticAberration _chromatic;
    private float _baseChromatic = 0.03f;
    private BehindYouDirector _behindDirector;
    private HouseMutationDirector _houseMutation;

    /// <summary>0 (relaxed) .. 1 (terrified).</summary>
    public float Tension => _tension;

    /// <summary>
    /// Tension from what is happening right now (cold, darkness, a voice at the door, recent scares),
    /// without the slowly rising baseline of the act. Drives the heartbeat and screen distortion.
    /// </summary>
    public float AcuteTension => _acute;

    /// <summary>True during a deliberate stretch of near silence (ambience reads this).</summary>
    public bool IsHush => Time.time < _hushUntil;

    /// <summary>Other systems (the outdoor creature) add a burst of fright that fades over time.</summary>
    public void AddFright(float amount) => _fright = Mathf.Clamp01(_fright + amount);
    public Phase CurrentPhase => _phase;

    private void Awake()
    {
        _heart = gameObject.AddComponent<AudioSource>();
        _heart.playOnAwake = false;
        _heart.spatialBlend = 0f;
        AudioRouting.Route(_heart, AudioRouting.Bus.Sfx);
        _heartClip = _heartbeatClip != null ? _heartbeatClip : ProceduralAudio.Heartbeat();
        CachePostFx();
    }

    private void Start()
    {
        _behindDirector = FindAnyObjectByType<BehindYouDirector>();
        _houseMutation = FindAnyObjectByType<HouseMutationDirector>();
    }

    private void CachePostFx()
    {
        Volume[] volumes = FindObjectsByType<Volume>();
        for (int i = 0; i < volumes.Length; i++)
        {
            Volume v = volumes[i];
            if (v != null && v.isGlobal && v.profile != null && v.profile.TryGet(out ChromaticAberration ca))
            {
                _chromatic = ca;
                _baseChromatic = ca.intensity.value;
                return;
            }
        }
    }

    private void OnEnable() => _director.EventFired += OnEventFired;
    private void OnDisable() => _director.EventFired -= OnEventFired;

    private void OnEventFired(ScareEventData e)
    {
        _hushUntil = 0f;   // something happened: the silence is over
        _fright = Mathf.Clamp01(_fright + e.Fright);
        _phase = Phase.Peak;
        _phaseTimer = 0f;
        _calm = 0f;
        _lastPlayed[e] = Time.time;
        if (e == _poolPick)
        {
            _poolPick = null;
            NightData night = NightEvents.CurrentNight;
            PlaytestLog.Write("tension_event", night != null ? night.NightNumber : 0, NightEvents.NightSeconds, e.Id + " tension=" + _tension.ToString("0.00"));
        }
    }

    private void Update()
    {
        NightData night = NightEvents.CurrentNight;
        if (night == null) return;
        if (_pool == null) { _pool = night.AmbientPool; ScheduleNext(); }

        if (InterrogationSystem.IsDawnPlaying)
        {
            _fright = Mathf.MoveTowards(_fright, 0f, _frightDecayPerSecond * 4f * Time.deltaTime);
            _tension = Mathf.MoveTowards(_tension, 0f, 0.5f * Time.deltaTime);
            if (_chromatic != null) _chromatic.intensity.value = Mathf.Lerp(_chromatic.intensity.value, _baseChromatic, 2f * Time.deltaTime);
            if (_hands != null) _hands.TensionTremble = 0f;
            return;
        }
        if (!NightEvents.IsRunning) return;

        UpdateTension();
        UpdateHeartbeat();
        WatchOthers();
        if (_input != null && !_input.GameplayEnabled) return;   // title cards, notes and the ending pause the pacing

        _fright = Mathf.MoveTowards(_fright, 0f, _frightDecayPerSecond * Time.deltaTime);
        float paced = Time.deltaTime * (EncounterDirector.Resting ? _restRate : 1f);
        _phaseTimer += paced;
        switch (_phase)
        {
            case Phase.Peak:
                if (_phaseTimer >= _peakSeconds) { _phase = Phase.Relax; _phaseTimer = 0f; }
                break;
            case Phase.Relax:
                if (_phaseTimer >= _relaxSeconds)
                {
                    _phase = Phase.Build;
                    _phaseTimer = 0f;
                    ScheduleNext();
                    if (Random.value < _hushChance) _hushUntil = Time.time + Random.Range(_hushSeconds.x, _hushSeconds.y);
                }
                break;
            default:
                if (Quiet() && !IsHush) _calm += paced;
                if (_calm >= _nextAt && Quiet()) TryPlayPoolEvent();
                break;
        }
    }

    // Encounters and hunts need air around them. Only their static flags are watched, so neither knows about this.
    private void WatchOthers()
    {
        bool encounter = EncounterDirector.Busy;
        bool hunt = HuntDirector.IsHunting;
        if (encounter != _wasEncounter) _holdUntil = Mathf.Max(_holdUntil, Time.time + _afterEncounterSeconds);
        if (_wasHunt && !hunt) _holdUntil = Mathf.Max(_holdUntil, Time.time + _afterHuntSeconds);
        _wasEncounter = encounter;
        _wasHunt = hunt;
    }

    // Nothing important is going on, so an ambient event would not step on a story beat.
    private bool Quiet()
    {
        if (Time.time < _holdUntil) return false;
        if (_doorVoice != null && _doorVoice.EncounterActive) return false;
        if (_phone != null && _phone.Busy) return false;
        if (_behindDirector != null && _behindDirector.EncounterActive) return false;
        if (_houseMutation != null && _houseMutation.IsHunting) return false;
        if (EncounterDirector.Busy || HuntDirector.IsHunting || CellarChild.IsPresent) return false;
        if (NightManager.MirrorPieceOwnsAct3 || NightManager.WellPieceOwnsReturn || CellarChild.IsTalking) return false;
        if (Flashback1985Director.IsRunning || HideSpot.IsPlayerHidden) return false;
        return true;
    }

    private float ConsequencePaceBonus()
    {
        float bonus = 0f;
        if (GameFlags.Has("answered_door_n1")) bonus += 0.25f;
        if (GameFlags.Has("answered_door_n7")) bonus += 0.25f;
        if (GameFlags.Has("answered_fake_call")) bonus += 0.30f;
        return bonus;
    }

    private float ConsequenceTensionFloor()
    {
        float actFloor = NightEvents.CurrentAct switch
        {
            1 => 0.16f,
            2 => 0.28f,
            3 => 0.44f,
            4 => 0.62f,
            _ => 0.80f
        };
        float floor = actFloor;
        if (GameFlags.Has("answered_door_any")) floor += 0.10f;
        if (GameFlags.Has("answered_fake_call")) floor += 0.10f;
        if (GameFlags.Has("missed_N01_MOTHER") || GameFlags.Has("missed_N03_MUHTAR")) floor += 0.05f;
        return floor;
    }

    private void ScheduleNext()
    {
        NightData night = NightEvents.CurrentNight;
        float actPace = 0.85f + (NightEvents.CurrentAct - 1) * 0.1f;
        float basePace = night != null && night.TensionPace > 0f ? Mathf.Max(night.TensionPace, actPace) : actPace;
        float pace = Mathf.Max(0.2f, basePace + ConsequencePaceBonus());
        _nextAt = _baseInterval / pace * Mathf.Lerp(0.65f, 1.15f, _tension) * Random.Range(0.75f, 1.2f);
        _calm = 0f;
    }

    private void TryPlayPoolEvent()
    {
        NightData night = NightEvents.CurrentNight;
        if (_pool == null || _pool.Count == 0 || night == null || night.TensionPace <= 0f) { ScheduleNext(); return; }

        _candidates.Clear();
        float total = 0f;
        for (int i = 0; i < _pool.Count; i++)
        {
            ScareEventData e = _pool[i];
            if (e == null || e.PoolWeight <= 0f) continue;
            if (_tension < e.MinTension || _tension > e.MaxTension) continue;
            if (_lastPlayed.TryGetValue(e, out float last) && Time.time - last < e.Cooldown) continue;
            _candidates.Add(e);
            total += e.PoolWeight;
        }
        if (_candidates.Count == 0) { _calm = _nextAt * 0.6f; return; }   // try again soon, tension may change

        float roll = Random.value * total;
        ScareEventData pick = _candidates[_candidates.Count - 1];
        for (int i = 0; i < _candidates.Count; i++)
        {
            roll -= _candidates[i].PoolWeight;
            if (roll <= 0f) { pick = _candidates[i]; break; }
        }
        _poolPick = pick;
        _director.Fire(pick, false);
        if (_poolPick != null) { _poolPick = null; ScheduleNext(); }   // Fire refused (stove condition etc.)
    }

    private void UpdateTension()
    {
        NightData night = NightEvents.CurrentNight;
        float storm = Mathf.Lerp(night.StormStart, night.StormEnd, NightEvents.NightProgress);
        float acute = 0.25f * _cold.Coldness
                + (_stove != null && !_stove.IsLit ? 0.2f : 0f)
                + (_cold.IsOutdoors ? 0.25f : 0f)
                + (_flashlight != null && !_flashlight.IsOn ? 0.08f : 0f)
                + 0.15f * storm
                + (_doorVoice != null && _doorVoice.EncounterActive ? 0.35f : 0f)
                + 0.3f * (1f - _cold.Health)
                + _fright;
        float t = acute + ConsequenceTensionFloor();
        float k = 1f - Mathf.Exp(-0.8f * Time.deltaTime);
        _tension = Mathf.Lerp(_tension, Mathf.Clamp01(t), k);
        _acute = Mathf.Lerp(_acute, Mathf.Clamp01(acute), k);
        if (_hands != null) _hands.TensionTremble = Mathf.Max(0f, _acute - 0.45f) * 0.35f;
        if (_chromatic != null)
        {
            // Acute, not total: the act baseline alone used to keep the screen permanently distorted late on.
            float spike = Mathf.Clamp01(Mathf.Max(_fright * 0.90f, Mathf.InverseLerp(0.55f, 1f, _acute)));
            _chromatic.intensity.value = Mathf.Lerp(_baseChromatic, 0.38f, spike);
        }
    }

    private void UpdateHeartbeat()
    {
        // Only when something is actually frightening now; the act baseline (0.62 in act 4) used to keep it
        // beating non-stop from the middle of the game on.
        if (_acute < _heartbeatStart || !_input.GameplayEnabled) return;
        if (IsHush && _acute < 0.7f) return;
        _heartTimer -= Time.deltaTime;
        if (_heartTimer > 0f) return;
        float k = Mathf.InverseLerp(_heartbeatStart, 1f, _acute);
        _heart.PlayOneShot(_heartClip, Mathf.Lerp(0.15f, 0.8f, k));
        HapticsService.Heartbeat(Mathf.Lerp(0.25f, 1f, k));
        _heartTimer = Mathf.Lerp(1.25f, 0.5f, k);
    }
}
