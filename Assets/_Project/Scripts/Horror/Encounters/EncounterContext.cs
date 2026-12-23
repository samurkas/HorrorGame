using System.Collections;
using UnityEngine;

/// <summary>
/// Everything an encounter needs to know about the player and the house right now, plus the visibility
/// questions every encounter asks. Built once by the director and refreshed every frame.
/// </summary>
public class EncounterContext
{
    public Transform Player;
    public Camera Cam;
    public PlayerInputReader Input;
    public Flashlight Flashlight;
    public HandsRig Hands;
    public ColdSystem Cold;
    public Stove Stove;
    public TensionDirector Tension;
    public AmbientAudio Ambient;
    public BloodCoughEffect BloodCough;
    public PlanarMirror HallMirror;
    public EncounterActors Actors;
    public Door[] Doors;

    public int Act = 1;
    public HouseRoom Room;
    public HouseRoom PreviousRoom;
    public float SecondsInRoom;
    public EncounterTrigger Trigger;
    public Vector3 TriggerPoint;

    private readonly RaycastHit[] _hits = new RaycastHit[24];
    private OilLampFlicker[] _lamps;
    private bool _dipping;
    private bool _dipCutTorch;

    public Vector3 Eye => Cam != null ? Cam.transform.position : Player.position + Vector3.up * 1.6f;
    public Vector3 LookFlat
    {
        get
        {
            Vector3 f = Cam != null ? Cam.transform.forward : Player.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.001f ? f.normalized : Player.forward;
        }
    }

    /// <summary>Angle in degrees between where the player looks and the point.</summary>
    public float AngleTo(Vector3 point) => Cam == null ? 180f : Vector3.Angle(Cam.transform.forward, point - Cam.transform.position);

    /// <summary>True when the point is inside the screen (margin shrinks it) and nothing solid is in the way.</summary>
    public bool CanSee(Vector3 point, float margin = 0f, Transform ignore = null)
    {
        if (Cam == null) return false;
        Vector3 v = Cam.WorldToViewportPoint(point);
        if (v.z <= 0f || v.x < margin || v.x > 1f - margin || v.y < margin || v.y > 1f - margin) return false;
        return Clear(Cam.transform.position, point, ignore);
    }

    /// <summary>True when any of head, chest or knees of a standing figure is visible.</summary>
    public bool CanSeeFigure(Transform figure, float height = 1.9f)
    {
        Vector3 p = figure.position;
        return CanSee(p + Vector3.up * height, 0f, figure) || CanSee(p + Vector3.up * height * 0.6f, 0f, figure)
            || CanSee(p + Vector3.up * height * 0.25f, 0f, figure);
    }

    /// <summary>True when a shown figure is on screen or in the raised hand mirror.</summary>
    public bool InSight(Transform figure, float height = 1.9f)
    {
        if (figure == null || !figure.gameObject.activeInHierarchy) return false;
        if (CanSeeFigure(figure, height)) return true;
        HandMirror mirror = HandMirror.Instance;
        if (mirror == null) return false;
        return mirror.Shows(figure.position + Vector3.up * height, figure)
            || mirror.Shows(figure.position + Vector3.up * (height * 0.6f), figure);
    }

    /// <summary>
    /// Switches the torch back on after an encounter cut it. Does nothing while the player is hiding, in the
    /// 1985 flashback or in a scene that owns the light.
    /// </summary>
    public void RestoreFlashlight()
    {
        if (Flashlight == null || HideSpot.IsPlayerHidden || Flashback1985Director.IsRunning) return;
        if (Input != null && (Input.HasLock("door_death") || Input.HasLock("hunt_thrown") || Input.HasLock("ending"))) return;
        Flashlight.SetOn(true);
    }

    /// <summary>The torch dies (and cannot be switched on) and the lamps sink, until <see cref="EndDip"/>.</summary>
    public void BeginDip(float seconds)
    {
        _dipping = true;
        if (Flashlight != null)
        {
            _dipCutTorch |= Flashlight.IsOn;
            Flashlight.Suppress(seconds);
        }
        ScaleLamps(0.05f);
    }

