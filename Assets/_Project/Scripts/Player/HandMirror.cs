using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

/// <summary>
/// Grandfather's shaving mirror. Held in the left hand while the Mirror action is down, it shows what is behind
/// the player: a camera looking backwards renders into the glass, flipped the way a real mirror flips.
/// Also the only camera besides the corridor mirror that draws the <see cref="LayerName"/> layer.
/// </summary>
[DefaultExecutionOrder(200)] // LateUpdate after HandsRig and Flashlight have set up this frame
[NoAutoStaticsCleanup]
public class HandMirror : MonoBehaviour
{
    /// <summary>Objects on this layer are drawn by mirrors only, never by the main camera.</summary>
    public const string LayerName = "MirrorOnly";
    /// <summary>Set by PickupItem on the object named Pickup_HandMirror.</summary>
    public const string OwnedFlag = "picked_Pickup_HandMirror";

    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private FirstPersonController _controller;
    [SerializeField] private HandsRig _hands;
    [SerializeField] private Flashlight _flashlight;
    [SerializeField] private GameObject _heldModel;       // child of the left hand, inactive while not held
    [SerializeField] private Renderer _glassRenderer;

    [Header("Raise")]
    [SerializeField] private float _raiseSeconds = 0.28f;
    [SerializeField] private float _lowerSeconds = 0.2f;
    [SerializeField, Range(0.1f, 1f)] private float _speedMultiplier = 0.5f;
    [SerializeField, Range(0f, 1f)] private float _flashlightDim = 0.6f;
    [SerializeField, Range(0f, 1f)] private float _monsterTremble = 0.28f;

    [Header("Reflection")]
    [SerializeField] private int _textureWidth = 384;
    [SerializeField] private int _textureHeight = 512;
    [SerializeField] private float _fieldOfView = 56f;
    [SerializeField] private float _nearClip = 0.12f;
    [SerializeField] private float _farClip = 30f;
    [SerializeField, Tooltip("How far inside the picture a point must be for Shows() (viewport units).")]
    private float _showsMargin = 0.04f;
    [SerializeField, Tooltip("Faint torch light thrown back behind the player, seen only in the glass. 0 disables it.")]
    private float _bounceIntensity = 4f;

    /// <summary>The mirror in the scene, or null when the scene has none.</summary>
    public static HandMirror Instance { get; private set; }

    /// <summary>The player picked the mirror up.</summary>
    public static bool Owned => GameFlags.Has(OwnedFlag);

    /// <summary>Fully up.</summary>
    public bool IsRaised { get; private set; }

    /// <summary>
    /// 0, the usual: looking up or down, the glass does too. 1: it shows what stands behind the player at their own
    /// height, wherever they look. For a scene that has to be seen by someone bent over a box on the floor.
    /// A raised mirror tilts there within a moment instead of jumping.
    /// </summary>
    public float Level { get; set; }

    private const float LevelPitch = 7f;   // a little downwards: a child is as tall as the player's belt
    private const string MonsterFearId = "mirror_monster";

    public event Action<bool> RaisedChanged;

    private readonly RaycastHit[] _hits = new RaycastHit[24];
    private Camera _rearCam;
    private Camera _mainCam;
    private Light _bounce;
    private RenderTexture _rt;
    private Material _glassMaterial;
    private Renderer[] _bodyRenderers;
    private bool[] _bodyWasOff;
    private float _pose;
    private float _level;
    private bool _modelShown;
    private bool _slowed;
    private float _speedBefore;
    private float _speedWhileSlowed;
    private int _monsterSeenFrame = -1;
    private float _monsterTrembleWeight;
    private bool _monsterTrembleApplied;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain() => Instance = null;

    private void Awake()
    {
        Instance = this;
        if (_heldModel != null) _heldModel.SetActive(false);
    }

