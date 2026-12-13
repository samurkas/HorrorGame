using System.Collections;
using UnityEngine;

public enum PhoneState { Idle, Ringing, Talking }

/// <summary>
/// Deniz's mobile phone. Signal depends on where the player stands (PhoneSignalZone), the storm and the
/// night. Incoming calls ring (RingPhone scare action) and play their lines only while the signal is
/// good enough; if it stays bad the call drops and can be resumed with the Phone key from a better
/// spot. While the voice at the door is calling, the Phone key phones the mother instead (the check call).
/// </summary>
public class PhoneSystem : MonoBehaviour
{
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private HandsRig _hands;
    [SerializeField] private NightManager _night;
    [SerializeField] private ScareDirector _director;
    [SerializeField] private DoorVoiceSystem _doorVoice;
    [SerializeField] private Transform _player;
    [Tooltip("Outgoing call made while the door voice is calling (phoning the real mother).")]
    [SerializeField] private PhoneCallData _checkCall;

    private PhoneSignalZone[] _zones;
    private AudioSource _ringSource;
    private AudioSource _staticSource;
    private AudioClip _ringClip;
    private float _signal;
    private float _staticVolume;
    private bool _raised;
    private PhoneState _state = PhoneState.Idle;
    private PhoneCallData _current;
    private PhoneCallData _resume;
    private int _resumeLine;
    private Coroutine _routine;
    private float _fearUntil;

    public PhoneState State => _state;
    public bool Busy => _state == PhoneState.Ringing || _state == PhoneState.Talking;
    public bool IsRaised => _raised || _state != PhoneState.Idle;
    public float Signal => _signal;
    public PhoneCallData CurrentCall => _current;
    /// <summary>Call that dropped and can be resumed with the Phone key (null when none).</summary>
    public PhoneCallData ResumableCall => _resume;

    /// <summary>Signal bars 0..4.</summary>
    public int Bars => _signal < 0.05f ? 0 : Mathf.Clamp(Mathf.CeilToInt(_signal * 4f), 1, 4);

    private void Awake()
    {
        _ringSource = gameObject.AddComponent<AudioSource>();
        _ringSource.playOnAwake = false;
        _ringSource.spatialBlend = 0f;
        _ringSource.volume = 0.55f;
        _staticSource = gameObject.AddComponent<AudioSource>();
        _staticSource.playOnAwake = false;
        _staticSource.loop = true;
        _staticSource.spatialBlend = 0f;
        _staticSource.volume = 0f;
        _staticSource.clip = ProceduralAudio.StaticNoise();
        _ringClip = ProceduralAudio.PhoneRing();
    }

    private void Start() => _zones = FindObjectsByType<PhoneSignalZone>(FindObjectsInactive.Exclude);

    private void OnEnable() => _input.PhonePressed += OnPhonePressed;
    private void OnDisable() => _input.PhonePressed -= OnPhonePressed;

    private void Update()
    {
        UpdateSignal();
        bool wantStatic = _state == PhoneState.Talking || _state == PhoneState.Ringing;
        float target = wantStatic ? Mathf.Clamp01(1f - _signal) * 0.4f : 0f;
        _staticVolume = Mathf.MoveTowards(_staticVolume, target, 1.2f * Time.deltaTime);
        _staticSource.volume = _staticVolume;
        if (_staticVolume > 0.01f && !_staticSource.isPlaying) _staticSource.Play();
        else if (_staticVolume <= 0.01f && _staticSource.isPlaying) _staticSource.Stop();
    }

    private void UpdateSignal()
    {
        float best = 0f;
        if (_zones != null && _player != null)
            for (int i = 0; i < _zones.Length; i++) best = Mathf.Max(best, _zones[i].StrengthAt(_player.position));

        NightData night = _night != null ? _night.CurrentNight : null;
        float storm = night != null ? Mathf.Lerp(night.StormStart, night.StormEnd, _night.NightProgress) : 0.3f;
        float scale = night != null ? night.PhoneSignal : 1f;
        float jitter = (Mathf.PerlinNoise(7.3f, Time.time * 0.6f) - 0.5f) * 0.3f * storm;
        float target = Mathf.Clamp01(best * (1f - 0.35f * storm) * scale + (best > 0f ? jitter : 0f));
        _signal = Mathf.MoveTowards(_signal, target, 0.8f * Time.deltaTime);
    }

    // ---------- incoming ----------

    /// <summary>Start an incoming call (ignored while another call is going on).</summary>
    public void Ring(PhoneCallData call)
    {
        if (call == null || _state != PhoneState.Idle) return;
        _current = call;
        _resume = null;
        _state = PhoneState.Ringing;
        if (!GameFlags.Has("tut_phone") && _hud != null) { GameFlags.Set("tut_phone"); _hud.ShowSubtitle("#tut.phone", 7f); }
        _routine = StartCoroutine(RingRoutine(call));
    }

