using UnityEngine;

/// <summary>Keeps a bulb's glow in step with its lamp: dark when the light is off. Wired by LookBuilder.</summary>
public class LampBulb : MonoBehaviour
{
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    [SerializeField] private Light _light;
    [SerializeField] private Renderer _renderer;

    private MaterialPropertyBlock _block;
    private Color _emission;
    private float _baseIntensity;
    private float _shown = -1f;

    private void Awake()
    {
        _block = new MaterialPropertyBlock();
        if (_renderer != null && _renderer.sharedMaterial != null) _emission = _renderer.sharedMaterial.GetColor(EmissionId);
        if (_light != null) _baseIntensity = _light.intensity;
    }

    private void LateUpdate()
    {
        if (_renderer == null) return;
        float level = _light != null && _light.isActiveAndEnabled && _baseIntensity > 0f
            ? Mathf.Clamp01(_light.intensity / _baseIntensity) : 0f;
        if (Mathf.Approximately(level, _shown)) return;
        _shown = level;
        _block.SetColor(EmissionId, _emission * level);
        _renderer.SetPropertyBlock(_block);
    }
}
