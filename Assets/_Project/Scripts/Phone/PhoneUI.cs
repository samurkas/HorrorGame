using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Small phone panel in the bottom-right corner: clock, signal bars, caller and status.</summary>
public class PhoneUI : MonoBehaviour
{
    [SerializeField] private PhoneSystem _phone;
    [SerializeField] private NightManager _night;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private TMP_Text _clock;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _status;
    [SerializeField] private Image[] _bars;
    [SerializeField] private Color _barOn = new Color(0.75f, 0.95f, 1f, 1f);
    [SerializeField] private Color _barOff = new Color(1f, 1f, 1f, 0.15f);

    private void Awake() => _group.alpha = 0f;

    private void Update()
    {
        float target = _phone.IsRaised ? 1f : 0f;
        _group.alpha = Mathf.MoveTowards(_group.alpha, target, 5f * Time.deltaTime);
        if (_group.alpha <= 0.01f) return;

        // Night runs 23:00 -> 06:00 (the wall clock puzzle's 03:00 falls at 57 % of Night 1).
        float hours = 23f + _night.NightProgress * 7f;
        int h = Mathf.FloorToInt(hours) % 24;
        int m = Mathf.FloorToInt((hours - Mathf.Floor(hours)) * 60f);
        _clock.text = h.ToString("00") + ":" + m.ToString("00");

        for (int i = 0; i < _bars.Length; i++) _bars[i].color = i < _phone.Bars ? _barOn : _barOff;

        PhoneCallData call = _phone.CurrentCall ?? _phone.ResumableCall;
        switch (_phone.State)
        {
            case PhoneState.Ringing:
                _title.text = Loc.T(call.Caller);
                _status.text = Loc.T("#phone.incoming");
                break;
            case PhoneState.Talking:
                _title.text = Loc.T(call.Caller);
                _status.text = _phone.Signal < call.MinSignal ? Loc.T("#phone.weak") : Loc.T("#phone.connected");
                break;
            default:
                _title.text = call != null ? Loc.T(call.Caller) : string.Empty;
                _status.text = call != null ? Loc.T("#phone.redial") : (_phone.Bars == 0 ? Loc.T("#phone.nosignal") : string.Empty);
                break;
        }
    }
}
