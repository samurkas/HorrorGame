using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum PhoneState { Idle, Ringing, Talking }

/// <summary>
/// The fixed landline phone in the corridor. Incoming calls (RingPhone scare action) make it ring from its
/// place in the house; the ring is a 3D sound, so it gets louder as the player walks up to it. The player
/// answers with Interact, hangs up with Interact. The caller's voice also comes out of the phone, so walking
/// away makes it fade. While the voice at the door is calling, Interact on the idle phone dials the real
/// mother (the "check call").
/// </summary>
public class PhoneSystem : MonoBehaviour, IInteractable
{
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private HandsRig _hands;
    [SerializeField] private ScareDirector _director;
    [SerializeField] private DoorVoiceSystem _doorVoice;
    [SerializeField] private ColdSystem _cold;
    [Tooltip("Outgoing call made while the door voice is calling (phoning the real mother).")]
    [SerializeField] private PhoneCallData _checkCall;
    [Tooltip("Recorded ring (optional). Falls back to the synthesized ring.")]
    [SerializeField] private AudioClip _ringAsset;
    [Tooltip("Handset that lifts off the cradle while a call is going on (optional).")]
    [SerializeField] private Transform _handset;

    private const float OccludedCutoffHz = 1800f;   // duller, but never too dull to be noticed: a call has to be answered
    private const float ClearCutoffHz = 22000f;
    private const float OcclusionCheckInterval = 0.12f;
    private const float OcclusionSmoothSeconds = 0.2f;

    private AudioSource _ringSource;
    private AudioSource _voiceSource;
    private AudioLowPassFilter _occlusionFilter;
    private AudioClip _ringClip;
    private PhoneState _state = PhoneState.Idle;
    private PhoneCallData _current;
    private Coroutine _routine;
    private float _fearUntil;
    private float _answeredAt = -10f;
    private readonly HashSet<PhoneCallData> _pendingRedials = new HashSet<PhoneCallData>();
    private InterrogationSystem _interrogation;
    private Vector3 _handsetRest;
    private Quaternion _handsetRestRot;

    private Transform _player;
    private Camera _cam;
    private readonly Dictionary<Collider, Door> _doorColliders = new Dictionary<Collider, Door>();
    private readonly HashSet<Collider> _wallColliders = new HashSet<Collider>();
    private readonly RaycastHit[] _occlusionHits = new RaycastHit[16];
    private bool _occluded;
    private float _occlusion;
    private float _nextOcclusionCheckAt;

    /// <summary>True while the landline call banner should be displayed.</summary>
    public bool ScreenOn => _state != PhoneState.Idle;
    public PhoneState State => _state;
    public bool Busy => _state == PhoneState.Ringing || _state == PhoneState.Talking;
    public PhoneCallData CurrentCall => _current;

    private void Awake()
    {
        _ringSource = MakeSource(2f, 28f, 0.9f);
        AudioRouting.Route(_ringSource, AudioRouting.Bus.Sfx);
        _voiceSource = MakeSource(1.5f, 14f, 1f);
        AudioRouting.Route(_voiceSource, AudioRouting.Bus.Voice);
        _occlusionFilter = GetComponent<AudioLowPassFilter>();
        if (_occlusionFilter == null) _occlusionFilter = gameObject.AddComponent<AudioLowPassFilter>();
        _occlusionFilter.cutoffFrequency = ClearCutoffHz;
        _occlusionFilter.lowpassResonanceQ = 1f;
        _ringClip = _ringAsset != null ? _ringAsset : ProceduralAudio.PhoneRing();
        if (_cold == null) _cold = FindAnyObjectByType<ColdSystem>();
        _interrogation = FindAnyObjectByType<InterrogationSystem>();
        if (_handset != null) { _handsetRest = _handset.localPosition; _handsetRestRot = _handset.localRotation; }
    }

    private void Start()
    {
        _cam = Camera.main;
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) _player = fpc.transform;

