using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dynamic psychological horror presence director — specifically designed to haunt what lies
/// BEHIND the player, around dark doorway corners, in the corridor mirror, and outside frosted windows.
/// Escalates organically with Act, Tension, darkness (stove low/out), and player exploration without
/// ever interrupting phone calls, door voices, note reading, code locks, or the finale interrogation.
/// </summary>
public class BehindYouDirector : MonoBehaviour
{
    [Header("Figures & Props")]
    [SerializeField] private Transform _figureBehind;
    [SerializeField] private Transform _figurePeeker;
    [SerializeField] private Transform _figureWindow;
    [SerializeField] private GameObject _mirrorApparition;
    [SerializeField] private Transform _mirrorTarget;

    [Header("Systems")]
    [SerializeField] private Transform _player;
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private Flashlight _flashlight;
    [SerializeField] private HandsRig _hands;
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private Stove _stove;
    [SerializeField] private TensionDirector _tension;
    [SerializeField] private DoorVoiceSystem _doorVoice;
    [SerializeField] private PhoneSystem _phone;
    [SerializeField] private InterrogationSystem _interrogation;
    [SerializeField] private AmbientAudio _ambient;
    [SerializeField] private HudMessages _hud;

    [Header("Audio (Real Organic Clips)")]
    [SerializeField] private AudioClip _passWhooshClip;
    [SerializeField] private AudioClip _closeBreathClip;
    [SerializeField] private AudioClip _altBreathClip;
    [SerializeField] private AudioClip _stingClip;
    [SerializeField] private AudioClip _creakClip;
    [SerializeField] private AudioClip _scrapeClip;

    [Header("Pacing")]
    [Tooltip("Minimum seconds of gameplay before the first behind-you / peeker encounter can occur.")]
    [SerializeField] private float _initialGraceSeconds = 28f;
    [SerializeField] private float _minIntervalSeconds = 75f;
    [SerializeField] private float _maxIntervalSeconds = 130f;
    [SerializeField] private float _mirrorCooldownSeconds = 120f;

    private struct PeekSpot
    {
        public Vector3 HiddenPos;
        public Vector3 PeekPos;
        public Vector3 FaceDir;
        public float LeanSign;
    }

    private readonly List<PeekSpot> _peekSpots = new List<PeekSpot>();
    private BloodCoughEffect _bloodCough;
    private HouseMutationDirector _houseMutation;
    private Camera _cam;
    private float _nextEncounterAt;
    private float _nextMirrorAt;
    private bool _busy;
    private int _behindCount;
    private int _peekerCount;
    private int _mirrorCount;

    public bool EncounterActive => _busy;

    private void Awake()
    {
        _cam = Camera.main;
        if (_figureBehind != null) _figureBehind.gameObject.SetActive(false);
        if (_figurePeeker != null) _figurePeeker.gameObject.SetActive(false);
        if (_mirrorApparition != null) _mirrorApparition.SetActive(false);
    }

    private void Start()
    {
        if (_player == null)
        {
            FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
            if (fpc != null) _player = fpc.transform;
        }
        if (_input == null) _input = FindAnyObjectByType<PlayerInputReader>();
        if (_flashlight == null) _flashlight = FindAnyObjectByType<Flashlight>();
        if (_hands == null) _hands = FindAnyObjectByType<HandsRig>();
        if (_cold == null) _cold = FindAnyObjectByType<ColdSystem>();
        if (_stove == null) _stove = FindAnyObjectByType<Stove>();
        if (_tension == null) _tension = FindAnyObjectByType<TensionDirector>();
        if (_doorVoice == null) _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        if (_phone == null) _phone = FindAnyObjectByType<PhoneSystem>();
        if (_interrogation == null) _interrogation = FindAnyObjectByType<InterrogationSystem>();
        if (_ambient == null) _ambient = FindAnyObjectByType<AmbientAudio>();
        if (_hud == null) _hud = FindAnyObjectByType<HudMessages>();
        if (_bloodCough == null) _bloodCough = FindAnyObjectByType<BloodCoughEffect>();
        _houseMutation = FindAnyObjectByType<HouseMutationDirector>();

        if (_mirrorTarget == null)
        {
            GameObject mir = GameObject.Find("Mirror_Cache");
            if (mir != null) _mirrorTarget = mir.transform;
        }
        if (_mirrorApparition == null && _mirrorTarget != null)
        {
            Transform ma = _mirrorTarget.Find("MirrorApparition");
            if (ma != null) _mirrorApparition = ma.gameObject;
        }

        DiscoverDoorwayPeekSpots();
        _nextEncounterAt = Time.time + _initialGraceSeconds;
        _nextMirrorAt = Time.time + 22f;
    }

