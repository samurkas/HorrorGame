using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tape recorder. Plays any cassettes the player has found so far (starting with unheard tapes,
/// or replaying all found tapes once heard). Sets individual played flags as well as the combined
/// done flag once all cassettes have been listened to.
/// </summary>
public class CassettePlayer : MonoBehaviour, IInteractable
{
    [SerializeField] private string[] _tapeFlags;
    [SerializeField] private AudioClip[] _clips;
    [Tooltip("Optional localized audio overrides aligned by index with _clips.")]
    [SerializeField] private LocalizedVoiceClip[] _localizedClips;
    [SerializeField] private string[] _subtitleKeys;
    [SerializeField] private string _doneFlag = "tapes_played";
    [SerializeField] private AudioSource _source;
    [SerializeField] private HudMessages _hud;
    [Header("Tape Mechanical SFX")]
    [SerializeField] private AudioClip _clickClip;
    [SerializeField] private AudioClip _hissLoopClip;

    private AudioSource _hissSource;
    private bool _playing;
    private readonly List<int> _queue = new List<int>();

    private void Awake()
    {
        if (_source != null) AudioRouting.Route(_source, AudioRouting.Bus.Voice);
        _hissSource = gameObject.AddComponent<AudioSource>();
        _hissSource.playOnAwake = false;
        _hissSource.loop = true;
        _hissSource.spatialBlend = 1f;
        _hissSource.minDistance = 1f;
        _hissSource.maxDistance = 8f;
        _hissSource.volume = 0.22f;
        AudioRouting.Route(_hissSource, AudioRouting.Bus.Sfx);
    }

    private void OnDisable()
    {
        if (_hissSource != null && _hissSource.isPlaying) _hissSource.Stop();
        _playing = false;
    }

    public string GetPrompt()
    {
        if (_playing) return string.Empty;
        int found = CountFound(out bool hasUnplayed);
        if (found == 0) return "#ui.play_tapes";
        return hasUnplayed ? "#ui.play_tapes" : "#ui.replay_tapes";
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (_playing) return;
        _queue.Clear();
        int count = _tapeFlags != null ? _tapeFlags.Length : 0;
        bool hasUnplayed = false;
        for (int i = 0; i < count; i++)
        {
            if (!GameFlags.Has(_tapeFlags[i])) continue;
            if (!GameFlags.Has(PlayedFlag(i))) hasUnplayed = true;
        }

        for (int i = 0; i < count; i++)
        {
            if (!GameFlags.Has(_tapeFlags[i])) continue;
            if (!hasUnplayed || !GameFlags.Has(PlayedFlag(i))) _queue.Add(i);
        }

        if (_queue.Count == 0)
        {
            if (_hud != null) _hud.ShowSystemMessage("#ui.need_tapes", 3.5f, true);
            return;
        }
        StartCoroutine(PlayQueue());
    }

    private int CountFound(out bool hasUnplayed)
    {
        int found = 0;
        hasUnplayed = false;
        if (_tapeFlags == null) return 0;
        for (int i = 0; i < _tapeFlags.Length; i++)
        {
            if (!GameFlags.Has(_tapeFlags[i])) continue;
            found++;
            if (!GameFlags.Has(PlayedFlag(i))) hasUnplayed = true;
        }
        return found;
    }

    private string PlayedFlag(int index) => _tapeFlags[index] + "_played";

    private IEnumerator PlayQueue()
    {
        _playing = true;
        if (_clickClip != null && _source != null) _source.PlayOneShot(_clickClip, 0.85f);
        if (_hissSource != null && _hissLoopClip != null)
        {
            _hissSource.clip = _hissLoopClip;
            _hissSource.Play();
        }
        yield return new WaitForSeconds(0.32f);

        TensionDirector td = FindAnyObjectByType<TensionDirector>();
        for (int q = 0; q < _queue.Count; q++)
        {
            int i = _queue[q];
            AudioClip baseClip = (_clips != null && i < _clips.Length) ? _clips[i] : null;
            LocalizedVoiceClip locClip = (_localizedClips != null && i < _localizedClips.Length) ? _localizedClips[i] : null;
            AudioClip clip = LocalizedAudio.Resolve(baseClip, locClip, out string voiceLocale);
            float duration = clip != null ? clip.length : 4f;
            string subKey = (_subtitleKeys != null && i < _subtitleKeys.Length) ? _subtitleKeys[i] : string.Empty;

            if (td != null) td.AddFright(0.16f);
            if (_hud != null && !string.IsNullOrEmpty(subKey)) _hud.ShowVoiceSubtitle(subKey, duration, voiceLocale, clip != null);
            if (_source != null && clip != null) _source.PlayOneShot(clip);
            yield return new WaitForSeconds(duration + 0.8f);
            GameFlags.Set(PlayedFlag(i));
        }

        if (_hissSource != null && _hissSource.isPlaying) _hissSource.Stop();
        if (_clickClip != null && _source != null) _source.PlayOneShot(_clickClip, 0.65f);

        if (AllTapesPlayed())
        {
            GameFlags.Set(_doneFlag);
            SteamService.Unlock("ALL_TAPES");
        }
        _playing = false;
    }

    private bool AllTapesPlayed()
    {
        if (_tapeFlags == null || _tapeFlags.Length == 0) return false;
        for (int i = 0; i < _tapeFlags.Length; i++)
            if (!GameFlags.Has(PlayedFlag(i))) return false;
        return true;
    }
}
