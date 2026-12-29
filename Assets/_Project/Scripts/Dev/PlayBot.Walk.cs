#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

/// <summary>Finding the way, walking it with the left stick, opening doors, and using things by looking at them.</summary>
public partial class PlayBot
{
    private const float Cell = 0.2f;
    private const float Reach = 2.3f;          // a little less than PlayerInteractor's own
    private const int MostNodes = 26000;

    private struct Node
    {
        public Vector3 Floor;
        public int From;
        public float Cost;
    }

    private readonly List<Node> _nodes = new List<Node>(8192);
    private readonly Dictionary<long, int> _index = new Dictionary<long, int>(8192);
    private readonly Collider[] _touching = new Collider[32];
    private readonly Dictionary<Collider, Door> _passable = new Dictionary<Collider, Door>();
    private readonly List<Vector3> _way = new List<Vector3>();
    private bool _ok;            // the result of the last step
    private bool _disturbed;     // a hunt or a call took over in the middle of a walk: plan again

    private static long Key(int x, int z, float y) =>
        ((long)(x + 4096) << 40) | ((long)(z + 4096) << 20) | (uint)(Mathf.FloorToInt((y + 50f) / 1.1f) & 0xFFFFF);

    private Door DoorOf(Collider c)
    {
        if (_passable.TryGetValue(c, out Door door)) return door;
        door = c.GetComponentInParent<Door>();
        _passable[c] = door;
        return door;
    }

    private bool CanOpen(Door door)
    {
        if (!door.IsLocked) return true;
        ItemData key = Peek<ItemData>(door, "_requiredKey");
        return key != null && _inventory != null && _inventory.Has(key);
    }

    // Free for the player's body; doors that can be opened do not count as walls.
    private bool Free(Vector3 floor, float radius)
    {
        int n = Physics.OverlapCapsuleNonAlloc(floor + Vector3.up * (radius + 0.33f), floor + Vector3.up * (1.68f - radius), radius,
            _touching, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = _touching[i];
            if (c.transform.IsChildOf(_fpc.transform)) continue;
            Door door = DoorOf(c);
            if (door != null && !door.IsOpen && CanOpen(door)) continue;
            return false;
        }
        return true;
    }

    private static bool FloorBelow(Vector3 near, out Vector3 floor)
    {
        floor = near;
        if (!Physics.Raycast(near + Vector3.up * 0.75f, Vector3.down, out RaycastHit hit, 1.5f, ~0, QueryTriggerInteraction.Ignore)) return false;
        floor = hit.point;
        return true;
    }

    /// <summary>Everything that can be walked to from here, as a tree that leads back.</summary>
    private void Flood(float radius)
    {
        _heavyFrame = Time.frameCount;
        Physics.SyncTransforms();
        _nodes.Clear();
        _index.Clear();
        Vector3 start = _fpc.transform.position;
        int sx = Mathf.RoundToInt(start.x / Cell), sz = Mathf.RoundToInt(start.z / Cell);
        _nodes.Add(new Node { Floor = start, From = -1 });
        _index[Key(sx, sz, start.y)] = 0;
        for (int head = 0; head < _nodes.Count && _nodes.Count < MostNodes; head++)
        {
            Node at = _nodes[head];
            int cx = head == 0 ? sx : Mathf.RoundToInt(at.Floor.x / Cell), cz = head == 0 ? sz : Mathf.RoundToInt(at.Floor.z / Cell);
            for (int k = 0; k < 8; k++)
            {
                int dx = k < 4 ? (k == 0 ? 1 : k == 1 ? -1 : 0) : (k == 4 || k == 5 ? 1 : -1);
                int dz = k < 4 ? (k == 2 ? 1 : k == 3 ? -1 : 0) : (k == 4 || k == 6 ? 1 : -1);
                int x = cx + dx, z = cz + dz;
                long key = Key(x, z, at.Floor.y);
                if (_index.ContainsKey(key)) continue;
                _index[key] = -1;
                if (!FloorBelow(new Vector3(x * Cell, at.Floor.y, z * Cell), out Vector3 floor)) continue;
                if (Mathf.Abs(floor.y - at.Floor.y) > 0.34f || !Free(floor, radius)) continue;
                _index[key] = _nodes.Count;
                _nodes.Add(new Node { Floor = floor, From = head, Cost = at.Cost + (k < 4 ? Cell : Cell * 1.414f) });
            }
        }
    }

