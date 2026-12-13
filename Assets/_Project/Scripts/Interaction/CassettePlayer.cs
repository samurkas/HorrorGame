using System.Collections;
using UnityEngine;

/// <summary>
/// Tape recorder. Needs all tape flags (found cassettes); then plays the tapes in order with subtitles
/// and sets the done flag. Tapes are found as ordinary notes that set tape_N flags.
/// </summary>
public class CassettePlayer : MonoBehaviour, IInteractable
{
    [SerializeField] private string[] _tapeFlags;
    [SerializeField] private AudioClip[] _clips;
    [SerializeField] private string[] _subtitleKeys;
    [SerializeField] private string _doneFlag = "tapes_played";
    [SerializeField] private AudioSource _source;
    [SerializeField] private HudMessages _hud;

    private bool _playing;

    public string GetPrompt() => _playing ? string.Empty : "#ui.play_tapes";

    public void Interact(PlayerInteractor interactor)
    {
        if (_playing) return;
        int found = 0;
        for (int i = 0; i < _tapeFlags.Length; i++) if (GameFlags.Has(_tapeFlags[i])) found++;
        if (found < _tapeFlags.Length) { if (_hud != null) _hud.ShowSubtitle("#ui.need_tapes", 3.5f, true); return; }
        StartCoroutine(PlayAll());
    }

    private IEnumerator PlayAll()
    {
        _playing = true;
        for (int i = 0; i < _clips.Length; i++)
        {
            if (_hud != null) _hud.ShowSubtitle(_subtitleKeys[i], _clips[i].length, true);
            _source.PlayOneShot(_clips[i]);
            yield return new WaitForSeconds(_clips[i].length + 0.8f);
        }
        GameFlags.Set(_doneFlag);
        _playing = false;
    }
}
