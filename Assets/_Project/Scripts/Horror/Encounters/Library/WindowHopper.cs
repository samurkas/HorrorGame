using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Something passes outside one window with a nail tap on the glass, falls silent, then waits at
/// another window near the player pressed right against the pane from outside. Uses HouseMap.Windows.
/// </summary>
public class WindowHopper : Encounter
{
    private const string FearKey = "enc_window_hopper";

    [Header("Audio")]
    [SerializeField] private AudioClip _nailTapGlass;
    [SerializeField] private AudioClip _houseCreak;

    private readonly List<int> _windowPool = new List<int>(4);

    private EncounterActorId _actorId;
    private Transform _figure;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.Timer | EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited | EncounterTrigger.StoodStill;

    public override EncounterWeight Weight => EncounterWeight.Presence;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(1, 4, 3, 145f, 1f);

    public override bool CanRun(EncounterContext ctx)
    {
        if (HouseMap.Windows == null || HouseMap.Windows.Length < 2) return false;
        if (ctx.Room != HouseRoom.Living && ctx.Room != HouseRoom.Bedroom && ctx.Room != HouseRoom.Grandfather)
            return false;
        if (!TryPickActor(ctx, out _)) return false;
        return TryPickWindowPair(ctx, out _, out _);
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (!TryPickActor(ctx, out _actorId)) yield break;
        if (!TryPickWindowPair(ctx, out HouseMap.Window firstWin, out HouseMap.Window secondWin)) yield break;

        float headOffset = _actorId == EncounterActorId.Karakoncolos ? 2.15f : 1.55f;

        // --- Phase 1: Pass outside the first window with nail_tap_glass ---
        Vector3 glass1 = HouseMap.ToWorld(firstWin.Glass);
        Vector3 out1 = WorldOutward(firstWin);
        Vector3 lateral1 = Vector3.Cross(Vector3.up, out1).normalized;
        float passSide = Random.value < 0.5f ? 1f : -1f;

        float baseY1 = glass1.y - headOffset + 0.08f;
        Vector3 start1 = new Vector3(glass1.x, baseY1, glass1.z) + out1 * 0.65f + lateral1 * (passSide * 1.45f);
        Vector3 end1 = new Vector3(glass1.x, baseY1, glass1.z) + out1 * 0.65f - lateral1 * (passSide * 1.45f);

        // Ensure the starting point is behind the solid wall and unseen.
        if (ctx.CanSee(start1 + Vector3.up * headOffset))
        {
            Vector3 swap = start1;
            start1 = end1;
            end1 = swap;
            if (ctx.CanSee(start1 + Vector3.up * headOffset)) yield break;
        }

        Vector3 moveDir1 = end1 - start1;
        moveDir1.y = 0f;
        _figure = ctx.Actors.Show(_actorId, start1, moveDir1);
        if (_figure == null) yield break;
        ctx.Actors.SetAnimationSpeed(_actorId, 1.35f);

        float passDur = Random.Range(0.75f, 1.15f);
        bool tappedFirst = false;
        for (float t = 0f; t < passDur; t += Time.deltaTime)
        {
            float u = Mathf.Clamp01(t / passDur);
            _figure.position = Vector3.Lerp(start1, end1, u);
            if (!tappedFirst && u >= 0.42f)
            {
                tappedFirst = true;
                AudioClip tap = _nailTapGlass != null ? _nailTapGlass : ProceduralAudio.Knock(2, 0.22f);
                Sound(tap, glass1, 0.85f, 1.2f, 18f);
            }
            yield return null;
        }

        ctx.Actors.Hide(_actorId);
        _figure = null;

        // --- Phase 2: Silence between windows ---
        if (ctx.Ambient != null) ctx.Ambient.DuckForScare(4.5f);
        float silence = Random.Range(1.8f, 3.2f);
        for (float t = 0f; t < silence; t += Time.deltaTime) yield return null;

        // --- Phase 3: Wait at the second window pressed to the glass from outside ---
        Vector3 glass2 = HouseMap.ToWorld(secondWin.Glass);
        Vector3 out2 = WorldOutward(secondWin);
        Vector3 lateral2 = Vector3.Cross(Vector3.up, out2).normalized;
        float baseY2 = glass2.y - headOffset + 0.05f;
        Vector3 pressedPos = new Vector3(glass2.x, baseY2, glass2.z) + out2 * 0.42f;
        Vector3 inward = -out2;

        // Test just inside the pane: a ray through the glass centre ends on the cross-bar colliders.
        Vector3 paneInside = glass2 - out2 * 0.22f;
        bool paneWatched = ctx.CanSee(paneInside) || ctx.AngleTo(glass2) < 55f;
        if (!paneWatched)
        {
            _figure = ctx.Actors.Show(_actorId, pressedPos, inward);
            if (_figure == null) yield break;
            ctx.Actors.SetAnimationSpeed(_actorId, 0.1f);
        }
        else
        {
            // Player is already watching the second pane: slide in slowly from behind the unseen wall edge.
            float creepSide = Random.value < 0.5f ? 1f : -1f;
            Vector3 edgePos = new Vector3(glass2.x, baseY2, glass2.z) + out2 * 0.52f + lateral2 * (creepSide * 1.4f);
            if (ctx.CanSee(edgePos + Vector3.up * headOffset))
                edgePos = new Vector3(glass2.x, baseY2, glass2.z) + out2 * 0.52f - lateral2 * (creepSide * 1.4f);
            if (ctx.CanSee(edgePos + Vector3.up * headOffset)) yield break;

            _figure = ctx.Actors.Show(_actorId, edgePos, inward);
            if (_figure == null) yield break;
            ctx.Actors.SetAnimationSpeed(_actorId, 0.25f);

            float creepDur = Random.Range(0.7f, 1.1f);
            for (float t = 0f; t < creepDur; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / creepDur);
                _figure.position = Vector3.Lerp(edgePos, pressedPos, u);
                yield return null;
            }
            _figure.position = pressedPos;
            ctx.Actors.SetAnimationSpeed(_actorId, 0.1f);
        }