    private void Start()
    {
        // The player's own hands and body are never drawn in the glass.
        _bodyRenderers = GetComponentsInChildren<Renderer>(true);
        _bodyWasOff = new bool[_bodyRenderers.Length];

        _mainCam = Camera.main;
        int layer = LayerMask.NameToLayer(LayerName);
        if (_mainCam != null && layer >= 0) _mainCam.cullingMask &= ~(1 << layer);

        _rt = new RenderTexture(_textureWidth, _textureHeight, 16, RenderTextureFormat.DefaultHDR);
        _rt.name = "HandMirrorRT";
        _rt.filterMode = FilterMode.Bilinear;
        _rt.Create();

        if (_glassRenderer != null)
        {
            _glassMaterial = new Material(_glassRenderer.sharedMaterial);
            _glassMaterial.SetTexture("_BaseMap", _rt);
            // A mirror swaps left and right compared with turning round to look.
            _glassMaterial.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
            _glassMaterial.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
            _glassRenderer.sharedMaterial = _glassMaterial;
        }

        // Child of the player, so RoomLightBudget leaves the bounce light alone.
        GameObject camGo = new GameObject("HandMirrorCamera");
        camGo.transform.SetParent(transform, false);
        _rearCam = camGo.AddComponent<Camera>();
        _rearCam.enabled = false;   // rendered on demand, only while the mirror is up
        _rearCam.targetTexture = _rt;
        _rearCam.fieldOfView = _fieldOfView;
        _rearCam.aspect = _textureWidth / (float)_textureHeight;
        _rearCam.nearClipPlane = _nearClip;
        _rearCam.farClipPlane = _farClip;
        _rearCam.allowHDR = true;

        GameObject lightGo = new GameObject("HandMirrorBounce");
        lightGo.transform.SetParent(camGo.transform, false);
        _bounce = lightGo.AddComponent<Light>();
        _bounce.type = LightType.Spot;
        _bounce.spotAngle = 75f;
        _bounce.innerSpotAngle = 30f;
        _bounce.range = 9f;
        _bounce.shadows = LightShadows.None;
        _bounce.intensity = 0f;
        _bounce.enabled = false;
    }

    private void OnDisable()
    {
        _pose = 0f;
        _monsterSeenFrame = -1;
        _monsterTrembleWeight = 0f;
        if (_hands != null)
        {
            _hands.MirrorPose = 0f;
            if (_monsterTrembleApplied) _hands.SetFearSource(MonsterFearId, 0f);
        }
        _monsterTrembleApplied = false;
        SetSlowed(false);
        ShowModel(false);
        SetRaised(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_rearCam != null) _rearCam.targetTexture = null;
        if (_rt != null) { _rt.Release(); Destroy(_rt); }
        if (_glassMaterial != null) Destroy(_glassMaterial);
    }

    private void Update()
    {
        bool usable = _input != null && _input.GameplayEnabled && !HideSpot.IsPlayerHidden && Time.timeScale > 0f && Owned
            && !Flashback1985Director.IsRunning && !InterrogationSystem.IsDawnPlaying;
        // The left hand is busy during a blood cough.
        bool handBusy = _hands != null && (_hands.MouthPose > 0.01f || _hands.PalmPose > 0.01f);
        bool want = usable && !handBusy && _input.MirrorHeld;

        if (!usable) _pose = 0f;   // notes, hiding, cutscenes: gone at once
        else
        {
            float seconds = Mathf.Max(0.01f, want ? _raiseSeconds : _lowerSeconds);
            _pose = Mathf.MoveTowards(_pose, want ? 1f : 0f, Time.deltaTime / seconds);
        }

        if (_hands != null) _hands.MirrorPose = _pose;
        SetSlowed(want);
        // Keep the model in the hand while the hand slides out of view, but not while that hand goes to the mouth.
        ShowModel(!handBusy && (_pose > 0.001f || (usable && _modelShown && _hands != null && _hands.LeftReveal > 0.05f)));
        SetRaised(want && _pose >= 1f);
        UpdateMonsterTremble();
    }

    private void LateUpdate()
    {
        _level = _pose <= 0.001f ? Level : Mathf.MoveTowards(_level, Level, Time.deltaTime * 4f);
        if (_pose <= 0.001f) return;
        RenderReflection();
        // Flashlight rewrites the intensity every Update while it is on, so scaling it here never accumulates.
        if (_flashlight != null && _flashlight.isActiveAndEnabled && _flashlight.IsOn && _flashlight.Beam != null)
            _flashlight.Beam.intensity *= Mathf.Lerp(1f, _flashlightDim, _pose);
    }

    /// <summary>Notes that Karakoncolos is seen in the raised glass on this frame.</summary>
    public void ReportMonsterSeen() => _monsterSeenFrame = Time.frameCount;

    /// <summary>The point is inside the raised mirror's picture and nothing solid is in the way.</summary>
    public bool Shows(Vector3 worldPoint, Transform ignore = null) => Shows(worldPoint, ignore, out _);

