using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Triggered when the hand mirror is raised: a figure stands behind the player on layer
/// MirrorOnly so it appears only in the reflection and is gone if the player turns around.
/// Early runs place it far back; later runs place it nearer. Lowering and raising the mirror
/// again moves it closer each time, while never touching the player.
/// </summary>
public class MirrorCompanion : Encounter
{
    private const string MirrorOnlyLayerName = "MirrorOnly";
    private const string FearKey = "enc_mirror_companion";
    private const float SafeMinDistance = 1.38f;
    private const float MaxRunSeconds = 22f;

    [Header("Audio")]
    [SerializeField] private AudioClip _breathShiverOld;

    private struct SavedLayer
    {
        public Transform Target;
        public int Layer;
    }

    private readonly List<SavedLayer> _savedLayers = new List<SavedLayer>(32);

    private EncounterActorId _actorId;
    private bool _actorShown;
    private MonsterPresence _presence;
    private bool _presenceWasEnabled;
    private bool _subscribed;
    private bool _mirrorRaised;
    private bool _pendingAdvance;
    private int _mirrorLayer = -1;

    public override EncounterTrigger Triggers => EncounterTrigger.MirrorRaised;

    public override EncounterWeight Weight => EncounterWeight.Presence;

    // Reset() populates serialized defaults when EncounterBuilder adds the component in Edit Mode,
    // without Awake() overwriting later Inspector tuning.
    private void Reset() => Configure(minAct: 1, maxAct: 4, maxRuns: 5, cooldown: 90f, chance: 1.25f);

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || ctx.Actors == null) return false;
        if (ctx.Room == HouseRoom.None) return false;
        if (!IsMirrorUp()) return false;

        _mirrorLayer = LayerMask.NameToLayer(MirrorOnlyLayerName);
        if (_mirrorLayer < 0) return false;

        if (!TryPickActor(ctx, out _)) return false;

        float desired = InitialDistanceForRun(Runs);
        return TryFindBehindSpot(ctx, desired, out _);
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || ctx.Actors == null) yield break;
        // The signal is buffered: the mirror may already be down again, and its lowering would never reach us.
        if (!IsMirrorUp()) yield break;

        _mirrorLayer = LayerMask.NameToLayer(MirrorOnlyLayerName);
        if (_mirrorLayer < 0) yield break;
        if (!TryPickActor(ctx, out _actorId)) yield break;

        float currentDist = InitialDistanceForRun(Runs);
        if (!TryFindBehindSpot(ctx, currentDist, out Vector3 spot)) yield break;

        float deadline = Time.time + MaxRunSeconds;
        _mirrorRaised = true;
        _pendingAdvance = false;

        EncounterSignals.Raised += OnSignal;
        _subscribed = true;

        if (!ShowOnMirrorLayer(ctx, _actorId, spot)) yield break;

        float loweredTimer = 0f;
        int reRaises = 0;

        while (Time.time < deadline)
        {
            if (_pendingAdvance)
            {
                _pendingAdvance = false;
                reRaises++;

                // Each lower-and-raise brings it noticeably closer, but never close enough to touch the player.
                currentDist = Mathf.Max(SafeMinDistance, currentDist - Random.Range(1.05f, 1.45f));
                if (TryFindBehindSpot(ctx, currentDist, out Vector3 nearerSpot))
                {
                    if (!ShowOnMirrorLayer(ctx, _actorId, nearerSpot)) break;

                    float closeness = 1f - Mathf.InverseLerp(SafeMinDistance, 5.5f, FlatDistance(nearerSpot, ctx.Player.position));
                    if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, Mathf.Lerp(0.15f, 0.55f, closeness));
                    if (ctx.Tension != null) ctx.Tension.AddFright(0.12f * closeness);

                    if (_breathShiverOld != null && currentDist <= 2.3f)
                        Sound(_breathShiverOld, nearerSpot + Vector3.up * 1.45f, 0.28f, 0.7f, 8f);
                }

                if (reRaises >= 3)
                {
                    // Let the player hold this final near glimpse for a few seconds, then end cleanly.
                    float hold = Random.Range(3.0f, 4.5f);
                    while (hold > 0f && _mirrorRaised && Time.time < deadline)
                    {
                        hold -= Time.deltaTime;
                        yield return null;
                    }
                    break;
                }
            }

            if (!_mirrorRaised)
            {
                // Keep hidden while lowered so it does not linger in wall mirrors if the player turns around.
                HideActorKeepingLayers(ctx);
                loweredTimer += Time.deltaTime;
                if (loweredTimer >= 4.2f) break;
            }
            else
            {
                loweredTimer = 0f;
                // Keep figure strictly behind the safe distance if the player backs into it.
                GameObject go = ctx.Actors.Get(_actorId);
                if (go != null && go.activeSelf && FlatDistance(go.transform.position, ctx.Player.position) < SafeMinDistance - 0.15f)
                {
                    HideActorKeepingLayers(ctx);
                    break;
                }
            }

            yield return null;
        }
    }

    public override void Cleanup(EncounterContext ctx)
    {
        if (_subscribed)
        {
            EncounterSignals.Raised -= OnSignal;
            _subscribed = false;
        }

        if (_presence != null)
        {
            _presence.enabled = _presenceWasEnabled;
            _presence = null;
        }

        if (_actorShown && ctx != null && ctx.Actors != null)
        {
            ctx.Actors.SetAnimationSpeed(_actorId, 1f);
            ctx.Actors.Hide(_actorId);
        }
        _actorShown = false;

        RestoreLayers();

        if (ctx != null && ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
        _mirrorRaised = false;
        _pendingAdvance = false;
    }

    private static bool IsMirrorUp() => HandMirror.Instance != null && HandMirror.Instance.IsRaised;

    private void OnSignal(EncounterTrigger trigger, Vector3 where)
    {
        if (trigger == EncounterTrigger.MirrorLowered)
        {
            _mirrorRaised = false;
        }
        else if (trigger == EncounterTrigger.MirrorRaised && !_mirrorRaised)
        {
            _mirrorRaised = true;
            _pendingAdvance = true;
        }
    }

    private bool ShowOnMirrorLayer(EncounterContext ctx, EncounterActorId id, Vector3 floorPos)
    {
        GameObject go = ctx.Actors.Get(id);
        if (go == null) return false;

        // Apply MirrorOnly BEFORE activating the actor so it never flashes on the main camera.
        ApplyMirrorOnlyLayer(go, _mirrorLayer);

        Vector3 facing = FlatDirection(floorPos, ctx.Player.position);
        Transform fig = ctx.Actors.Show(id, floorPos, facing);
        if (fig == null) return false;

        _actorShown = true;
        if (_presence == null)
        {
            _presence = fig.GetComponentInChildren<MonsterPresence>(true);
            if (_presence != null)
            {
                _presenceWasEnabled = _presence.enabled;
                _presence.enabled = false;
            }
        }
        ctx.Actors.SetAnimationSpeed(id, 0f);
        return true;
    }

    private void HideActorKeepingLayers(EncounterContext ctx)
    {
        if (_actorShown && ctx != null && ctx.Actors != null)
            ctx.Actors.Hide(_actorId);
    }

    private void ApplyMirrorOnlyLayer(GameObject root, int mirrorLayer)
    {
        if (_savedLayers.Count > 0)
        {
            for (int i = 0; i < _savedLayers.Count; i++)
                if (_savedLayers[i].Target != null) _savedLayers[i].Target.gameObject.layer = mirrorLayer;
            return;
        }

        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            _savedLayers.Add(new SavedLayer { Target = all[i], Layer = all[i].gameObject.layer });
            all[i].gameObject.layer = mirrorLayer;
        }
    }

    private void RestoreLayers()
    {
        for (int i = 0; i < _savedLayers.Count; i++)
        {
            if (_savedLayers[i].Target != null)
                _savedLayers[i].Target.gameObject.layer = _savedLayers[i].Layer;
        }
        _savedLayers.Clear();
    }

    private static float InitialDistanceForRun(int runs)
    {
        if (runs <= 0) return Random.Range(4.8f, 6.2f);
        if (runs == 1) return Random.Range(3.3f, 4.3f);
        return Random.Range(2.1f, 3.0f);
    }

    private static bool TryFindBehindSpot(EncounterContext ctx, float desiredDist, out Vector3 floorPos)
    {
        // Step inward from desiredDist down to SafeMinDistance so narrow rooms still work cleanly.
        for (float d = desiredDist; d >= SafeMinDistance; d -= 0.65f)
        {
            if (!ctx.TryBehind(d, out Vector3 candidate, 28f)) continue;
            if (ctx.CanSee(candidate + Vector3.up * 1.4f)) continue;
            floorPos = candidate;
            return true;
        }
        floorPos = Vector3.zero;
        return false;
    }

    private static bool TryPickActor(EncounterContext ctx, out EncounterActorId id)
    {
        bool hasF = ctx.Actors.MayAppear(EncounterActorId.Frozen);
        bool hasK = ctx.Actors.MayAppear(EncounterActorId.Karakoncolos);
        if (hasF && hasK)
        {
            id = Random.value < 0.55f ? EncounterActorId.Frozen : EncounterActorId.Karakoncolos;
            return true;
        }
        if (hasF) { id = EncounterActorId.Frozen; return true; }
        if (hasK) { id = EncounterActorId.Karakoncolos; return true; }
        if (ctx.Actors.MayAppear(EncounterActorId.Child)) { id = EncounterActorId.Child; return true; }
        id = EncounterActorId.Frozen;
        return false;
    }

    private static Vector3 FlatDirection(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        d.y = 0f;
        return d.sqrMagnitude > 0.001f ? d.normalized : Vector3.forward;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
