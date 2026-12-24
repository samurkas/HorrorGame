using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

/// <summary>
/// "Fifteen Winters", walked straight after the first memory: one long house corridor, four winters behind four door
/// frames (2010, 2015, 2020, 2025) and a mirror at the end. The player grows while walking; the child in the red scarf
/// stands at a window in every winter, nearer each time and never taller. Nothing can fail or hurt, and a player who
/// stands still is carried on, so the scene always ends.
/// <see cref="Flashback1985Director"/> runs it while the screen is black and puts the player, fog, ambient colours,
/// speed, camera offset and torch back afterwards; everything else changed here is undone here.
/// The set is built by Zemheri/Build/Fifteen Winters; its local +Z is the way forward.
/// </summary>
[NoAutoStaticsCleanup]
public class WintersCorridor : MonoBehaviour
{
    [Serializable]
    public class Winter
    {
        public Light Lamp;
        public float Intensity;
        public GameObject Flame;
        public GameObject Outside;
        public Transform Glass;       // middle of the window pane
        public Transform LightSpot;   // where the blue light outside stands
        public Transform ChildSpot;   // empty in the last winter: the child has come in
        public Color Ambient;
        public float Fog;
    }

    [Serializable]
    public class Leaf
    {
        public Transform Hinge;       // at rotation 0 the leaf is closed and reaches along +X
        public Collider Block;
    }

    private enum LeafState { Open, Closing, Closed, Opening, Reopened }

    private const int LastWinter = 3;
    private const int EndRoom = 4;
    private const float WalkMultiplier = 1.35f / 2.1f;      // FirstPersonController walks at 2.1 m/s
    private const float SprintMultiplier = 1.7f / 3.8f;     // and runs at 3.8
    private const float HeadStep = 1.3f;
    private const float NearestHead = 2.4f;

    private static readonly float[] EyeHeights = { 1.00f, 1.22f, 1.44f, 1.62f };
    private static readonly Color FogColor = new Color(0.020f, 0.024f, 0.036f);
    private static readonly Color EyeGlow = new Color(1f, 0.12f, 0.04f) * 2.2f;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    /// <summary>Multiplies waiting times and patience (1 = normal, 0.1 = ten times shorter) for the automated audit.</summary>
    public static float TestSpeed = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain() => TestSpeed = 1f;

    [Header("Set (built by Zemheri/Build/Fifteen Winters)")]
    [SerializeField] private Transform _set;
    [SerializeField] private float _bayLength = 9f;
    [SerializeField] private Winter[] _winters;
    [SerializeField, Tooltip("The doors between the winters, at one, two and three bay lengths.")] private Leaf[] _leaves;
    [SerializeField] private float _leafWidth = 1.25f;
    [SerializeField] private float _leafOpenAngle = -117f;
    [SerializeField] private Collider _threshold;
    [SerializeField] private GameObject _void;
    [SerializeField] private Transform _frozenSpot;
    [SerializeField] private Collider _frozenBlock;
    [SerializeField] private Transform _monsterSpot;
    [SerializeField] private Collider _monsterBlock;
    [SerializeField] private Transform _endChildSpot;
    [SerializeField] private Transform _behindGlassSpot;
    [SerializeField, Tooltip("How far from the child the player stands when the light comes back in the mirror room.")]
    private float _mirrorDistance = 1.45f;

    [Header("Lights")]
    [SerializeField] private Light _windowLight;
    [SerializeField] private float _windowIntensity = 1.6f;
    [SerializeField] private Light _endLight;
    [SerializeField] private Transform _endLightSpot;
    [SerializeField] private Color _endColor = new Color(0.8f, 0.82f, 0.9f);
    [SerializeField] private float _endIntensity = 1.4f;
    [SerializeField, Tooltip("Falls on what stands in the reopened door.")] private Light _monsterLight;
    [SerializeField] private float _monsterIntensity = 7f;
    [SerializeField] private Transform _mirrorLightSpot;
    [SerializeField] private Color _mirrorColor = new Color(0.76f, 0.85f, 1f);
    [SerializeField] private float _mirrorIntensity = 2.4f;

    [Header("Scene")]
    [SerializeField] private EncounterActors _actors;
    [SerializeField] private Light _moon;
    [SerializeField] private AmbientAudio _ambient;

    [Header("Feel")]
    [SerializeField, Tooltip("A player who gains no ground for this long is carried to the next winter.")]
    private float _patienceSeconds = 25f;

    [Header("Voices (all optional)")]
    [SerializeField] private FinaleVoice _grandfatherFirst;
    [SerializeField] private FinaleVoice _motherFirst;
    [SerializeField] private FinaleVoice _motherSecond;
    [SerializeField] private FinaleVoice _grandfatherSecond;

