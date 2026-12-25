using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Drives the first-person hands: breathing, walking bob, look sway and a hand tremble.
/// Tremble is always faintly present; the cold system (Phase 2) raises <see cref="Tremble"/>.
/// The flashlight is parented to a hand, so the beam shakes with it.
/// </summary>
public class HandsRig : MonoBehaviour
{
    /// <summary>
    /// The built-in TransparentFX layer, used by nothing else here. Mirrors leave it out: there is no body to go with
    /// the hands, and a glass that shows only what stands behind is better than one with a floating arm.
    /// </summary>
    public const int ViewModelLayer = 1;

    [SerializeField] private FirstPersonController _controller;
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private Transform _hands;            // rig root, child of the camera root
    [SerializeField] private Vector3 _restPosition = new Vector3(0f, 0f, 0f);
    [SerializeField] private Flashlight _flashlight;
    [SerializeField, Tooltip("Hands slide out of view when nothing is held.")] private float _hiddenDrop = 0.32f;
    [SerializeField] private float _revealSpeed = 7f;

    [Header("Motion")]
    [SerializeField] private float _bobFrequency = 9f;
    [SerializeField] private float _bobAmplitude = 0.007f;
    [SerializeField] private float _breathAmplitude = 0.003f;
    [SerializeField] private float _lookSway = 0.0012f;
    [SerializeField] private float _smoothing = 12f;

    [Header("Tremble")]
    [SerializeField, Range(0f, 1f)] private float _baseTremble = 0.03f;
    [SerializeField] private float _trembleFrequency = 14f;
    [SerializeField] private float _trembleMoveMeters = 0.003f;
    [SerializeField] private float _trembleDegrees = 0.5f;

    [Header("Palm pose (blood cough)")]
    [SerializeField, Tooltip("Left hand held up in front of the camera, palm facing the player.")]
    private Vector3 _palmPosePosition = new Vector3(-0.05f, -0.15f, 0.30f);
    [SerializeField] private Vector3 _palmPoseEuler = new Vector3(-50f, 10f, -15f);
    [SerializeField, Tooltip("Left hand pressed against the mouth (mostly out of view).")]
    private Vector3 _mouthPosePosition = new Vector3(-0.03f, -0.07f, 0.14f);
    [SerializeField] private Vector3 _mouthPoseEuler = new Vector3(-75f, 20f, -10f);

    [Header("Mirror pose (hand mirror)")]
    [SerializeField, Tooltip("Left hand gripping the mirror handle, left of the view centre. Rebuild the hand mirror after changing it.")]
    private Vector3 _mirrorPosePosition = new Vector3(-0.12f, -0.17f, 0.30f);
    [SerializeField] private Vector3 _mirrorPoseEuler = new Vector3(-75f, 15f, -10f);

    /// <summary>Both hands stay out of view, whatever they hold: a page is up in front of the eyes.</summary>
    public bool Lowered { get; set; }

    /// <summary>Tremble 0..1 from cold (written by ColdSystem every frame).</summary>
    public float Tremble { get; set; }

    private readonly Dictionary<string, float> _fearSources = new Dictionary<string, float>();
    private float _cachedFearTremble;

    /// <summary>
    /// Combined fear tremble 0..1 across all active horror sources.
    /// Prefer <see cref="SetFearSource"/> so systems never overwrite each other with 0.
    /// </summary>
    public float FearTremble
    {
        get => _cachedFearTremble;
        set => SetFearSource("default", value);
    }

    /// <summary>Sets or clears a named fear tremble channel; active tremble is the max across channels.</summary>
    public void SetFearSource(string sourceId, float value)
    {
        if (string.IsNullOrEmpty(sourceId)) sourceId = "default";
        if (value <= 0.001f) _fearSources.Remove(sourceId);
        else _fearSources[sourceId] = Mathf.Clamp01(value);

        float max = 0f;
        foreach (KeyValuePair<string, float> kv in _fearSources)
            if (kv.Value > max) max = kv.Value;
        _cachedFearTremble = max;
    }

    /// <summary>Small constant tremble 0..1 from overall tension (written by TensionDirector).</summary>
    public float TensionTremble { get; set; }

    /// <summary>0 = normal, 1 = left hand at the mouth (cough).</summary>
    public float MouthPose { get; set; }

    /// <summary>0 = normal, 1 = left hand held up, palm toward the player (looking at the blood).</summary>
    public float PalmPose { get; set; }

    /// <summary>0 = normal, 1 = left hand holding up the hand mirror (written by HandMirror).</summary>
    public float MirrorPose { get; set; }

    /// <summary>0 = left hand out of view, 1 = fully in view.</summary>
    public float LeftReveal => _revealL;

    /// <summary>The left hand transform, so effects can attach marks to it.</summary>
    public Transform LeftHand => _handL;

    private Transform _handR, _handL;
    private Renderer[] _rendR, _rendL;
    private Vector3 _baseR, _baseL;
    private Quaternion _baseRotL;
    private float _revealR, _revealL, _showTimer;

    /// <summary>Brings both hands into view for a moment (picking up, opening, reading).</summary>
    public void ShowFor(float seconds)
    {
        _showTimer = Mathf.Max(_showTimer, seconds);
        _reach = 1f;   // restart the little reach-forward gesture
    }

    private float _reach;

    private float _bobPhase;
    private Vector3 _swayOffset;
    private float _seedA, _seedB, _seedC;

