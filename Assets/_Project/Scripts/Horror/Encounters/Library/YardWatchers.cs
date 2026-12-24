using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Seen only from inside through a window looking onto the yard: three figures of the Frozen stand
/// side by side far off in the snow with their backs to the house. They never move while any of them
/// is in view. Each time the player looks away for more than about a second and looks back, they stand
/// nearer and one more faces the house. After three advances (four looks) the nearest stands right
/// outside the glass; at the next look away all three are gone, with a single nail tap on the pane.
/// </summary>
public class YardWatchers : Encounter
{
    private const int WatcherCount = 3;
    private const int StageCount = 4;
    private const float MaxRunSeconds = 95f;
    private const float WaitLookTimeout = 28f;

    // They stand bowed and the sill is higher than their chins: close up they are lifted, their feet are out of sight.
    private static readonly float[] StageLift = { 0f, 0f, 0.15f, 0.4f };

    [Header("Audio (filled by EncounterBuilder)")]
    [SerializeField] private AudioClip _nailTapGlass;

    private readonly GameObject[] _clones = new GameObject[WatcherCount];
    private readonly Animator[] _animators = new Animator[WatcherCount];
    private readonly FrozenPresence[] _presences = new FrozenPresence[WatcherCount];
    private readonly RaycastHit[] _hits = new RaycastHit[24];
    private readonly List<int> _windowCandidates = new List<int>(4);
    private readonly Vector3[] _stagePos = new Vector3[StageCount * WatcherCount];
    private readonly int[] _turnOrder = { 0, 1, 2 };

    private GameObject _cloneRoot;
    private bool _clonesBuilt;
    private bool _clonesVisible;

    private bool _siteCached;
    private Rect _yardBounds;
    private Rect _houseBounds;
    private Rect _barnBounds;
    private readonly List<Vector3> _avoidCircles = new List<Vector3>(8); // x, z, radius

    public override EncounterTrigger Triggers =>
        EncounterTrigger.Timer | EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited | EncounterTrigger.StoodStill;

    public override EncounterWeight Weight => EncounterWeight.Presence;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(minAct: 3, maxAct: 4, maxRuns: 2, cooldown: 195f, chance: 1.0f);

    private void Start() => CacheYardLayout();

    private void OnDestroy()
    {
        if (_cloneRoot != null)
        {
            Destroy(_cloneRoot);
            _cloneRoot = null;
        }
        _clonesBuilt = false;
        _clonesVisible = false;
    }