    [Header("Audio (all optional)")]
    [SerializeField] private AudioClip _slamClip;
    [SerializeField] private AudioClip _creakOpenClip;
    [SerializeField] private AudioClip _floorCreakClip;
    [SerializeField] private AudioClip[] _tapClips;
    [SerializeField] private AudioClip _windowWindClip;
    [SerializeField] private AudioClip _clockClip;
    [SerializeField] private AudioClip[] _oldBreathClips;
    [SerializeField] private AudioClip _monsterBreathClip;
    [SerializeField] private AudioClip _lampOutClip;

    public bool IsPlaying { get; private set; }

    /// <summary>0..3 = the winters 2010..2025, 4 = the end room.</summary>
    public int Bay { get; private set; }

    private FirstPersonController _player;
    private CharacterController _cc;
    private PlayerLook _look;
    private PlayerInputReader _input;
    private HudMessages _hud;
    private Flashlight _flashlight;
    private Camera _cam;
    private Light _handFill;

    private AudioSource _voice;
    private AudioLowPassFilter _voiceFilter;
    private AudioSource _roomTone;
    private AudioSource _clock;
    private AudioSource _windowWind;

    private Transform _child;
    private ChildPresence _childPose;
    private Transform _frozen;
    private FrozenPresence _frozenPose;
    private Transform _monster;
    private MonsterPresence _monsterPose;
    private readonly List<Renderer> _monsterEyes = new List<Renderer>();

    // What Flashback1985Director does not put back
    private AmbientMode _savedAmbientMode;
    private float _savedReflection;
    private bool _savedMoon;
    private bool _savedHandFill;

    private readonly LeafState[] _leafState = new LeafState[3];
    private readonly float[] _leafTime = new float[3];
    private readonly float[] _lampLevel = new float[4];
    private readonly float[] _lampTarget = new float[4];
    private readonly Queue<int> _voiceQueue = new Queue<int>();
    private float _voiceAt;
    private float _voiceUntil;
    private float _eye;
    private float _furthest;
    private float _progressMark;
    private float _idle;
    private bool _carryRequested;
    private Color _ambientNow;
    private float _lightScale;
    private float _lightTarget;
    private float _lightRate;
    private float _endLevel;
    private bool _niche;
    private float _nicheLevel;
    private float _nicheRate;
    private bool _finale;
    private float _watched;
    private int _tapsLeft;
    private float _nextTap;
    private bool _tapped;
    private bool _frozenFollows;
    private bool _lampDied;
    private bool _monsterSeen;
    private bool _monsterMet;
    private float _unseen;

    private bool Running => IsPlaying && NightEvents.IsRunning;

    private static float Scaled(float seconds) => seconds * Mathf.Max(0.01f, TestSpeed);

    private static LightShadows LampShadows => Application.isMobilePlatform ? LightShadows.None : LightShadows.Soft;

    private void OnDisable() => Abort();

    /// <summary>Ends the scene at once and undoes what it changed. Safe to call at any time.</summary>
    public void Abort() => Cleanup();

    [ContextMenu("Test: carry on to the next winter")]
    public void CarryOn() => _carryRequested = true;

    /// <summary>Runs the whole scene. Call it with the screen black; it returns with the screen black.</summary>
    public IEnumerator Play(FirstPersonController player, CharacterController cc, PlayerLook look, PlayerInputReader input,
        HudMessages hud, Flashlight flashlight)
    {
        if (IsPlaying) yield break;
        if (!IsWired() || player == null || hud == null || Camera.main == null)
        {
            Debug.LogWarning("[Zemheri] Fifteen Winters is not wired (run Zemheri/Build/Fifteen Winters). Skipping it.");
            yield break;
        }

        _player = player;
        _cc = cc;
        _look = look;
        _input = input;
        _hud = hud;
        _flashlight = flashlight;
        Begin();

        yield return Fade(1f, 0f, 1.6f);
        while (Running && !AtMirror())
        {
            Tick();
            if (_carryRequested || _idle >= Scaled(_patienceSeconds)) yield return Carry();
            yield return null;
        }
        if (Running) yield return MirrorScene();
        Cleanup();
    }

    private bool IsWired()
    {
        if (_set == null || _winters == null || _winters.Length != _lampLevel.Length) return false;
        if (_leaves == null || _leaves.Length != _leafState.Length) return false;
        foreach (Winter w in _winters)
            if (w == null || w.Lamp == null || w.Glass == null || w.LightSpot == null) return false;
        foreach (Leaf leaf in _leaves)
            if (leaf == null || leaf.Hinge == null) return false;
        return _endChildSpot != null && _behindGlassSpot != null && _monsterSpot != null && _frozenSpot != null;
    }

    // ------------------------------------------------------------------ start and end