        AudioClip secondTap = _nailTapGlass != null ? _nailTapGlass : ProceduralAudio.Knock(2, 0.28f);
        Sound(secondTap, glass2, 0.9f, 1.2f, 18f);

        float maxWatch = Random.Range(7.5f, 9.5f);
        float elapsed = 0f;
        float lookedSeconds = 0f;
        bool noticed = false;

        while (elapsed < maxWatch)
        {
            elapsed += Time.deltaTime;
            float dist = Vector3.Distance(ctx.Eye, glass2);
            if (dist < 10f && ctx.AngleTo(glass2) < 28f && ctx.Clear(ctx.Eye, paneInside, _figure))
            {
                lookedSeconds += Time.deltaTime;
                if (lookedSeconds >= 0.45f)
                {
                    noticed = true;
                    break;
                }
            }
            else
            {
                lookedSeconds = Mathf.Max(0f, lookedSeconds - Time.deltaTime * 0.5f);
            }
            yield return null;
        }

        if (noticed)
        {
            if (ctx.Tension != null) ctx.Tension.AddFright(0.42f);
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.48f);

            float hold = Random.Range(0.45f, 0.8f);
            for (float t = 0f; t < hold; t += Time.deltaTime) yield return null;
        }

        // Noticed or not, it leaves by dropping below the sill, never by blinking out on the glass.
        if (noticed || ctx.CanSee(paneInside)) Sound(_houseCreak, glass2, 0.45f, 1.0f, 14f);
        Vector3 dropPos = pressedPos + Vector3.down * 1.25f;
        float dropDur = 0.38f;
        for (float t = 0f; t < dropDur; t += Time.deltaTime)
        {
            float u = Mathf.Clamp01(t / dropDur);
            _figure.position = Vector3.Lerp(pressedPos, dropPos, u * u);
            yield return null;
        }
        _figure.position = dropPos;

        ctx.Actors.SetAnimationSpeed(_actorId, 1f);
        ctx.Actors.Hide(_actorId);
        _figure = null;
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
    }

    public override void Cleanup(EncounterContext ctx)
    {
        if (ctx != null)
        {
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
            if (ctx.Actors != null && _figure != null)
            {
                ctx.Actors.SetAnimationSpeed(_actorId, 1f);
                ctx.Actors.Hide(_actorId);
            }
        }
        _figure = null;
    }

    private bool TryPickWindowPair(EncounterContext ctx, out HouseMap.Window first, out HouseMap.Window second)
    {
        first = default;
        second = default;
        HouseMap.Window[] all = HouseMap.Windows;
        if (all == null || all.Length < 2) return false;

        _windowPool.Clear();
        for (int i = 0; i < all.Length; i++)
            if (all[i].Room == ctx.Room) _windowPool.Add(i);

        // Living room has two windows: randomize which one is tapped first and which one it waits at.
        if (_windowPool.Count >= 2)
        {
            int a = Random.Range(0, _windowPool.Count);
            int b = (a + Random.Range(1, _windowPool.Count)) % _windowPool.Count;
            first = all[_windowPool[a]];
            second = all[_windowPool[b]];
            return true;
        }

        // Single-window room (Bedroom / Grandfather): tap another window first, then wait at the player's window.
        if (_windowPool.Count == 1)
        {
            int secondIdx = _windowPool[0];
            int bestOther = -1;
            float bestDist = float.MaxValue;
            Vector3 secondWorld = HouseMap.ToWorld(all[secondIdx].Glass);
            for (int i = 0; i < all.Length; i++)
            {
                if (i == secondIdx) continue;
                float d = (HouseMap.ToWorld(all[i].Glass) - secondWorld).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    bestOther = i;
                }
            }
            if (bestOther < 0) return false;
            first = all[bestOther];
            second = all[secondIdx];
            return true;
        }

        return false;
    }

    private static Vector3 WorldOutward(HouseMap.Window win)
    {
        Vector3 a = HouseMap.ToWorld(win.Glass);
        Vector3 b = HouseMap.ToWorld(win.Glass + win.Outward);
        Vector3 dir = b - a;
        dir.y = 0f;
        return dir.sqrMagnitude > 0.0001f ? dir.normalized : win.Outward.normalized;
    }

    private static bool TryPickActor(EncounterContext ctx, out EncounterActorId id)
    {
        id = EncounterActorId.Frozen;
        if (ctx.Actors == null) return false;
        bool pickFrozen = ctx.Act >= 3 ? Random.value < 0.7f : Random.value < 0.35f;
        EncounterActorId primary = pickFrozen ? EncounterActorId.Frozen : EncounterActorId.Karakoncolos;
        EncounterActorId secondary = pickFrozen ? EncounterActorId.Karakoncolos : EncounterActorId.Frozen;
        if (ctx.Actors.MayAppear(primary)) { id = primary; return true; }
        if (ctx.Actors.MayAppear(secondary)) { id = secondary; return true; }
        return false;
    }
}
