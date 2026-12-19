using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Deniz's mobile phone screen, toggled with the Phone key (no model in the hand). It is a clock and a
/// status line: in the storm there is never any signal, so the landline is the only way to call.
/// </summary>
public class PhoneUI : MonoBehaviour
{
    [SerializeField] private PhoneSystem _phone;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private TMP_Text _clock;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _status;
    [SerializeField] private Image[] _bars;
    [SerializeField] private Color _barOff = new Color(1f, 1f, 1f, 0.15f);

    private PlayerInputReader _input;

    private void Awake()
    {
        if (_group != null) _group.alpha = 0f;
        _input = FindAnyObjectByType<PlayerInputReader>();
    }

    private void Update()
    {
        if (_phone == null || _group == null) return;
        bool gameplay = _input == null || _input.GameplayEnabled;
        float target = gameplay && _phone.ScreenOn ? 1f : 0f;
        _group.alpha = Mathf.MoveTowards(_group.alpha, target, (gameplay ? 5f : 12f) * Time.unscaledDeltaTime);
        if (_group.alpha <= 0.01f) return;

        // Single-chapter Zemheri night runs 23:00 -> 03:00 (matching the 03:00 climax hour).
        float hours = 23f + NightEvents.NightProgress * 4f;
        int h = Mathf.FloorToInt(hours) % 24;
        int m = Mathf.FloorToInt((hours - Mathf.Floor(hours)) * 60f);
        if (_clock != null) _clock.text = h.ToString("00") + ":" + m.ToString("00");
        if (_bars != null)
            for (int i = 0; i < _bars.Length; i++) if (_bars[i] != null) _bars[i].color = _barOff;

        PhoneCallData call = _phone.CurrentCall;
        if (_title != null) _title.text = call != null ? Loc.T(call.Caller) : string.Empty;
        if (_status != null)
        {
            switch (_phone.State)
            {
                case PhoneState.Ringing: _status.text = Loc.T("#phone.landline_ring"); break;
                case PhoneState.Talking: _status.text = Loc.T("#phone.connected"); break;
                default: _status.text = Loc.T("#phone.nosignal"); break;
            }
        }
    }
}
