using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Life in the main menu picture: a slow handheld camera, a candle that flickers, and now and then a candle that
/// almost dies and comes back to a table where one thing is different. Nothing is ever explained. The picture itself
/// is built by MenuDioramaBuilder. All timing is unscaled.
/// </summary>
public class MenuDiorama : MonoBehaviour
{
    private const int FrozenChange = 0, ChildChange = 1, StoolChange = 2, ColdBowlChange = 3, ChangeCount = 4;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Header("Set by MenuDioramaBuilder / Phase4Builder")]
    [SerializeField] private Transform _camera;
    [SerializeField] private Light _candle;
    [SerializeField] private Transform _flame;
    [SerializeField] private Light _moon;
    [SerializeField] private Renderer _nightSky;
    [SerializeField] private GameObject _frozen;
    [SerializeField] private GameObject _child;
    [SerializeField] private Transform _farStool;
    [SerializeField] private ParticleSystem _farSteam;
    [SerializeField] private AudioClip _creakClip;
    [SerializeField] private AudioClip _breathClip;
    [SerializeField, Tooltip("The scare waits while this is hidden (settings, credits, archive, first-run notice).")]
    private GameObject _mainPanel;

    [Header("Camera")]
    [SerializeField] private float _driftMetres = 0.004f;
    [SerializeField] private float _driftDegrees = 0.25f;
    [SerializeField] private float _parallaxMetres = 0.016f;
    [SerializeField] private float _parallaxDegrees = 0.35f;

    [Header("Candle")]
    [SerializeField, Range(0f, 0.5f)] private float _flicker = 0.15f;

    [Header("Gutter")]
    [SerializeField] private Vector2 _firstGutter = new Vector2(20f, 34f);
    [SerializeField] private Vector2 _gutterInterval = new Vector2(28f, 55f);
    [SerializeField] private Vector2 _gutterDuration = new Vector2(0.3f, 0.7f);
    [SerializeField, Tooltip("On: a gutter that undoes a change does not bring the next one; changes and normality alternate.")]
    private bool _restBetweenChanges = true;
    [SerializeField] private Vector3 _stoolPull = new Vector3(0.1f, 0f, 0.46f);
    [SerializeField] private float _stoolPullYaw = 35f;
    [SerializeField] private float _creakVolume = 0.16f;
    [SerializeField] private float _breathVolume = 0.22f;

    private Vector3 _cameraPosition;
    private Quaternion _cameraRotation;
    private Vector2 _parallax;
    private Vector3 _lightPosition;
    private Vector3 _flameScale;
    private float _candleIntensity;
    private float _moonIntensity;
    private Color _skyColor;
    private MaterialPropertyBlock _skyBlock;
    private Vector3 _stoolPosition;
    private Quaternion _stoolRotation;
    private Quaternion _childRotation;

    private Coroutine _gutter;
    private float _gutterLevel = 1f;
    private float _appliedGutterLevel = 1f;
    private float _outLevel = 1f;
    private float _countdown;
    private float _seed;
    private int _active = -1;
    private int _last = -1;
    private bool _reducedMotion;
    private bool _extinguishing;

    private bool ScarePaused => _mainPanel != null && !_mainPanel.activeInHierarchy;

    private void Awake()
    {
        _seed = Random.value * 100f;
        _countdown = Random.Range(_firstGutter.x, _firstGutter.y);

        if (_camera != null)
        {
            _cameraPosition = _camera.position;
            _cameraRotation = _camera.rotation;
        }
        if (_candle != null)
        {
            _candleIntensity = _candle.intensity;
            _lightPosition = _candle.transform.position;
        }
        if (_flame != null) _flameScale = _flame.localScale;
        if (_moon != null) _moonIntensity = _moon.intensity;
        if (_nightSky != null && _nightSky.sharedMaterial != null)
        {
            _skyColor = _nightSky.sharedMaterial.GetColor(BaseColorId);
            _skyBlock = new MaterialPropertyBlock();
        }
        if (_farStool != null)
        {
            _stoolPosition = _farStool.position;
            _stoolRotation = _farStool.rotation;
        }
        if (_child != null)
        {
            _childRotation = _child.transform.rotation;
            _child.SetActive(false);
        }
        if (_frozen != null) _frozen.SetActive(false);
    }

    private void OnEnable()
    {
        GameSettings.SettingsChanged += ReadSettings;
        ReadSettings();
    }

    private void OnDisable() => GameSettings.SettingsChanged -= ReadSettings;

    private void ReadSettings() => _reducedMotion = GameSettings.ReducedMotion;

    private void Update()
    {
        float t = Time.unscaledTime;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        if (!_extinguishing && _gutter == null && !ScarePaused)
        {
            _countdown -= dt;
            if (_countdown <= 0f) _gutter = StartCoroutine(Gutter());
        }

        MoveCamera(t, dt);
        BurnCandle(t);
        DimOutside();
    }

    /// <summary>Puts the candle out for good (a game is starting).</summary>
    public void Extinguish(float duration)
    {
        if (_extinguishing) return;
        _extinguishing = true;
        if (_gutter != null) StopCoroutine(_gutter);
        _gutter = null;
        StartCoroutine(Die(duration));
    }

    private IEnumerator Die(float duration)
    {
        float from = _outLevel;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            _outLevel = Mathf.Lerp(from, 0f, Mathf.SmoothStep(0f, 1f, t / duration));
            yield return null;
        }
        _outLevel = 0f;
    }

    private void MoveCamera(float t, float dt)
    {
        if (_camera == null) return;

        Vector2 pointer = Vector2.zero;
        if (!_reducedMotion && Mouse.current != null && Application.isFocused && Screen.width > 0 && Screen.height > 0)
        {
            Vector2 p = Mouse.current.position.ReadValue();
            pointer = new Vector2(Mathf.Clamp(p.x / Screen.width * 2f - 1f, -1f, 1f), Mathf.Clamp(p.y / Screen.height * 2f - 1f, -1f, 1f));
        }
        _parallax = Vector2.Lerp(_parallax, pointer, 1f - Mathf.Exp(-2f * dt));

        if (_reducedMotion)
        {
            _camera.SetPositionAndRotation(_cameraPosition, _cameraRotation);
            return;
        }

        float x = Noise(1f, t * 0.13f), y = Noise(2f, t * 0.17f);
        float pitch = Noise(3f, t * 0.11f), yaw = Noise(4f, t * 0.09f), roll = Noise(5f, t * 0.07f);
        Vector3 offset = new Vector3(x * _driftMetres + _parallax.x * _parallaxMetres, y * _driftMetres + _parallax.y * _parallaxMetres * 0.6f, 0f);
        // Turning back a little against the sideways step keeps the table in place and lets the depth move.
        Vector3 turn = new Vector3(pitch * _driftDegrees + _parallax.y * _parallaxDegrees * 0.6f,
            yaw * _driftDegrees - _parallax.x * _parallaxDegrees, roll * _driftDegrees * 0.4f);
        _camera.SetPositionAndRotation(_cameraPosition + _cameraRotation * offset, _cameraRotation * Quaternion.Euler(turn));
    }

    // Perlin noise around zero, roughly -1..1.
    private float Noise(float channel, float t) => (Mathf.PerlinNoise(_seed + channel * 13.7f, t) - 0.5f) * 2f;

    private void BurnCandle(float t)
    {
        bool calm = GameSettings.ReducedFlashing;
        float amount = calm ? _flicker * 0.25f : _flicker;
        float n = Noise(6f, t * 2.1f) * 0.65f + Noise(7f, t * (calm ? 3f : 9f)) * 0.35f;
        float level = _gutterLevel * _outLevel;

        if (_candle != null)
        {
            _candle.intensity = _candleIntensity * level * (1f + n * amount);
            Vector3 sway = calm || _reducedMotion ? Vector3.zero : new Vector3(Noise(8f, t * 3.1f), 0f, Noise(9f, t * 2.7f)) * 0.004f;
            _candle.transform.position = _lightPosition + sway;
        }
        if (_flame != null)
        {
            float width = (0.3f + 0.7f * _gutterLevel) * _outLevel;
            float height = (0.18f + 0.82f * _gutterLevel) * _outLevel * (1f + n * amount * 1.8f);
            _flame.localScale = Vector3.Scale(_flameScale, new Vector3(width, height, width));
            _flame.localRotation = Quaternion.Euler(0f, 0f, calm ? 0f : Noise(10f, t * 1.7f) * 6f);
        }
    }

    // The window darkens with the candle, so that nobody sees the change being made out there.
    private void DimOutside()
    {
        if (_gutterLevel == _appliedGutterLevel) return;
        _appliedGutterLevel = _gutterLevel;
        float k = Mathf.Lerp(0.15f, 1f, _gutterLevel);
        if (_moon != null) _moon.intensity = _moonIntensity * k;
        if (_skyBlock == null) return;
        Color c = _skyColor * k;
        c.a = 1f;
        _skyBlock.SetColor(BaseColorId, c);
        _nightSky.SetPropertyBlock(_skyBlock);
    }

    private IEnumerator Gutter()
    {
        // Photosensitive players get one slow dim and a slow return instead of a sputtering flame.
        bool calm = GameSettings.ReducedFlashing;
        float duration = Random.Range(_gutterDuration.x, _gutterDuration.y);
        float down = calm ? 1.5f : duration * 0.25f;
        float hold = calm ? duration : duration * 0.5f;
        float up = calm ? 1.8f : duration * 0.25f;
        float low = calm ? 0.12f : 0.05f;

        for (float t = 0f; t < down; t += Time.unscaledDeltaTime)
        {
            float k = t / down;
            float sputter = calm ? 0f : Noise(11f, t * 30f) * 0.25f * (1f - k);
            _gutterLevel = Mathf.Clamp01(Mathf.Lerp(1f, low, Mathf.SmoothStep(0f, 1f, k)) + sputter);
            yield return null;
        }

        _gutterLevel = low;
        yield return null;
        int appeared = ChangeOneThing();
        Play(_creakClip, _farStool, _creakVolume);

        for (float t = 0f; t < hold; t += Time.unscaledDeltaTime)
        {
            _gutterLevel = calm ? low : Mathf.Clamp01(low + Noise(12f, t * 24f) * 0.05f);
            yield return null;
        }
        if (appeared == FrozenChange) Play(_breathClip, _frozen.transform, _breathVolume);
        for (float t = 0f; t < up; t += Time.unscaledDeltaTime)
        {
            float k = t / up;
            float sputter = calm ? 0f : Noise(13f, t * 26f) * 0.2f * (1f - k);
            _gutterLevel = Mathf.Clamp01(Mathf.Lerp(low, 1f, Mathf.SmoothStep(0f, 1f, k)) + sputter);
            yield return null;
        }

        _gutterLevel = 1f;
        _countdown = Random.Range(_gutterInterval.x, _gutterInterval.y);
        _gutter = null;
    }

    private static void Play(AudioClip clip, Transform at, float volume)
    {
        if (clip != null && at != null) AudioRouting.PlayOneShotAt(clip, at.position, AudioRouting.Bus.Sfx, volume);
    }

    // Undoes the last change, then (unless resting) makes a different one. Returns the new change or -1.
    private int ChangeOneThing()
    {
        if (_active >= 0)
        {
            Set(_active, false);
            _active = -1;
            if (_restBetweenChanges) return -1;
        }

        int count = 0;
        for (int i = 0; i < ChangeCount; i++)
            if (i != _last && Exists(i)) count++;
        if (count == 0) return -1;

        int pick = Random.Range(0, count);
        for (int i = 0; i < ChangeCount; i++)
        {
            if (i == _last || !Exists(i) || pick-- > 0) continue;
            Set(i, true);
            _active = _last = i;
            return i;
        }
        return -1;
    }

    private bool Exists(int change)
    {
        switch (change)
        {
            case FrozenChange: return _frozen != null;
            case ChildChange: return _child != null;
            case StoolChange: return _farStool != null;
            case ColdBowlChange: return _farSteam != null;
            default: return false;
        }
    }

    private void Set(int change, bool on)
    {
        switch (change)
        {
            case FrozenChange:
                _frozen.SetActive(on);
                break;
            case ChildChange:
                if (on) _child.transform.rotation = Random.value < 0.5f ? _childRotation : _childRotation * Quaternion.Euler(0f, 180f, 0f);
                _child.SetActive(on);
                break;
            case StoolChange:
                if (on) _farStool.SetPositionAndRotation(_stoolPosition + _stoolPull, Quaternion.Euler(0f, _stoolPullYaw, 0f) * _stoolRotation);
                else _farStool.SetPositionAndRotation(_stoolPosition, _stoolRotation);
                break;
            case ColdBowlChange:
                if (on) _farSteam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                else _farSteam.Play(true);
                break;
        }
    }
}
