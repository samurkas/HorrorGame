using UnityEngine;

/// <summary>
/// The body language of the child in the red scarf. Runs when it is being moved, stands with its head down when it is
/// not, and can put one hand out in front of it (against a window). It never breathes visibly: see the fifth rule.
/// Whoever moves the figure gets the right animation without asking for it. Set up by ActorBuilder.
/// </summary>
public class ChildPresence : MonoBehaviour
{
    private static readonly int IdleState = Animator.StringToHash("Idle");
    private static readonly int RunState = Animator.StringToHash("Run");

    [SerializeField] private Animator _animator;
    [SerializeField] private Transform _head;
    [SerializeField] private Transform _leftUpperArm;
    [SerializeField] private Transform _leftForeArm;
    [SerializeField] private Transform _rightUpperArm;
    [SerializeField] private Transform _rightForeArm;
    [SerializeField, Tooltip("How far the raised arm swings forward from hanging.")] private float _reachDegrees = 96f;

    /// <summary>0 = both arms hang, 1 = one hand flat against whatever is in front.</summary>
    public float HandOut { get; set; }

    /// <summary>Which hand: true for the right one.</summary>
    public bool UseRightHand { get; set; }

    /// <summary>Degrees the head lifts from its hanging position (the child looks up at the player).</summary>
    public float LookUp { get; set; }

    private Vector3 _last;
    private float _speed;
    private float _hand;
    private float _look;
    private bool _running;

    private void OnEnable()
    {
        _last = transform.position;
        _speed = 0f;
        _hand = 0f;
        _look = 0f;
        HandOut = 0f;
        LookUp = 0f;
        _running = false;
        if (_animator != null) _animator.Play(IdleState, 0, Random.value);
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 moved = transform.position - _last;
        moved.y = 0f;
        _last = transform.position;
        float speed = moved.magnitude / dt;
        if (speed > 6f) speed = 0f;   // put somewhere else, not running
        _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-14f * dt));

        bool run = _speed > 0.5f;
        if (run != _running && _animator != null)
        {
            _running = run;
            _animator.CrossFadeInFixedTime(run ? RunState : IdleState, 0.12f);
        }

        // The animator has just written the pose, so these turns never add up from frame to frame.
        Vector3 right = transform.right;
        _look = Mathf.MoveTowards(_look, LookUp, 60f * dt);
        if (_head != null && Mathf.Abs(_look) > 0.05f) _head.rotation = Quaternion.AngleAxis(-_look, right) * _head.rotation;

        _hand = Mathf.MoveTowards(_hand, HandOut, 0.8f * dt);
        if (_hand <= 0.001f) return;
        float k = Mathf.SmoothStep(0f, 1f, _hand);
        Transform upper = UseRightHand ? _rightUpperArm : _leftUpperArm;
        Transform fore = UseRightHand ? _rightForeArm : _leftForeArm;
        if (upper != null) upper.rotation = Quaternion.AngleAxis(-_reachDegrees * k, right) * upper.rotation;
        if (fore != null) fore.rotation = Quaternion.AngleAxis(-12f * k, right) * fore.rotation;
    }
}