    private void Awake()
    {
        _seedA = Random.value * 100f;
        _seedB = Random.value * 100f;
        _seedC = Random.value * 100f;
        foreach (Renderer part in _hands.GetComponentsInChildren<Renderer>(true)) part.gameObject.layer = ViewModelLayer;
        _handR = _hands.Find("Hand_R");
        _handL = _hands.Find("Hand_L");
        if (_handR != null) { _rendR = _handR.GetComponentsInChildren<Renderer>(true); _baseR = _handR.localPosition; }
        if (_handL != null) { _rendL = _handL.GetComponentsInChildren<Renderer>(true); _baseL = _handL.localPosition; _baseRotL = _handL.localRotation; }
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        float t = Time.time;

        float speed = (_controller != null && _controller.enabled) ? _controller.CurrentSpeed : 0f;
        float moveFactor = Mathf.Clamp01(speed / 3f);
        _bobPhase += dt * _bobFrequency * Mathf.Lerp(0.4f, 1.3f, moveFactor) * (moveFactor > 0.05f ? 1f : 0.2f);

        float motionScale = GameSettings.ReducedMotion ? 0.2f : 1f;
        Vector3 bob = new Vector3(
            Mathf.Sin(_bobPhase * 0.5f) * _bobAmplitude * 0.6f,
            -Mathf.Abs(Mathf.Sin(_bobPhase)) * _bobAmplitude,
            0f) * (moveFactor * motionScale);
        Vector3 breath = new Vector3(0f, Mathf.Sin(t * 1.6f) * _breathAmplitude * motionScale, 0f);

        // LookDelta is degrees per frame: rescaled to a 60 FPS frame so the sway does not fade at high frame rates.
        Vector2 look = _input != null && dt > 0f ? _input.LookDelta / (dt * 60f) : Vector2.zero;
        Vector3 swayTarget = new Vector3(-look.x, look.y, 0f) * (_lookSway * motionScale);
        swayTarget = Vector3.ClampMagnitude(swayTarget, 0.04f);
        _swayOffset = Vector3.Lerp(_swayOffset, swayTarget, 1f - Mathf.Exp(-_smoothing * dt));

        float tremble = Mathf.Clamp01(_baseTremble + Tremble + FearTremble + TensionTremble) * motionScale;
        Vector3 shakePos = new Vector3(Noise(_seedA, t), Noise(_seedB, t), Noise(_seedC, t)) * (_trembleMoveMeters * tremble);
        Quaternion shakeRot = Quaternion.Euler(
            Noise(_seedB + 7f, t) * _trembleDegrees * tremble,
            Noise(_seedC + 3f, t) * _trembleDegrees * tremble,
            Noise(_seedA + 5f, t) * _trembleDegrees * tremble);

        _reach = Mathf.MoveTowards(_reach, 0f, dt * 3.2f);
        float reachCurve = Mathf.Sin((1f - _reach) * Mathf.PI) * (_reach > 0f ? 1f : 0f);
        Vector3 reach = new Vector3(0f, 0.015f, 0.08f) * reachCurve;
        Vector3 targetPos = _restPosition + bob + breath + _swayOffset + shakePos + reach;
        _hands.localPosition = Vector3.Lerp(_hands.localPosition, targetPos, 1f - Mathf.Exp(-_smoothing * 2f * dt));
        _hands.localRotation = shakeRot;
        UpdateReveal(dt);
    }

    // Right hand shows while the flashlight is on; both show briefly after an interaction.
    private void UpdateReveal(float dt)
    {
        _showTimer = Mathf.Max(0f, _showTimer - dt);
        bool right = !Lowered && (_showTimer > 0f || (_flashlight != null && _flashlight.IsOn));
        float pose = Mathf.Max(MirrorPose, Mathf.Max(MouthPose, PalmPose));
        bool left = !Lowered && (_showTimer > 0f || pose > 0.001f);
        Reveal(_handR, _rendR, _baseR, ref _revealR, right, dt);
        Reveal(_handL, _rendL, _baseL, ref _revealL, left, dt);
        ApplyLeftPose();
    }

    // Blends the left hand from its rest pose to the mirror pose and the mouth / palm-up poses of the blood cough.
    private void ApplyLeftPose()
    {
        if (_handL == null) return;
        float mirror = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(MirrorPose));
        float mouth = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(MouthPose));
        float palm = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(PalmPose));
        if (mirror <= 0.001f && mouth <= 0.001f && palm <= 0.001f)
        {
            _handL.localRotation = _baseRotL;
            return;
        }
        // Layered blend: rest -> mirror, then palm, then the mouth pose on top (it wins while coughing).
        Vector3 pos = Vector3.Lerp(_handL.localPosition, _mirrorPosePosition, mirror);
        pos = Vector3.Lerp(pos, _palmPosePosition, palm);
        pos = Vector3.Lerp(pos, _mouthPosePosition, mouth);
        Quaternion rot = Quaternion.Slerp(_baseRotL, Quaternion.Euler(_mirrorPoseEuler), mirror);
        rot = Quaternion.Slerp(rot, Quaternion.Euler(_palmPoseEuler), palm);
        rot = Quaternion.Slerp(rot, Quaternion.Euler(_mouthPoseEuler), mouth);
        _handL.localPosition = pos;
        _handL.localRotation = rot;
    }

    private void Reveal(Transform hand, Renderer[] rends, Vector3 basePos, ref float reveal, bool show, float dt)
    {
        if (hand == null) return;
        reveal = Mathf.MoveTowards(reveal, show ? 1f : 0f, _revealSpeed * dt);
        hand.localPosition = basePos + new Vector3(0f, -(1f - Mathf.SmoothStep(0f, 1f, reveal)) * _hiddenDrop, 0f);
        bool visible = reveal > 0.02f;
        for (int i = 0; i < rends.Length; i++) rends[i].enabled = visible;
    }

    // Perlin noise remapped to -1..1 at the tremble frequency.
    private float Noise(float seed, float t) => (Mathf.PerlinNoise(seed, t * _trembleFrequency) - 0.5f) * 2f;
}
