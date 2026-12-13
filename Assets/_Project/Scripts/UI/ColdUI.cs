using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Screen effects for cold: a frosty edge overlay and a heavier vignette as warmth drops.
/// The overlay texture is a procedurally generated radial gradient (no art asset needed).
/// </summary>
public class ColdUI : MonoBehaviour
{
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private Image _frost;
    [SerializeField] private Volume _volume;
    [SerializeField] private Color _frostColor = new Color(0.5f, 0.62f, 0.78f, 1f);
    [SerializeField] private float _maxFrostAlpha = 0.6f;
    [SerializeField] private float _extraVignette = 0.3f;

    private const float FrostAlphaCap = 0.12f;
    private Vignette _vignette;
    private float _baseVignette;
    private Texture2D _tex;
    private Sprite _sprite;

    private void Awake()
    {
        _tex = MakeRadialGradient(128);
        _sprite = Sprite.Create(_tex, new Rect(0, 0, _tex.width, _tex.height), new Vector2(0.5f, 0.5f));
        _frost.sprite = _sprite;
        _frost.raycastTarget = false;
        _frost.color = new Color(_frostColor.r, _frostColor.g, _frostColor.b, 0f);

        if (_volume != null && _volume.profile.TryGet(out _vignette))
            _baseVignette = _vignette.intensity.value;
    }

    private void OnDestroy()
    {
        if (_sprite != null) Destroy(_sprite);
        if (_tex != null) Destroy(_tex);
    }

    private void Update()
    {
        float cold = Mathf.Clamp01((_cold.Coldness - 0.15f) / 0.85f);
        float shaped = cold * cold;
        Color c = _frostColor;
        c.a = shaped * Mathf.Min(_maxFrostAlpha, FrostAlphaCap);   // never a white-out: the yard must stay readable
        _frost.color = c;
        if (_vignette != null) _vignette.intensity.value = Mathf.Clamp01(_baseVignette + shaped * _extraVignette);
    }

    // Transparent in the centre, increasingly opaque toward the edges.
    private static Texture2D MakeRadialGradient(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.SmoothStep(0.8f, 1.6f, r);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }
}
