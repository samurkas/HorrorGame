using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Silently rearranges small props and details behind the player's back across Acts 2 to 5.
/// A change runs once, only when every object it touches is unseen by the main camera (outside the
/// view frustum, occluded by solid geometry, or on another floor) and at least 3 metres from the player.
/// Never fires during hunts, phone calls, door voices, the interrogation, or any modal/cutscene lock.
/// Emits no sound and no on-screen message. Changes from earlier acts are applied immediately on Continue.
/// </summary>
public class LivingHouseChanges : MonoBehaviour
{
    [Serializable]
    public class TransformMove
    {
        public Transform Target;
        public Vector3 LocalPosition;
        public Vector3 LocalEulerAngles;
    }

    [Serializable]
    public class HouseChange
    {
        public string Id;
        public int FirstAct = 2;
        public string RequiredFlag;
        public List<TransformMove> Moves = new List<TransformMove>();
        public List<GameObject> Show = new List<GameObject>();
        public List<GameObject> Hide = new List<GameObject>();
        [Range(0f, 1f)] public float Chance = 1f;
    }

    private struct CachedBounds
    {
        public Vector3 LocalCenter;
        public Vector3 LocalExtents;
    }

    private struct ChangeCache
    {
        public CachedBounds[] MoveBounds;
        public CachedBounds[] ShowBounds;
        public CachedBounds[] HideBounds;
    }

    // World-Y floor boundaries for the 1.25x scaled house: Cellar < -0.30, Main -0.30..3.30, Attic > 3.30.
    private const float CellarCeilingWorldY = -0.30f;
    private const float AtticFloorWorldY = 3.30f;
    private const float OcclusionSlack = 0.08f;
    private const float BoundsPadding = 0.08f;

    [SerializeField] private List<HouseChange> _changes = new List<HouseChange>();
    [SerializeField] private float _minPlayerDistance = 3f;
    [SerializeField] private float _cooldownSeconds = 40f;
    [SerializeField] private float _pollInterval = 0.5f;
    [SerializeField] private float _missedRollRetrySeconds = 25f;

    private readonly Plane[] _frustumPlanes = new Plane[6];
    private readonly RaycastHit[] _rayHits = new RaycastHit[32];

    private Camera _cam;
    private Transform _player;
    private PlayerInputReader _input;
    private PhoneSystem _phone;
    private DoorVoiceSystem _doorVoice;
    private InterrogationSystem _interrogation;
    private DoorDeathSequence _doorDeath;

    private bool[] _applied;
    private float[] _nextRollAt;
    private ChangeCache[] _cache;

    private float _pollTimer;
    private float _nextAllowedAt;
    private int _scanCursor;
    private bool _continueCatchUpDone;
    private bool _initialized;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void OnEnable()
    {
        NightEvents.ActChanged += OnActChanged;
        NightEvents.NightStarted += OnNightStarted;
    }

    private void OnDisable()
    {
        NightEvents.ActChanged -= OnActChanged;
        NightEvents.NightStarted -= OnNightStarted;
    }

    private void Start()
    {
        EnsureInitialized();

        _cam = Camera.main;
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) _player = fpc.transform;
        _input = FindAnyObjectByType<PlayerInputReader>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _interrogation = FindAnyObjectByType<InterrogationSystem>();
        _doorDeath = FindAnyObjectByType<DoorDeathSequence>();