    private void Begin()
    {
        IsPlaying = true;
        Bay = 0;
        _cam = Camera.main;

        if (_actors == null) _actors = FindAnyObjectByType<EncounterActors>();
        if (_ambient == null) _ambient = FindAnyObjectByType<AmbientAudio>();
        if (_moon == null) _moon = RenderSettings.sun;
        _handFill = null;
        foreach (Light l in _player.GetComponentsInChildren<Light>(true))
            if (l.name == "HandFill") _handFill = l;

        _savedAmbientMode = RenderSettings.ambientMode;
        _savedReflection = RenderSettings.reflectionIntensity;
        _savedMoon = _moon != null && _moon.enabled;
        _savedHandFill = _handFill != null && _handFill.enabled;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.reflectionIntensity = 0.15f;
        RenderSettings.fog = true;
        RenderSettings.fogColor = FogColor;
        RenderSettings.fogDensity = _winters[0].Fog;
        if (_moon != null) _moon.enabled = false;

        // A later house build may have swept the set under the scaled HouseRoot; it is authored at scale 1.
        if (_set.parent != null) _set.SetParent(null, false);
        _set.localScale = Vector3.one;
        _set.gameObject.SetActive(true);
        ResetSet();
        BringFigures();
        StartSounds();

        _eye = EyeHeights[0];
        PlacePlayer(0.6f);
        _voiceQueue.Clear();
        QueueVoice(0, 1.2f);
        Tick();
    }

    private void ResetSet()
    {
        for (int i = 0; i < _leaves.Length; i++)
        {
            _leafState[i] = LeafState.Open;
            _leafTime[i] = 0f;
            SetLeaf(i, _leafOpenAngle);
            SetBlock(_leaves[i].Block, false);
        }
        for (int i = 0; i < _winters.Length; i++)
        {
            _lampLevel[i] = _lampTarget[i] = 1f;
            _winters[i].Lamp.shadows = i == 0 ? LampShadows : LightShadows.None;
            if (_winters[i].Outside != null) _winters[i].Outside.SetActive(true);
        }
        SetBlock(_threshold, false);
        SetBlock(_frozenBlock, false);
        SetBlock(_monsterBlock, false);
        if (_void != null) _void.SetActive(false);
        if (_windowLight != null) _windowLight.transform.position = _winters[0].LightSpot.position;
        if (_endLight != null)
        {
            if (_endLightSpot != null) _endLight.transform.position = _endLightSpot.position;
            _endLight.color = _endColor;
            _endLight.shadows = LightShadows.None;
        }

        _ambientNow = _winters[0].Ambient;
        _lightScale = _lightTarget = 1f;
        _lightRate = 1f;
        _endLevel = _nicheLevel = 0f;
        _niche = _finale = _carryRequested = _tapped = _frozenFollows = _lampDied = _monsterSeen = _monsterMet = false;
        _watched = _unseen = _idle = 0f;
        _tapsLeft = 0;
        _voiceUntil = 0f;
        Physics.SyncTransforms();
    }

    private void Cleanup()
    {
        if (!IsPlaying) return;
        IsPlaying = false;
        Bay = 0;
        _voiceQueue.Clear();
        StopSound(_voice);
        StopSound(_roomTone);
        StopSound(_clock);
        StopSound(_windowWind);
        ReleaseFigures();

        RenderSettings.ambientMode = _savedAmbientMode;
        RenderSettings.reflectionIntensity = _savedReflection;
        if (_moon != null) _moon.enabled = _savedMoon;
        if (_handFill != null) _handFill.enabled = _savedHandFill;
        if (_set != null) _set.gameObject.SetActive(false);
    }

    private static void StopSound(AudioSource source)
    {
        if (source != null) source.Stop();
    }

    private void StartSounds()
    {
        if (_voice == null)
        {
            _voice = FinaleAudio.CreateSource(transform, "WintersVoice", AudioRouting.Bus.Voice, 1f, 1f);
            _voiceFilter = _voice.gameObject.AddComponent<AudioLowPassFilter>();
            _voiceFilter.cutoffFrequency = 1400f;
        }
        if (_roomTone == null)
        {
            _roomTone = FinaleAudio.CreateSource(transform, "WintersRoomTone", AudioRouting.Bus.Ambience, 0f, 0.16f);
            _roomTone.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 320f;
        }
        if (_clock == null) _clock = FinaleAudio.CreateSource(transform, "WintersClock", AudioRouting.Bus.Sfx, 0f, 0.22f);
        if (_windowWind == null) _windowWind = FinaleAudio.CreateSource(transform, "WintersWindowWind", AudioRouting.Bus.Ambience, 1f, 0.6f);

        Loop(_roomTone, ProceduralAudio.Wind(), 1f);
        Loop(_clock, _clockClip, 0.78f);
    }