    private void WayTo(int node)
    {
        _way.Clear();
        List<Vector3> raw = new List<Vector3>();
        for (int i = node; i >= 0; i = _nodes[i].From) raw.Add(_nodes[i].Floor);
        raw.Reverse();
        // As few straight legs as the body fits through.
        int from = 0;
        while (from < raw.Count - 1)
        {
            int to = from + 1;
            for (int k = Mathf.Min(raw.Count - 1, from + 60); k > from + 1; k--)
                if (LegFree(raw[from], raw[k])) { to = k; break; }
            _way.Add(raw[to]);
            from = to;
        }
    }

    private bool LegFree(Vector3 a, Vector3 b)
    {
        if (Mathf.Abs(a.y - b.y) > 0.25f) return false;   // on slopes and steps keep to the cells
        int n = Mathf.CeilToInt(Vector3.Distance(a, b) / 0.15f);
        for (int i = 1; i < n; i++)
        {
            if (!FloorBelow(Vector3.Lerp(a, b, i / (float)n), out Vector3 floor) || Mathf.Abs(floor.y - a.y) > 0.3f || !Free(floor, 0.3f)) return false;
        }
        return true;
    }

    private int Nearest(Vector3 point, out float distance)
    {
        int best = -1;
        distance = float.MaxValue;
        for (int i = 0; i < _nodes.Count; i++)
        {
            float d = Vector3.Distance(_nodes[i].Floor, point);
            if (d >= distance) continue;
            distance = d;
            best = i;
        }
        return best;
    }

    /// <summary>Walks as near to a floor point as it gets. _ok is false when that is further than the tolerance.</summary>
    private IEnumerator WalkTo(Vector3 point, float tolerance, float timeout = 60f)
    {
        _ok = false;
        float until = Time.time + timeout;
        while (Time.time < until)
        {
            Flood(0.31f);
            int node = Nearest(point, out float left);
            if (node < 0) yield break;
            WayTo(node);
            yield return Follow(until);
            if (_disturbed) continue;
            _ok = left <= tolerance && Flat(_fpc.transform.position, _nodes[node].Floor) < 0.6f;
            if (_ok || left > tolerance) break;
        }
        if (!_ok) Say("could not get to " + HouseMap.ToPlan(point).ToString("F1") + ", nearest free floor is off by " + (Nearest(point, out float off) >= 0 ? F(off, 1) : "?") + " m");
    }

    private static float Flat(Vector3 a, Vector3 b)
    {
        a.y = b.y;
        return Vector3.Distance(a, b);
    }

    // Walks _way. Stops early when something has to be dealt with (then _disturbed is set).
    private IEnumerator Follow(float until)
    {
        _disturbed = false;
        int i = 0;
        Vector3 lastSpot = _fpc.transform.position;
        float lastMove = Time.time;
        int bumps = 0;
        while (i < _way.Count && Time.time < until)
        {
            if (NeedsReflex)
            {
                LetGo();
                yield return Reflex();
                _disturbed = true;
                yield break;
            }
            if (!InControl)
            {
                _leftStick = _rightStick = Vector2.zero;
                lastMove = Time.time;
                yield return null;
                continue;
            }

            Vector3 here = _fpc.transform.position;
            Vector3 to = _way[i] - here;
            to.y = 0f;
            if (to.magnitude < (i == _way.Count - 1 ? 0.14f : 0.24f)) { i++; continue; }

            Door door = DoorInTheWay(here, i);
            if (door != null)
            {
                _leftStick = Vector2.zero;
                yield return OpenDoor(door);
                if (!_ok) { _disturbed = false; yield break; }
                lastMove = Time.time;
                continue;
            }

            float off = Steer(to.normalized + Vector3.down * 0.12f, 6f);
            Vector3 local = Quaternion.Euler(0f, -_fpc.transform.eulerAngles.y, 0f) * to.normalized;
            _leftStick = new Vector2(local.x, local.z) * (off > 70f ? 0.25f : _pace);
            _buttons = _run && off < 25f ? _buttons | (1u << (int)GamepadButton.LeftStick) : _buttons & ~(1u << (int)GamepadButton.LeftStick);

            if (Flat(here, lastSpot) > 0.12f) { lastSpot = here; lastMove = Time.time; }
            else if (Time.time - lastMove > 1.6f)
            {
                if (++bumps > 3)
                {
                    Fail("stuck on the way to " + HouseMap.ToPlan(_way[_way.Count - 1]).ToString("F1"));
                    yield return Shot("stuck");
                    break;
                }
                // Step back and to the side, as anyone does who has walked into a table.
                _leftStick = new Vector2(UnityEngine.Random.value < 0.5f ? -0.8f : 0.8f, -0.8f);
                yield return new WaitForSeconds(0.45f);
                lastMove = Time.time;
            }
            yield return null;
        }
        LetGo();
        yield return null;
    }

