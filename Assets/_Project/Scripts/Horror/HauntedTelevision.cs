using System.Collections;
using UnityEngine;

/// <summary>
/// Hüsrev's old black-and-white television in the living room. Its plug lies pulled out on the floor, and after
/// the power is cut it has no current to run on at all, yet now and then it thunks on by itself, hisses, and shows
/// the night of 14 January 1985 through the snow (see TVFeedDirector): one episode per act, in order, the first
/// time the player is near it in that act; afterwards only short glimpses. The player can switch it off; it comes
/// back on later. It gives way to door voices, calls and hunts, and an episode counts as seen only if the player
/// stayed in the room for it; one that was cut short is tried again after a while.
/// </summary>
public class HauntedTelevision : MonoBehaviour, IInteractable
{
    private enum State { Off, On }

    [SerializeField] private TVFeedDirector _feed;
    [SerializeField] private Renderer _screen;
    [SerializeField] private Light _glow;
    [SerializeField] private AudioSource _hiss;
    [SerializeField] private AudioClip _powerOn;
    [SerializeField] private AudioClip _powerOff;
    [SerializeField] private HudMessages _hud;

    [Header("When it turns itself on")]
    [SerializeField, Tooltip("Seconds into an act before that act's episode may start.")]
    private float _actDelay = 35f;
    [SerializeField] private Vector2 _glimpseInterval = new Vector2(90f, 170f);
    [SerializeField, Tooltip("The player must be this close (the living room) for it to start.")]
    private float _range = 6.5f;
    [SerializeField, Tooltip("Acts in which it plays. The final questioning is left alone.")]
    private int _lastAct = 4;
    [SerializeField, Tooltip("Max seconds to wait for the player to look away before starting anyway.")]
    private float _waitForBack = 18f;
    [SerializeField, Tooltip("Seconds before an episode that was switched off or interrupted may start again.")]
    private Vector2 _retryInterval = new Vector2(60f, 90f);
    [SerializeField, Tooltip("The living room in world space. The player must be inside it, not just near through a wall.")]
    private Bounds _room = new Bounds(new Vector3(3.75f, 1.5f, 3.125f), new Vector3(7.5f, 4f, 6.25f));
    [SerializeField, Tooltip("Seconds the player may be out of the room (or in a menu) before a running picture gives up.")]
    private float _awayGrace = 4f;

    private static readonly int PowerId = Shader.PropertyToID("_Power");
    private static readonly int SignalId = Shader.PropertyToID("_Signal");
    private static readonly int TearId = Shader.PropertyToID("_Tear");
    private static readonly int RollId = Shader.PropertyToID("_Roll");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

    private State _state;
    private Material _mat;
    private Camera _cam;
    private PlayerInputReader _input;
    private DoorVoiceSystem _doorVoice;
    private PhoneSystem _phone;
    private InterrogationSystem _interrogation;
    private BehindYouDirector _behind;
    private Coroutine _show;
    private float _power;
    private float _glowBase;
    private float _hissBase;
    private float _nextGlimpse;
    private float _nextEpisode;
    private float _awayFor;
    private float _actStart;
    private float _readySince = -1f;
    private int _act;
    private float _check;

    public bool IsOn => _state == State.On;

    private void Start()
    {
        _cam = Camera.main;
        _input = FindAnyObjectByType<PlayerInputReader>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _interrogation = FindAnyObjectByType<InterrogationSystem>();
        _behind = FindAnyObjectByType<BehindYouDirector>();
        if (_hud == null) _hud = FindAnyObjectByType<HudMessages>();
        if (_screen != null)
        {
            _mat = _screen.material;
            if (_feed != null) _mat.SetTexture(MainTexId, _feed.Texture);
        }
        if (_glow != null) { _glowBase = _glow.intensity; _glow.enabled = false; }
        if (_hiss != null) { _hissBase = _hiss.volume; _hiss.Stop(); AudioRouting.Route(_hiss, AudioRouting.Bus.Sfx); }
        SetPower(0f);
        _act = NightEvents.CurrentAct;
        _actStart = Time.time;
        _nextGlimpse = Time.time + Random.Range(_glimpseInterval.x, _glimpseInterval.y);
    }

    private void OnDestroy()
    {
        if (_mat != null) Destroy(_mat);
    }

    public string GetPrompt() => Loc.T(IsOn ? "#ui.tv_off" : "#ui.tv_look");

    public void Interact(PlayerInteractor interactor)
    {
        if (IsOn)
        {
            CutShort();
        }
        else if (_hud != null)
        {
            _hud.ShowSubtitle(Loc.T("#tv.unplugged"), 4.5f);
        }
    }