    /// <summary>Same as <see cref="Shows(Vector3, Transform)"/>, and also returns the distance from the eye.</summary>
    public bool Shows(Vector3 worldPoint, Transform ignore, out float distance)
    {
        distance = 0f;
        if (!IsRaised || _rearCam == null || _mainCam == null) return false;
        PoseRearCamera();
        Vector3 v = _rearCam.WorldToViewportPoint(worldPoint);
        if (v.z <= _nearClip || v.z > _farClip) return false;
        if (v.x < _showsMargin || v.x > 1f - _showsMargin || v.y < _showsMargin || v.y > 1f - _showsMargin) return false;

        Vector3 from = _rearCam.transform.position;
        Vector3 d = worldPoint - from;
        float dist = d.magnitude;
        int n = Physics.RaycastNonAlloc(from, d / dist, _hits, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Transform t = _hits[i].transform;
            if (t.IsChildOf(transform)) continue;
            if (ignore != null && t.IsChildOf(ignore)) continue;
            return false;
        }
        distance = dist;
        return true;
    }

    private void UpdateMonsterTremble()
    {
        bool seen = IsRaised && _monsterSeenFrame == Time.frameCount;
        if (!IsRaised) _monsterTrembleWeight = 0f;
        else _monsterTrembleWeight = Mathf.MoveTowards(_monsterTrembleWeight, seen ? 1f : 0f, Time.deltaTime / (seen ? 0.18f : 0.35f));

        if (_hands == null) return;
        float strength = _monsterTrembleWeight * _monsterTremble;
        if (strength > 0.001f)
        {
            _hands.SetFearSource(MonsterFearId, strength);
            _monsterTrembleApplied = true;
        }
        else if (_monsterTrembleApplied)
        {
            _hands.SetFearSource(MonsterFearId, 0f);
            _monsterTrembleApplied = false;
        }
    }

    // From the eye (never inside a wall), turned half a circle; looking up or down still looks up or down.
    private void PoseRearCamera()
    {
        Transform eye = _mainCam.transform;
        Vector3 e = eye.eulerAngles;
        float pitch = Mathf.Lerp(Mathf.DeltaAngle(0f, e.x), LevelPitch, Mathf.SmoothStep(0f, 1f, _level));
        _rearCam.transform.SetPositionAndRotation(eye.position, Quaternion.Euler(pitch, e.y + 180f, 0f));
    }

    private void RenderReflection()
    {
        if (_rearCam == null || _glassRenderer == null || Time.timeScale <= 0f) return;
        if (_mainCam == null) _mainCam = Camera.main;
        if (_mainCam == null) return;

        PoseRearCamera();
        int layer = LayerMask.NameToLayer(LayerName);
        _rearCam.cullingMask = (_mainCam.cullingMask | (layer >= 0 ? 1 << layer : 0)) & ~(1 << HandsRig.ViewModelLayer);
        _rearCam.clearFlags = _mainCam.clearFlags;
        _rearCam.backgroundColor = _mainCam.backgroundColor;

        for (int i = 0; i < _bodyRenderers.Length; i++)
        {
            Renderer r = _bodyRenderers[i];
            if (r == null) continue;
            _bodyWasOff[i] = r.forceRenderingOff;
            r.forceRenderingOff = true;
        }
        bool bounce = _bounceIntensity > 0f && _flashlight != null && _flashlight.IsOn && _flashlight.Beam != null;
        if (bounce)
        {
            _bounce.color = _flashlight.Beam.color;
            _bounce.intensity = _bounceIntensity;
            _bounce.enabled = true;
        }

        _rearCam.Render();

        // Intensity stays 0 outside the render so no light manager ever switches it on for the main view.
        _bounce.intensity = 0f;
        _bounce.enabled = false;
        for (int i = 0; i < _bodyRenderers.Length; i++)
            if (_bodyRenderers[i] != null) _bodyRenderers[i].forceRenderingOff = _bodyWasOff[i];
    }

    private void SetRaised(bool raised)
    {
        if (raised == IsRaised) return;
        IsRaised = raised;
        FoleyBank.PlayInHands(Foley.MirrorLift, raised ? 0.8f : 0.55f);
        RaisedChanged?.Invoke(raised);
        EncounterSignals.Raise(raised ? EncounterTrigger.MirrorRaised : EncounterTrigger.MirrorLowered, transform.position);
    }

    private void SetSlowed(bool slow)
    {
        if (slow == _slowed || _controller == null) return;
        _slowed = slow;
        if (slow)
        {
            _speedBefore = _controller.SpeedMultiplier;
            _speedWhileSlowed = _speedBefore * _speedMultiplier;
            _controller.SpeedMultiplier = _speedWhileSlowed;
        }
        // Leave it alone if another system has written its own value in the meantime.
        else if (Mathf.Approximately(_controller.SpeedMultiplier, _speedWhileSlowed))
            _controller.SpeedMultiplier = _speedBefore;
    }

    private void ShowModel(bool show)
    {
        if (show == _modelShown || _heldModel == null) return;
        _modelShown = show;
        _heldModel.SetActive(show);
    }
}
