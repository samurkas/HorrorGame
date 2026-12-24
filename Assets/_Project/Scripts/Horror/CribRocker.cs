using UnityEngine;

/// <summary>
/// Gently rocks the old wooden baby cradle (bebek besigi) on its own — both during the opening
/// intro cinematic and eerily in the dark cellar whenever the player draws near.
/// </summary>
public class CribRocker : MonoBehaviour
{
    [SerializeField] private float _maxAngle = 6.5f;
    [SerializeField] private float _speed = 1.65f;
    [SerializeField] private float _triggerDistance = 8.5f;
    [SerializeField] private bool _alwaysRock;

    private Quaternion _baseRot;
    private Transform _player;
    private float _phase;
    private float _weight;
    private int _swing;

    public bool ForceRock { get; set; }

    private void Awake()
    {
        _baseRot = transform.localRotation;
    }

    private void Start()
    {
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) _player = fpc.transform;
    }

    private void Update()
    {
        bool shouldRock = _alwaysRock || ForceRock;
        if (!shouldRock && _player != null)
        {
            float dist = Vector3.Distance(transform.position, _player.position);
            shouldRock = dist < _triggerDistance;
        }

        _weight = Mathf.MoveTowards(_weight, shouldRock ? 1f : 0f, Time.deltaTime * 0.85f);
        if (_weight > 0.001f)
        {
            _phase += Time.deltaTime * _speed;
            float angle = Mathf.Sin(_phase) * _maxAngle * _weight;
            transform.localRotation = _baseRot * Quaternion.Euler(0f, 0f, angle);

            // The dry joint speaks at the end of every swing.
            int swing = Mathf.FloorToInt(_phase / Mathf.PI + 0.5f);
            if (swing != _swing)
            {
                _swing = swing;
                if (_weight > 0.25f) FoleyBank.Play(Foley.CradleCreak, transform.position, 0.5f * _weight, null, 12f);
            }
        }
    }
}