    public override bool CanRun(EncounterContext ctx)
    {
        if (!IsValidIndoorState(ctx)) return false;
        if (ctx.Actors == null || !ctx.Actors.MayAppear(EncounterActorId.Frozen)) return false;
        if (!_siteCached) CacheYardLayout();
        return TryPlanWindow(ctx, out _, out _, out _);
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (!IsValidIndoorState(ctx)) yield break;
        if (ctx.Actors == null || !ctx.Actors.Has(EncounterActorId.Frozen)) yield break;
        if (!_siteCached) CacheYardLayout();
        if (!TryPlanWindow(ctx, out _, out Vector3 glassWorld, out Vector3 outward)) yield break;
        if (!EnsureClones(ctx.Actors)) yield break;

        // Shuffle which figure turns toward the house on each look-back.
        _turnOrder[0] = 0; _turnOrder[1] = 1; _turnOrder[2] = 2;
        for (int i = WatcherCount - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            int tmp = _turnOrder[i];
            _turnOrder[i] = _turnOrder[j];
            _turnOrder[j] = tmp;
        }

        // Wait briefly if the player happens to be staring straight at the initial spawn spot.
        float deadline = Time.time + MaxRunSeconds;
        float waitClear = Time.time + 4.5f;
        while (StagePointsInView(ctx, 0) && Time.time < waitClear && Time.time < deadline)
        {
            if (!IsValidIndoorState(ctx)) yield break;
            yield return null;
        }
        if (StagePointsInView(ctx, 0)) yield break;

        HouseRoom startRoom = ctx.Room;
        int stage = 0;
        PlaceStage(stage, outward);

        float stageEnteredAt = Time.time;
        float seenDuration = 0f;
        bool seenThisStage = false;
        float awayDuration = 0f;
        float awayNeeded = Random.Range(1.05f, 1.35f);
        float outsideRoomTime = 0f;

        while (Time.time < deadline)
        {
            // Stepping outside the house ends the illusion immediately. Another room only does so unseen (below).
            if (HideSpot.IsPlayerHidden || (ctx.Cold != null && ctx.Cold.IsOutdoors))
            {
                HideClones();
                yield break;
            }

            if (ctx.Room != startRoom)
            {
                outsideRoomTime += Time.deltaTime;
                if (outsideRoomTime > 4.5f && !AnyCloneInView(ctx))
                {
                    HideClones();
                    yield break;
                }
            }
            else
            {
                outsideRoomTime = 0f;
            }

            bool inView = AnyCloneInView(ctx);
            if (inView)
            {
                // Never move while any of them is in view.
                awayDuration = 0f;
                seenDuration += Time.deltaTime;
                if (!seenThisStage && seenDuration >= 0.22f)
                {
                    seenThisStage = true;
                    if (stage == StageCount - 1 && ctx.Tension != null)
                        ctx.Tension.AddFright(0.32f);
                }
            }
            else if (seenThisStage)
            {
                awayDuration += Time.deltaTime;
                if (awayDuration >= awayNeeded)
                {
                    if (stage < StageCount - 1)
                    {
                        int nextStage = stage + 1;
                        if (!StagePointsInView(ctx, nextStage))
                        {
                            stage = nextStage;
                            PlaceStage(stage, outward);
                            stageEnteredAt = Time.time;
                            seenThisStage = false;
                            seenDuration = 0f;
                            awayDuration = 0f;
                            awayNeeded = Random.Range(1.05f, 1.35f);
                        }
                    }
                    else
                    {
                        // Looked away after seeing the nearest right outside the glass: all gone + one nail tap.
                        HideClones();
                        AudioClip tap = _nailTapGlass != null ? _nailTapGlass : ProceduralAudio.Knock(1, 0.18f);
                        Sound(tap, glassWorld, 0.72f, 1.0f, 16f);
                        if (ctx.Tension != null) ctx.Tension.AddFright(0.22f);

                        float endHold = Mathf.Min(Time.time + 0.6f, deadline);
                        while (Time.time < endHold) yield return null;
                        yield break;
                    }
                }
            }
            else if (Time.time - stageEnteredAt > WaitLookTimeout)
            {
                // Player never looked back toward the window: vanish unseen.
                HideClones();
                yield break;
            }

            yield return null;
        }

        // Hard timeout fallback: vanish unseen (or inside a short dip if stared at to the end).
        yield return ctx.VanishUnseen(() => AnyCloneInView(ctx), HideClones, 2.0f);
    }

    public override void Cleanup(EncounterContext ctx)
    {
        HideClones();
    }

    // ------------------------------------------------------------------ clones (max 3, made once, zero lights/colliders)

    private bool EnsureClones(EncounterActors actors)
    {
        if (_clonesBuilt && _cloneRoot != null) return true;
        GameObject template = actors.Get(EncounterActorId.Frozen);
        if (template == null) return false;

        if (_cloneRoot != null) Destroy(_cloneRoot);
        _cloneRoot = new GameObject("YardWatchersPool");

        for (int i = 0; i < WatcherCount; i++)
        {
            GameObject clone = Instantiate(template, _cloneRoot.transform);
            clone.name = "YardWatcher_" + i;

            // Cost & safety: no new lights, no colliders, no audio sources, no shadow casting, never occlusion-culled.
            foreach (Light l in clone.GetComponentsInChildren<Light>(true)) Destroy(l);
            foreach (Collider c in clone.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (AudioSource a in clone.GetComponentsInChildren<AudioSource>(true)) Destroy(a);
            foreach (Renderer r in clone.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.allowOcclusionWhenDynamic = false;
            }

            // Activate briefly so Awake() lowers arms if unclipped, sample one idle frame, then freeze motionless.
            clone.transform.position = new Vector3(0f, -45f, 0f);
            clone.SetActive(true);

            Animator anim = clone.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.applyRootMotion = false;
                anim.Update(0.05f + i * 0.37f);
                anim.speed = 0f;
            }

            FrozenPresence presence = clone.GetComponentInChildren<FrozenPresence>(true);
            if (presence != null)
            {
                presence.HeadYaw = 0f;
                presence.enabled = false;
            }

            clone.SetActive(false);
            _clones[i] = clone;
            _animators[i] = anim;
            _presences[i] = presence;
        }

        _clonesBuilt = true;
        _clonesVisible = false;
        return true;
    }

