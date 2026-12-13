using UnityEngine;

/// <summary>
/// The creature seen from the yard. A few seconds after the player steps outside, it appears far off in
/// the dark and walks toward the house. It moves faster while nobody looks at it and slows when watched.
/// It never reaches the player: close by (or when the player goes back in) it fades away.
/// </summary>
public class OutdoorStalker : MonoBehaviour
{
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private Transform _player;
    [SerializeField] private Transform _figure;
    [Tooltip("What it walks toward (a point inside the house, e.g. the stove).")]
    [SerializeField] private Transform _houseCenter;
    [SerializeField] private HandsRig _hands;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private TensionDirector _tension;

    [Header("Behaviour")]
    [SerializeField] private float _delayOutdoors = 4f;
    [SerializeField] private float _spawnDistance = 26f;
    [SerializeField] private float _speedUnseen = 1.7f;
    [SerializeField] private float _speedSeen = 0.8f;
    [SerializeField] private float _vanishDistance = 9f;
    [SerializeField] private float _cooldownSeconds = 35f;
    [Range(0f, 1f)] [SerializeField] private float _repeatChance = 0.6f;

    private bool _active;
    private float _outdoorTime;
    private float _cooldown;
    private bool _firstSeen;
    private int _appearances;
    private Camera _cam;

    public bool IsVisible => _active;

    private void Awake()
    {
        _cam = Camera.main;
        if (_figure != null) _figure.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (_cooldown > 0f) _cooldown -= Time.deltaTime;
        if (_cam == null) _cam = Camera.main;

        if (!_cold.IsOutdoors)
        {
            _outdoorTime = 0f;
            if (_active) Vanish();
            return;
        }

        _outdoorTime += Time.deltaTime;
        if (!_active)
        {
            if (_outdoorTime >= _delayOutdoors && _cooldown <= 0f) TrySpawn();
            return;
        }
        Walk();
    }

    private void TrySpawn()
    {
        _cooldown = _cooldownSeconds;
        if (_appearances > 0 && Random.value > _repeatChance) return;
        if (_figure == null || _houseCenter == null || _cam == null) return;

        // Out beyond the player, away from the house, somewhere in the half of the view that faces outward.
        Vector3 outward = _player.position - _houseCenter.position; outward.y = 0f;
        if (outward.sqrMagnitude < 0.5f) outward = -_cam.transform.forward;
        outward.Normalize();
        // Lean toward where the player is looking, as long as that is not back at the house.
        Vector3 look = _cam.transform.forward; look.y = 0f;
        if (look.sqrMagnitude > 0.01f && Vector3.Dot(look.normalized, outward) > -0.2f) outward = Vector3.Slerp(outward, look.normalized, 0.65f).normalized;
        // Try a few bearings; reject spots where something tall (tree, wall, prop) stands.
        Vector3 pos = _player.position;
        bool found = false;
        for (int attempt = 0; attempt < 8 && !found; attempt++)
        {
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * outward;
            pos = _player.position + dir * _spawnDistance;
            bool ground = Physics.Raycast(pos + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore);
            if (ground && hit.point.y < _player.position.y + 0.6f
                && !Physics.CheckCapsule(hit.point + Vector3.up * 0.4f, hit.point + Vector3.up * 1.9f, 0.5f, ~0, QueryTriggerInteraction.Ignore))
            { pos.y = hit.point.y; found = true; }
        }
        if (!found) return;

        _figure.position = pos;
        FaceHouse();
        _figure.gameObject.SetActive(true);
        _active = true;
        _appearances++;
        if (_tension != null) _tension.AddFright(0.25f);
        if (!_firstSeen && _hud != null) { _firstSeen = true; _hud.ShowSubtitle("#sys.stalker", 5f); }
        PlaytestLog.Write("stalker_appeared", 0, Time.time, "dist=" + _spawnDistance.ToString("0"));
    }

    private void FaceHouse()
    {
        Vector3 to = _houseCenter.position - _figure.position; to.y = 0f;
        if (to.sqrMagnitude > 0.01f) _figure.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
    }

    private void Walk()
    {
        Vector3 head = _figure.position + Vector3.up * 1.6f;
        Vector3 toFig = (head - _cam.transform.position).normalized;
        bool watched = Vector3.Dot(_cam.transform.forward, toFig) > 0.82f;
        float speed = watched ? _speedSeen : _speedUnseen;

        FaceHouse();
        // Walk around obstacles instead of through them: if something blocks the way, sidestep along it.
        Vector3 waist = _figure.position + Vector3.up * 1f;
        Vector3 step = _figure.forward;
        if (Physics.SphereCast(waist, 0.35f, _figure.forward, out RaycastHit block, 1.2f, ~0, QueryTriggerInteraction.Ignore)
            && block.collider.transform != _player && !block.collider.transform.IsChildOf(_figure))
        {
            Vector3 slide = Vector3.ProjectOnPlane(_figure.forward, block.normal);
            step = slide.sqrMagnitude > 0.01f ? slide.normalized : _figure.right;
        }
        _figure.position += step * (speed * Time.deltaTime);
        // Heavy, uneven gait: a slow sway so it does not glide.
        _figure.position += _figure.right * (Mathf.Sin(Time.time * 2.2f) * 0.25f * Time.deltaTime);

        if (_hands != null) _hands.FearTremble = Mathf.Max(_hands.FearTremble, watched ? 0.3f : 0.12f);

        Vector3 flat = _figure.position - _player.position; flat.y = 0f;
        if (flat.magnitude < _vanishDistance) Vanish();
    }

    private void Vanish()
    {
        _active = false;
        if (_figure != null) _figure.gameObject.SetActive(false);
        if (_hands != null) _hands.FearTremble = 0f;
    }
}