    private Door DoorInTheWay(Vector3 here, int from)
    {
        Vector3 a = here + Vector3.up;
        for (int i = from; i < _way.Count && i < from + 3; i++)
        {
            Vector3 b = _way[i] + Vector3.up;
            if (Physics.Linecast(a, b, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
            {
                Door door = DoorOf(hit.collider);
                return door != null && !door.IsOpen && Flat(hit.point, here) < 1.45f ? door : null;
            }
            if (Flat(b, here) > 2.2f) return null;
            a = b;
        }
        return null;
    }

    private IEnumerator OpenDoor(Door door)
    {
        _ok = false;
        Say("opens " + door.name);
        float until = Time.time + 6f;
        while (Time.time < until && !door.IsOpen)
        {
            Collider leaf = door.GetComponentInChildren<Collider>();
            Vector3 aim = leaf.bounds.center;
            aim.y = _eye.position.y - 0.25f;
            yield return Face(() => aim, 4f, 1.2f);
            yield return new WaitForSeconds(0.08f);
            if (ReferenceEquals(LookedAt, door)) yield return Press(GamepadButton.South);
            float wait = Time.time + 0.6f;
            while (Time.time < wait && !door.IsOpen) yield return null;
        }
        _ok = door.IsOpen;
        if (!_ok) Fail("could not open " + door.name + ", prompt: " + door.GetPrompt());
        yield return new WaitForSeconds(0.55f);
    }

    // ---------------------------------------------------------------- using things

    // By name, or as Parent/Name where the name alone says too little.
    private static GameObject Find(string name)
    {
        GameObject found = null, active = null;
        int slash = name.IndexOf('/');
        if (slash > 0)
        {
            GameObject parent = Find(name.Substring(0, slash));
            Transform child = parent != null ? parent.transform.Find(name.Substring(slash + 1)) : null;
            return child != null ? child.gameObject : null;
        }
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t.name != name || !t.gameObject.scene.IsValid() || t.hideFlags != HideFlags.None) continue;
            if (!t.gameObject.activeInHierarchy) { found = t.gameObject; continue; }
            // Sound anchors share the names of the doors they belong to, and the order of the search is not fixed.
            if (TargetOf(t.gameObject) != null) return t.gameObject;
            active = t.gameObject;
        }
        return active != null ? active : found;
    }

    private static IInteractable TargetOf(GameObject go) => go.GetComponentInChildren<IInteractable>() ?? go.GetComponentInParent<IInteractable>();

    private static Collider HandleOf(IInteractable target)
    {
        foreach (Collider c in ((Component)target).GetComponentsInChildren<Collider>())
            if (c.enabled && ReferenceEquals(c.GetComponentInParent<IInteractable>(), target)) return c;
        return null;
    }

