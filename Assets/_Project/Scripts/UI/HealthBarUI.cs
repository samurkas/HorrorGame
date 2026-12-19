using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Small health bar. Hidden while the player is healthy and sheltered; fades in when health drops
/// or the player is outdoors, so the yard feels dangerous without cluttering the indoor screen.
/// </summary>
public class HealthBarUI : MonoBehaviour
{
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private Image _fill;   // stretched child; its right anchor follows health
    [SerializeField] private Color _healthy = new Color(0.75f, 0.2f, 0.18f, 1f);
    [SerializeField] private Color _critical = new Color(1f, 0.5f, 0.1f, 1f);
    [SerializeField] private float _fadeSpeed = 3f;

    private PlayerInputReader _input;

    private void Awake()
    {
        _input = FindAnyObjectByType<PlayerInputReader>();
    }

    private void Update()
    {
        if (_cold == null || _group == null || _fill == null) return;
        float h = _cold.Health;
        bool gameplay = _input == null || _input.GameplayEnabled;
        bool show = gameplay && (_cold.IsOutdoors || h < 0.995f);
        _group.alpha = Mathf.MoveTowards(_group.alpha, show ? 1f : 0f, (gameplay ? _fadeSpeed : 12f) * Time.unscaledDeltaTime);
        RectTransform r = _fill.rectTransform;
        r.anchorMax = new Vector2(Mathf.Clamp01(h), 1f);
        _fill.color = Color.Lerp(_critical, _healthy, Mathf.Clamp01(h * 1.6f));
    }
}