    private void PlaceStage(int stage, Vector3 outward)
    {
        int baseIdx = stage * WatcherCount;
        // Stage 0: 0 face the house. Stage 1: 1 faces the house. Stage 2: 2 face the house. Stage 3: all 3 face the house.
        for (int i = 0; i < WatcherCount; i++)
        {
            GameObject clone = _clones[i];
            if (clone == null) continue;

            bool faceHouse = false;
            for (int k = 0; k < stage && k < WatcherCount; k++)
            {
                if (_turnOrder[k] == i) { faceHouse = true; break; }
            }

            Vector3 dir = faceHouse ? -outward : outward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;

            clone.transform.SetPositionAndRotation(_stagePos[baseIdx + i] + Vector3.up * StageLift[stage], Quaternion.LookRotation(dir.normalized, Vector3.up));
            // Motionless out in the snow. At the glass the three bowed heads come up, slowly, to look in.
            if (_presences[i] != null) _presences[i].enabled = stage == StageCount - 1;
            if (_animators[i] != null) _animators[i].speed = 0f;
            if (!clone.activeSelf) clone.SetActive(true);
        }
        _clonesVisible = true;
    }

    private void HideClones()
    {
        for (int i = 0; i < WatcherCount; i++)
        {
            if (_clones[i] != null && _clones[i].activeSelf)
                _clones[i].SetActive(false);
        }
        _clonesVisible = false;
    }

    // ------------------------------------------------------------------ window & snow placement

    private bool TryPlanWindow(EncounterContext ctx, out HouseMap.Window chosen, out Vector3 glassWorld, out Vector3 outward)
    {
        chosen = default;
        glassWorld = Vector3.zero;
        outward = Vector3.back;

        HouseMap.Window[] all = HouseMap.Windows;
        if (all == null || all.Length == 0) return false;

        _windowCandidates.Clear();
        for (int i = 0; i < all.Length; i++)
            if (all[i].Room == ctx.Room) _windowCandidates.Add(i);

        if (_windowCandidates.Count == 0) return false;

        int startOffset = Random.Range(0, _windowCandidates.Count);
        for (int n = 0; n < _windowCandidates.Count; n++)
        {
            HouseMap.Window w = all[_windowCandidates[(n + startOffset) % _windowCandidates.Count]];
            Vector3 g = HouseMap.ToWorld(w.Glass);
            Vector3 outDir = WorldOutward(w);
            if (!TryBuildStagesForWindow(ctx, g, outDir)) continue;

            chosen = w;
            glassWorld = g;
            outward = outDir;
            return true;
        }
        return false;
    }

    private bool TryBuildStagesForWindow(EncounterContext ctx, Vector3 glassWorld, Vector3 outward)
    {
        Vector3 lateral = Vector3.Cross(Vector3.up, outward).normalized;
        float fenceLimit = DistanceToFence(glassWorld, outward);
        float maxDist = Mathf.Min(9.2f, fenceLimit - 1.15f);
        if (maxDist < 4.2f) return false;

        // Four progressive distances from far off in the snow up to right outside the pane.
        float[] dists =
        {
            maxDist,
            Mathf.Lerp(maxDist, 0.62f, 0.36f),
            Mathf.Lerp(maxDist, 0.62f, 0.70f),
            0.58f
        };
        float[] spreads = { 1.05f, 0.92f, 0.80f, 0.72f };

        // Standing eye inside the room in front of this window for visibility verification rays.
        Vector3 viewerInside = glassWorld - outward * 1.15f;
        viewerInside.y = Mathf.Max(glassWorld.y - 0.15f, HouseMap.FloorY(ctx.Room) + 1.55f);

        for (int s = 0; s < StageCount; s++)
        {
            int rowBase = s * WatcherCount;
            float baseD = dists[s];
            float spread = spreads[s];

            // Try small lateral shifts so all 3 stay clear of well, woodpile, graves, fences, and barn wall.
            bool rowOk = false;
            float[] shiftTries = { 0f, -0.7f, 0.7f, -1.4f, 1.4f };
            for (int t = 0; t < shiftTries.Length; t++)
            {
                float shift = shiftTries[t];
                bool allThreeOk = true;
                for (int i = 0; i < WatcherCount; i++)
                {
                    float side = (i - 1) * spread + shift;
                    // At the final stage, the middle watcher presses right against the glass while the flanks hang slightly back.
                    float depth = baseD + (s == StageCount - 1 && i != 1 ? 0.55f : 0f);
                    Vector3 pos = new Vector3(glassWorld.x, 0f, glassWorld.z) + outward * depth + lateral * side;
                    pos.y = SampleSnowY(pos);

                    if (!IsSnowSpotClear(pos)) { allThreeOk = false; break; }
                    if (!RayClearThroughWindow(ctx, viewerInside, pos + Vector3.up * 1.45f)) { allThreeOk = false; break; }
                    _stagePos[rowBase + i] = pos;
                }
                if (allThreeOk) { rowOk = true; break; }
            }
            if (!rowOk) return false;
        }
        return true;
    }

