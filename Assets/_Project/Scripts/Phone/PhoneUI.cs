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
    [SerializeField] private NightManager _night;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private TMP_Text _clock;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _status;
    [SerializeField] private Image[] _bars;
    [SerializeField] private Color _barOff = new Color(1f, 1f, 1f, 0.15f);

    private void Awake() => _group.alpha = 0f;

    private void Update()
    {
        float target = _phone.ScreenOn ? 1f : 0f;
        _group.alpha = Mathf.MoveTowards(_group.alpha, target, 5f * Time.deltaTime);
        if (_group.alpha <= 0.01f) return;

        // Night runs 23:00 -> 06:00 (the wall clock puzzle's 03:00 falls at 57 % of Night 1).
        float hours = 23f + _night.NightProgress * 7f;
        int h = Mathf.FloorToInt(hours) % 24;
        int m = Mathf.FloorToInt((hours - Mathf.Floor(hours)) * 60f);
        _clock.text = h.ToString("00") + ":" + m.ToString("00");
        for (int i = 0; i < _bars.Length; i++) _bars[i].color = _barOff;

        PhoneCallData call = _phone.CurrentCall;
        _title.text = call != null ? Loc.T(call.Caller) : string.Empty;
        switch (_phone.State)
        {
            case PhoneState.Ringing: _status.text = Loc.T("#phone.landline_ring"); break;
            case PhoneState.Talking: _status.text = Loc.T("#phone.connected"); break;
            default: _status.text = Loc.T("#phone.nosignal"); break;
        }
    }
}