        // If NightManager already published the loaded Continue act before our Start(), catch up while faded out.
        if (NightEvents.CurrentAct > 1 && !_continueCatchUpDone)
        {
            ApplyEarlierActChanges(NightEvents.CurrentAct);
            if (NightEvents.IsRunning) _continueCatchUpDone = true;
        }
    }

    private void Update()
    {
        if (!NightEvents.IsRunning || _changes == null || _changes.Count == 0) return;

        _pollTimer -= Time.deltaTime;
        if (_pollTimer > 0f) return;
        _pollTimer = _pollInterval;

        TryApplyOneChange();
    }

    private void OnActChanged(int act)
    {
        // Before gameplay starts (during Continue load / fade-in), earlier-act changes snap in immediately.
        if (!NightEvents.IsRunning && !_continueCatchUpDone && act > 1)
        {
            EnsureInitialized();
            ApplyEarlierActChanges(act);
        }
    }

    private void OnNightStarted(NightData _)
    {
        if (!_continueCatchUpDone)
        {
            EnsureInitialized();
            if (NightEvents.CurrentAct > 1) ApplyEarlierActChanges(NightEvents.CurrentAct);
            _continueCatchUpDone = true;
        }
    }

    private void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        int count = _changes != null ? _changes.Count : 0;
        _applied = new bool[count];
        _nextRollAt = new float[count];
        _cache = new ChangeCache[count];

        for (int i = 0; i < count; i++)
        {
            HouseChange change = _changes[i];
            if (change == null) continue;

            int moveCount = change.Moves != null ? change.Moves.Count : 0;
            int showCount = change.Show != null ? change.Show.Count : 0;
            int hideCount = change.Hide != null ? change.Hide.Count : 0;

            ChangeCache entry = new ChangeCache
            {
                MoveBounds = moveCount > 0 ? new CachedBounds[moveCount] : Array.Empty<CachedBounds>(),
                ShowBounds = showCount > 0 ? new CachedBounds[showCount] : Array.Empty<CachedBounds>(),
                HideBounds = hideCount > 0 ? new CachedBounds[hideCount] : Array.Empty<CachedBounds>(),
            };

            for (int m = 0; m < moveCount; m++)
            {
                TransformMove mv = change.Moves[m];
                entry.MoveBounds[m] = ComputeLocalBounds(mv != null ? mv.Target : null);
            }
            for (int s = 0; s < showCount; s++)
            {
                GameObject go = change.Show[s];
                entry.ShowBounds[s] = ComputeLocalBounds(go != null ? go.transform : null);
            }
            for (int h = 0; h < hideCount; h++)
            {
                GameObject go = change.Hide[h];
                entry.HideBounds[h] = ComputeLocalBounds(go != null ? go.transform : null);
            }

            _cache[i] = entry;
        }
    }

    private void ApplyEarlierActChanges(int currentAct)
    {
        if (_changes == null) return;
        for (int i = 0; i < _changes.Count; i++)
        {
            if (_applied[i]) continue;
            HouseChange change = _changes[i];
            if (change == null || change.FirstAct >= currentAct) continue;
            if (!FlagSatisfied(change.RequiredFlag)) continue;
            ApplyChange(i, change);
        }
    }

    private void TryApplyOneChange()
    {
        float now = Time.time;
        if (now < _nextAllowedAt || IsBlocked()) return;

        if (_cam == null) _cam = Camera.main;
        if (_cam == null || _player == null) return;

        GeometryUtility.CalculateFrustumPlanes(_cam, _frustumPlanes);
        Vector3 playerPos = _player.position;
        Vector3 camPos = _cam.transform.position;
        int playerFloor = FloorOf(playerPos.y);
        float minDistSqr = _minPlayerDistance * _minPlayerDistance;
        int currentAct = NightEvents.CurrentAct;
        int count = _changes.Count;

        for (int offset = 0; offset < count; offset++)
        {
            int idx = (_scanCursor + offset) % count;
            if (_applied[idx]) continue;

            HouseChange change = _changes[idx];
            if (change == null || currentAct < change.FirstAct) continue;
            if (!FlagSatisfied(change.RequiredFlag)) continue;
            if (change.Chance <= 0f) continue;
            if (now < _nextRollAt[idx]) continue;

            if (!IsChangeUnseenAndFar(idx, change, playerPos, camPos, playerFloor, minDistSqr))
                continue;

            if (change.Chance < 1f && UnityEngine.Random.value > change.Chance)
            {
                _nextRollAt[idx] = now + _missedRollRetrySeconds;
                continue;
            }

            ApplyChange(idx, change);
            _nextAllowedAt = now + _cooldownSeconds;
            _scanCursor = (idx + 1) % count;
            return;
        }
    }

    private bool IsBlocked()
    {
        if (Time.timeScale <= 0f) return true;
        if (HuntDirector.IsHunting) return true;
        if (Flashback1985Director.IsRunning) return true;
        if (InterrogationSystem.IsDawnPlaying) return true;
        if (NightEvents.DoorEncounterActive) return true;
        if (_phone != null && _phone.Busy) return true;
        if (_doorVoice != null && _doorVoice.EncounterActive) return true;
        if (_interrogation != null && _interrogation.IsActive) return true;
        if (_doorDeath != null && _doorDeath.Running) return true;
        if (_input != null && !_input.GameplayEnabled) return true;
        return false;
    }

    private static bool FlagSatisfied(string requiredFlag)
    {
        return string.IsNullOrEmpty(requiredFlag) || GameFlags.Has(requiredFlag);
    }

    private bool IsChangeUnseenAndFar(int idx, HouseChange change, Vector3 playerPos, Vector3 camPos, int playerFloor, float minDistSqr)
    {
        ChangeCache entry = _cache[idx];
        bool touchesAnything = false;

        if (change.Moves != null)
        {
            for (int i = 0; i < change.Moves.Count; i++)
            {
                TransformMove move = change.Moves[i];
                if (move == null || move.Target == null) continue;
                touchesAnything = true;

                // Check current position (player must not see it vanish).
                Bounds currentWorld = TransformBounds(move.Target, entry.MoveBounds[i]);
                if (!IsBoundsFarAndUnseen(currentWorld, move.Target, playerPos, camPos, playerFloor, minDistSqr))
                    return false;

                // Check destination position (player must not see it appear).
                Bounds destWorld = DestinationBounds(move, entry.MoveBounds[i]);
                if (!IsBoundsFarAndUnseen(destWorld, move.Target, playerPos, camPos, playerFloor, minDistSqr))
                    return false;
            }
        }

        if (change.Show != null)
        {
            for (int i = 0; i < change.Show.Count; i++)
            {
                GameObject go = change.Show[i];
                if (go == null) continue;
                touchesAnything = true;

                Bounds world = TransformBounds(go.transform, entry.ShowBounds[i]);
                if (!IsBoundsFarAndUnseen(world, go.transform, playerPos, camPos, playerFloor, minDistSqr))
                    return false;
            }
        }

        if (change.Hide != null)
        {
            for (int i = 0; i < change.Hide.Count; i++)
            {
                GameObject go = change.Hide[i];
                if (go == null) continue;
                touchesAnything = true;

                Bounds world = TransformBounds(go.transform, entry.HideBounds[i]);
                if (!IsBoundsFarAndUnseen(world, go.transform, playerPos, camPos, playerFloor, minDistSqr))
                    return false;
            }
        }

        return touchesAnything;
    }

    private bool IsBoundsFarAndUnseen(Bounds worldBounds, Transform self, Vector3 playerPos, Vector3 camPos, int playerFloor, float minDistSqr)
    {
        Vector3 center = worldBounds.center;
        if ((center - playerPos).sqrMagnitude < minDistSqr) return false;

        if (FloorOf(center.y) != playerFloor) return true;
        if (!GeometryUtility.TestPlanesAABB(_frustumPlanes, worldBounds)) return true;

        // Inside the camera frustum on the same floor: unseen only if solid geometry blocks line of sight.
        if (!IsPointOccluded(camPos, center, self)) return false;

        // Tall props also check an upper point so low furniture does not falsely hide the top half.
        if (worldBounds.extents.y > 0.25f)
        {
            Vector3 upper = center + Vector3.up * (worldBounds.extents.y * 0.65f);
            if (!IsPointOccluded(camPos, upper, self)) return false;
        }

        return true;
    }

    private bool IsPointOccluded(Vector3 from, Vector3 target, Transform self)
    {
        Vector3 delta = target - from;
        float dist = delta.magnitude;
        if (dist <= 0.05f) return false;

        int hits = Physics.RaycastNonAlloc(from, delta / dist, _rayHits, dist, ~0, QueryTriggerInteraction.Ignore);
        float maxBlockDist = dist - OcclusionSlack;
        for (int i = 0; i < hits; i++)
        {
            RaycastHit hit = _rayHits[i];
            if (hit.transform == null || hit.distance >= maxBlockDist) continue;
            if (_player != null && hit.transform.IsChildOf(_player)) continue;
            if (self != null && hit.transform.IsChildOf(self)) continue;
            return true;
        }
        return false;
    }

    private void ApplyChange(int index, HouseChange change)
    {
        _applied[index] = true;

        if (change.Moves != null)
        {
            for (int i = 0; i < change.Moves.Count; i++)
            {
                TransformMove move = change.Moves[i];
                if (move == null || move.Target == null) continue;
                move.Target.localPosition = move.LocalPosition;
                move.Target.localEulerAngles = move.LocalEulerAngles;
            }
        }

        if (change.Show != null)
        {
            for (int i = 0; i < change.Show.Count; i++)
                if (change.Show[i] != null) change.Show[i].SetActive(true);
        }

        if (change.Hide != null)
        {
            for (int i = 0; i < change.Hide.Count; i++)
                if (change.Hide[i] != null) change.Hide[i].SetActive(false);
        }
    }

    private static int FloorOf(float worldY)
    {
        if (worldY < CellarCeilingWorldY) return -1;
        if (worldY > AtticFloorWorldY) return 1;
        return 0;
    }

    private static CachedBounds ComputeLocalBounds(Transform root)
    {
        if (root == null) return new CachedBounds { LocalCenter = Vector3.zero, LocalExtents = Vector3.one * 0.25f };

        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
        Bounds b = default;
        bool hasAny = false;
        Matrix4x4 toRoot = root.worldToLocalMatrix;

        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter f = filters[i];
            if (f == null || f.sharedMesh == null) continue;
            Bounds mb = f.sharedMesh.bounds;
            Matrix4x4 m = toRoot * f.transform.localToWorldMatrix;
            Vector3 c = m.MultiplyPoint3x4(mb.center);
            Vector3 e = mb.extents;
            Vector3 ex = new Vector3(
                Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z,
                Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z,
                Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z);
            Bounds localBox = new Bounds(c, ex * 2f);
            if (!hasAny) { b = localBox; hasAny = true; }
            else b.Encapsulate(localBox);
        }

        if (!hasAny) return new CachedBounds { LocalCenter = Vector3.zero, LocalExtents = Vector3.one * 0.25f };
        Vector3 padded = Vector3.Max(b.extents, Vector3.one * BoundsPadding);
        return new CachedBounds { LocalCenter = b.center, LocalExtents = padded };
    }

    private static Bounds TransformBounds(Transform t, CachedBounds local)
    {
        Matrix4x4 m = t.localToWorldMatrix;
        Vector3 center = m.MultiplyPoint3x4(local.LocalCenter);
        Vector3 e = local.LocalExtents;
        Vector3 worldExtents = new Vector3(
            Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z,
            Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z,
            Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z);
        return new Bounds(center, worldExtents * 2f);
    }

    private static Bounds DestinationBounds(TransformMove move, CachedBounds local)
    {
        Transform t = move.Target;
        Transform parent = t.parent;
        Quaternion localRot = Quaternion.Euler(move.LocalEulerAngles);
        Matrix4x4 localToParent = Matrix4x4.TRS(move.LocalPosition, localRot, t.localScale);
        Matrix4x4 m = parent != null ? parent.localToWorldMatrix * localToParent : localToParent;
        Vector3 center = m.MultiplyPoint3x4(local.LocalCenter);
        Vector3 e = local.LocalExtents;
        Vector3 worldExtents = new Vector3(
            Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z,
            Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z,
            Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z);
        return new Bounds(center, worldExtents * 2f);
    }
}