    private void DiscoverDoorwayPeekSpots()
    {
        _peekSpots.Clear();
        // Discover actual doorway frames in world space so HouseRoot 1.25x scaling is respected automatically
        string[] frameNames =
        {
            "Frame_Arch_Living", "Frame_Arch_Kitchen", "Frame_Arch_LK",
            "Frame_Door_Bedroom", "Frame_Door_Pantry", "Frame_Door_Grandfather"
        };
        for (int i = 0; i < frameNames.Length; i++)
        {
            GameObject f = GameObject.Find(frameNames[i]);
            if (f == null) continue;
            Transform jambL = f.transform.Find("JambL");
            Transform jambR = f.transform.Find("JambR");
            if (jambL == null || jambR == null) continue;

            Vector3 a = jambL.position; a.y = 0f;
            Vector3 b = jambR.position; b.y = 0f;
            Vector3 mid = (a + b) * 0.5f;
            Vector3 across = (b - a).normalized;
            Vector3 normal = Vector3.Cross(Vector3.up, across).normalized;

            // Create peek spots on both sides of the doorway so whichever side the player approaches from works
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 backOffset = normal * (side * 0.52f);
                // Peek from left jamb edge, slide back deeper behind the wall
                _peekSpots.Add(new PeekSpot
                {
                    PeekPos = mid - across * 0.34f + backOffset,
                    HiddenPos = mid - across * 1.15f + backOffset,
                    FaceDir = -normal * side,
                    LeanSign = 1f
                });
                _peekSpots.Add(new PeekSpot
                {
                    PeekPos = mid + across * 0.34f + backOffset,
                    HiddenPos = mid + across * 1.15f + backOffset,
                    FaceDir = -normal * side,
                    LeanSign = -1f
                });
            }
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (_figureBehind != null && (_houseMutation == null || !_houseMutation.IsHunting)) _figureBehind.gameObject.SetActive(false);
        if (_figurePeeker != null) _figurePeeker.gameObject.SetActive(false);
        if (_figureWindow != null) _figureWindow.gameObject.SetActive(false);
        if (_mirrorApparition != null) _mirrorApparition.SetActive(false);
        if (_flashlight != null) _flashlight.SetFlickerSource("behind_you", 0f);
        if (_hands != null)
        {
            _hands.SetFearSource("behind_pass", 0f);
            _hands.SetFearSource("behind_stalk", 0f);
            _hands.SetFearSource("peeker", 0f);
            _hands.SetFearSource("mirror_ghost", 0f);
        }
        _busy = false;
    }

    private bool CanTrigger()
    {
        if (_busy || _player == null || _cam == null || !NightEvents.IsRunning) return false;
        if (_input != null && !_input.GameplayEnabled) return false;
        if (_doorVoice != null && _doorVoice.EncounterActive) return false;
        if (_phone != null && _phone.Busy) return false;
        if (_interrogation != null && _interrogation.IsActive) return false;
        if (_houseMutation != null && _houseMutation.IsHunting) return false;
        if (HideSpot.IsPlayerHidden || Flashback1985Director.IsRunning) return false;
        if (_cold != null && _cold.IsOutdoors) return false;   // OutdoorStalker owns the blizzard yard
        return true;
    }

