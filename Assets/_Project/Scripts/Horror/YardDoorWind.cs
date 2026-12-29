using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// If the player leaves <c>Door_Yard</c> open (including after loading a save with it open), a winter gust
/// catches the door after 25-45 s: the open leaf shudders and creaks, nearby candles dip and tremble for 2-3 s
/// without going out, and the door slams shut on its own while staying unlocked and usable. Waits and tries
/// again whenever the doorway, player, creatures, or story systems make a slam unsafe, and spaces gusts by at
/// least 150 s.
/// </summary>
public class YardDoorWind : MonoBehaviour
{
    private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");

    [Header("Timing (seconds)")]
    [SerializeField] private float _minOpenDelay = 25f;
    [SerializeField] private float _maxOpenDelay = 45f;
    [SerializeField] private float _minGustInterval = 150f;
    [SerializeField] private float _minGustDuration = 2.2f;
    [SerializeField] private float _maxGustDuration = 2.8f;
    [SerializeField] private float _recoverSeconds = 0.35f;
    [SerializeField] private float _retryDelay = 3f;
    [SerializeField] private float _abortRetryDelay = 8f;

    [Header("Clearance & Reach (metres)")]
    [SerializeField] private float _minPlayerDistance = 1.6f;
    [SerializeField] private float _minCreatureDistance = 3f;
    [SerializeField] private float _candleRadius = 8f;

    [Header("Feel")]
    [SerializeField] private float _slamViolence = 3.5f;
    [SerializeField] private float _windPeakVolume = 0.72f;

    private struct CandleTarget
    {
        public Transform Flame;
        public MeshRenderer FlameRenderer;
        public Light Light;
        public OilLampFlicker Flicker;
        public Vector3 BaseFlamePosition;
        public Quaternion BaseFlameRotation;
        public Vector3 BaseFlameScale;
        public Color BaseFlameColor;
        public float BaseLightIntensity;
        public float BaseLightRange;
        public float Proximity;
        public Vector3 LeanAxisLocal;
        public Vector3 FlutterAxisLocal;
        public float Seed;
        public bool ActiveInGust;
    }

    private Door _yardDoor;
    private Transform _player;
    private Transform _stalkerFigure;
    private PlayerInputReader _input;
    private DoorVoiceSystem _doorVoice;
    private PhoneSystem _phone;
    private InterrogationSystem _interrogation;
    private BehindYouDirector _behind;
    private IntroCinematicPlayer _intro;
    private DoorDeathSequence _doorDeath;
    private OutdoorStalker _stalker;
    private EncounterActors _actors;
    private Image _fadeImage;

    private Vector3 _doorPoint;
    private float _doorFloorY;
    private Transform[] _creatures = new Transform[0];
    private CandleTarget[] _candles = new CandleTarget[0];
    private MaterialPropertyBlock _flameBlock;

    private AudioSource _windSource;
    private AudioClip _windClip;

    private float _openElapsed;
    private float _armedDelay;
    private float _nextGustAllowedAt;
    private float _retryAt;

    private bool _gusting;
    private float _gustTime;
    private float _gustDuration;
    private float _gustSeed;
    private bool _rattlePlayed;
    private float _openSign = 1f;
    private float _doorSwayDegrees;
    private Quaternion _doorBeforeSway;
    private bool _doorSwayApplied;

    private bool _recovering;
    private float _recoverTime;
    private bool _candlesModified;

    /// <summary>Supplies references already cached by <see cref="OutdoorStalker"/> at startup.</summary>
    public void Configure(Door yardDoor, Transform player, Transform stalkerFigure)
    {
        if (yardDoor != null) _yardDoor = yardDoor;
        if (player != null) _player = player;
        if (stalkerFigure != null) _stalkerFigure = stalkerFigure;
    }

