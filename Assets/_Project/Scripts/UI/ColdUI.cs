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
    [SerializeField] private Color _frostColor = new Color(0.56f, 0.70f, 0.88f, 1f);
    [SerializeField] private float _maxFrostAlpha = 0.22f;
    [SerializeField] private float _extraVignette = 0.075f;

    private const float FrostAlphaCap = 0.22f;
    private Vignette _vignette;
    private float _baseVignette;
    private float _smoothedCold;
    private Texture2D _tex;
    private Sprite _sprite;

    private void Awake()
    {
        _tex = MakeRadialGradient(128);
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
        // Only begin visual freezing cues below ~58% warmth, and ramp very slowly so the player never loses sight abruptly
        float targetCold = Mathf.Clamp01((_cold.Coldness - 0.42f) / 0.58f);
        float rate = targetCold > _smoothedCold ? 0.24f : 0.65f;
        _smoothedCold = Mathf.MoveTowards(_smoothedCold, targetCold, rate * Time.deltaTime);

        float shaped = Mathf.Pow(_smoothedCold, 2.2f);
        Color c = _frostColor;
        c.a = shaped * Mathf.Min(_maxFrostAlpha, FrostAlphaCap);   // icy rim only: center stays clearly readable
        if (_frost != null) _frost.color = c;
        if (_vignette != null)
            _vignette.intensity.value = Mathf.Clamp(_baseVignette + shaped * Mathf.Min(_extraVignette, 0.08f), 0f, 0.44f);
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
                float a = Mathf.SmoothStep(0.95f, 1.65f, r);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }
}