    private void Update()
    {
        if (_cam == null) _cam = Camera.main;
        if (!CanTrigger()) return;

        // 1. Corridor cracked-mirror apparition check (opportunistic when player walks up and inspects mirror)
        if (_mirrorApparition != null && _mirrorTarget != null && Time.time >= _nextMirrorAt && _mirrorCount < 3)
        {
            Vector3 toMirror = _mirrorTarget.position - _cam.transform.position;
            float dist = toMirror.magnitude;
            if (dist > 0.7f && dist < 2.6f && Vector3.Dot(_cam.transform.forward, toMirror / dist) > 0.78f)
            {
                _nextMirrorAt = Time.time + _mirrorCooldownSeconds;
                StartCoroutine(MirrorApparitionRoutine());
                return;
            }
        }

        // 2. Scheduled behind-you / doorway peeker / window watcher dread encounters
        if (Time.time < _nextEncounterAt) return;

        float act = Mathf.Clamp(NightEvents.CurrentAct, 1, 5);
        float tension = _tension != null ? _tension.Tension : 0.25f;
        bool lowFire = _stove != null && _stove.Fuel < 0.32f;

        // Faster escalation in later acts or when the stove fire is dying; locking all 4 iron combs eases its grip!
        float combWard = GameFlags.Has("house_warded_combs") ? 1.32f : 1.0f;
        float pace = Mathf.Lerp(1.0f, 0.56f, (act - 1f) / 4f) * (lowFire ? 0.75f : 1f) * Mathf.Lerp(1.05f, 0.75f, tension) * combWard;
        _nextEncounterAt = Time.time + Random.Range(_minIntervalSeconds, _maxIntervalSeconds) * pace;

        float roll = Random.value;
        bool intense = act >= 3 || lowFire || tension > 0.65f;
        // Strongly prioritize signature Behind-You Pass-By (triggers blood cough!), Behind-You Stalk, and Doorway Peeker!
        if (roll < 0.36f && _figureBehind != null)
        {
            StartCoroutine(BehindPassByRoutine(intense));
        }
        else if (roll < 0.68f && _figureBehind != null)
        {
            StartCoroutine(BehindStalkRoutine(intense));
        }
        else if (roll < 0.90f && _figurePeeker != null && TryPickPeekSpot(out PeekSpot spot))
        {
            StartCoroutine(DoorwayPeekerRoutine(spot));
        }
        else if (_figureWindow != null && _player.position.y > -0.5f)
        {
            StartCoroutine(WindowWatcherRoutine());
        }
        else if (_figureBehind != null)
        {
            StartCoroutine(BehindPassByRoutine(intense));
        }
    }

    // =========================================================================
    // 0. BEHIND-YOU PASS-BY ("Something just swept past behind your back -> Blood Cough!")
    // =========================================================================