    private void Update()
    {
        if (NightEvents.CurrentAct != _act)
        {
            _act = NightEvents.CurrentAct;
            _actStart = Time.time;
            if (IsOn) SwitchOff(false);
            _nextEpisode = 0f;   // a new act's episode does not wait for the old one's retry
        }

        if (IsOn)
        {
            _awayFor = Watching() ? 0f : _awayFor + Time.deltaTime;
            if (Interrupted() || _awayFor > _awayGrace) CutShort();
            else TickPicture();
        }

        _check -= Time.deltaTime;
        if (_check > 0f) return;
        _check = 0.5f;
        if (IsOn || _act > _lastAct || !Quiet()) { _readySince = -1f; return; }

        bool episodeDue = !GameFlags.Has(EpisodeFlag(_act)) && Time.time - _actStart >= _actDelay && Time.time >= _nextEpisode;
        bool glimpseDue = GameFlags.Has(EpisodeFlag(_act)) && Time.time >= _nextGlimpse;
        if (!episodeDue && !glimpseDue) { _readySince = -1f; return; }
        if (_readySince < 0f) _readySince = Time.time;

        // It is best heard first: wait until the player has their back to it, but not for ever.
        bool lookingAtIt = _cam != null && Vector3.Angle(_cam.transform.forward, transform.position - _cam.transform.position) < 55f;
        if (lookingAtIt && Time.time - _readySince < _waitForBack) return;
        _show = StartCoroutine(Show(_act, !episodeDue));
    }

    /// <summary>May it start now?</summary>
    private bool Quiet()
    {
        if (_feed == null || Interrupted() || !Watching()) return false;
        if (_behind != null && _behind.EncounterActive) return false;
        if (EncounterDirector.Busy) return false;   // does not start over an encounter; a running picture stays on
        return (_cam.transform.position - transform.position).sqrMagnitude < _range * _range;
    }

    /// <summary>Something that needs the player's full attention is happening: never start, and stop if running.</summary>
    private bool Interrupted() =>
        !NightEvents.IsRunning
        || NightManager.StagedScene
        || (_interrogation != null && _interrogation.IsActive)
        || (_doorVoice != null && _doorVoice.EncounterActive)
        || (_phone != null && _phone.Busy)
        || HuntDirector.IsHunting
        || Flashback1985Director.IsRunning
        || (_input != null && (_input.HasLock("door_death") || _input.HasLock("ending")));

    /// <summary>The player is in the living room and in control.</summary>
    private bool Watching()
    {
        if (_cam == null) _cam = Camera.main;
        if (_cam == null || (_input != null && !_input.GameplayEnabled)) return false;
        return _room.Contains(_cam.transform.position);
    }

    /// <summary>Ends the picture early. The episode stays unseen, but neither it nor a glimpse returns at once.</summary>
    private void CutShort()
    {
        SwitchOff(false);
        _nextEpisode = Time.time + Random.Range(_retryInterval.x, _retryInterval.y);
        _nextGlimpse = Time.time + Random.Range(_glimpseInterval.x, _glimpseInterval.y);
    }

    private static string EpisodeFlag(int act) => "tv_episode_" + act;

    private IEnumerator Show(int act, bool glimpse)
    {
        _state = State.On;
        _awayFor = 0f;
        Play(_powerOn, 0.9f);
        if (_glow != null) _glow.enabled = true;
        if (_hiss != null) { _hiss.volume = _hissBase * AudioRouting.GetBusVolume(AudioRouting.Bus.Sfx); _hiss.Play(); }

        // The feed starts first so the tube opens onto a live picture.
        _feed.Begin(act, glimpse);
        for (float t = 0f; t < 0.55f; t += Time.deltaTime)
        {
            SetPower(t / 0.55f);
            yield return null;
        }
        SetPower(1f);
        while (_feed.IsPlaying) yield return null;

        if (!glimpse) GameFlags.Set(EpisodeFlag(act));
        _nextGlimpse = Time.time + Random.Range(_glimpseInterval.x, _glimpseInterval.y);
        _show = null;
        SwitchOff(_feed.HardCut);
    }

    private void SwitchOff(bool hard)
    {
        if (_show != null) { StopCoroutine(_show); _show = null; }
        if (_feed != null) _feed.Stop();
        _state = State.Off;
        StartCoroutine(PowerDown(hard));
    }

    private IEnumerator PowerDown(bool hard)
    {
        Play(_powerOff, hard ? 1f : 0.75f);
        if (_hiss != null) _hiss.Stop();
        float seconds = hard ? 0.12f : 0.4f;
        float from = _power;
        for (float t = 0f; t < seconds && _state == State.Off; t += Time.deltaTime)
        {
            SetPower(Mathf.Lerp(from, 0f, t / seconds));
            if (_glow != null) _glow.intensity = _glowBase * _power * 0.6f;
            yield return null;
        }
        if (_state != State.Off) yield break;
        SetPower(0f);
        if (_glow != null) _glow.enabled = false;
        if (_feed != null) _feed.Park();
    }

    private void TickPicture()
    {
        if (_mat == null || _feed == null) return;
        float s = _feed.Signal;
        _mat.SetFloat(SignalId, s);
        _mat.SetFloat(TearId, _feed.Tear);
        _mat.SetFloat(RollId, _feed.Roll);
        if (_glow != null)
        {
            float flicker = 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 9f, 0.4f);
            _glow.intensity = _glowBase * _power * Mathf.Lerp(0.85f, 0.55f, s) * flicker;
        }
        if (_hiss != null) _hiss.volume = _hissBase * Mathf.Lerp(1f, 0.28f, s) * AudioRouting.GetBusVolume(AudioRouting.Bus.Sfx);
    }

    private void SetPower(float p)
    {
        _power = p;
        if (_mat != null) _mat.SetFloat(PowerId, p);
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip != null) AudioRouting.PlayOneShotAt(clip, transform.position, AudioRouting.Bus.Sfx, volume, 1.5f, 16f);
    }
}