    private static void Loop(AudioSource source, AudioClip clip, float pitch)
    {
        if (clip == null) return;
        source.clip = clip;
        source.loop = true;
        source.pitch = pitch;
        source.Play();
    }

    // ------------------------------------------------------------------ figures

    private void BringFigures()
    {
        _child = _frozen = _monster = null;
        _childPose = null;
        _frozenPose = null;
        _monsterPose = null;
        _monsterEyes.Clear();
        if (_actors == null) return;

        GameObject child = _actors.Get(EncounterActorId.Child);
        if (child != null) _childPose = child.GetComponentInChildren<ChildPresence>(true);
        PlaceChild(_winters[0].ChildSpot, 16f, 0f);

        _frozen = _actors.Show(EncounterActorId.Frozen, _frozenSpot.position, _frozenSpot.forward);
        if (_frozen != null)
        {
            _actors.SetAnimationSpeed(EncounterActorId.Frozen, 1f);
            _frozenPose = _frozen.GetComponentInChildren<FrozenPresence>(true);
            if (_frozenPose != null) _frozenPose.HeadYaw = 0f;   // face to the wall until the player is close
            SetBlock(_frozenBlock, true);
        }
        _actors.Hide(EncounterActorId.Karakoncolos);
    }

    private void PlaceChild(Transform spot, float lookUp, float handOut)
    {
        if (_actors == null || spot == null)
        {
            if (_actors != null) _actors.Hide(EncounterActorId.Child);
            _child = null;
            return;
        }
        _child = _actors.Show(EncounterActorId.Child, spot.position, spot.forward);
        if (_childPose == null) return;
        _childPose.LookUp = lookUp;
        _childPose.HandOut = handOut;
        _childPose.UseRightHand = true;
    }

    // It stands perfectly still: no stutter and no twitching, only the eyes.
    private void ShowMonster()
    {
        if (_actors == null) return;
        _monster = _actors.Show(EncounterActorId.Karakoncolos, _monsterSpot.position, _monsterSpot.forward);
        if (_monster == null) return;

        _monsterPose = _monster.GetComponentInChildren<MonsterPresence>(true);
        if (_monsterPose != null) _monsterPose.enabled = false;
        Animator animator = _monster.GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.speed = 1f;
            animator.Update(0.5f);
            animator.speed = 0f;
        }