    private void Start()
    {
        if (_yardDoor == null)
        {
            Door[] doors = FindObjectsByType<Door>(FindObjectsInactive.Include);
            for (int i = 0; i < doors.Length; i++)
                if (doors[i] != null && doors[i].name == "Door_Yard") { _yardDoor = doors[i]; break; }
        }
        if (_yardDoor == null)
        {
            enabled = false;
            return;
        }

        _doorPoint = _yardDoor.ClosedCenter;
        _doorFloorY = _yardDoor.transform.position.y;

        if (_player == null)
        {
            FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
            if (fpc != null) _player = fpc.transform;
        }
        _input = FindAnyObjectByType<PlayerInputReader>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _interrogation = FindAnyObjectByType<InterrogationSystem>();
        _behind = FindAnyObjectByType<BehindYouDirector>();
        _intro = FindAnyObjectByType<IntroCinematicPlayer>();
        _doorDeath = FindAnyObjectByType<DoorDeathSequence>();
        _stalker = GetComponent<OutdoorStalker>();
        if (_stalker == null) _stalker = FindAnyObjectByType<OutdoorStalker>();
        _actors = FindAnyObjectByType<EncounterActors>(FindObjectsInactive.Include);

        HudMessages hud = FindAnyObjectByType<HudMessages>();
        if (hud != null)
        {
            Transform fade = hud.transform.Find("Fade");
            if (fade != null) _fadeImage = fade.GetComponent<Image>();
        }

        CacheAudio();
        CacheCreatures();
        CacheCandles();
        _flameBlock = new MaterialPropertyBlock();
    }

    private void OnDisable()
    {
        StopGustAudio();
        if (_doorSwayApplied && _yardDoor != null && _yardDoor.IsOpen)
            _yardDoor.transform.localRotation = _doorBeforeSway;
        _doorSwayApplied = false;
        _doorSwayDegrees = 0f;
        _gusting = false;
        _recovering = false;
        RestoreCandles();
    }

    private void Update()
    {
        if (_yardDoor == null || Time.timeScale <= 0f) return;

        if (_recovering)
        {
            if (!NightEvents.IsRunning)
            {
                _recovering = false;
                RestoreCandles();
            }
            else
            {
                _recoverTime += Time.deltaTime;
                float remain = 1f - Mathf.Clamp01(_recoverTime / Mathf.Max(0.05f, _recoverSeconds));
                if (remain <= 0f)
                {
                    _recovering = false;
                    RestoreCandles();
                }
                else
                {
                    ApplyCandles(remain * remain, _gustTime + _recoverTime);
                }
            }
        }

        if (_gusting)
        {
            TickGust();
            return;
        }

        if (!_yardDoor.IsOpen)
        {
            _openElapsed = 0f;
            _armedDelay = 0f;
            return;
        }

        if (!NightEvents.IsRunning || IsFadeOrCutscene()) return;

        if (_armedDelay <= 0f) _armedDelay = Random.Range(_minOpenDelay, _maxOpenDelay);
        _openElapsed += Time.deltaTime;

        if (_openElapsed < _armedDelay || Time.time < _nextGustAllowedAt || Time.time < _retryAt) return;
        if (IsBlocked())
        {
            _retryAt = Time.time + _retryDelay;
            return;
        }

        StartGust();
    }

    // Door.Update writes the open leaf pose every frame; layer the wind shudder on top while the gust lasts.
    private void LateUpdate()
    {
        if (!_gusting || _yardDoor == null || !_yardDoor.IsOpen || Time.timeScale <= 0f)
        {
            _doorSwayApplied = false;
            return;
        }
        _doorBeforeSway = _yardDoor.transform.localRotation;
        _yardDoor.transform.localRotation = _doorBeforeSway * Quaternion.Euler(0f, _doorSwayDegrees, 0f);
        _doorSwayApplied = true;
    }

    // ------------------------------------------------------------------ gust lifecycle

    private void StartGust()
    {
        _gusting = true;
        _recovering = false;
        _gustTime = 0f;
        _gustDuration = Random.Range(_minGustDuration, _maxGustDuration);
        _gustSeed = Random.value * 97f;
        _rattlePlayed = false;
        _doorSwayDegrees = 0f;

        Quaternion delta = Quaternion.Inverse(_yardDoor.ClosedLocalRotation) * _yardDoor.transform.localRotation;
        float openYaw = delta.eulerAngles.y;
        if (openYaw > 180f) openYaw -= 360f;
        _openSign = openYaw < 0f ? -1f : 1f;

        BeginCandles();
        StartGustAudio();
        FoleyBank.Play(Foley.CradleCreak, _doorPoint, 0.55f, ProceduralAudio.Creak(), 20f);
    }