    private bool Sees(Vector3 eye, Vector3 aim, IInteractable target)
    {
        Vector3 to = aim - eye;
        RaycastHit[] hits = Physics.RaycastAll(eye, to.normalized, to.magnitude + 0.02f, ~0, QueryTriggerInteraction.Collide);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(_fpc.transform)) continue;
            if (ReferenceEquals(hit.collider.GetComponentInParent<IInteractable>(), target)) return true;
            if (hit.collider.isTrigger) continue;
            return hit.distance > to.magnitude - 0.04f;
        }
        return true;
    }

    /// <summary>Walks to a place it can be used from, looks at it and presses the button. _ok tells whether it worked.</summary>
    private IEnumerator Use(string name)
    {
        _ok = false;
        GameObject go = Find(name);
        if (go == null) { Fail("there is no " + name); yield break; }
        if (!go.activeInHierarchy) { Fail(name + " is not there yet"); yield break; }
        IInteractable target = TargetOf(go);
        if (target == null) { Fail(name + " cannot be used"); yield break; }
        yield return Use(target, name);
    }

    private IEnumerator Use(IInteractable target, string name)
    {
        _ok = false;
        List<Vector3> tried = new List<Vector3>();
        string saw = string.Empty;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            while (!InControl) yield return null;
            Component owner = (Component)target;
            if (owner == null) { Fail(name + " is gone"); yield break; }
            Collider handle = HandleOf(target);
            if (handle == null) { Fail(name + " has nothing to touch"); yield break; }
            // The middle of a hiding place is inside its bed: look at the side one crawls in from.
            Vector3 aim = target is HideSpot low
                ? handle.ClosestPoint(low.FrontPoint + Vector3.up * handle.bounds.extents.y)
                : handle.bounds.center;

            Flood(0.31f);
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _nodes.Count; i++)
            {
                Vector3 floor = _nodes[i].Floor;
                float flat = Flat(floor, aim);
                if (flat > 2.2f || flat < 0.35f) continue;
                Vector3 eye = floor + Vector3.up * EyeHeight;
                if (Vector3.Distance(eye, aim) > Reach + Mathf.Min(0.6f, handle.bounds.extents.magnitude * 0.6f)) continue;
                float score = _nodes[i].Cost + Mathf.Abs(flat - 1.1f) * 2f;
                foreach (Vector3 t in tried) if (Flat(t, floor) < 0.5f) score += 6f;
                if (score >= bestScore || !Sees(eye, aim, target)) continue;
                best = i;
                bestScore = score;
            }
            if (best < 0) { Fail("no place to use " + name + " from (" + _nodes.Count + " cells in reach)"); yield return Shot("cannot_" + name); yield break; }

            Vector3 stand = _nodes[best].Floor;
            tried.Add(stand);
            WayTo(best);
            yield return Follow(Time.time + 60f);
            if (_disturbed) { attempt--; tried.Clear(); continue; }

            // Look at it, and a little around its middle: the line of sight may graze an edge.
            for (int k = 0; k < 5; k++)
            {
                if (owner == null || !InControl) break;
                Bounds b = handle.bounds;
                Vector3 offset = k == 0 ? Vector3.zero : new Vector3(k == 1 ? 0.5f : k == 2 ? -0.5f : 0f, k == 3 ? 0.6f : 0f, k == 1 ? 0.5f : k == 2 ? -0.5f : 0f);
                Vector3 point = aim + Vector3.Scale(b.extents, offset);
                yield return Face(() => point, 1.2f, 1.6f);
                yield return new WaitForSeconds(0.1f);
                if (ReferenceEquals(LookedAt, target)) break;
            }
            if (ReferenceEquals(LookedAt, target))
            {
                Say("uses " + name + " [" + Loc.T(target.GetPrompt()) + "]");
                yield return Press(GamepadButton.South);
                _ok = true;
                yield return new WaitForSeconds(0.25f);
                yield break;
            }
            saw = LookedAt is Component other ? other.name : "nothing";
        }
        Fail("could not aim at " + name + ", the crosshair finds " + saw);
        yield return Shot("cannot_" + name);
    }

    // Runs toward the active hunter using normal walking until caught or the hunt ends.
    private IEnumerator SeekHunter(float timeout)
    {
        bool wasRunning = _run;
        _run = true;
        float end = Time.time + timeout;
        while (Time.time < end && Ready && HuntDirector.IsHunting && InControl)
        {
            Transform hunter = Hunter;
            if (hunter == null) { yield return null; continue; }
            Flood(0.31f);
            int node = Nearest(hunter.position, out _);
            if (node < 0) { yield return null; continue; }
            WayTo(node);
            if (_way.Count == 0) { yield return null; continue; }
            yield return Follow(Mathf.Min(end, Time.time + 1.2f));
        }
        _run = wasRunning;
        LetGo();
    }
}
#endif
