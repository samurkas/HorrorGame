using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The voice at the front door. Knocks, calls out, then waits.
/// Player options while it lasts:
///   E on the door  = open it       -> fatal ending, whoever knocked (the folklore's core rule)
///   R (Answer)     = answer back   -> an imitation: the hands shake, the fire sinks and a follow-up scare plays;
///                                     a living caller (DoorCaller.Living): they say what they came to say and go
///   do nothing     = stay silent   -> the caller gives up and leaves
/// </summary>
public class DoorVoiceSystem : MonoBehaviour
{
    [SerializeField] private Door _door;
    [SerializeField] private AudioSource _voiceSource;      // 3D source at the door
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private ScareDirector _director;
    [SerializeField] private EndingController _ending;
    [SerializeField] private HandsRig _hands;
    [SerializeField, Tooltip("Plays the door-opened death before the ending card. Found in the scene if left empty.")]
    private DoorDeathSequence _death;
    [Header("Organic Audio")]
    [SerializeField] private AudioClip _knockClip;
    [SerializeField] private AudioClip _angryKnockClip;
    [SerializeField] private AudioClip _scratchClip;

    private enum State { Idle, Calling, Resolved }
    private State _state = State.Idle;
    private DoorVoiceData _data;
    private Coroutine _routine;
    private bool _answered;
    private AmbientAudio _ambient;

    public bool EncounterActive => _state == State.Calling;

    /// <summary>The player has answered a borrowed voice tonight, at the door or on the phone: it knows theirs.</summary>
    public static bool ImitationKnowsVoice => GameFlags.Has("answered_door_any") || GameFlags.Has("answered_fake_call");

    private void SetState(State state)
    {
        bool wasCalling = _state == State.Calling;
        bool calling = state == State.Calling;
        _state = state;
        if (_door != null) _door.HandDrawsBolt = calling;
        if (calling != wasCalling)
        {
            if (calling && _ambient == null) _ambient = FindAnyObjectByType<AmbientAudio>();
            if (_ambient != null) _ambient.SetWindDuck(calling, 3f);
        }
    }

    private void Awake()
    {
        // Use a dedicated AudioSource for Voice so ScareDirector's Door_Front SFX source never races on AudioRouting bus.
        if (_voiceSource != null && _voiceSource.GetComponent<Door>() == null)
        {
            // A new AudioSource starts with playOnAwake on. On this anchor (an SFX source plus the
            // behind-the-door low-pass filter) Unity then tries to play it without a clip and logs
            // "Only custom filters can be played" on every load. Adding it while the anchor is inactive
            // lets playOnAwake be switched off first. Only for a plain anchor: toggling an object that
            // carries scripts would run their OnDisable/OnEnable.
            GameObject host = _voiceSource.gameObject;
            bool toggle = host.activeSelf && host.GetComponent<MonoBehaviour>() == null;
            if (toggle) host.SetActive(false);
            AudioSource dedicated = host.AddComponent<AudioSource>();
            dedicated.playOnAwake = false;
            dedicated.spatialBlend = _voiceSource.spatialBlend;
            dedicated.minDistance = _voiceSource.minDistance;
            dedicated.maxDistance = _voiceSource.maxDistance;
            dedicated.rolloffMode = _voiceSource.rolloffMode;
            if (toggle) host.SetActive(true);
            _voiceSource = dedicated;
        }
        AudioRouting.Route(_voiceSource, AudioRouting.Bus.Voice);
    }

    private void Start() => _ambient = FindAnyObjectByType<AmbientAudio>();

    private void OnEnable()
    {
        if (_input != null) _input.AnswerPressed += OnAnswer;
        if (_door != null) _door.InteractAttempted += OnDoorTouched;
    }

    private void OnDisable()
    {
        if (_input != null) _input.AnswerPressed -= OnAnswer;
        if (_door != null) _door.InteractAttempted -= OnDoorTouched;
        if (_routine != null) { StopCoroutine(_routine); _routine = null; }
        if (_voiceSource != null) _voiceSource.Stop();
        if (_hands != null) _hands.SetFearSource("door_voice", 0f);
        if (_state == State.Calling)
        {
            SetState(State.Idle);
            NightEvents.SetDoorEncounterState(false, false);
        }
    }

    public void Begin(DoorVoiceData data)
    {
        if (data == null || _state == State.Calling) return;
        if (_routine != null) { StopCoroutine(_routine); _routine = null; }
        if (_hands != null) _hands.SetFearSource("door_voice", 0f);   // the last visit's fear may still have been fading
        _data = data;
        _answered = false;
        SetState(State.Calling);
        NightEvents.SetDoorEncounterState(true);
        _routine = StartCoroutine(Encounter());
    }