    private IEnumerator BehindPassByRoutine(bool intense)
    {
        if (_figureBehind == null || _cam == null || _player == null) yield break;
        if (!FindSpotBehindPlayer(1.9f, out Vector3 midSpot))
        {
            _nextEncounterAt = Time.time + 12f;
            yield break;
        }

        _busy = true;
        _behindCount++;

        if (_ambient != null) _ambient.DuckForScare(4.5f);
        yield return new WaitForSeconds(0.32f);
        if (!NightEvents.IsRunning || (_input != null && !_input.GameplayEnabled))
        {
            _busy = false;
            yield break;
        }

        // Sweep from left-rear to right-rear (or vice versa) directly behind the player's neck
        float dirSign = (Random.value < 0.5f) ? 1f : -1f;
        Vector3 right = _cam.transform.right; right.y = 0f;
        if (right.sqrMagnitude < 0.01f) right = Vector3.right;
        right.Normalize();

        Vector3 startPos = midSpot - right * (1.85f * dirSign);
        Vector3 endPos = midSpot + right * (1.85f * dirSign);
        startPos.y = _player.position.y;
        endPos.y = _player.position.y;

        // Moving 3D AudioSource for realistic left-to-right binaural sweep behind the player's ears
        GameObject mover = new GameObject("BehindPassAudio");
        mover.transform.position = startPos + Vector3.up * 1.45f;
        AudioSource src = mover.AddComponent<AudioSource>();
        src.spatialBlend = 1f;
        src.minDistance = 0.7f;
        src.maxDistance = 12f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        AudioRouting.Route(src, AudioRouting.Bus.Sfx);

        AudioClip whoosh = _passWhooshClip != null ? _passWhooshClip : GetBreathClip();
        if (whoosh != null)
        {
            src.pitch = Random.Range(0.92f, 1.04f);
            src.PlayOneShot(whoosh, 0.96f);
        }

        // Brief shadowy silhouette gliding behind the player (caught if player whips around!)
        _figureBehind.position = startPos;
        Vector3 travelDir = (endPos - startPos).normalized;
        _figureBehind.rotation = Quaternion.LookRotation(travelDir, Vector3.up);
        _figureBehind.gameObject.SetActive(true);

        if (_hands != null) _hands.SetFearSource("behind_pass", 0.72f);
        if (_tension != null) _tension.AddFright(0.46f);
        if (_flashlight != null) _flashlight.SetFlickerSource("behind_you", 0.55f);

        float passDur = 1.45f;
        float t = 0f;
        bool playedCreak = false;
        while (t < passDur && NightEvents.IsRunning)
        {
            if (_input != null && !_input.GameplayEnabled) break;
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / passDur);
            float ease = u * u * (3f - 2f * u);
            Vector3 p = Vector3.Lerp(startPos, endPos, ease);
            _figureBehind.position = p;
            mover.transform.position = p + Vector3.up * 1.45f;

            if (!playedCreak && u > 0.42f)
            {
                playedCreak = true;
                AudioClip crk = _creakClip != null ? _creakClip : ProceduralAudio.Creak();
                if (crk != null) AudioRouting.PlayOneShotAt(crk, p + Vector3.up * 0.1f, AudioRouting.Bus.Sfx, 0.78f);
            }
            yield return null;
        }

        _figureBehind.gameObject.SetActive(false);
        if (_flashlight != null) _flashlight.SetFlickerSource("behind_you", 0f);
        if (_hands != null) _hands.SetFearSource("behind_pass", 0f);
        if (_cold != null) _cold.ApplyColdShock(0.05f, 0f);

        // Immediately after the monster passes behind the player, trigger the blood-coughing reaction!
        yield return new WaitForSeconds(0.55f);
        if (_bloodCough != null && NightEvents.IsRunning && (_input == null || _input.GameplayEnabled))
            _bloodCough.TriggerAfterPass(intense, _behindCount == 1);

