using System.Collections;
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
    [SerializeField] private NightManager _night;
    [SerializeField] private ScareDirector _director;
    [SerializeField] private DoorVoiceSystem _doorVoice;
    [Tooltip("Outgoing call made while the door voice is calling (phoning the real mother).")]
    [SerializeField] private PhoneCallData _checkCall;
    [Tooltip("Recorded ring (optional). Falls back to the synthesized ring.")]
    [SerializeField] private AudioClip _ringAsset;
    [Tooltip("Handset that lifts off the cradle while a call is going on (optional).")]
    [SerializeField] private Transform _handset;

    private AudioSource _ringSource;
    private AudioSource _voiceSource;
    private AudioClip _ringClip;
    private PhoneState _state = PhoneState.Idle;
    private PhoneCallData _current;
    private Coroutine _routine;
    private float _fearUntil;
    private Vector3 _handsetRest;
    private Quaternion _handsetRestRot;

    private bool _screenOn;

    /// <summary>True while the mobile phone screen is raised (Phone key).</summary>
    public bool ScreenOn => _screenOn || _state != PhoneState.Idle;
    public PhoneState State => _state;
    public bool Busy => _state == PhoneState.Ringing || _state == PhoneState.Talking;
    public PhoneCallData CurrentCall => _current;

    private void Awake()
    {
        _ringSource = MakeSource(2f, 28f, 0.9f);
        AudioRouting.Route(_ringSource, AudioRouting.Bus.Sfx);
        _voiceSource = MakeSource(1.5f, 14f, 1f);
        AudioRouting.Route(_voiceSource, AudioRouting.Bus.Voice);
        _ringClip = _ringAsset != null ? _ringAsset : ProceduralAudio.PhoneRing();
        if (_handset != null) { _handsetRest = _handset.localPosition; _handsetRestRot = _handset.localRotation; }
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

    private void OnEnable() { if (_input != null) _input.PhonePressed += OnPhoneKey; }
    private void OnDisable() { if (_input != null) _input.PhonePressed -= OnPhoneKey; }
    private void OnPhoneKey() => _screenOn = !_screenOn;

    private void Update()
    {
        if (_handset == null) return;
        bool lifted = _state == PhoneState.Talking;
        Vector3 pos = lifted ? _handsetRest + new Vector3(0f, 0.06f, 0f) : _handsetRest;
        Quaternion rot = lifted ? _handsetRestRot * Quaternion.Euler(0f, 0f, 14f) : _handsetRestRot;
        // A ringing phone rattles a little.
        if (_state == PhoneState.Ringing) pos += new Vector3(0f, Mathf.Abs(Mathf.Sin(Time.time * 55f)) * 0.004f, 0f);
        _handset.localPosition = Vector3.Lerp(_handset.localPosition, pos, 12f * Time.deltaTime);
        _handset.localRotation = Quaternion.Slerp(_handset.localRotation, rot, 12f * Time.deltaTime);
    }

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
                BeginCall(_current);
                break;
            case PhoneState.Talking:
                HangUp();
                break;
            default:
                if (CanDialCheck()) { _current = _checkCall; BeginCall(_checkCall); }
                break;
        }
    }

    private bool CanDialCheck() => _doorVoice != null && _doorVoice.EncounterActive && _checkCall != null && !GameFlags.Has(_checkCall.DoneFlag);

    // ---------- incoming ----------

    /// <summary>Start an incoming call (ignored while another call is going on).</summary>
    public void Ring(PhoneCallData call)
    {
        if (call == null) return;
        if (_state != PhoneState.Idle) { StartCoroutine(RingWhenFree(call, 0)); return; }
        _current = call;
        _state = PhoneState.Ringing;
        if (!GameFlags.Has("tut_phone") && _hud != null) { GameFlags.Set("tut_phone"); _hud.ShowSubtitle("#tut.phone", 7f); }
        _routine = StartCoroutine(RingRoutine(call, 0));
    }

    private IEnumerator RingRoutine(PhoneCallData call, int redial)
    {
        float t = 0f;
        while (t < call.RingSeconds && _state == PhoneState.Ringing)
        {
            _ringSource.PlayOneShot(_ringClip);
            float wait = _ringClip.length + 1.2f;
            while (wait > 0f && _state == PhoneState.Ringing) { wait -= Time.deltaTime; t += Time.deltaTime; yield return null; }
        }
        if (_state == PhoneState.Ringing)
        {
            _ringSource.Stop();
            _state = PhoneState.Idle;
            _current = null;
            if (_hud != null) _hud.ShowSubtitle(call.MissedText, 4f);
            PlaytestLog.Write("phone_missed", NightNumber(), NightSeconds(), call.Id);
            // A missed call is not lost: it rings again (twice at most) before it counts as missed.
            if (redial < MaxRedials) StartCoroutine(RingWhenFree(call, redial + 1, 35f));
            else GameFlags.Set("missed_" + call.Id);
        }
    }

    private const int MaxRedials = 2;

    private IEnumerator RingWhenFree(PhoneCallData call, int redial, float delay = 2f)
    {
        yield return new WaitForSeconds(delay);
        // Wait until the line is free; give up if the call was answered meanwhile.
        while (_state != PhoneState.Idle) yield return new WaitForSeconds(1f);
        if (!string.IsNullOrEmpty(call.DoneFlag) && GameFlags.Has(call.DoneFlag)) yield break;
        _current = call;
        _state = PhoneState.Ringing;
        _routine = StartCoroutine(RingRoutine(call, redial));
    }

    private void BeginCall(PhoneCallData call)
    {
        if (_routine != null) StopCoroutine(_routine);
        _current = call;
        _state = PhoneState.Talking;
        PlaytestLog.Write("phone_answered", NightNumber(), NightSeconds(), call.Id);
        if (call.FearOnAnswer > 0f && (call.IsFake || call == _checkCall)) Frighten(call.FearOnAnswer, call.FearSeconds);
        if (call.IsFake) GameFlags.Set("answered_fake_call");
        if (call.OnAnswer != null && _director != null) _director.Fire(call.OnAnswer);
        _routine = StartCoroutine(CallRoutine(call));
    }

    private void Frighten(float amount, float seconds)
    {
        if (_hands == null) return;
        _hands.FearTremble = Mathf.Max(_hands.FearTremble, amount);
        _fearUntil = Time.time + seconds;
        StartCoroutine(CalmLater(seconds));
    }

    private IEnumerator CalmLater(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (_hands != null && Time.time >= _fearUntil - 0.05f) _hands.FearTremble = 0f;
    }

    private void HangUp()
    {
        if (_routine != null) StopCoroutine(_routine);
        _voiceSource.Stop();
        _state = PhoneState.Idle;
        _current = null;
    }

    private IEnumerator CallRoutine(PhoneCallData call)
    {
        yield return new WaitForSeconds(0.6f);   // line connects
        for (int i = 0; i < call.Lines.Count; i++)
        {
            PhoneLine line = call.Lines[i];
            float seconds = line.Clip != null ? line.Clip.length : line.FallbackSeconds;
            string who = line.FromPlayer ? Loc.T("#speaker.you") : Loc.T(call.Caller);
            if (_hud != null) _hud.ShowSubtitle(who + ": " + Loc.T(line.Text), seconds, true);
            if (line.Clip != null) _voiceSource.PlayOneShot(line.Clip, 1f);
            yield return new WaitForSeconds(seconds + line.PauseAfter);
        }

        if (!string.IsNullOrEmpty(call.DoneFlag)) GameFlags.Set(call.DoneFlag);
        PlaytestLog.Write("phone_done", NightNumber(), NightSeconds(), call.Id);
        if (call == _checkCall && _hud != null) _hud.ShowSubtitle("#phone.check_hint", 6f);
        // Hearing a real, familiar voice steadies the player (the fake call does the opposite).
        if (!call.IsFake && call != _checkCall)
        {
            ColdSystem cold = FindAnyObjectByType<ColdSystem>();
            if (cold != null) cold.Comfort(0.2f);
        }
        _state = PhoneState.Idle;
        _current = null;
    }

    private int NightNumber() => _night != null && _night.CurrentNight != null ? _night.CurrentNight.NightNumber : 0;
    private float NightSeconds() => _night != null ? _night.NightSeconds : 0f;
}