    private float DistanceToFence(Vector3 glassWorld, Vector3 outward)
    {
        if (Mathf.Abs(outward.z) > Mathf.Abs(outward.x))
            return outward.z < 0f ? glassWorld.z - _yardBounds.yMin : _yardBounds.yMax - glassWorld.z;
        return outward.x < 0f ? glassWorld.x - _yardBounds.xMin : _yardBounds.xMax - glassWorld.x;
    }

    private float SampleSnowY(Vector3 xz)
    {
        if (Physics.Raycast(new Vector3(xz.x, 2.5f, xz.z), Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (Mathf.Abs(hit.point.y) < 0.65f) return hit.point.y;
        }
        return 0f;
    }

    private bool IsSnowSpotClear(Vector3 worldPos)
    {
        Vector2 p = new Vector2(worldPos.x, worldPos.z);

        // Stay inside the yard fences with a margin.
        if (p.x < _yardBounds.xMin + 0.9f || p.x > _yardBounds.xMax - 0.9f
            || p.y < _yardBounds.yMin + 0.9f || p.y > _yardBounds.yMax - 0.9f)
            return false;

        // Stay outside house and barn footprints.
        if (InsideExpanded(_houseBounds, p, 0.35f) || InsideExpanded(_barnBounds, p, 0.45f))
            return false;

        // Keep clear of well, woodpile, graves, and grave digger pit.
        for (int i = 0; i < _avoidCircles.Count; i++)
        {
            Vector3 c = _avoidCircles[i];
            float dx = p.x - c.x;
            float dz = p.y - c.y;
            if (dx * dx + dz * dz < c.z * c.z) return false;
        }

        // Keep standing space clear of solid obstacles (posts, props).
        if (Physics.CheckCapsule(worldPos + Vector3.up * 0.45f, worldPos + Vector3.up * 1.55f, 0.28f, ~0, QueryTriggerInteraction.Ignore))
            return false;

        return true;
    }

    private void CacheYardLayout()
    {
        _siteCached = true;
        _avoidCircles.Clear();

        // House and barn footprints from HouseMap (plan metres -> world metres).
        Vector3 hMin = HouseMap.ToWorld(new Vector3(0f, 0f, 0f));
        Vector3 hMax = HouseMap.ToWorld(new Vector3(12f, 0f, 11f));
        _houseBounds = Rect.MinMaxRect(Mathf.Min(hMin.x, hMax.x), Mathf.Min(hMin.z, hMax.z), Mathf.Max(hMin.x, hMax.x), Mathf.Max(hMin.z, hMax.z));

        Vector3 bMin = HouseMap.ToWorld(new Vector3(6f, 0f, -5f));
        Vector3 bMax = HouseMap.ToWorld(new Vector3(12f, 0f, 0f));
        _barnBounds = Rect.MinMaxRect(Mathf.Min(bMin.x, bMax.x), Mathf.Min(bMin.z, bMax.z), Mathf.Max(bMin.x, bMax.x), Mathf.Max(bMin.z, bMax.z));

        // Fence bounds: read live Fence_* objects if present, else fall back to Phase5Builder plan coords.
        Vector3 fMin = HouseMap.ToWorld(new Vector3(-11.5f, 0f, -9f));
        Vector3 fMax = HouseMap.ToWorld(new Vector3(18f, 0f, 16f));
        float xMin = Mathf.Min(fMin.x, fMax.x), xMax = Mathf.Max(fMin.x, fMax.x);
        float zMin = Mathf.Min(fMin.z, fMax.z), zMax = Mathf.Max(fMin.z, fMax.z);

        GameObject fw = GameObject.Find("Fence_W");
        GameObject fe = GameObject.Find("Fence_E");
        GameObject fs = GameObject.Find("Fence_S");
        GameObject fn = GameObject.Find("Fence_N");
        if (fw != null) xMin = fw.transform.position.x;
        if (fe != null) xMax = fe.transform.position.x;
        if (fs != null) zMin = fs.transform.position.z;
        if (fn != null) zMax = fn.transform.position.z;
        _yardBounds = Rect.MinMaxRect(xMin, zMin, xMax, zMax);

        // Obstacles to keep clear of: well, woodpile, graves, grave digger.
        AddAvoid("Well_Base", HouseMap.ToWorld(new Vector3(-3.5f, 0f, 1.5f)), 2.2f);
        AddAvoid("Log_0_0", HouseMap.ToWorld(new Vector3(-1.2f, 0f, 8.7f)), 2.1f);
        AddAvoid("Exterior_Graveyard", HouseMap.ToWorld(new Vector3(-7.8f, 0f, 4.2f)), 3.2f);
        AddAvoid("WindowGraveDigger", new Vector3(4.6f, 0f, -15f), 3.0f);
    }

    private void AddAvoid(string objectName, Vector3 fallbackWorld, float radius)
    {
        GameObject go = GameObject.Find(objectName);
        Vector3 pos = go != null ? go.transform.position : fallbackWorld;
        _avoidCircles.Add(new Vector3(pos.x, pos.z, radius));
    }

    // ------------------------------------------------------------------ visibility checks through windows

    private bool AnyCloneInView(EncounterContext ctx)
    {
        if (!_clonesVisible) return false;
        for (int i = 0; i < WatcherCount; i++)
        {
            if (_clones[i] == null || !_clones[i].activeInHierarchy) continue;
            if (IsFigurePointInView(ctx, _clones[i].transform.position)) return true;
        }
        return false;
    }

    private bool StagePointsInView(EncounterContext ctx, int stage)
    {
        int baseIdx = stage * WatcherCount;
        for (int i = 0; i < WatcherCount; i++)
            if (IsFigurePointInView(ctx, _stagePos[baseIdx + i])) return true;
        return false;
    }

    private bool IsFigurePointInView(EncounterContext ctx, Vector3 floorPos)
    {
        if (ctx.Cam == null) return false;
        Vector3 head = floorPos + Vector3.up * 1.55f;
        Vector3 chest = floorPos + Vector3.up * 1.15f;
        return IsPointVisibleThroughWindow(ctx, head) || IsPointVisibleThroughWindow(ctx, chest);
    }

    private bool IsPointVisibleThroughWindow(EncounterContext ctx, Vector3 worldPoint)
    {
        Vector3 v = ctx.Cam.WorldToViewportPoint(worldPoint);
        if (v.z <= 0.25f || v.x < -0.04f || v.x > 1.04f || v.y < -0.04f || v.y > 1.04f)
        {
            // Also respect the raised hand mirror so they never move while reflected in it.
            HandMirror mirror = HandMirror.Instance;
            return mirror != null && mirror.IsRaised && mirror.Shows(worldPoint);
        }
        return RayClearThroughWindow(ctx, ctx.Eye, worldPoint);
    }

    /// <summary>
    /// Checks line of sight through a house window, ignoring the thin pane and mullion bars
    /// ("Glass", "BarV", "BarH") and invisible boundaries, matching WindowGraveDigger.
    /// </summary>
    private bool RayClearThroughWindow(EncounterContext ctx, Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        float dist = d.magnitude;
        if (dist < 0.05f) return true;
        int n = Physics.RaycastNonAlloc(from, d / dist, _hits, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = _hits[i].collider;
            if (ctx.Player != null && c.transform.IsChildOf(ctx.Player)) continue;
            string hitName = c.name;
            if (hitName == "Glass" || hitName == "BarV" || hitName == "BarH") continue;
            Renderer r = c.GetComponent<Renderer>();
            if (r == null || !r.enabled) continue;
            return false;
        }
        return true;
    }

    private static bool IsValidIndoorState(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || ctx.Cam == null) return false;
        if (HideSpot.IsPlayerHidden) return false;
        if (ctx.Cold != null && ctx.Cold.IsOutdoors) return false;
        return ctx.Room == HouseRoom.Living || ctx.Room == HouseRoom.Bedroom || ctx.Room == HouseRoom.Grandfather;
    }

    private static bool InsideExpanded(Rect rect, Vector2 p, float pad) =>
        p.x >= rect.xMin - pad && p.x <= rect.xMax + pad && p.y >= rect.yMin - pad && p.y <= rect.yMax + pad;

    private static Vector3 WorldOutward(HouseMap.Window win)
    {
        Vector3 a = HouseMap.ToWorld(win.Glass);
        Vector3 b = HouseMap.ToWorld(win.Glass + win.Outward);
        Vector3 dir = b - a;
        dir.y = 0f;
        return dir.sqrMagnitude > 0.0001f ? dir.normalized : win.Outward.normalized;
    }
}
