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
        _routine = StartCoroutine(Encounter());
    }

    private IEnumerator Encounter()
    {
        _voiceSource.PlayOneShot(ProceduralAudio.Knock(_data.KnockCount, 0.42f));
        yield return new WaitForSeconds(_data.KnockCount * 0.42f + 1.6f);

        foreach (DoorVoiceLine line in _data.Lines)
        {
            if (_state != State.Calling) yield break;
            // Subtitle follows the audible language: Turkish clip -> Turkish text, otherwise English.
            string text = (line.Clip != null && !string.IsNullOrEmpty(line.TextTr)) ? line.TextTr : line.TextEn;
            if (_hud != null) _hud.ShowSubtitle(_data.Speaker + ": " + text, line.Clip != null ? line.Clip.length : line.FallbackSeconds);
            if (line.Clip != null) _voiceSource.PlayOneShot(line.Clip);
            yield return new WaitForSeconds((line.Clip != null ? line.Clip.length : line.FallbackSeconds) + line.PauseAfter);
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
        if (_routine != null) StopCoroutine(_routine);
        _voiceSource.Stop();
        if (_hud != null) _hud.ShowSubtitle(_data.AnsweredSubtitle, 4f);
        StartCoroutine(Aftermath());
    }

    private IEnumerator Aftermath()
    {
        _voiceSource.PlayOneShot(ProceduralAudio.Knock(5, 0.28f));
        if (_hands != null) _hands.FearTremble = _data.FearOnAnswer;
        if (_data.OnAnswer != null && _director != null) _director.Fire(_data.OnAnswer);
        yield return new WaitForSeconds(_data.FearSeconds);
        if (_hands != null) _hands.FearTremble = 0f;
        _state = State.Resolved;
    }

    private void OnDoorTouched(Door door)
    {
        if (_state != State.Calling) return;
        // The player reached for the handle while the voice was still there.
        if (_routine != null) StopCoroutine(_routine);
        _voiceSource.Stop();
        _state = State.Resolved;
        _ending.Trigger(_data.EndingTitle, _data.EndingBody);
    }

    private void Resolve()
    {
        _state = State.Resolved;
        if (_hud != null) _hud.ShowSubtitle(_data.ResolvedSubtitle, 5f);
        if (_director != null) _director.PlayAt("Door_Front", null, ProceduralSound.Scratch, 0.5f);
    }
}
