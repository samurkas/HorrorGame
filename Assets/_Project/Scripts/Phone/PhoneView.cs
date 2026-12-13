using UnityEngine;

/// <summary>
/// The phone in Deniz's left hand: slides up into view when the phone is raised, glows cold blue and
/// brightens while ringing or talking. Purely visual; PhoneSystem owns the state.
/// </summary>
public class PhoneView : MonoBehaviour
{
    [SerializeField] private PhoneSystem _phone;
    [SerializeField] private Transform _body;
    [SerializeField] private Light _glow;
    [SerializeField] private Vector3 _hiddenPos = new Vector3(-0.17f, -0.5f, 0.35f);
    [SerializeField] private Vector3 _raisedPos = new Vector3(-0.15f, -0.19f, 0.45f);
    [SerializeField] private Vector3 _raisedEuler = new Vector3(28f, -8f, 0f);
    [SerializeField] private Vector3 _hiddenEuler = new Vector3(75f, -8f, 0f);
    [SerializeField] private float _speed = 9f;

    private float _t;

    private void Awake()
    {
        _body.localPosition = _hiddenPos;
        _body.gameObject.SetActive(false);
        if (_glow != null) _glow.enabled = false;
    }

    private void Update()
    {
        float target = _phone.IsRaised ? 1f : 0f;
        _t = Mathf.MoveTowards(_t, target, _speed * Time.deltaTime);
        float e = _t * _t * (3f - 2f * _t);
        bool show = _t > 0.01f;
        if (_body.gameObject.activeSelf != show) _body.gameObject.SetActive(show);
        if (!show) { if (_glow != null) _glow.enabled = false; return; }

        float buzz = _phone.State == PhoneState.Ringing ? Mathf.Sin(Time.time * 70f) * 0.004f : 0f;
        _body.localPosition = Vector3.Lerp(_hiddenPos, _raisedPos, e) + new Vector3(buzz, 0f, 0f);
        _body.localRotation = Quaternion.Slerp(Quaternion.Euler(_hiddenEuler), Quaternion.Euler(_raisedEuler), e);

        if (_glow != null)
        {
            _glow.enabled = true;
            float pulse = _phone.State == PhoneState.Ringing ? 0.5f + 0.5f * Mathf.Sin(Time.time * 10f) : 0.6f;
            _glow.intensity = (0.25f + 0.35f * pulse) * e;
        }
    }
}