    private const string AnsweredPrefix = "answered_door_";

    // The end of this visit's flags. The two oldest voices keep the names they had when every act was a night: n1, n7.
    private string SaveTag()
    {
        if (_data == null) return "n1";
        if (!string.IsNullOrEmpty(_data.VisitId)) return _data.VisitId;
        if (_data.name.IndexOf("N07", System.StringComparison.OrdinalIgnoreCase) >= 0
            || _data.name.IndexOf("Grandfather", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return "n7";
        return "n" + (NightEvents.CurrentNight != null ? NightEvents.CurrentNight.NightNumber : 1);
    }

    private IEnumerator Encounter()
    {
        yield return Knock();
        yield return new WaitForSeconds(1.6f);
        if (!NightEvents.IsRunning || _state != State.Calling) { CancelSilent(); yield break; }

        // If the player answered an earlier night's door or the fake call, the creature remembers their voice:
        // it holds a longer silence after the knock. Nothing is written on screen.
        if (_data.Caller == DoorCaller.Imitation && ImitationKnowsVoice)
        {
            yield return new WaitForSeconds(3.2f);
            if (!NightEvents.IsRunning || _state != State.Calling) { CancelSilent(); yield break; }
        }

        foreach (DoorVoiceLine line in _data.Lines)
        {
            if (_state != State.Calling || !NightEvents.IsRunning) { CancelSilent(); yield break; }
            if (line.Applies) yield return Say(line);
        }

        // Last line said: the player must now stay silent for the patience time.
        float waited = 0f;
        while (waited < _data.PatienceSeconds && _state == State.Calling && NightEvents.IsRunning)
        {
            waited += Time.deltaTime;
            yield return null;
        }
        if (!NightEvents.IsRunning) { CancelSilent(); yield break; }
        if (_state != State.Calling) yield break;
        if (_data.Caller == DoorCaller.Living)
        {
            // Too late to answer now: they have made up their mind.
            _answered = true;
            yield return TakeLeave(_data.SilentLines, "silent_door_");
        }
        else Resolve();
    }

    private IEnumerator Say(DoorVoiceLine line)
    {
        AudioClip clip = line.ResolveClip(out string voiceLocale);
        float dur = clip != null ? clip.length : line.FallbackSeconds;
        if (_hud != null) _hud.ShowVoiceSubtitle(Loc.T(_data.Speaker) + ": " + Loc.T(line.Text), dur, voiceLocale, clip != null);
        if (clip != null && _voiceSource != null) _voiceSource.PlayOneShot(clip);
        yield return new WaitForSeconds(dur + line.PauseAfter);
    }

    // An imitation always knocks with the same recording, evenly. A caller with a knock of their own has a hand, and habits.
    private IEnumerator Knock()
    {
        Vector3 at = _voiceSource != null ? _voiceSource.transform.position : transform.position;
        if (!_data.HasOwnKnock)
        {
            AudioClip clip = _knockClip != null ? _knockClip : ProceduralAudio.Knock(_data.KnockCount, 0.42f);
            AudioRouting.PlayOneShotAt(clip, at, AudioRouting.Bus.Sfx, 1f, 1.5f, 32f);
            if (_door != null) _door.Rattle(0.65f);
            HapticsService.Knocks(_data.KnockCount, 0.42f, 0.45f);
            yield return new WaitForSeconds(_data.KnockCount * 0.42f);
            yield break;
        }

        at += Vector3.down * _data.KnockLower;
        AudioClip single = ProceduralAudio.Knock(1, 0.42f);
        for (int i = 0; i <= _data.KnockGaps.Count; i++)
        {
            if (i > 0) yield return new WaitForSeconds(_data.KnockGaps[i - 1]);
            AudioRouting.PlayOneShotAt(single, at, AudioRouting.Bus.Sfx, _data.KnockVolume, 1.5f, 32f);
            HapticsService.Knocks(1, 0.1f, 0.45f * _data.KnockVolume);
        }
        yield return new WaitForSeconds(0.42f);
    }

    // Whoever means no harm goes without a scratch or a blow: some last words, and steps in the snow.
    private IEnumerator TakeLeave(IReadOnlyList<DoorVoiceLine> lines, string flagPrefix)
    {
        if (_data.KnocksBack && flagPrefix == AnsweredPrefix)
        {
            yield return new WaitForSeconds(1.3f);
            if (!NightEvents.IsRunning || _state != State.Calling) { CancelSilent(); yield break; }
            yield return Knock();
        }
        foreach (DoorVoiceLine line in lines)
        {
            if (!NightEvents.IsRunning || _state != State.Calling) { CancelSilent(); yield break; }
            if (line.Applies) yield return Say(line);
        }
        if (!NightEvents.IsRunning || _state != State.Calling) { CancelSilent(); yield break; }
        // Only a visit heard to its end counts. Cut short by a quit it comes again, with what it brings.
        if (!string.IsNullOrEmpty(_data.VisitId)) GameFlags.Set(flagPrefix + _data.VisitId);
        SetState(State.Resolved);
        NightEvents.SetDoorEncounterState(false, true);
        _routine = null;
    }

    private void CancelSilent()
    {
        if (_state == State.Calling)
        {
            SetState(State.Idle);
            NightEvents.SetDoorEncounterState(false, false);
        }
        if (_voiceSource != null) _voiceSource.Stop();
        _routine = null;
    }

    private void OnAnswer()
    {
        if (_state != State.Calling || _answered || _data == null) return;
        _answered = true;
        PlaytestLog.Write("door_answered", NightEvents.CurrentAct, NightEvents.NightSeconds, _data.name);
        if (_routine != null) StopCoroutine(_routine);
        if (_voiceSource != null) _voiceSource.Stop();
        if (_hud != null) _hud.ClearSubtitle();   // the voice stops mid-line; its words go with it
        if (_data.Caller == DoorCaller.Living)
        {
            _routine = StartCoroutine(TakeLeave(_data.AnsweredLines, AnsweredPrefix));
            return;
        }
        GameFlags.Set("answered_door_any");
        GameFlags.Set(AnsweredPrefix + SaveTag());
        _routine = StartCoroutine(Aftermath());
    }

    private IEnumerator Aftermath()
    {
        const int angryKnocks = 5;
        const float knockInterval = 0.28f;
        float knockBeat = angryKnocks * knockInterval + 1.2f;

        AudioClip angry = _angryKnockClip != null ? _angryKnockClip : ProceduralAudio.Knock(angryKnocks, knockInterval);
        // Knocks are not a voice: they follow the effects volume.
        AudioRouting.PlayOneShotAt(angry, _voiceSource.transform.position, AudioRouting.Bus.Sfx, _voiceSource.volume, _voiceSource.minDistance, _voiceSource.maxDistance);
        HapticsService.Knocks(angryKnocks, knockInterval, 0.9f);
        if (_door != null) _door.Rattle(1.55f);
        if (_hands != null) _hands.SetFearSource("door_voice", _data.FearOnAnswer);
        Stove stove = FindAnyObjectByType<Stove>();
        if (stove != null) stove.DrainFuel(0.24f);
        TensionDirector td = FindAnyObjectByType<TensionDirector>();
        if (td != null) td.AddFright(0.55f);
        if (_data.OnAnswer != null && _director != null) _director.Fire(_data.OnAnswer);

        // End the active door encounter once the violent knocking stops, while letting fear linger.
        yield return new WaitForSeconds(Mathf.Min(knockBeat, _data.FearSeconds));
        SetState(State.Resolved);
        NightEvents.SetDoorEncounterState(false, true);

        float remainingFear = _data.FearSeconds - knockBeat;
        if (remainingFear > 0f) yield return new WaitForSeconds(remainingFear);
        if (_hands != null) _hands.SetFearSource("door_voice", 0f);
    }

    private void OnDoorTouched(Door door)
    {
        if (_state != State.Calling) return;
        // The player reached for the handle while the voice was still there.
        if (_routine != null) StopCoroutine(_routine);
        _voiceSource.Stop();
        if (_hands != null) _hands.SetFearSource("door_voice", 0f);
        SetState(State.Resolved);
        NightEvents.SetDoorEncounterState(false, true);
        // The night is over from here: no call, hunt or scare may start over the death in the doorway.
        NightEvents.SetRunning(false);
        if (_director != null) _director.Stop();
        SteamService.Unlock("ENDING_DOOR");
        string title = _data.EndingTitle, body = _data.EndingBody;
        if (_death == null) _death = FindAnyObjectByType<DoorDeathSequence>();
        if (_death != null) _death.Play(door, () => _ending.Trigger(title, body));
        else _ending.Trigger(title, body);
    }

    private void Resolve()
    {
        SetState(State.Resolved);
        GameFlags.Set("silent_door_" + SaveTag());
        NightEvents.SetDoorEncounterState(false, true);
        if (_director != null) _director.PlayAt("Door_Front", _scratchClip, ProceduralSound.Scratch, 0.55f);
    }
}
