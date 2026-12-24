using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// The house freezing, seen at the edges of the picture: frost closes in one step at a time as the house cools and
/// the vignette grows a little heavier. The overlay texture is generated here (no art asset needed).
/// </summary>
public class ColdUI : MonoBehaviour
{
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private Image _frost;
    [SerializeField] private Volume _volume;
    [SerializeField] private Color _frostColor = new Color(0.56f, 0.70f, 0.88f, 1f);
    [SerializeField] private float _extraVignette = 0.075f;

    [Header("Steps")]
    [SerializeField, Range(0f, 1f), Tooltip("Frost opacity at the very rim once the house is frozen through.")]
    private float _rimAlpha = 0.5f;
    [SerializeField, Tooltip("Seconds one step takes to creep in.")]
    private float _creepSeconds = 4f;
    [SerializeField, Tooltip("Seconds one step takes to go once the house warms again.")]
    private float _thawSeconds = 1.5f;
    [SerializeField, Tooltip("How much larger than the screen the frost sits at the first step (1 = no creeping).")]
    private float _startScale = 1.3f;

    // Coldness at which each further step of frost sets in.
    private static readonly float[] Steps = { 0.15f, 0.38f, 0.6f, 0.82f };

    private Vignette _vignette;
    private float _baseVignette;
    private float _level;
    private Texture2D _tex;
    private Sprite _sprite;

    private void Awake()
    {
        _tex = MakeFrostTexture(256);
        _sprite = Sprite.Create(_tex, new Rect(0, 0, _tex.width, _tex.height), new Vector2(0.5f, 0.5f));
        if (_frost != null)
        {
            _frost.sprite = _sprite;
            _frost.raycastTarget = false;
            _frost.color = new Color(_frostColor.r, _frostColor.g, _frostColor.b, 0f);
        }

        if (_volume != null && _volume.profile != null && _volume.profile.TryGet(out _vignette))
            _baseVignette = _vignette.intensity.value;
    }

    private void OnDestroy()
    {
        if (_sprite != null) Destroy(_sprite);
        if (_tex != null) Destroy(_tex);
    }

    private void Update()
    {
        if (_cold == null) return;
        float coldness = _cold.Coldness;
        int reached = 0;
        while (reached < Steps.Length && coldness >= Steps[reached]) reached++;

        float target = reached / (float)Steps.Length;
        float seconds = target > _level ? _creepSeconds : _thawSeconds;
        _level = Mathf.MoveTowards(_level, target, Time.deltaTime / (Steps.Length * Mathf.Max(0.1f, seconds)));

        Color c = _frostColor;
        c.a = _level * _rimAlpha;   // the texture is clear in the middle: the centre stays readable
        if (_frost != null)
        {
            _frost.color = c;
            float scale = Mathf.Lerp(_startScale, 1f, _level);
            _frost.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }
        if (_vignette != null)
            _vignette.intensity.value = Mathf.Clamp(_baseVignette + _level * Mathf.Min(_extraVignette, 0.08f), 0f, 0.44f);
    }

    // Clear in the centre, thickening toward the edges, broken up like ice on a pane.
    private static Texture2D MakeFrostTexture(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                float dx = u * 2f - 1f;
                float dy = v * 2f - 1f;
                float ice = Mathf.PerlinNoise(u * 11f + 3.1f, v * 11f + 7.9f) * 0.7f + Mathf.PerlinNoise(u * 37f, v * 37f) * 0.3f;
                float r = Mathf.Sqrt(dx * dx + dy * dy) + (ice - 0.5f) * 0.35f;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1.35f, r)) * Mathf.Lerp(0.65f, 1f, ice);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }
}