        Door[] doors = FindObjectsByType<Door>(FindObjectsInactive.Include);
        for (int i = 0; i < doors.Length; i++)
        {
            Door door = doors[i];
            if (door == null) continue;
            Collider[] cols = door.GetComponentsInChildren<Collider>(true);
            for (int k = 0; k < cols.Length; k++)
                if (cols[k] != null) _doorColliders[cols[k]] = door;
        }

        GameObject houseRoot = GameObject.Find("HouseRoot");
        Transform root = houseRoot != null ? houseRoot.transform : null;
        AddWallBranch(root != null ? root.Find("Blockout") : GameObject.Find("Blockout")?.transform);
        if (root != null)
        {
            AddWallBranch(root.Find("Annex"));
            AddWallBranch(root.Find("Roof"));
            AddWallBranch(root.Find("Attic"));
        }
    }

    private void OnDisable()
    {
        _occluded = false;
        _occlusion = 0f;
        if (_occlusionFilter != null) _occlusionFilter.cutoffFrequency = ClearCutoffHz;
    }

    private void AddWallBranch(Transform branch)
    {
        if (branch == null) return;
        Collider[] cols = branch.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            Collider c = cols[i];
            if (c == null || c.isTrigger || _doorColliders.ContainsKey(c)) continue;
            _wallColliders.Add(c);
        }
    }

    // 3D source: full spatial blend with a linear rolloff, so the volume rises steadily as the player approaches.
    private AudioSource MakeSource(float minDistance, float maxDistance, float volume)
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 1f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = minDistance;
        s.maxDistance = maxDistance;
        s.volume = volume;
        s.dopplerLevel = 0f;
        return s;
    }

    private void Update()
    {
        UpdateOcclusion();
        if (_handset == null) return;
        bool lifted = _state == PhoneState.Talking;
        Vector3 pos = lifted ? _handsetRest + new Vector3(0f, 0.06f, 0f) : _handsetRest;
        Quaternion rot = lifted ? _handsetRestRot * Quaternion.Euler(0f, 0f, 14f) : _handsetRestRot;
        // A ringing phone rattles a little.
        if (_state == PhoneState.Ringing) pos += new Vector3(0f, Mathf.Abs(Mathf.Sin(Time.time * 55f)) * 0.004f, 0f);
        float k = 1f - Mathf.Exp(-12f * Time.deltaTime);
        _handset.localPosition = Vector3.Lerp(_handset.localPosition, pos, k);
        _handset.localRotation = Quaternion.Slerp(_handset.localRotation, rot, k);
    }

    private void UpdateOcclusion()
    {
        if (_occlusionFilter == null || Time.timeScale <= 0f) return;
        bool sounding = _state != PhoneState.Idle
            || (_ringSource != null && _ringSource.isPlaying)
            || (_voiceSource != null && _voiceSource.isPlaying);
        if (!sounding)
        {
            if (_occlusion > 0f)
            {
                _occlusion = 0f;
                _occluded = false;
                _occlusionFilter.cutoffFrequency = ClearCutoffHz;
            }
            return;
        }

        if (Time.time >= _nextOcclusionCheckAt)
        {
            _nextOcclusionCheckAt = Time.time + OcclusionCheckInterval;
            _occluded = CheckOccluded();
        }

        float target = _occluded ? 1f : 0f;
        float prev = _occlusion;
        _occlusion = Mathf.MoveTowards(_occlusion, target, Time.deltaTime / OcclusionSmoothSeconds);
        if (!Mathf.Approximately(prev, _occlusion))
            _occlusionFilter.cutoffFrequency = OcclusionCutoff(_occlusion);
    }

    private void PrimeOcclusion()
    {
        if (_occlusionFilter == null) return;
        _occluded = CheckOccluded();
        _occlusion = _occluded ? 1f : 0f;
        _nextOcclusionCheckAt = Time.time + OcclusionCheckInterval;
        _occlusionFilter.cutoffFrequency = OcclusionCutoff(_occlusion);
    }

    private bool CheckOccluded()
    {
        if (_cam == null) _cam = Camera.main;
        if (_cam == null && _player == null) return false;
        Vector3 listenerPos = _cam != null ? _cam.transform.position : _player.position + Vector3.up * 1.55f;
        Vector3 from = _handset != null ? _handset.position : transform.position + Vector3.up * 0.15f;
        Vector3 delta = listenerPos - from;
        float dist = delta.magnitude;
        if (dist < 0.25f) return false;

        int n = Physics.RaycastNonAlloc(from, delta / dist, _occlusionHits, dist, ~0, QueryTriggerInteraction.Ignore);
        bool hasWalls = _wallColliders.Count > 0;
        for (int i = 0; i < n; i++)
        {
            Collider col = _occlusionHits[i].collider;
            if (col == null) continue;
            Transform t = col.transform;
            if (t.IsChildOf(transform)) continue;
            if (_player != null && t.IsChildOf(_player)) continue;
            if (_doorColliders.TryGetValue(col, out Door door))
            {
                if (!door.IsOpen) return true;
                continue;
            }
            if (hasWalls)
            {
                if (_wallColliders.Contains(col)) return true;
            }
            else
            {
                return true;
            }
        }
        return false;
    }

    private static float OcclusionCutoff(float occlusion01) =>
        ClearCutoffHz * Mathf.Pow(OccludedCutoffHz / ClearCutoffHz, Mathf.Clamp01(occlusion01));

    // ---------- IInteractable ----------

    public string GetPrompt()
    {
        switch (_state)
        {
            case PhoneState.Ringing: return "#ui.phone_answer";
            case PhoneState.Talking: return "#ui.phone_hangup";
            default: return CanDialCheck() ? "#ui.phone_call_mother" : string.Empty;
        }
    }

    public void Interact(PlayerInteractor interactor)
    {
        switch (_state)
        {
            case PhoneState.Ringing:
                _ringSource.Stop();
                FoleyBank.Play(Foley.PhoneLift, transform.position, 0.9f);
                BeginCall(_current);
                break;
            case PhoneState.Talking:
                // 1.1s debounce prevents an accidental double-tap on E from immediately hanging up and dropping the call.
                if (Time.time - _answeredAt >= 1.1f) HangUp();
                break;
            default:
                if (!CanDialCheck()) break;
                FoleyBank.Play(Foley.PhoneLift, transform.position, 0.9f);
                _current = _checkCall;
                BeginCall(_checkCall);
                break;
        }
    }

    private bool CanDialCheck() => _checkCall != null && !GameFlags.Has(_checkCall.DoneFlag)
        && ((_doorVoice != null && _doorVoice.EncounterActive) || GameFlags.Has("beat_door_mother"));

    // ---------- incoming ----------

    private bool IsBlockedByMajorBeat() =>
        !NightEvents.IsRunning
        || (_doorVoice != null && _doorVoice.EncounterActive)
        || (_interrogation != null && _interrogation.IsActive)
        || Flashback1985Director.IsRunning
        || HuntDirector.IsHunting
        || NightManager.StagedScene
        || NightEvents.CurrentAct >= 5;

    /// <summary>Start an incoming call (queued cleanly if busy or during another story beat).</summary>
    public void Ring(PhoneCallData call)
    {
        if (call == null) return;
        if (!string.IsNullOrEmpty(call.DoneFlag) && GameFlags.Has(call.DoneFlag)) return;
        if (_state != PhoneState.Idle || IsBlockedByMajorBeat())
        {
            if (_pendingRedials.Add(call)) StartCoroutine(RingWhenFree(call, 0));
            return;
        }
        _current = call;
        _state = PhoneState.Ringing;
        PrimeOcclusion();
        TellHowToAnswer(0);
        _routine = StartCoroutine(RingRoutine(call, 0));
    }

    private IEnumerator RingRoutine(PhoneCallData call, int redial)
    {
        float t = 0f;
        while (t < call.RingSeconds && _state == PhoneState.Ringing && !IsBlockedByMajorBeat())
        {
            _ringSource.PlayOneShot(_ringClip);
            float wait = _ringClip.length + 1.2f;
            while (wait > 0f && _state == PhoneState.Ringing && !IsBlockedByMajorBeat()) { wait -= Time.deltaTime; t += Time.deltaTime; yield return null; }
        }
        if (_state == PhoneState.Ringing)
        {
            _ringSource.Stop();
            _state = PhoneState.Idle;
            _current = null;
            if (IsBlockedByMajorBeat())
            {
                if (NightEvents.IsRunning && _pendingRedials.Add(call))
                    StartCoroutine(RingWhenFree(call, redial, 6f));
                yield break;
            }
            if (_hud != null) _hud.ShowSystemMessage(call.MissedText, 4f);
            PlaytestLog.Write("phone_missed", NightNumber(), NightSeconds(), call.Id);
            // A missed call is not lost: it rings again (twice at most) before it counts as missed.
            if (redial < MaxRedials && _pendingRedials.Add(call)) StartCoroutine(RingWhenFree(call, redial + 1, 35f));
            else GameFlags.Set("missed_" + call.Id);
        }
    }

    private const int MaxRedials = 2;
    private const string AnsweredFlag = "answered_any_call";   // not "tut_phone": older saves set that one as soon as the hint had been shown

    private IEnumerator RingWhenFree(PhoneCallData call, int redial, float delay = 2f)
    {
        yield return new WaitForSeconds(delay);
        // Wait until the line and major beats are free; give up if answered meanwhile or night ended.
        while (NightEvents.IsRunning && NightEvents.CurrentAct < 5 && (_state != PhoneState.Idle || IsBlockedByMajorBeat()))
            yield return new WaitForSeconds(1f);
        _pendingRedials.Remove(call);
        if (!NightEvents.IsRunning || NightEvents.CurrentAct >= 5) yield break;   // nobody calls any more in the last act
        if (!string.IsNullOrEmpty(call.DoneFlag) && GameFlags.Has(call.DoneFlag)) yield break;
        _current = call;
        _state = PhoneState.Ringing;
        PrimeOcclusion();
        TellHowToAnswer(redial);
        _routine = StartCoroutine(RingRoutine(call, redial));
    }

    // Until the first call has been answered, and again whenever one has just gone unanswered.
    private void TellHowToAnswer(int redial)
    {
        if (_hud == null || !GameSettings.Hints || (redial == 0 && GameFlags.Has(AnsweredFlag))) return;
        _hud.ShowSystemMessage(Loc.ForDevice("#tut.phone"), 7f);
    }

    private void BeginCall(PhoneCallData call)
    {
        if (_routine != null) StopCoroutine(_routine);
        GameFlags.Set(AnsweredFlag);
        _current = call;
        _state = PhoneState.Talking;
        _answeredAt = Time.time;
        PrimeOcclusion();
        PlaytestLog.Write("phone_answered", NightNumber(), NightSeconds(), call.Id);
        if (call.FearOnAnswer > 0f && (call.IsFake || call == _checkCall)) Frighten(call.FearOnAnswer, call.FearSeconds);
        if (call.IsFake) GameFlags.Set("answered_fake_call");
        if (call.OnAnswer != null && _director != null) _director.Fire(call.OnAnswer);
        _routine = StartCoroutine(CallRoutine(call));
    }

    private void Frighten(float amount, float seconds)
    {
        if (_hands == null) return;
        _hands.SetFearSource("phone", amount);
        _fearUntil = Time.time + seconds;
        StartCoroutine(CalmLater(seconds));
    }

    private IEnumerator CalmLater(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (_hands != null && Time.time >= _fearUntil - 0.05f) _hands.SetFearSource("phone", 0f);
    }

    /// <summary>Stops an unanswered ringing phone (e.g. when the Act 5 front-door climax begins).</summary>
    public void CancelRinging()
    {
        if (_state != PhoneState.Ringing) return;
        if (_routine != null) { StopCoroutine(_routine); _routine = null; }
        if (_ringSource != null) _ringSource.Stop();
        _state = PhoneState.Idle;
        _current = null;
    }

    private void HangUp()
    {
        PhoneCallData ended = _current;
        if (_routine != null) { StopCoroutine(_routine); _routine = null; }
        if (_voiceSource != null) _voiceSource.Stop();
        if (_hud != null) _hud.ClearSubtitle();
        FoleyBank.Play(Foley.PhoneHangUp, transform.position, 0.9f);
        // Record DoneFlag when hanging up an answered call so story progression doesn't stall permanently.
        if (ended != null && !string.IsNullOrEmpty(ended.DoneFlag)) GameFlags.Set(ended.DoneFlag);
        _state = PhoneState.Idle;
        _current = null;
    }

    private IEnumerator CallRoutine(PhoneCallData call)
    {
        yield return new WaitForSeconds(0.6f);   // line connects
        AudioClip dial = call == _checkCall ? FoleyBank.Get(Foley.PhoneDial) : null;
        if (dial != null && _voiceSource != null)
        {
            // On the voice source, so hanging up cuts it off.
            _voiceSource.PlayOneShot(dial, 0.8f);
            yield return new WaitForSeconds(dial.length + 0.8f);
        }
        for (int i = 0; i < call.Lines.Count; i++)
        {
            if (!NightEvents.IsRunning || Flashback1985Director.IsRunning)
            {
                if (_voiceSource != null) _voiceSource.Stop();
                _state = PhoneState.Idle;
                _current = null;
                // The 1985 flashback cut the line mid-call. Its beat flag is already set, so without a
                // redial the call (and its story content) would be lost for good: ring again afterwards.
                if (NightEvents.IsRunning && call != _checkCall && !string.IsNullOrEmpty(call.DoneFlag)
                    && !GameFlags.Has(call.DoneFlag) && _pendingRedials.Add(call))
                    StartCoroutine(RingWhenFree(call, 0, 6f));
                yield break;
            }
            PhoneLine line = call.Lines[i];
            AudioClip clip = line.ResolveClip(out string voiceLocale);
            float seconds = clip != null ? clip.length : line.FallbackSeconds;
            string who = line.FromPlayer ? Loc.T("#speaker.you") : Loc.T(call.Caller);
            if (_hud != null) _hud.ShowVoiceSubtitle(who + ": " + Loc.T(line.Text), seconds, voiceLocale, clip != null);
            if (clip != null) _voiceSource.PlayOneShot(clip, 1f);
            yield return new WaitForSeconds(seconds + line.PauseAfter);
        }

        if (!string.IsNullOrEmpty(call.DoneFlag)) GameFlags.Set(call.DoneFlag);
        PlaytestLog.Write("phone_done", NightNumber(), NightSeconds(), call.Id);
        if (call == _checkCall)
        {
            SteamService.Unlock("MOTHER_CHECK");
            if (_hud != null) _hud.ShowSystemMessage("#phone.check_hint", 6f);
        }
        // Hearing a real, familiar voice steadies the player (the fake call does the opposite).
        if (!call.IsFake && call != _checkCall && _cold != null)
        {
            _cold.Comfort(0.2f);
        }
        FoleyBank.Play(Foley.PhoneHangUp, transform.position, 0.8f);
        _state = PhoneState.Idle;
        _current = null;
    }

    private int NightNumber() => NightEvents.CurrentNight != null ? NightEvents.CurrentNight.NightNumber : 0;
    private float NightSeconds() => NightEvents.NightSeconds;
}