        Destroy(mover, 1.8f);
        PlaytestLog.Write("behind_pass", NightEvents.CurrentAct, NightEvents.NightSeconds, "intense=" + intense);
        _busy = false;
    }

    private AudioClip GetBreathClip()
    {
        if (_behindCount % 2 == 1 && _closeBreathClip != null) return _closeBreathClip;
        if (_altBreathClip != null) return _altBreathClip;
        if (_closeBreathClip != null) return _closeBreathClip;
        return ProceduralAudio.CloseBreath();
    }

    // =========================================================================
    // 1. BEHIND-YOU STALK ("Something is standing right behind you...")
    // =========================================================================

    private IEnumerator BehindStalkRoutine(bool intense)
    {
        if (_figureBehind == null || _cam == null) yield break;

        float spawnDist = intense ? 1.85f : 2.25f;
        if (!FindSpotBehindPlayer(spawnDist, out Vector3 spawnPos))
        {
            // Retry soon if player is backed tightly against a wall
            _nextEncounterAt = Time.time + 12f;
            yield break;
        }

        _busy = true;
        _behindCount++;

        // Brief unnatural silence right before the cold breath behind the player's neck
        if (_ambient != null) _ambient.DuckForScare(4.2f);
        yield return new WaitForSeconds(0.45f);
        if (!NightEvents.IsRunning || (_input != null && !_input.GameplayEnabled))
        {
            _busy = false;
            yield break;
        }

        // Re-verify spot behind player in case they walked during the silence beat
        if (!FindSpotBehindPlayer(spawnDist, out spawnPos))
        {
            _busy = false;
            yield break;
        }

        // Play chilling close organic breath directly behind the player's ear
        Vector3 neckBack = _cam.transform.position - _cam.transform.forward * 0.95f;
        AudioClip cue = GetBreathClip();
        if (cue != null) AudioRouting.PlayOneShotAt(cue, neckBack, AudioRouting.Bus.Sfx, 0.92f);

        if (_hands != null) _hands.SetFearSource("behind_stalk", 0.52f);
        if (_tension != null) _tension.AddFright(0.32f);
        if (_behindCount == 1 && _hud != null)
            _hud.ShowSystemMessage("#sys.behind_breath", 3.6f, true);

        // Place Karakoncolos silently behind the player staring straight at their back
        _figureBehind.position = spawnPos;
        FacePlayerFlat(_figureBehind);
        _figureBehind.gameObject.SetActive(true);

        float elapsed = 0f;
        float maxWait = 7.2f;
        bool seen = false;
        bool creptCloser = false;

        while (elapsed < maxWait && NightEvents.IsRunning)
        {
            if (_input != null && !_input.GameplayEnabled)
            {
                // Player opened pause/note — vanish cleanly so we never softlock or freeze awkwardly
                break;
            }

            elapsed += Time.deltaTime;
            FacePlayerFlat(_figureBehind);

            // Subtle uncanny breathing sway while waiting behind you
            _figureBehind.position = new Vector3(
                spawnPos.x,
                spawnPos.y + Mathf.Sin(elapsed * 2.3f) * 0.025f,
                spawnPos.z);

            Vector3 headPos = _figureBehind.position + Vector3.up * 1.52f;
            Vector3 toFig = headPos - _cam.transform.position;
            float dist = toFig.magnitude;
            float dot = dist > 0.05f ? Vector3.Dot(_cam.transform.forward, toFig / dist) : 0f;

            // Player whipped around and locked eyes with it!
            if (dot > 0.62f && dist < 5.5f)
            {
                seen = true;
                yield return StartCoroutine(OnCaughtLookingRoutine(intense));
                break;
            }

            // If player refuses to turn around after 3.8s, take one slow heavy step closer behind their neck
            if (!creptCloser && elapsed > 3.8f)
            {
                creptCloser = true;
                AudioClip crk = _creakClip != null ? _creakClip : ProceduralAudio.Creak();
                AudioRouting.PlayOneShotAt(crk, _figureBehind.position + Vector3.up * 0.2f, AudioRouting.Bus.Sfx, 0.85f);
                Vector3 stepDir = (_player.position - spawnPos); stepDir.y = 0f;
                if (stepDir.magnitude > 1.25f)
                {
                    spawnPos += stepDir.normalized * 0.55f;
                    _figureBehind.position = spawnPos;
                }
                if (_flashlight != null) _flashlight.SetFlickerSource("behind_you", 0.65f);
            }

            yield return null;
        }

        // If player never turned around, leave a chilling draft & shoulder touch before vanishing
        if (!seen && NightEvents.IsRunning && (_input == null || _input.GameplayEnabled))
        {
            AudioClip scr = _scrapeClip != null ? _scrapeClip : ProceduralAudio.Scratch();
            AudioRouting.PlayOneShotAt(scr, _figureBehind.position + Vector3.up, AudioRouting.Bus.Sfx, 0.72f);
            if (_cold != null) _cold.ApplyColdShock(0.06f, 0f);
        }

        // Always clear flicker & fear even if player opened a modal or saw the figure!
        if (_flashlight != null) _flashlight.SetFlickerSource("behind_you", 0f);
        _figureBehind.gameObject.SetActive(false);
        if (_hands != null) _hands.SetFearSource("behind_stalk", 0f);

        // Right after the entity brushes away behind the player, occasionally trigger the visceral blood cough!
        if (_bloodCough != null && NightEvents.IsRunning && (_input == null || _input.GameplayEnabled))
        {
            yield return new WaitForSeconds(0.65f);
            _bloodCough.TriggerAfterPass(intense, false);
        }

        PlaytestLog.Write("behind_stalk", NightEvents.CurrentAct, NightEvents.NightSeconds, seen ? "seen" : "ignored");
        _busy = false;
    }

    private IEnumerator OnCaughtLookingRoutine(bool intense)
    {
        // Organic folk-horror sting + violent flashlight blackout stutter + quick uncanny lurch forward before vanishing!
        AudioClip sting = _stingClip != null ? _stingClip : ProceduralAudio.HorrorSting();
        AudioRouting.PlayOneShotAt(sting, _figureBehind.position + Vector3.up * 1.4f, AudioRouting.Bus.Sfx, 0.95f);
        if (_tension != null) _tension.AddFright(0.80f);
        if (_hands != null) _hands.SetFearSource("behind_stalk", 1.0f);
        if (_flashlight != null) _flashlight.SetFlickerSource("behind_you", 0.98f);

        Vector3 startPos = _figureBehind.position;
        Vector3 lungeDir = _player.position - startPos;
        lungeDir.y = 0f;
        float dist = lungeDir.magnitude;
        Vector3 endPos = dist > 1.15f ? startPos + lungeDir.normalized * Mathf.Min(0.55f, dist - 1.05f) : startPos;

        float hold = intense ? 0.58f : 0.46f;
        float t = 0f;
        while (t < hold)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / hold);
            // Sudden jerky lurch in the last half before the blackout frame vanishes it!
            float lurch = k > 0.35f ? Mathf.SmoothStep(0f, 1f, (k - 0.35f) / 0.65f) : 0f;
            _figureBehind.position = Vector3.Lerp(startPos, endPos, lurch);
            FacePlayerFlat(_figureBehind);
            yield return null;
        }

        // Vanish right on a split-second blackout, and ALWAYS clear behind_you flicker so torch never stays stuck blacking out!
        _figureBehind.gameObject.SetActive(false);
        if (intense && _flashlight != null && _flashlight.IsOn)
        {
            _flashlight.SetFlickerSource("behind_you", 0f);
            _flashlight.Suppress(1.45f);
            if (_cold != null) _cold.ApplyColdShock(0.08f, 0f);
        }
        else if (_flashlight != null)
        {
            yield return new WaitForSeconds(0.55f);
            _flashlight.SetFlickerSource("behind_you", 0f);
        }

        if (_behindCount <= 2 && _hud != null)
            _hud.ShowSystemMessage("#sys.behind_gone", 4.0f, true);
    }

    private bool FindSpotBehindPlayer(float desiredDist, out Vector3 result)
    {
        result = Vector3.zero;
        if (_cam == null || _player == null) return false;

        Vector3 back = -_cam.transform.forward;
        back.y = 0f;
        if (back.sqrMagnitude < 0.01f) return false;
        back.Normalize();

        Vector3 eye = _cam.transform.position;
        float[] angles = { 0f, 18f, -18f, 36f, -36f, 55f, -55f };

        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, angles[i], 0f) * back;
            float usable = desiredDist;
            if (Physics.SphereCast(eye, 0.30f, dir, out RaycastHit wallHit, desiredDist + 0.40f, ~0, QueryTriggerInteraction.Ignore))
                usable = wallHit.distance - 0.42f;
            if (usable < 1.15f) continue;

            Vector3 cand = eye + dir * usable;
            if (!Physics.Raycast(cand + Vector3.up * 0.4f, Vector3.down, out RaycastHit floorHit, 3.5f, ~0, QueryTriggerInteraction.Ignore))
                continue;

            // Keep on the same floor level as the player (never spawn through cellar ceiling!)
            if (Mathf.Abs(floorHit.point.y - _player.position.y) > 0.65f) continue;

            Vector3 foot = new Vector3(cand.x, floorHit.point.y, cand.z);
            // Make sure the body capsule isn't buried inside furniture or a closed door
            if (Physics.CheckCapsule(foot + Vector3.up * 0.45f, foot + Vector3.up * 1.75f, 0.28f, ~0, QueryTriggerInteraction.Ignore))
                continue;

            result = foot;
            return true;
        }
        return false;
    }

    // =========================================================================
    // 2. DOORWAY CORNER PEEKER ("Did someone just duck behind that doorframe?!")
    // =========================================================================

    private bool TryPickPeekSpot(out PeekSpot best)
    {
        best = default;
        if (_cam == null || _peekSpots.Count == 0) return false;

        Vector3 eye = _cam.transform.position;
        Vector3 fwd = _cam.transform.forward;
        List<PeekSpot> valid = new List<PeekSpot>();

        for (int i = 0; i < _peekSpots.Count; i++)
        {
            PeekSpot s = _peekSpots[i];
            if (Mathf.Abs(s.PeekPos.y - _player.position.y) > 0.7f) continue;
            Vector3 head = s.PeekPos + Vector3.up * 1.55f;
            Vector3 to = head - eye;
            float dist = to.magnitude;
            if (dist < 4.2f || dist > 11.5f) continue;

            float dot = Vector3.Dot(fwd, to / dist);
            // In player's forward cone or peripheral vision, NOT right under their nose
            if (dot < 0.25f || dot > 0.88f) continue;

            // Must face roughly toward the player side of the doorway
            if (Vector3.Dot(s.FaceDir, -to.normalized) < 0.25f) continue;

            // Clear line of sight to peeking head (no closed door or wall blocking)
            if (Physics.Raycast(eye, to / dist, out RaycastHit hit, dist - 0.35f, ~0, QueryTriggerInteraction.Ignore))
                continue;

            valid.Add(s);
        }

        if (valid.Count == 0) return false;
        best = valid[Random.Range(0, valid.Count)];
        return true;
    }

    private IEnumerator DoorwayPeekerRoutine(PeekSpot spot)
    {
        _busy = true;
        _peekerCount++;

        Quaternion baseRot = Quaternion.LookRotation(spot.FaceDir, Vector3.up);
        Quaternion leanRot = baseRot * Quaternion.Euler(0f, 0f, spot.LeanSign * 14f);

        _figurePeeker.position = spot.PeekPos;
        _figurePeeker.rotation = leanRot;
        _figurePeeker.gameObject.SetActive(true);

        float elapsed = 0f;
        bool noticed = false;
        while (elapsed < 9.0f && NightEvents.IsRunning)
        {
            if (_input != null && !_input.GameplayEnabled) break;
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) break;
            elapsed += Time.deltaTime;

            Vector3 head = _figurePeeker.position + Vector3.up * 1.55f;
            Vector3 to = head - _cam.transform.position;
            float dist = to.magnitude;
            float dot = dist > 0.1f ? Vector3.Dot(_cam.transform.forward, to / dist) : 0f;

            // Player aims straight at the doorway or walks too close
            if (dot > 0.82f || dist < 3.4f)
            {
                noticed = true;
                break;
            }
            yield return null;
        }

        if (noticed)
        {
            // Freeze just long enough for dread to register, then duck rapidly behind the jamb!
            if (_tension != null) _tension.AddFright(0.35f);
            if (_hands != null) _hands.SetFearSource("peeker", 0.45f);
            yield return new WaitForSeconds(0.32f);

            AudioClip crk = _creakClip != null ? _creakClip : ProceduralAudio.Creak();
            AudioRouting.PlayOneShotAt(crk, spot.PeekPos + Vector3.up * 0.4f, AudioRouting.Bus.Sfx, 0.72f);
            float retreatDur = 0.24f;
            for (float t = 0f; t < retreatDur; t += Time.deltaTime)
            {
                float k = t / retreatDur;
                _figurePeeker.position = Vector3.Lerp(spot.PeekPos, spot.HiddenPos, k * k);
                yield return null;
            }

            if (_peekerCount == 1 && _hud != null)
                _hud.ShowSystemMessage("#sys.peeker_seen", 4.0f, true);
        }

        _figurePeeker.gameObject.SetActive(false);
        if (_hands != null) _hands.SetFearSource("peeker", 0f);
        PlaytestLog.Write("doorway_peeker", NightEvents.CurrentAct, NightEvents.NightSeconds, noticed ? "spotted" : "missed");
        _busy = false;
    }

    // =========================================================================
    // 3. CORRIDOR CRACKED-MIRROR APPARITION
    // =========================================================================

    private IEnumerator MirrorApparitionRoutine()
    {
        _busy = true;
        _mirrorCount++;

        _mirrorApparition.SetActive(true);
        AudioClip mCue = GetBreathClip();
        AudioRouting.PlayOneShotAt(mCue, _mirrorTarget.position, AudioRouting.Bus.Sfx, 0.78f);
        if (_flashlight != null) _flashlight.SetFlickerSource("behind_you", 0.72f);
        if (_hands != null) _hands.SetFearSource("mirror_ghost", 0.65f);
        if (_tension != null) _tension.AddFright(0.45f);

        yield return new WaitForSeconds(0.58f);

        _mirrorApparition.SetActive(false);
        if (_mirrorCount == 1 && _hud != null)
            _hud.ShowSystemMessage("#sys.mirror_glimpse", 4.2f, true);

        yield return new WaitForSeconds(0.65f);
        if (_flashlight != null) _flashlight.SetFlickerSource("behind_you", 0f);
        if (_hands != null) _hands.SetFearSource("mirror_ghost", 0f);
        PlaytestLog.Write("mirror_apparition", NightEvents.CurrentAct, NightEvents.NightSeconds, "count=" + _mirrorCount);
        _busy = false;
    }

    // =========================================================================
    // 4. FROSTED WINDOW SILHOUETTE WATCHER
    // =========================================================================

    private IEnumerator WindowWatcherRoutine()
    {
        if (_figureWindow == null || _cam == null) yield break;
        _busy = true;

        _figureWindow.gameObject.SetActive(true);
        AudioRouting.PlayOneShotAt(ProceduralAudio.Knock(1, 0.3f), _figureWindow.position + Vector3.up * 1.4f, AudioRouting.Bus.Sfx, 0.55f);

        float elapsed = 0f;
        bool seen = false;
        while (elapsed < 5.5f && NightEvents.IsRunning)
        {
            if (_input != null && !_input.GameplayEnabled) break;
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) break;
            elapsed += Time.deltaTime;
            Vector3 to = (_figureWindow.position + Vector3.up * 1.5f) - _cam.transform.position;
            if (to.magnitude < 8.5f && Vector3.Dot(_cam.transform.forward, to.normalized) > 0.78f)
            {
                seen = true;
                if (_tension != null) _tension.AddFright(0.42f);
                yield return new WaitForSeconds(0.65f);
                break;
            }
            yield return null;
        }

        _figureWindow.gameObject.SetActive(false);
        PlaytestLog.Write("window_watcher", NightEvents.CurrentAct, NightEvents.NightSeconds, seen ? "seen" : "timeout");
        _busy = false;
    }

    private void FacePlayerFlat(Transform t)
    {
        if (t == null || _player == null) return;
        Vector3 to = _player.position - t.position;
        to.y = 0f;
        if (to.sqrMagnitude > 0.001f) t.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
    }
}
