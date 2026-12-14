using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Plays the data-driven New Game opening cinematic (camera path, fades, localized cards, existing audio).
/// Runs only once on a fresh New Game (NightIndex == 0 and flag "intro_seen" not set) and can be skipped
/// at any time via Cancel (Esc / Gamepad B).
/// </summary>
public class IntroCinematicPlayer : MonoBehaviour
{
    public const string SeenFlag = "intro_seen";
    private const string LockOwner = "intro_cinematic";

    [SerializeField] private IntroSequenceData _sequence;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private TMP_Text _skipHintLabel;

    private AudioSource _ambienceSource;
    private AudioSource _sfxSource;
    private bool _skipRequested;
    private bool _playing;

    public bool IsPlaying => _playing;

    /// <summary>True only when starting a fresh New Game that has not yet seen the intro.</summary>
    public bool ShouldPlay()
    {
        return _sequence != null
            && _sequence.Beats != null
            && _sequence.Beats.Count > 0
            && SaveSystem.NightIndex == 0
            && !GameFlags.Has(SeenFlag);
    }

    private void Awake()
    {
        _ambienceSource = gameObject.AddComponent<AudioSource>();
        _ambienceSource.playOnAwake = false;
        _ambienceSource.loop = true;
        _ambienceSource.spatialBlend = 0f;
        AudioRouting.Route(_ambienceSource, AudioRouting.Bus.Ambience);

        _sfxSource = gameObject.AddComponent<AudioSource>();
        _sfxSource.playOnAwake = false;
        _sfxSource.loop = false;
        _sfxSource.spatialBlend = 0f;
        AudioRouting.Route(_sfxSource, AudioRouting.Bus.Voice);

        if (_skipHintLabel != null) _skipHintLabel.gameObject.SetActive(false);
    }

    public void RequestSkip()
    {
        if (_playing) _skipRequested = true;
    }

    /// <summary>Runs the cinematic coroutine and yields until finished or skipped.</summary>
    public IEnumerator Play()
    {
        if (!ShouldPlay() || _hud == null) yield break;

        _playing = true;
        _skipRequested = false;

        if (_input != null) _input.PushLock(LockOwner, RequestSkip);

        Camera cam = Camera.main;
        CinemachineBrain brain = cam != null ? cam.GetComponent<CinemachineBrain>() : null;
        Vector3 savedPos = cam != null ? cam.transform.position : Vector3.zero;
        Quaternion savedRot = cam != null ? cam.transform.rotation : Quaternion.identity;
        if (brain != null) brain.enabled = false;

        if (_skipHintLabel != null)
        {
            _skipHintLabel.text = Loc.T(_sequence.SkipHintKey);
            _skipHintLabel.gameObject.SetActive(true);
        }

        if (_sequence.AmbienceLoop != null)
        {
            _ambienceSource.clip = _sequence.AmbienceLoop;
            _ambienceSource.volume = _sequence.AmbienceVolume;
            _ambienceSource.Play();
        }

        PlaytestLog.Write("intro_start", 1, 0f);
        _hud.SetFade(1f);

        for (int i = 0; i < _sequence.Beats.Count && !_skipRequested; i++)
        {
            IntroBeat beat = _sequence.Beats[i];
            if (beat == null || beat.Duration <= 0.1f) continue;

            _hud.SetCard(beat.TitleKey ?? string.Empty, beat.BodyKey ?? string.Empty);
            if (!string.IsNullOrEmpty(beat.SubtitleKey))
                _hud.ShowSystemMessage(beat.SubtitleKey, Mathf.Max(2f, beat.Duration - 0.8f), true);

            if (beat.Clip != null)
            {
                _sfxSource.Stop();
                _sfxSource.PlayOneShot(beat.Clip, beat.Volume);
            }

            bool knocksPlayed = beat.ProceduralKnocks <= 0;
            float elapsed = 0f;
            while (elapsed < beat.Duration && !_skipRequested)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / beat.Duration);

                if (cam != null)
                {
                    float smooth = u * u * (3f - 2f * u);
                    Vector3 pos = Vector3.Lerp(beat.CameraStartPos, beat.CameraEndPos, smooth);
                    cam.transform.position = pos;
                    Vector3 dir = beat.LookTarget - pos;
                    if (dir.sqrMagnitude > 0.001f)
                        cam.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }

                if (!knocksPlayed && elapsed >= beat.KnockDelay)
                {
                    knocksPlayed = true;
                    AudioClip knock = ProceduralAudio.Knock(beat.ProceduralKnocks, 0.55f);
                    if (knock != null) _sfxSource.PlayOneShot(knock, beat.Volume);
                }

                // Fade curve: fade in from black, hold slightly dim for readability, fade out to black.
                float alpha = 0.22f;
                if (beat.FadeIn > 0.01f && elapsed < beat.FadeIn)
                    alpha = Mathf.Lerp(1f, 0.22f, elapsed / beat.FadeIn);
                else if (beat.FadeOut > 0.01f && elapsed > beat.Duration - beat.FadeOut)
                    alpha = Mathf.Lerp(0.22f, 1f, (elapsed - (beat.Duration - beat.FadeOut)) / beat.FadeOut);
                _hud.SetFade(alpha);

                yield return null;
            }
        }

        // Clean teardown
        _sfxSource.Stop();
        _ambienceSource.Stop();
        _hud.SetCard(string.Empty, string.Empty);
        _hud.SetFade(1f);

        if (_skipHintLabel != null) _skipHintLabel.gameObject.SetActive(false);

        if (cam != null)
        {
            cam.transform.position = savedPos;
            cam.transform.rotation = savedRot;
        }
        if (brain != null) brain.enabled = true;

        GameFlags.Set(SeenFlag);
        PlaytestLog.Write(_skipRequested ? "intro_skipped" : "intro_finished", 1, 0f);

        if (_input != null) _input.PopLock(LockOwner);
        _playing = false;
    }
}
