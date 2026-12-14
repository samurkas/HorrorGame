using System.Collections;
using UnityEngine;

/// <summary>
/// The voice at the front door. Knocks, calls out in a loved one's voice, then waits.
/// Player options while it lasts:
///   E on the door  = open it       -> fatal ending (the folklore's core rule)
///   R (Answer)     = answer back   -> survives, but the hands shake and a follow-up scare plays
///   do nothing     = stay silent   -> the voice gives up and leaves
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

    private enum State { Idle, Calling, Resolved }
    private State _state = State.Idle;
    private DoorVoiceData _data;
    private Coroutine _routine;
    private bool _answered;

    public bool EncounterActive => _state == State.Calling;

    private void Awake() { AudioRouting.Route(_voiceSource, AudioRouting.Bus.Voice); }

    private void OnEnable()
    {
        _input.AnswerPressed += OnAnswer;
        if (_door != null) _door.InteractAttempted += OnDoorTouched;
    }

    private void OnDisable()
    {
        _input.AnswerPressed -= OnAnswer;
        if (_door != null) _door.InteractAttempted -= OnDoorTouched;
    }

    public void Begin(DoorVoiceData data)
    {
        if (_state == State.Calling) return;
        _data = data;
        _answered = false;
        _state = State.Calling;
        NightEvents.SetDoorEncounterState(true);
        _routine = StartCoroutine(Encounter());
    }

    private IEnumerator Encounter()
    {
        _voiceSource.PlayOneShot(ProceduralAudio.Knock(_data.KnockCount, 0.42f));
        yield return new WaitForSeconds(_data.KnockCount * 0.42f + 1.6f);

        // If the player answered an earlier night's door or the fake call, the creature remembers their voice.
        if ((GameFlags.Has("answered_door_any") || GameFlags.Has("answered_fake_call")) && _hud != null)
        {
            _hud.ShowSystemMessage("#sys.door_remembers", 4.5f, true);
            yield return new WaitForSeconds(3.2f);
        }

        foreach (DoorVoiceLine line in _data.Lines)
        {
            if (_state != State.Calling) yield break;
            AudioClip clip = line.ResolveClip(out string voiceLocale);
            float dur = clip != null ? clip.length : line.FallbackSeconds;
            if (_hud != null) _hud.ShowVoiceSubtitle(Loc.T(_data.Speaker) + ": " + Loc.T(line.Text), dur, voiceLocale, clip != null);
            if (clip != null) _voiceSource.PlayOneShot(clip);
            yield return new WaitForSeconds(dur + line.PauseAfter);
        }

        // Last line said: the player must now stay silent for the patience time.
        float waited = 0f;
        while (waited < _data.PatienceSeconds && _state == State.Calling)
        {
            waited += Time.deltaTime;
            yield return null;
        }
        if (_state == State.Calling) Resolve();
    }

    private void OnAnswer()
    {
        if (_state != State.Calling || _answered) return;
        _answered = true;
        int nightNum = NightEvents.CurrentNight != null ? NightEvents.CurrentNight.NightNumber : 0;
        GameFlags.Set("answered_door_any");
        if (nightNum > 0) GameFlags.Set("answered_door_n" + nightNum);
        PlaytestLog.Write("door_answered", nightNum, NightEvents.NightSeconds);
        if (_routine != null) StopCoroutine(_routine);
        _voiceSource.Stop();
        if (_hud != null) _hud.ShowSystemMessage(_data.AnsweredSubtitle, 4f, true);
        _routine = StartCoroutine(Aftermath());
    }

    private IEnumerator Aftermath()
    {
        const int angryKnocks = 5;
        const float knockInterval = 0.28f;
        float knockBeat = angryKnocks * knockInterval + 1.2f;

        _voiceSource.PlayOneShot(ProceduralAudio.Knock(angryKnocks, knockInterval));
        if (_hands != null) _hands.SetFearSource("door_voice", _data.FearOnAnswer);
        if (_data.OnAnswer != null && _director != null) _director.Fire(_data.OnAnswer);

        // End the active door encounter once the violent knocking stops, while letting fear linger.
        yield return new WaitForSeconds(Mathf.Min(knockBeat, _data.FearSeconds));
        _state = State.Resolved;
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
        _state = State.Resolved;
        NightEvents.SetDoorEncounterState(false, true);
        SteamService.Unlock("ENDING_DOOR");
        _ending.Trigger(_data.EndingTitle, _data.EndingBody);
    }

    private void Resolve()
    {
        _state = State.Resolved;
        int nightNum = NightEvents.CurrentNight != null ? NightEvents.CurrentNight.NightNumber : 0;
        if (nightNum > 0) GameFlags.Set("silent_door_n" + nightNum);
        NightEvents.SetDoorEncounterState(false, true);
        if (_hud != null) _hud.ShowSystemMessage(_data.ResolvedSubtitle, 5f, true);
        if (_director != null) _director.PlayAt("Door_Front", null, ProceduralSound.Scratch, 0.5f);
    }
}