    private void TickGust()
    {
        if (!_yardDoor.IsOpen)
        {
            // Player shut the door mid-gust: let the draught die down and count this gust toward the cooldown.
            EndGust(false);
            _nextGustAllowedAt = Time.time + _minGustInterval;
            _openElapsed = 0f;
            _armedDelay = 0f;
            if (NightEvents.IsRunning) BeginRecovery();
            else RestoreCandles();
            return;
        }

        if (IsBlocked())
        {
            // Unsafe or interrupted before the slam: restore immediately and try again later.
            EndGust(true);
            _retryAt = Time.time + _abortRetryDelay;
            return;
        }

        _gustTime += Time.deltaTime;
        float u = Mathf.Clamp01(_gustTime / Mathf.Max(0.1f, _gustDuration));

        if (!_rattlePlayed && u >= 0.42f)
        {
            _rattlePlayed = true;
            AudioClip rattle = FoleyBank.Get(Foley.LockRattle);
            if (rattle != null) AudioRouting.PlayOneShotAt(rattle, _doorPoint, AudioRouting.Bus.Sfx, 0.42f, 1.5f, 18f);
        }

        // Swells quickly as the gust pushes in, peaks before the slam.
        float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.24f)) * (0.72f + 0.28f * Mathf.Sin(u * Mathf.PI * 0.85f));
        UpdateGustAudio(env, u);

        float motionScale = GameSettings.ReducedMotion ? 0.35f : 1f;
        float wobble = (Mathf.PerlinNoise(_gustSeed, _gustTime * 9.5f) - 0.5f) * 5.2f * motionScale
            + Mathf.Sin(_gustTime * 27f + _gustSeed) * 1.1f * motionScale;
        float inwardPull = -_openSign * Mathf.SmoothStep(0f, 1f, u) * 9.5f;
        _doorSwayDegrees = inwardPull + wobble * env;

        ApplyCandles(env, _gustTime);

        if (_gustTime < _gustDuration) return;

        EndGust(false);
        if (_yardDoor.IsOpen && !IsBlocked())
        {
            _yardDoor.SlamShut(_slamViolence);
            _nextGustAllowedAt = Time.time + _minGustInterval;
            _openElapsed = 0f;
            _armedDelay = 0f;
            BeginRecovery();
        }
        else
        {
            RestoreCandles();
            _retryAt = Time.time + _abortRetryDelay;
        }
    }

    private void EndGust(bool restoreCandlesNow)
    {
        _gusting = false;
        _doorSwayDegrees = 0f;
        if (_doorSwayApplied && _yardDoor != null && _yardDoor.IsOpen)
            _yardDoor.transform.localRotation = _doorBeforeSway;
        _doorSwayApplied = false;
        StopGustAudio();
        if (restoreCandlesNow) RestoreCandles();
    }

    private void BeginRecovery()
    {
        if (!_candlesModified) return;
        _recovering = true;
        _recoverTime = 0f;
    }

    // ------------------------------------------------------------------ safety checks (zero allocations / strings)

    private bool IsFadeOrCutscene()
    {
        if (_fadeImage != null && _fadeImage.color.a > 0.02f) return true;
        if (_intro != null && _intro.IsPlaying) return true;
        if (Flashback1985Director.IsRunning || InterrogationSystem.IsDawnPlaying) return true;
        if (_interrogation != null && _interrogation.IsActive) return true;
        if (_doorDeath != null && _doorDeath.Running) return true;
        return false;
    }

    private bool IsBlocked()
    {
        if (!NightEvents.IsRunning || _yardDoor == null || _yardDoor.HoldOpen) return true;
        if (IsFadeOrCutscene()) return true;
        if (_input != null && !_input.GameplayEnabled && !HideSpot.IsPlayerHidden) return true;
        if (HuntDirector.IsHunting || EncounterDirector.Busy) return true;
        if (NightManager.StagedScene || CellarChild.IsPresent) return true;
        if (WellInteractable.AnyBusy || (_stalker != null && !_stalker.enabled)) return true;
        if (NightEvents.DoorEncounterActive || (_doorVoice != null && _doorVoice.EncounterActive)) return true;
        if (_phone != null && _phone.Busy) return true;
        if (_behind != null && _behind.EncounterActive) return true;
        if (_player != null && IsNearDoor(_player.position, _minPlayerDistance * _minPlayerDistance)) return true;
        if (AnyCreatureNearDoor()) return true;
        return false;
    }

    private bool AnyCreatureNearDoor()
    {
        float maxSqr = _minCreatureDistance * _minCreatureDistance;
        for (int i = 0; i < _creatures.Length; i++)
        {
            Transform c = _creatures[i];
            if (c != null && c.gameObject.activeInHierarchy && IsNearDoor(c.position, maxSqr)) return true;
        }
        return false;
    }

    private bool IsNearDoor(Vector3 worldPos, float maxFlatSqr)
    {
        if (Mathf.Abs(worldPos.y - _doorFloorY) > 2.5f) return false;
        float dx = worldPos.x - _doorPoint.x;
        float dz = worldPos.z - _doorPoint.z;
        return dx * dx + dz * dz < maxFlatSqr;
    }

    // ------------------------------------------------------------------ candles

    private void BeginCandles()
    {
        _candlesModified = false;
        for (int i = 0; i < _candles.Length; i++)
        {
            CandleTarget c = _candles[i];
            bool lit = (c.Flicker == null || !c.Flicker.IsExtinguished)
                && (c.Flame == null || c.Flame.gameObject.activeInHierarchy)
                && (c.Light == null || c.Light.intensity > 0.001f);
            c.ActiveInGust = lit;
            if (lit && c.Flicker == null && c.Light != null)
            {
                c.BaseLightIntensity = c.Light.intensity;
                c.BaseLightRange = c.Light.range;
            }
            _candles[i] = c;
            if (lit) _candlesModified = true;
        }
    }

    private void ApplyCandles(float strength, float time)
    {
        if (!_candlesModified) return;
        bool calm = GameSettings.ReducedFlashing;

        for (int i = 0; i < _candles.Length; i++)
        {
            CandleTarget c = _candles[i];
            if (!c.ActiveInGust) continue;
            if ((c.Flicker != null && c.Flicker.IsExtinguished) || (c.Flame != null && !c.Flame.gameObject.activeInHierarchy))
                continue;

            float reach = strength * c.Proximity;
            float lightMul;
            float scaleY;
            float scaleXZ;
            float leanDeg;
            float flutterDeg;

            if (calm)
            {
                // Reduced flashing: gentle slow sag and soft sway, never below 0.68.
                float drift = Mathf.PerlinNoise(c.Seed, time * 1.4f);
                lightMul = Mathf.Clamp(1f - reach * (0.20f + 0.10f * drift), 0.68f, 1f);
                scaleY = Mathf.Lerp(1f, 0.80f, reach * (0.75f + 0.25f * drift));
                scaleXZ = Mathf.Lerp(1f, 0.92f, reach);
                leanDeg = reach * (11f + 4f * drift);
                flutterDeg = (drift - 0.5f) * 4f * reach;
            }
            else
            {
                float n1 = Mathf.PerlinNoise(c.Seed, time * 10.5f);
                float n2 = Mathf.PerlinNoise(c.Seed + 23.7f, time * 22f);
                float turb = n1 * 0.65f + n2 * 0.35f;
                // Guttering dip and tremble: visibly shaken, never snuffed out.
                lightMul = Mathf.Clamp(1f - reach * (0.32f + 0.42f * turb), 0.22f, 1f);
                scaleY = Mathf.Lerp(1f, 0.48f, reach * (0.45f + 0.55f * turb));
                scaleXZ = Mathf.Lerp(1f, 0.84f, reach * (0.5f + 0.5f * n2));
                leanDeg = reach * (14f + 16f * turb);
                flutterDeg = (n2 - 0.5f) * 14f * reach;
            }

            if (c.Flicker != null)
            {
                c.Flicker.SetScareMultiplier(lightMul);
            }
            else if (c.Light != null)
            {
                c.Light.intensity = c.BaseLightIntensity * lightMul;
                c.Light.range = c.BaseLightRange * Mathf.Lerp(1f, 0.88f, 1f - lightMul);
            }

            if (c.Flame != null)
            {
                Quaternion lean = Quaternion.AngleAxis(leanDeg, c.LeanAxisLocal)
                    * Quaternion.AngleAxis(flutterDeg, c.FlutterAxisLocal);
                c.Flame.localRotation = lean * c.BaseFlameRotation;
                c.Flame.localScale = new Vector3(
                    c.BaseFlameScale.x * scaleXZ,
                    c.BaseFlameScale.y * scaleY,
                    c.BaseFlameScale.z * scaleXZ);
            }

            if (c.FlameRenderer != null && _flameBlock != null)
            {
                float glow = Mathf.Lerp(calm ? 0.82f : 0.62f, 1f, lightMul);
                _flameBlock.SetColor(BaseColorProp, new Color(
                    c.BaseFlameColor.r * glow,
                    c.BaseFlameColor.g * glow,
                    c.BaseFlameColor.b * glow,
                    c.BaseFlameColor.a));
                c.FlameRenderer.SetPropertyBlock(_flameBlock);
            }
        }
    }

    private void RestoreCandles()
    {
        if (!_candlesModified) return;
        for (int i = 0; i < _candles.Length; i++)
        {
            CandleTarget c = _candles[i];
            if (!c.ActiveInGust) continue;

            if (c.Flicker != null)
            {
                c.Flicker.SetScareMultiplier(1f);
            }
            else if (c.Light != null && (c.Flame == null || c.Flame.gameObject.activeInHierarchy))
            {
                c.Light.intensity = c.BaseLightIntensity;
                c.Light.range = c.BaseLightRange;
            }

            if (c.Flame != null)
            {
                c.Flame.localPosition = c.BaseFlamePosition;
                c.Flame.localRotation = c.BaseFlameRotation;
                c.Flame.localScale = c.BaseFlameScale;
            }
            if (c.FlameRenderer != null) c.FlameRenderer.SetPropertyBlock(null);

            c.ActiveInGust = false;
            _candles[i] = c;
        }
        _candlesModified = false;
    }

    // ------------------------------------------------------------------ audio

    private void CacheAudio()
    {
        AmbientAudio ambient = FindAnyObjectByType<AmbientAudio>();
        if (ambient != null)
        {
            AudioSource ambientSource = ambient.GetComponent<AudioSource>();
            if (ambientSource != null) _windClip = ambientSource.clip;
        }
        if (_windClip == null) _windClip = ProceduralAudio.Wind();

        GameObject host = new GameObject("YardDoorWindAudio");
        host.transform.SetParent(transform, false);
        host.transform.position = _doorPoint;
        _windSource = host.AddComponent<AudioSource>();
        _windSource.playOnAwake = false;
        _windSource.loop = true;
        _windSource.spatialBlend = 1f;
        _windSource.rolloffMode = AudioRolloffMode.Linear;
        _windSource.minDistance = 1.5f;
        _windSource.maxDistance = 22f;
        _windSource.volume = 0f;
        _windSource.clip = _windClip;
        AudioRouting.Route(_windSource, AudioRouting.Bus.Sfx);
    }

    private void StartGustAudio()
    {
        if (_windSource == null || _windClip == null) return;
        _windSource.transform.position = _doorPoint;
        _windSource.time = _windClip.length > 1f ? Random.Range(0f, _windClip.length * 0.7f) : 0f;
        _windSource.pitch = 0.94f;
        _windSource.volume = 0f;
        _windSource.Play();
    }

    private void UpdateGustAudio(float env, float u)
    {
        if (_windSource == null || !_windSource.isPlaying) return;
        _windSource.volume = Mathf.Clamp01(env * _windPeakVolume) * AudioRouting.GetBusVolume(AudioRouting.Bus.Sfx);
        _windSource.pitch = Mathf.Lerp(0.94f, 1.14f, u);
    }

    private void StopGustAudio()
    {
        if (_windSource == null) return;
        _windSource.Stop();
        _windSource.volume = 0f;
    }

    // ------------------------------------------------------------------ startup caching

    private void CacheCreatures()
    {
        List<Transform> list = new List<Transform>(10);
        void AddUnique(Transform t)
        {
            if (t == null || list.Contains(t)) return;
            list.Add(t);
        }

        AddUnique(_stalkerFigure);
        if (_actors != null)
        {
            GameObject k = _actors.Get(EncounterActorId.Karakoncolos);
            GameObject f = _actors.Get(EncounterActorId.Frozen);
            GameObject ch = _actors.Get(EncounterActorId.Child);
            if (k != null) AddUnique(k.transform);
            if (f != null) AddUnique(f.transform);
            if (ch != null) AddUnique(ch.transform);
        }

        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t == null || !t.gameObject.scene.IsValid()) continue;
            string n = t.name;
            if (n == "Figure_Stalker" || n == "Figure_Door" || n == "Figure_Behind"
                || n == "Figure_Peeker" || n == "Figure_Window")
                AddUnique(t);
        }

        foreach (MonsterPresence p in FindObjectsByType<MonsterPresence>(FindObjectsInactive.Include))
            if (p != null) AddUnique(p.transform);
        foreach (FrozenPresence p in FindObjectsByType<FrozenPresence>(FindObjectsInactive.Include))
            if (p != null) AddUnique(p.transform);
        foreach (ChildPresence p in FindObjectsByType<ChildPresence>(FindObjectsInactive.Include))
            if (p != null) AddUnique(p.transform);

        _creatures = list.ToArray();
    }

    private void CacheCandles()
    {
        OilLampFlicker[] flickers = FindObjectsByType<OilLampFlicker>(FindObjectsInactive.Include);
        List<CandleTarget> list = new List<CandleTarget>(4);
        float maxSqr = _candleRadius * _candleRadius;

        for (int i = 0; i < flickers.Length; i++)
        {
            OilLampFlicker flicker = flickers[i];
            if (flicker == null || flicker.transform.parent == null) continue;
            Transform root = flicker.transform.parent;
            Transform flame = root.Find("Flame");
            if (flame == null) continue;

            Vector3 pos = root.position;
            if (pos.y < _doorFloorY - 0.5f || pos.y > _doorFloorY + 2.8f) continue;
            Vector3 fromDoor = pos - _doorPoint;
            fromDoor.y = 0f;
            float flatSqr = fromDoor.sqrMagnitude;
            if (flatSqr > maxSqr) continue;

            float flatDist = Mathf.Sqrt(flatSqr);
            Vector3 windDir = flatDist > 0.01f ? fromDoor / flatDist : Vector3.right;
            Vector3 leanWorld = Vector3.Cross(Vector3.up, windDir).normalized;
            Vector3 leanLocal = root.InverseTransformDirection(leanWorld).normalized;
            Vector3 flutterLocal = root.InverseTransformDirection(windDir).normalized;

            Light light = flicker.GetComponent<Light>();
            MeshRenderer flameRenderer = flame.GetComponent<MeshRenderer>();
            Color baseColor = new Color(2f, 1.8f, 1.5f, 1f);
            if (flameRenderer != null && flameRenderer.sharedMaterial != null
                && flameRenderer.sharedMaterial.HasProperty(BaseColorProp))
                baseColor = flameRenderer.sharedMaterial.GetColor(BaseColorProp);

            list.Add(new CandleTarget
            {
                Flame = flame,
                FlameRenderer = flameRenderer,
                Light = light,
                Flicker = flicker,
                BaseFlamePosition = flame.localPosition,
                BaseFlameRotation = flame.localRotation,
                BaseFlameScale = flame.localScale,
                BaseFlameColor = baseColor,
                BaseLightIntensity = light != null ? light.intensity : 0f,
                BaseLightRange = light != null ? light.range : 0f,
                Proximity = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(flatDist / _candleRadius)),
                LeanAxisLocal = leanLocal.sqrMagnitude > 0.001f ? leanLocal : Vector3.back,
                FlutterAxisLocal = flutterLocal.sqrMagnitude > 0.001f ? flutterLocal : Vector3.right,
                Seed = (i + 1) * 31.7f
            });
        }

        _candles = list.ToArray();
    }
}
