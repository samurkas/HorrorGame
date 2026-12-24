using System.Collections;
using UnityEngine;

/// <summary>
/// The Child stands outside a room window, looking in with a hand raised toward the glass
/// while a very faint hum carries through the pane. It remains as long as it is watched
/// (up to 6 s) and is gone as soon as the player blinks away.
/// </summary>
public class ChildAtWindow : Encounter
{
    private const float MaxWatchSeconds = 6f;
    private const float MaxRunSeconds = 22f;

    [Header("Audio")]
    [SerializeField] private AudioClip _childHum;

    private GameObject _humHost;
    private bool _childShown;
    private int _plannedWindowIndex = -1;

    // Cached arm pose state (never searched per frame).
    private Transform _armBone;
    private Quaternion _armRestLocalRot;
    private bool _armSaved;
    private bool _poseHand;
    private ChildPresence _presence;
    private float _handSideSign = 1f;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.Timer | EncounterTrigger.RoomEntered
        | EncounterTrigger.RoomRevisited | EncounterTrigger.StoodStill;

    public override EncounterWeight Weight => EncounterWeight.Presence;

    // Reset() populates serialized defaults when EncounterBuilder adds the component in Edit Mode,
    // without Awake() overwriting later Inspector tuning.
    private void Reset() => Configure(minAct: 1, maxAct: 4, maxRuns: 3, cooldown: 165f, chance: 0.9f);

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || ctx.Actors == null) return false;
        if (!ctx.Actors.MayAppear(EncounterActorId.Child)) return false;

        _plannedWindowIndex = PickUnseenWindowIndex(ctx);
        return _plannedWindowIndex >= 0;
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || ctx.Actors == null) yield break;

        int winIdx = _plannedWindowIndex >= 0 ? _plannedWindowIndex : PickUnseenWindowIndex(ctx);
        _plannedWindowIndex = -1;
        if (winIdx < 0 || winIdx >= HouseMap.Windows.Length) yield break;

        HouseMap.Window w = HouseMap.Windows[winIdx];
        Vector3 glassWorld = HouseMap.ToWorld(w.Glass);
        Vector3 outward = w.Outward.normalized;
        Vector3 along = Vector3.Cross(Vector3.up, outward).normalized;

        // Re-check that the player is not currently looking at the window before placing the Child.
        if (IsWindowInView(ctx, glassWorld, outward, 55f)) yield break;

        float deadline = Time.time + MaxRunSeconds;
        float lateral = Random.Range(-0.18f, 0.18f);
        // Child is ~1.15 m tall while the sill is ~1.19 m above floor; lift feet so face & hand meet the glass.
        Vector3 standPos = glassWorld + outward * 0.54f + along * lateral;
        standPos.y = glassWorld.y - 0.84f;

        Transform child = ctx.Actors.Show(EncounterActorId.Child, standPos, -outward);
        if (child == null) yield break;

        _childShown = true;
        ctx.Actors.SetAnimationSpeed(EncounterActorId.Child, 0.5f);
        _presence = child.GetComponentInChildren<ChildPresence>();
        if (_presence != null)
        {
            _presence.UseRightHand = Random.value < 0.5f;
            _presence.HandOut = 1f;
            _presence.LookUp = 16f;
        }
        else
        {
            CacheArmBone(child);
            _poseHand = true;
        }

        // Very faint humming outside the glass.
        AudioSource humSrc = StartFaintHum(glassWorld + outward * 0.25f);

        bool watched = false;
        float watchSeconds = 0f;
        float waitForNotice = 0f;
        float awaySeconds = 0f;
        const float maxNoticeWait = 12f;

        while (Time.time < deadline)
        {
            if (ctx.Room != w.Room && ctx.Room != HouseRoom.Corridor)
            {
                // Player left the area while not watching.
                if (!watched || awaySeconds > 0.1f) break;
            }

            bool lookingNow = IsLookingAtChild(ctx, glassWorld, outward);
            if (!watched)
            {
                waitForNotice += Time.deltaTime;
                if (lookingNow)
                {
                    watched = true;
                    awaySeconds = 0f;
                }
                else if (waitForNotice >= maxNoticeWait)
                {
                    break;
                }
            }
            else
            {
                if (lookingNow)
                {
                    awaySeconds = 0f;
                    watchSeconds += Time.deltaTime;
                    if (watchSeconds >= MaxWatchSeconds) break;   // ducks below the sill after the loop
                }
                else
                {
                    // Player blinked / looked away: gone as soon as the window leaves their view.
                    awaySeconds += Time.deltaTime;
                    if (awaySeconds >= 0.12f && !IsPaneOnScreen(ctx, glassWorld, outward))
                    {
                        HideChild(ctx);
                        if (humSrc != null) humSrc.Stop();
                        break;
                    }
                }
            }

            yield return null;
        }

        // Whatever ended the watch, a Child still on screen ducks away instead of blinking out.
        if (_childShown && IsPaneOnScreen(ctx, glassWorld, outward))
            yield return DuckBelowSill(child, humSrc, standPos);
    }

    private void LateUpdate()
    {
        if (!_poseHand || _armBone == null) return;
        // Raise one arm toward the glass after the Animator evaluates.
        _armBone.localRotation = _armRestLocalRot * Quaternion.Euler(-78f, _handSideSign * 14f, _handSideSign * -12f);
    }

    public override void Cleanup(EncounterContext ctx)
    {
        _poseHand = false;
        if (_armSaved && _armBone != null) _armBone.localRotation = _armRestLocalRot;
        _armBone = null;
        _armSaved = false;

        HideChild(ctx);

        if (_humHost != null)
        {
            Destroy(_humHost);
            _humHost = null;
        }
        _plannedWindowIndex = -1;
    }

    private void HideChild(EncounterContext ctx)
    {
        _poseHand = false;
        if (_childShown && ctx != null && ctx.Actors != null)
        {
            ctx.Actors.SetAnimationSpeed(EncounterActorId.Child, 1f);
            ctx.Actors.Hide(EncounterActorId.Child);
        }
        _childShown = false;
    }

    private IEnumerator DuckBelowSill(Transform child, AudioSource humSrc, Vector3 startPos)
    {
        Vector3 endPos = startPos + Vector3.down * 1.35f;   // the whole head under the sill
        float dur = 0.45f;
        float t = 0f;
        float startVol = humSrc != null ? humSrc.volume : 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            if (child != null) child.position = Vector3.Lerp(startPos, endPos, k * k);
            if (humSrc != null) humSrc.volume = Mathf.Lerp(startVol, 0f, k);
            yield return null;
        }
    }

    private AudioSource StartFaintHum(Vector3 where)
    {
        if (_childHum == null) return null;
        _humHost = new GameObject("ChildWindowHum");
        _humHost.transform.position = where;
        AudioSource src = _humHost.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.clip = SoundVariantBank.Pick(_childHum);
        src.loop = true;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 0.8f;
        src.maxDistance = 8.5f;
        src.volume = Random.Range(0.11f, 0.16f);
        src.pitch = Random.Range(0.97f, 1.03f);
        AudioRouting.Route(src, AudioRouting.Bus.Sfx);
        src.Play();
        return src;
    }

    private void CacheArmBone(Transform child)
    {
        _armBone = null;
        _armSaved = false;
        _handSideSign = Random.value < 0.5f ? 1f : -1f;
        if (child == null) return;

        Animator anim = child.GetComponentInChildren<Animator>(true);
        if (anim != null && anim.isHuman)
        {
            HumanBodyBones bone = _handSideSign > 0f ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm;
            _armBone = anim.GetBoneTransform(bone);
        }

        if (_armBone == null)
        {
            Transform[] all = child.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].name;
                if (n.IndexOf("Arm", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Hand", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _armBone = all[i];
                    break;
                }
            }
        }

        if (_armBone != null)
        {
            _armRestLocalRot = _armBone.localRotation;
            _armSaved = true;
        }
    }

    private static int PickUnseenWindowIndex(EncounterContext ctx)
    {
        int best = -1;
        int count = 0;
        int offset = Random.Range(0, HouseMap.Windows.Length);
        for (int n = 0; n < HouseMap.Windows.Length; n++)
        {
            int i = (n + offset) % HouseMap.Windows.Length;
            HouseMap.Window w = HouseMap.Windows[i];
            if (w.Room != ctx.Room) continue;

            Vector3 glassWorld = HouseMap.ToWorld(w.Glass);
            Vector3 outward = w.Outward.normalized;
            if (IsWindowInView(ctx, glassWorld, outward, 62f)) continue;

            count++;
            if (Random.Range(0, count) == 0) best = i;
        }
        return best;
    }

    private static bool IsWindowInView(EncounterContext ctx, Vector3 glassWorld, Vector3 outward, float minSafeAngle)
    {
        if (ctx.AngleTo(glassWorld) < minSafeAngle) return true;
        return IsPaneOnScreen(ctx, glassWorld, outward);
    }

    // The middle and both sides of the pane, each slightly inside so the cross-bars do not give a false negative.
    private static bool IsPaneOnScreen(EncounterContext ctx, Vector3 glassWorld, Vector3 outward)
    {
        Vector3 inside = glassWorld - outward * 0.22f;
        Vector3 across = Vector3.Cross(Vector3.up, outward).normalized * 0.5f;
        return ctx.CanSee(inside) || ctx.CanSee(inside + across) || ctx.CanSee(inside - across);
    }

    private static bool IsLookingAtChild(EncounterContext ctx, Vector3 glassWorld, Vector3 outward)
    {
        if (ctx.Cam == null) return false;
        Vector3 insidePane = glassWorld - outward * 0.22f;
        if (ctx.AngleTo(glassWorld) > 34f) return false;
        return ctx.CanSee(insidePane, 0.06f);
    }
}