        _monsterEyes.Clear();
        foreach (Renderer r in _monster.GetComponentsInChildren<Renderer>(true))
            if (r.name.StartsWith("Eye_", StringComparison.Ordinal)) _monsterEyes.Add(r);
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor(BaseColorId, EyeGlow);
        foreach (Renderer eye in _monsterEyes) eye.SetPropertyBlock(block);
    }

    private void ReleaseFigures()
    {
        foreach (Renderer eye in _monsterEyes)
            if (eye != null) eye.SetPropertyBlock(null);
        _monsterEyes.Clear();
        if (_monsterPose != null) _monsterPose.enabled = true;
        if (_frozenPose != null) _frozenPose.HeadYaw = null;
        if (_childPose != null)
        {
            _childPose.HandOut = 0f;
            _childPose.LookUp = 0f;
        }
        if (_actors != null)
        {
            _actors.SetAnimationSpeed(EncounterActorId.Karakoncolos, 1f);
            _actors.SetAnimationSpeed(EncounterActorId.Frozen, 1f);
            _actors.HideAll();
        }
        _child = _frozen = _monster = null;
    }

    // ------------------------------------------------------------------ per frame

    // Everything is applied after the other systems' Update, so the lights and the player stay as this scene wants them.
    private void Tick()
    {
        float dt = Time.deltaTime;
        Vector3 local = Local(_player.transform.position);
        HoldPlayer(local, dt);
        if (!_finale)
        {
            AdvanceBays(local);
            UpdateLeaves(local, dt);
            UpdateVoices();
            UpdateTaps(dt);
            UpdateFrozen(local, dt);
            UpdateDarkness(local);
            UpdateMonster(local, dt);
        }
        UpdateLight(local, dt);
        if (_ambient != null) _ambient.DuckForScare(1f);   // the storm of the present house stays far away
    }

    private Vector3 Local(Vector3 world) => _set.InverseTransformPoint(world);

    private void HoldPlayer(Vector3 local, float dt)
    {
        _furthest = Mathf.Max(_furthest, local.z);
        _eye = Mathf.MoveTowards(_eye, EyeAt(_furthest), 0.5f * dt);
        float standingEye = (_cc != null ? _cc.height : 1.7f) - 0.12f;
        _player.AdditiveCameraOffset = new Vector3(0f, Mathf.Min(0.05f, _eye - standingEye), 0f);

        bool sprint = _input != null && _input.SprintHeld;
        _player.SpeedMultiplier = _finale ? 0.15f : sprint ? SprintMultiplier : WalkMultiplier;
        if (_flashlight != null && _flashlight.IsOn) _flashlight.SetOn(false);

        if (_finale || (_input != null && !_input.GameplayEnabled)) return;
        if (local.z > _progressMark + 0.5f)
        {
            _progressMark = local.z;
            _idle = 0f;
        }
        else _idle += dt;
    }

    private float EyeAt(float z)
    {
        float t = Mathf.Clamp((z - 3f) / _bayLength, 0f, EyeHeights.Length - 1);
        int i = Mathf.Min((int)t, EyeHeights.Length - 2);
        return Mathf.Lerp(EyeHeights[i], EyeHeights[i + 1], t - i);
    }

    private void PlacePlayer(float z)
    {
        Transform player = _player.transform;
        if (_cc != null) _cc.enabled = false;
        player.SetPositionAndRotation(_set.TransformPoint(0f, 0.08f, z), Quaternion.LookRotation(_set.forward, Vector3.up));
        if (_cc != null) _cc.enabled = true;
        if (_look != null) _look.ResetPitch();
        _furthest = _progressMark = z;
        _idle = 0f;
    }

    private void AdvanceBays(Vector3 local)
    {
        int reached = Mathf.Clamp(Mathf.FloorToInt((local.z - 0.3f) / _bayLength), 0, EndRoom);
        while (Bay < reached)
        {
            Bay++;
            if (Bay <= LastWinter) EnterWinter(Bay);
        }
    }

    private void EnterWinter(int winter)
    {
        for (int i = 0; i < _winters.Length; i++) _winters[i].Lamp.shadows = i == winter ? LampShadows : LightShadows.None;
        if (_windowLight != null) _windowLight.transform.position = _winters[winter].LightSpot.position;
        QueueVoice(winter, 0.3f);

        if (winter < LastWinter)
        {
            PlaceChild(_winters[winter].ChildSpot, 16f, winter == 2 ? 1f : 0f);
            return;
        }

        PlaceChild(_endChildSpot, 0f, 0f);   // the end room is still dark, so it is not seen arriving
        StopSound(_clock);
        _windowWind.transform.position = _winters[winter].Glass.position;
        Loop(_windowWind, _windowWindClip != null ? _windowWindClip : ProceduralAudio.Wind(), 1f);
    }

    private bool AtMirror()
    {
        Vector3 to = Local(_player.transform.position) - Local(_endChildSpot.position);
        to.y = 0f;
        return to.magnitude <= 2.2f;
    }

    private IEnumerator Carry()
    {
        _carryRequested = false;
        _idle = 0f;
        yield return Fade(0f, 1f, 0.4f);
        if (!Running) yield break;

        float z = Bay >= LastWinter ? Local(_endChildSpot.position).z - 2f : (Bay + 1) * _bayLength + 2.2f;
        PlacePlayer(z);
        _eye = EyeAt(z);
        yield return Fade(1f, 0f, 0.4f);
    }

    // ------------------------------------------------------------------ doors

    private void UpdateLeaves(Vector3 local, float dt)
    {
        for (int i = 0; i < _leaves.Length; i++)
        {
            float doorZ = (i + 1) * _bayLength;
            switch (_leafState[i])
            {
                case LeafState.Open:
                    if (local.z - doorZ > 1.8f && DistanceToSwing(i, local) >= 0.7f) _leafState[i] = LeafState.Closing;
                    break;

                case LeafState.Closing:
                    _leafTime[i] = Mathf.Min(1f, _leafTime[i] + dt / 0.45f);
                    SetLeaf(i, _leafOpenAngle * (1f - _leafTime[i] * _leafTime[i]));
                    if (_leafTime[i] < 1f) break;
                    _leafState[i] = LeafState.Closed;
                    _leafTime[i] = 0f;
                    SetBlock(_leaves[i].Block, true);
                    PlayAt(_slamClip, _leaves[i].Hinge.position + Vector3.up, 0.9f);
                    break;

                case LeafState.Opening:
                    _leafTime[i] = Mathf.Min(1f, _leafTime[i] + dt / 2.2f);
                    SetLeaf(i, _leafOpenAngle * Mathf.SmoothStep(0f, 1f, _leafTime[i]));
                    if (_leafTime[i] >= 1f) _leafState[i] = LeafState.Reopened;
                    break;
            }
        }
    }

    private void SetLeaf(int i, float angle) => _leaves[i].Hinge.localRotation = Quaternion.Euler(0f, angle, 0f);

    // Flat distance from the player to the quarter disc the leaf sweeps.
    private float DistanceToSwing(int i, Vector3 local)
    {
        Vector3 hinge = Local(_leaves[i].Hinge.position);
        Vector2 to = new Vector2(local.x - hinge.x, local.z - hinge.z);
        float angle = Mathf.Atan2(-to.y, to.x) * Mathf.Rad2Deg;
        if (angle >= _leafOpenAngle && angle <= 0f) return Mathf.Max(0f, to.magnitude - _leafWidth);
        return Mathf.Min(DistanceToLeaf(to, 0f), DistanceToLeaf(to, _leafOpenAngle));
    }

    private float DistanceToLeaf(Vector2 point, float angle)
    {
        float rad = angle * Mathf.Deg2Rad;
        Vector2 along = new Vector2(Mathf.Cos(rad), -Mathf.Sin(rad));
        return (point - along * Mathf.Clamp(Vector2.Dot(point, along), 0f, _leafWidth)).magnitude;
    }

    private static void SetBlock(Collider block, bool on)
    {
        if (block != null) block.enabled = on;
    }

    private static void PlayAt(AudioClip clip, Vector3 at, float volume)
    {
        AudioRouting.PlayOneShotAt(clip, at, AudioRouting.Bus.Sfx, volume);
    }

    // ------------------------------------------------------------------ voices

    private void QueueVoice(int winter, float delay)
    {
        _voiceQueue.Enqueue(winter);
        _voiceAt = Time.time + Scaled(delay);
    }

    private void UpdateVoices()
    {
        if (_voiceQueue.Count == 0 || Time.time < _voiceAt || Time.time < _voiceUntil) return;
        int winter = _voiceQueue.Dequeue();
        FinaleVoice line;
        string key;
        Vector3 from;
        bool behindWall = true;
        float middle = (winter + 0.5f) * _bayLength;
        switch (winter)
        {
            case 0: line = _grandfatherFirst; key = "#voice.WC_GRANDFATHER_01"; from = new Vector3(2.2f, 1.5f, middle); break;
            case 1: line = _motherFirst; key = "#voice.WC_MOTHER_01"; from = new Vector3(2.2f, 1.5f, middle); break;
            case 2: line = _motherSecond; key = "#voice.WC_MOTHER_02"; from = new Vector3(2.2f, 1.5f, middle); break;
            default:
                line = _grandfatherSecond; key = "#voice.WC_GRANDFATHER_02"; from = new Vector3(-2.2f, 1.5f, middle);
                behindWall = false;   // the window is open
                break;
        }

        string locale = string.Empty;
        AudioClip clip = line != null ? line.Resolve(out locale) : null;
        float seconds = clip != null ? clip.length : 4f;
        if (clip != null)
        {
            _voiceFilter.enabled = behindWall;
            _voice.transform.position = _set.TransformPoint(from);
            _voice.PlayOneShot(clip);
        }
        _hud.ShowVoiceSubtitle(key, seconds, locale, clip != null);
        _voiceUntil = Time.time + Scaled(seconds + 0.4f);
    }

    // ------------------------------------------------------------------ beats

    // 2015: the first real look at the child is answered with two taps on the glass.
    private void UpdateTaps(float dt)
    {
        if (_tapsLeft > 0 && Time.time >= _nextTap)
        {
            _tapsLeft--;
            _nextTap = Time.time + 0.42f;
            if (_tapClips != null && _tapClips.Length > 0)
                PlayAt(_tapClips[Random.Range(0, _tapClips.Length)], _winters[1].Glass.position, 0.55f);
        }

        if (_tapped || Bay != 1 || _child == null) return;
        _watched = SeenThroughWindow(1) ? _watched + dt : 0f;
        if (_watched < 0.7f) return;
        _tapped = true;
        _tapsLeft = 2;
        _nextTap = Time.time;
    }

    private bool SeenThroughWindow(int winter)
    {
        Vector3 eye = Local(_cam.transform.position);
        Vector3 head = Local(_child.position) + Vector3.up * 1f;
        Vector3 glass = Local(_winters[winter].Glass.position);
        if (eye.x <= glass.x || head.x >= glass.x) return false;

        Vector3 through = Vector3.Lerp(eye, head, (eye.x - glass.x) / (eye.x - head.x));
        if (Mathf.Abs(through.z - glass.z) > 0.47f || Mathf.Abs(through.y - glass.y) > 0.53f) return false;

        Vector3 v = _cam.WorldToViewportPoint(_set.TransformPoint(head));
        return v.z > 0f && v.x > 0.15f && v.x < 0.85f && v.y > 0.1f && v.y < 0.9f;
    }

    // 2020: his face is to the wall until the player is close; then the head comes round and his own stare takes over.
    private void UpdateFrozen(Vector3 local, float dt)
    {
        if (Bay != 2 || _frozenPose == null) return;
        Vector3 toPlayer = _player.transform.position - _frozen.position;
        toPlayer.y = 0f;
        if (!_frozenFollows)
        {
            if (toPlayer.magnitude > 3f) return;
            _frozenFollows = true;
            if (_oldBreathClips != null && _oldBreathClips.Length > 0)
                PlayAt(_oldBreathClips[Random.Range(0, _oldBreathClips.Length)], _frozen.position + Vector3.up * 1.5f, 0.7f);
        }
        if (!_frozenPose.HeadYaw.HasValue) return;

        float target = Mathf.Clamp(Vector3.SignedAngle(_frozen.forward, toPlayer, Vector3.up), -115f, 115f);
        float yaw = Mathf.MoveTowards(_frozenPose.HeadYaw.Value, target, 45f * dt);
        if (Mathf.Abs(yaw - target) < 3f) _frozenPose.HeadYaw = null;
        else _frozenPose.HeadYaw = yaw;
    }

    private void UpdateDarkness(Vector3 local)
    {
        // Past the old man, the lamp behind the player dies.
        if (!_lampDied && Bay >= 2 && local.z > Local(_frozenSpot.position).z + 1.5f)
        {
            _lampDied = true;
            _lampTarget[2] = 0f;
            PlayAt(_lampOutClip, _winters[2].Lamp.transform.position, 0.8f);
        }

        // 2025: the door that slammed creaks open again, onto nothing.
        int last = _leaves.Length - 1;
        if (_leafState[last] != LeafState.Closed || local.z < LastWinter * _bayLength + 3.5f) return;
        _leafState[last] = LeafState.Opening;
        _leafTime[last] = 0f;
        SetBlock(_leaves[last].Block, false);
        SetBlock(_threshold, true);
        if (_void != null) _void.SetActive(true);
        for (int i = 0; i < LastWinter; i++) _lampLevel[i] = _lampTarget[i] = 0f;
        if (_actors != null) _actors.Hide(EncounterActorId.Frozen);
        _frozen = null;
        _frozenPose = null;
        SetBlock(_frozenBlock, false);
        ShowMonster();
        PlayAt(_creakOpenClip, _leaves[last].Hinge.position + Vector3.up, 0.8f);
    }

    // It never moves while it can be seen. Every look away brings it one step nearer.
    private void UpdateMonster(Vector3 local, float dt)
    {
        if (_monster == null || _leafState[_leaves.Length - 1] != LeafState.Reopened) return;
        if (MonsterInView())
        {
            _monsterSeen = true;
            _unseen = 0f;
            if (_monsterMet) return;
            _monsterMet = true;
            PlayAt(_monsterBreathClip, _monster.position + Vector3.up * 2f, 0.7f);
            return;
        }

        if (!_monsterSeen) return;
        _unseen += dt;
        if (_unseen < 0.6f) return;
        _monsterSeen = false;
        _unseen = 0f;

        Vector3 at = Local(_monster.position);
        float z = Mathf.Min(at.z + HeadStep, local.z - NearestHead);
        if (z < at.z + 0.25f) return;
        at.z = z;
        _monster.position = _set.TransformPoint(at);
        if (_monsterBlock != null)
        {
            _monsterBlock.transform.position = _monster.position;
            _monsterBlock.enabled = true;
        }
        PlayAt(_floorCreakClip, _monster.position, 0.9f);
    }

    private bool MonsterInView()
    {
        for (float height = 0.2f; height <= 2.45f; height += 0.45f)
        {
            for (int side = -1; side <= 1; side++)
            {
                Vector3 v = _cam.WorldToViewportPoint(_monster.position + Vector3.up * height + _set.right * (side * 0.45f));
                if (v.z > 0f && v.x > -0.03f && v.x < 1.03f && v.y > -0.03f && v.y < 1.03f) return true;
            }
        }
        return false;
    }

    // ------------------------------------------------------------------ light

    // RoomLightBudget and others switch lights by their own rules, so every light is written every frame.
    private void UpdateLight(Vector3 local, float dt)
    {
        Winter now = _winters[Mathf.Min(Bay, LastWinter)];
        float ease = 1f - Mathf.Exp(-1.2f * dt);
        _ambientNow = Color.Lerp(_ambientNow, now.Ambient, ease);
        _lightScale = Mathf.MoveTowards(_lightScale, _lightTarget, _lightRate * dt);

        Color sky = _ambientNow * _lightScale;
        RenderSettings.ambientSkyColor = sky;
        RenderSettings.ambientEquatorColor = sky * 0.7f;
        RenderSettings.ambientGroundColor = sky * 0.45f;
        RenderSettings.fogColor = FogColor;
        RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, now.Fog, ease);

        bool calm = GameSettings.ReducedFlashing;
        for (int i = 0; i < _winters.Length; i++)
        {
            Winter w = _winters[i];
            _lampLevel[i] = Mathf.MoveTowards(_lampLevel[i], _lampTarget[i], dt / 0.6f);
            float flicker = 1f + (Mathf.PerlinNoise(i * 7.3f, Time.time * 3f) - 0.5f) * (calm ? 0.04f : 0.16f);
            Set(w.Lamp, w.Intensity * _lampLevel[i] * _lightScale * flicker);
            if (w.Flame != null) w.Flame.SetActive(_lampLevel[i] * _lightScale > 0.3f);
        }

        Set(_windowLight, _windowIntensity * _lightScale);
        if (_monsterLight != null)
        {
            // A spot from above and in front: brow, shoulders and hands, never the whole of it.
            if (_monster != null)
            {
                Vector3 from = _monster.position + Vector3.up * 2.85f + _set.forward * 1.35f;
                _monsterLight.transform.SetPositionAndRotation(from, Quaternion.LookRotation(_monster.position + Vector3.up * 1.75f - from));
            }
            Set(_monsterLight, _monster != null ? _monsterIntensity * _lightScale : 0f);
        }

        if (_niche)
        {
            _nicheLevel = Mathf.MoveTowards(_nicheLevel, 1f, _nicheRate * dt);
            Set(_endLight, _mirrorIntensity * _nicheLevel);
        }
        else
        {
            // Dark until the player is well into the last winter.
            if (local.z > LastWinter * _bayLength + 2.5f) _endLevel = Mathf.MoveTowards(_endLevel, 1f, dt / 2f);
            Set(_endLight, _endIntensity * _endLevel * _lightScale);
        }

        if (_handFill != null) _handFill.enabled = _savedHandFill && _lightScale > 0.5f;
    }

    private static void Set(Light light, float intensity)
    {
        if (light == null) return;
        light.intensity = intensity;
        light.enabled = intensity > 0.001f;
    }

    // ------------------------------------------------------------------ the mirror

    private IEnumerator MirrorScene()
    {
        _finale = true;
        Bay = EndRoom;
        bool calm = GameSettings.ReducedFlashing;

        // Every light goes out; softer and shorter for photosensitive players.
        _lightTarget = 0f;
        _lightRate = calm ? 5f : 1000f;
        _niche = false;
        PlayAt(_lampOutClip, _endChildSpot.position + Vector3.up * 2f, 0.9f);
        yield return Wait(calm ? 0.2f : 0.05f);
        if (!Running) yield break;

        foreach (Winter w in _winters)
            if (w.Outside != null) w.Outside.SetActive(false);
        if (_actors != null)
        {
            _actors.Hide(EncounterActorId.Karakoncolos);
            _actors.Hide(EncounterActorId.Frozen);
            _actors.Hide(EncounterActorId.Child);
        }
        _child = _monster = _frozen = null;
        StopSound(_windowWind);
        StopSound(_clock);
        yield return Wait(calm ? 0.3f : 0.85f);
        if (!Running) yield break;

        // The child is not in the room any more: it is behind the glass, and the glass is suddenly very near.
        if (_mirrorDistance > 0f)
        {
            PlacePlayer(Local(_behindGlassSpot.position).z - _mirrorDistance);
            if (_look != null) _look.SetPitch(15f);   // down to its face
        }
        PlaceChild(_behindGlassSpot, 22f, 0f);
        if (_endLight != null)
        {
            if (_mirrorLightSpot != null) _endLight.transform.position = _mirrorLightSpot.position;
            _endLight.color = _mirrorColor;
            _endLight.shadows = LampShadows;   // the wall keeps it inside the frame
        }
        _niche = true;
        _nicheLevel = 0f;
        _nicheRate = calm ? 4f : 1000f;
        _hud.ShowSystemMessage("#voice.CHILD_04", 3.5f, true);

        yield return Wait(3.5f);
        if (Running) yield return Fade(0f, 1f, 1.8f);
    }

    private IEnumerator Wait(float seconds)
    {
        seconds = Scaled(seconds);
        for (float t = 0f; t < seconds && Running; t += Time.deltaTime)
        {
            Tick();
            yield return null;
        }
    }

    // Its own fade, because the scene has to keep running underneath.
    private IEnumerator Fade(float from, float to, float seconds)
    {
        seconds = Scaled(seconds);
        for (float t = 0f; t < seconds && Running; t += Time.deltaTime)
        {
            _hud.SetFade(Mathf.Lerp(from, to, t / seconds));
            Tick();
            yield return null;
        }
        if (Running) _hud.SetFade(to);
    }
}