    private IEnumerator RingRoutine(PhoneCallData call)
    {
        float t = 0f;
        while (t < call.RingSeconds && _state == PhoneState.Ringing)
        {
            _ringSource.PlayOneShot(_ringClip);
            if (_hands != null) _hands.FearTremble = Mathf.Max(_hands.FearTremble, 0.15f);
            float wait = 2.7f;
            while (wait > 0f && _state == PhoneState.Ringing) { wait -= Time.deltaTime; t += Time.deltaTime; yield return null; }
        }
        if (_state == PhoneState.Ringing)
        {
            _state = PhoneState.Idle;
            _current = null;
            GameFlags.Set("missed_" + call.Id);
            if (_hud != null) _hud.ShowSubtitle(call.MissedText, 4f);
            PlaytestLog.Write("phone_missed", NightNumber(), NightSeconds(), call.Id);
        }
        if (_hands != null && Time.time >= _fearUntil) _hands.FearTremble = 0f;
    }

    private void OnPhonePressed()
    {
        switch (_state)
        {
            case PhoneState.Ringing:
                _ringSource.Stop();
                BeginCall(_current, 0);
                break;
            case PhoneState.Talking:
                HangUp();
                break;
            case PhoneState.Idle:
                if (_doorVoice != null && _doorVoice.EncounterActive && _checkCall != null) { TryOutgoing(_checkCall, 0); break; }
                if (_resume != null) { TryOutgoing(_resume, _resumeLine); break; }
                _raised = !_raised;
                break;
        }
    }

    private void TryOutgoing(PhoneCallData call, int fromLine)
    {
        if (_signal < call.MinSignal)
        {
            _raised = true;
            if (_hud != null) _hud.ShowSubtitle("#phone.nosignal", 3f);
            return;
        }
        _current = call;
        BeginCall(call, fromLine);
    }

    private void BeginCall(PhoneCallData call, int fromLine)
    {
        if (_routine != null) StopCoroutine(_routine);
        _current = call;
        _resume = null;
        _state = PhoneState.Talking;
        _raised = true;
        if (fromLine == 0)
        {
            PlaytestLog.Write("phone_answered", NightNumber(), NightSeconds(), call.Id);
            if (call.FearOnAnswer > 0f && (call.IsFake || call == _checkCall)) Frighten(call.FearOnAnswer, call.FearSeconds);
            if (call.IsFake) GameFlags.Set("answered_fake_call");
            if (call.OnAnswer != null && _director != null) _director.Fire(call.OnAnswer);
        }
        _routine = StartCoroutine(CallRoutine(call, fromLine));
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
        if (_current != null && _current != _checkCall) { _resume = _current; _resumeLine = Mathf.Max(0, _resumeLine); }
        _state = PhoneState.Idle;
        _current = null;
        _raised = false;
    }

    private IEnumerator CallRoutine(PhoneCallData call, int start)
    {
        for (int i = start; i < call.Lines.Count; i++)
        {
            _resumeLine = i;
            // Wait for a usable signal; static only until then.
            float bad = 0f;
            while (_signal < call.MinSignal)
            {
                bad += Time.deltaTime;
                if (bad > call.DropSeconds) { Drop(call, i); yield break; }
                yield return null;
            }

            PhoneLine line = call.Lines[i];
            float seconds = line.Clip != null ? line.Clip.length : line.FallbackSeconds;
            string who = line.FromPlayer ? Loc.T("#speaker.you") : Loc.T(call.Caller);
            if (_hud != null) _hud.ShowSubtitle(who + ": " + Loc.T(line.Text), seconds);
            if (line.Clip != null) _ringSource.PlayOneShot(line.Clip, 0.9f);

            float elapsed = 0f, lost = 0f;
            while (elapsed < seconds + line.PauseAfter)
            {
                elapsed += Time.deltaTime;
                lost = _signal < call.MinSignal * 0.7f ? lost + Time.deltaTime : 0f;
                if (lost > 1.5f) { _ringSource.Stop(); Drop(call, i); yield break; }
                yield return null;
            }
        }

        if (!string.IsNullOrEmpty(call.DoneFlag)) GameFlags.Set(call.DoneFlag);
        PlaytestLog.Write("phone_done", NightNumber(), NightSeconds(), call.Id);
        if (call == _checkCall && _hud != null) _hud.ShowSubtitle("#phone.check_hint", 6f);
        _state = PhoneState.Idle;
        _current = null;
        _resume = null;
        _raised = false;
    }

    private void Drop(PhoneCallData call, int atLine)
    {
        _state = PhoneState.Idle;
        _raised = true;
        StartCoroutine(LowerLater(5f));
        _resume = call == _checkCall ? null : call;
        _resumeLine = atLine;
        _current = null;
        if (_hud != null) _hud.ShowSubtitle("#phone.dropped", 4f);
        PlaytestLog.Write("phone_dropped", NightNumber(), NightSeconds(), call.Id);
    }

    private IEnumerator LowerLater(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (_state == PhoneState.Idle) _raised = false;
    }

    private int NightNumber() => _night != null && _night.CurrentNight != null ? _night.CurrentNight.NightNumber : 0;
    private float NightSeconds() => _night != null ? _night.NightSeconds : 0f;
}
