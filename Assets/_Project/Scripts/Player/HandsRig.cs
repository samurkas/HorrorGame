using UnityEngine;

/// <summary>
/// Drives the first-person hands: breathing, walking bob, look sway and a hand tremble.
/// Tremble is always faintly present; the cold system (Phase 2) raises <see cref="Tremble"/>.
/// The flashlight is parented to a hand, so the beam shakes with it.
/// </summary>
public class HandsRig : MonoBehaviour
{
    [SerializeField] private FirstPersonController _controller;
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private Transform _hands;            // rig root, child of the camera root
    [SerializeField] private Vector3 _restPosition = new Vector3(0f, 0f, 0f);

    [Header("Motion")]
    [SerializeField] private float _bobFrequency = 9f;
    [SerializeField] private float _bobAmplitude = 0.012f;
    [SerializeField] private float _breathAmplitude = 0.003f;
    [SerializeField] private float _lookSway = 0.0012f;
    [SerializeField] private float _smoothing = 12f;

    [Header("Tremble")]
    [SerializeField, Range(0f, 1f)] private float _baseTremble = 0.18f;
    [SerializeField] private float _trembleFrequency = 14f;
    [SerializeField] private float _trembleMoveMeters = 0.006f;
    [SerializeField] private float _trembleDegrees = 1.2f;

    /// <summary>Tremble 0..1 from cold (written by ColdSystem every frame).</summary>
    public float Tremble { get; set; }

    /// <summary>Tremble 0..1 from fear (written by scare events).</summary>
    public float FearTremble { get; set; }

    private float _bobPhase;
    private Vector3 _swayOffset;
    private float _seedA, _seedB, _seedC;

    private void Awake()
    {
        _seedA = Random.value * 100f;
        _seedB = Random.value * 100f;
        _seedC = Random.value * 100f;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        float t = Time.time;

        float speed = _controller.CurrentSpeed;
        float moveFactor = Mathf.Clamp01(speed / 3f);
        _bobPhase += dt * _bobFrequency * Mathf.Lerp(0.4f, 1.3f, moveFactor) * (moveFactor > 0.05f ? 1f : 0.2f);

        Vector3 bob = new Vector3(
            Mathf.Sin(_bobPhase * 0.5f) * _bobAmplitude * 0.6f,
            -Mathf.Abs(Mathf.Sin(_bobPhase)) * _bobAmplitude,
            0f) * moveFactor;
        Vector3 breath = new Vector3(0f, Mathf.Sin(t * 1.6f) * _breathAmplitude, 0f);

        Vector2 look = _input != null ? _input.LookDelta : Vector2.zero;
        Vector3 swayTarget = new Vector3(-look.x, look.y, 0f) * _lookSway;
        swayTarget = Vector3.ClampMagnitude(swayTarget, 0.04f);
        _swayOffset = Vector3.Lerp(_swayOffset, swayTarget, 1f - Mathf.Exp(-_smoothing * dt));

        float tremble = Mathf.Clamp01(_baseTremble + Tremble + FearTremble);
        Vector3 shakePos = new Vector3(Noise(_seedA, t), Noise(_seedB, t), Noise(_seedC, t)) * (_trembleMoveMeters * tremble);
        Quaternion shakeRot = Quaternion.Euler(
            Noise(_seedB + 7f, t) * _trembleDegrees * tremble,
            Noise(_seedC + 3f, t) * _trembleDegrees * tremble,
            Noise(_seedA + 5f, t) * _trembleDegrees * tremble);

        Vector3 targetPos = _restPosition + bob + breath + _swayOffset + shakePos;
        _hands.localPosition = Vector3.Lerp(_hands.localPosition, targetPos, 1f - Mathf.Exp(-_smoothing * 2f * dt));
        _hands.localRotation = shakeRot;
    }

    // Perlin noise remapped to -1..1 at the tremble frequency.
    private float Noise(float seed, float t) => (Mathf.PerlinNoise(seed, t * _trembleFrequency) - 0.5f) * 2f;
}
