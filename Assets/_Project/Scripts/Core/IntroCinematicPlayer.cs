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
            _ambienceSource.volume = _sequence.AmbienceVolume * AudioRouting.GetBusVolume(AudioRouting.Bus.Ambience);
            _ambienceSource.Play();
        }

        PlaytestLog.Write("intro_start", 1, 0f);
        _hud.SetFade(1f);

        // Locate optional 3D prologue vignettes (hidden automatically when intro ends or is skipped)
        GameObject funeralGroup = FindSceneObject("Intro_FuneralMourners");
        GameObject cribGroup = FindSceneObject("Intro_CribSet");
        GameObject cribShadow = FindSceneObject("Intro_ShadowFigure");
        GameObject mirrorGhost = FindSceneObject("MirrorApparition");
        Vector3 cribShadowBasePos = cribShadow != null ? cribShadow.transform.localPosition : Vector3.zero;

        if (funeralGroup != null) funeralGroup.SetActive(false);
        if (cribGroup != null) cribGroup.SetActive(false);
        if (cribShadow != null) cribShadow.SetActive(false);

        for (int i = 0; i < _sequence.Beats.Count && !_skipRequested; i++)
        {
            IntroBeat beat = _sequence.Beats[i];
            if (beat == null || beat.Duration <= 0.1f) continue;

            // Activate only the 3D prop vignette belonging to this beat
            if (funeralGroup != null) funeralGroup.SetActive(beat.ActivateGroupName == "Intro_FuneralMourners");
            if (cribGroup != null) cribGroup.SetActive(beat.ActivateGroupName == "Intro_CribSet");
            if (cribShadow != null)
            {
                cribShadow.SetActive(beat.RevealCribShadow);
                if (beat.RevealCribShadow)
                    cribShadow.transform.localPosition = cribShadowBasePos + new Vector3(0f, -0.55f, 0.35f);
            }
            if (mirrorGhost != null) mirrorGhost.SetActive(false);

            _hud.SetCard(beat.TitleKey ?? string.Empty, beat.BodyKey ?? string.Empty);
            if (!string.IsNullOrEmpty(beat.SubtitleKey))
                _hud.ShowSystemMessage(beat.SubtitleKey, Mathf.Max(2f, beat.Duration - 0.8f), true);

            if (beat.Clip != null)
            {
                _sfxSource.Stop();
                _sfxSource.PlayOneShot(beat.Clip, beat.Volume);
            }

            bool knocksPlayed = beat.ProceduralKnocks <= 0;
            bool secondaryPlayed = beat.SecondaryClip == null;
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

                // Looming Karakoncolos shadow slowly rises behind the rocking baby cradle
                if (beat.RevealCribShadow && cribShadow != null)
                {
                    float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 0.78f, u));
                    cribShadow.transform.localPosition = Vector3.Lerp(
                        cribShadowBasePos + new Vector3(0f, -0.55f, 0.35f),
                        cribShadowBasePos,
                        rise);
                }

                // Flash ghostly apparition inside the cracked corridor mirror right when the glass cracks!
                if (beat.FlashMirrorGhost && mirrorGhost != null)
                {
                    bool flashOn = elapsed >= beat.SecondaryDelay + 0.15f && elapsed <= beat.SecondaryDelay + 0.85f;
                    if (mirrorGhost.activeSelf != flashOn) mirrorGhost.SetActive(flashOn);
                }

                if (!secondaryPlayed && elapsed >= beat.SecondaryDelay)
                {
                    secondaryPlayed = true;
                    _sfxSource.PlayOneShot(beat.SecondaryClip, Mathf.Clamp01(beat.Volume * 1.05f));
                }

                if (!knocksPlayed && elapsed >= beat.KnockDelay)
                {
                    knocksPlayed = true;
                    AudioClip knock = ProceduralAudio.Knock(beat.ProceduralKnocks, 0.55f);
                    if (knock != null) _sfxSource.PlayOneShot(knock, beat.Volume);
                }

                // Fade curve: fade in from black, keep dim subtle veil (0.14) so 3D scenes stay clearly visible, fade out to black.
                float alpha = 0.14f;
                if (beat.FadeIn > 0.01f && elapsed < beat.FadeIn)
                    alpha = Mathf.Lerp(1f, 0.14f, elapsed / beat.FadeIn);
                else if (beat.FadeOut > 0.01f && elapsed > beat.Duration - beat.FadeOut)
                    alpha = Mathf.Lerp(0.14f, 1f, (elapsed - (beat.Duration - beat.FadeOut)) / beat.FadeOut);
                _hud.SetFade(alpha);

                yield return null;
            }
        }

        // Clean teardown of all temporary 3D intro actors
        if (funeralGroup != null) funeralGroup.SetActive(false);
        if (cribGroup != null) cribGroup.SetActive(false);
        if (cribShadow != null)
        {
            cribShadow.transform.localPosition = cribShadowBasePos;
            cribShadow.SetActive(false);
        }
        if (mirrorGhost != null) mirrorGhost.SetActive(false);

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

    private static GameObject FindSceneObject(string name)
    {
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            if (t != null && t.name == name && t.gameObject.scene.IsValid())
                return t.gameObject;
        return null;
    }
}