    /// <summary>Brings the light back. Safe to call when no dip is running.</summary>
    public void EndDip()
    {
        if (!_dipping) return;
        _dipping = false;
        ScaleLamps(1f);
        if (_dipCutTorch) RestoreFlashlight();
        _dipCutTorch = false;
    }

    /// <summary>
    /// Takes a figure away without the player watching it pop: waits up to maxWait seconds for it to leave
    /// their sight, and if they keep looking, hides it inside a short light dip.
    /// </summary>
    public IEnumerator VanishUnseen(System.Func<bool> inSight, System.Action hide, float maxWait = 1.2f, float dip = 0.35f)
    {
        float until = Time.time + maxWait;
        while (Time.time < until && inSight()) yield return null;
        if (!inSight())
        {
            hide();
            yield break;
        }

        if (GameSettings.ReducedFlashing) dip *= 1.4f;
        BeginDip(dip);
        hide();
        until = Time.time + dip;
        while (Time.time < until) yield return null;
        EndDip();
    }

    private void ScaleLamps(float scale)
    {
        if (_lamps == null) _lamps = Object.FindObjectsByType<OilLampFlicker>(FindObjectsInactive.Exclude);
        for (int i = 0; i < _lamps.Length; i++)
            if (_lamps[i] != null) _lamps[i].SetScareMultiplier(scale);
    }

    /// <summary>Straight line between two points with nothing solid in it (the player and an optional transform are ignored).</summary>
    public bool Clear(Vector3 from, Vector3 to, Transform ignore = null)
    {
        Vector3 d = to - from;
        float dist = d.magnitude;
        if (dist < 0.05f) return true;
        int n = Physics.RaycastNonAlloc(from, d / dist, _hits, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Transform t = _hits[i].transform;
            if (Player != null && t.IsChildOf(Player)) continue;
            if (ignore != null && t.IsChildOf(ignore)) continue;
            return false;
        }
        return true;
    }

    /// <summary>True when a standing figure fits at the floor point without touching walls or furniture.</summary>
    public bool Fits(Vector3 floor, float radius = 0.28f, float height = 1.8f) =>
        !Physics.CheckCapsule(floor + Vector3.up * (radius + 0.12f), floor + Vector3.up * (height - radius), radius, ~0, QueryTriggerInteraction.Ignore);

    /// <summary>
    /// A free floor point behind the player's back at the given distance, on the same floor. False when walls are too close.
    /// </summary>
    public bool TryBehind(float distance, out Vector3 floor, float spreadDegrees = 50f)
    {
        Vector3 origin = Player.position + Vector3.up * 1.1f;
        for (int i = 0; i < 8; i++)
        {
            float yaw = Random.Range(-spreadDegrees, spreadDegrees);
            Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * -LookFlat;
            Vector3 p = Player.position + dir * distance;
            // There has to be level floor there: not the cellar pit, not the ramp.
            if (!Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out RaycastHit ground, 1.1f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (ground.normal.y < 0.9f || Mathf.Abs(ground.point.y - Player.position.y) > 0.45f) continue;
            p.y = ground.point.y;
            if (!Clear(origin, p + Vector3.up * 1.1f)) continue;
            if (!Fits(p)) continue;
            floor = p;
            return true;
        }
        floor = Vector3.zero;
        return false;
    }

    /// <summary>The nearest door to a point, or null when none is within range.</summary>
    public Door NearestDoor(Vector3 point, float maxDistance)
    {
        Door best = null;
        float bestSqr = maxDistance * maxDistance;
        if (Doors == null) return null;
        for (int i = 0; i < Doors.Length; i++)
        {
            if (Doors[i] == null) continue;
            float sqr = (Doors[i].transform.position - point).sqrMagnitude;
            if (sqr < bestSqr) { bestSqr = sqr; best = Doors[i]; }
        }
        return best;
    }
}
