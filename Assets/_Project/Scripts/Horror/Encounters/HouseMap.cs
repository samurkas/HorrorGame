using UnityEngine;

/// <summary>Every place in the game an encounter can happen in.</summary>
public enum HouseRoom { None, Living, Kitchen, Corridor, Bedroom, Pantry, Grandfather, Barn, Cellar, Attic, Yard }

/// <summary>
/// The floor plan as data. Positions are written in the plan's own metres (see Docs/Design/Ev_Plani.md) and
/// converted with the live HouseRoot transform, so nothing here hard-codes the 1.25 house scale.
/// Encounters ask it which room a point is in, where that room's corners are, and what a window looks out from.
/// </summary>
public static class HouseMap
{
    public struct Room
    {
        public HouseRoom Id;
        public Vector3 Min;          // plan metres
        public Vector3 Max;
        public Vector3[] Corners;    // floor points tucked into the corners, facing the wall reads well from the door
        public Vector3 Door;         // floor point in the middle of the main doorway (plan metres)
    }

    /// <summary>A window: where the glass is and which way is outside.</summary>
    public struct Window
    {
        public HouseRoom Room;
        public Vector3 Glass;        // plan metres, eye height
        public Vector3 Outward;
    }

    private static readonly Room[] Rooms =
    {
        Make(HouseRoom.Living,      0f, 0f, 6f, 5f,        0f, 2.6f, new Vector3(3f, 0f, 5f)),
        Make(HouseRoom.Kitchen,     6f, 0f, 12f, 5f,       0f, 2.6f, new Vector3(9f, 0f, 5f)),
        Make(HouseRoom.Corridor,    0f, 5f, 12f, 7f,       0f, 2.6f, new Vector3(3f, 0f, 5f)),
        Make(HouseRoom.Bedroom,     0f, 7f, 5f, 11f,       0f, 2.6f, new Vector3(2.5f, 0f, 7f)),
        Make(HouseRoom.Pantry,      5f, 7f, 8.5f, 11f,     0f, 2.6f, new Vector3(6.75f, 0f, 7f)),
        Make(HouseRoom.Grandfather, 8.5f, 7f, 12f, 11f,    0f, 2.6f, new Vector3(10.25f, 0f, 7f)),
        Make(HouseRoom.Barn,        6f, -5f, 12f, 0f,      0f, 2.6f, new Vector3(11f, 0f, 0f)),
        Make(HouseRoom.Cellar,      6f, -5f, 12f, 0f,      -2.8f, -0.25f, new Vector3(11f, -2.7f, -0.9f)),
        Make(HouseRoom.Attic,       0f, 0f, 12f, 11f,      2.7f, 5.5f, new Vector3(8.25f, 2.84f, 6.6f)),
    };

    public static readonly Window[] Windows =
    {
        new Window { Room = HouseRoom.Living,      Glass = new Vector3(1.3f, 1.5f, 0f),   Outward = Vector3.back },
        new Window { Room = HouseRoom.Living,      Glass = new Vector3(4.8f, 1.5f, 0f),   Outward = Vector3.back },
        new Window { Room = HouseRoom.Bedroom,     Glass = new Vector3(2.5f, 1.5f, 11f),  Outward = Vector3.forward },
        new Window { Room = HouseRoom.Grandfather, Glass = new Vector3(10.25f, 1.5f, 11f), Outward = Vector3.forward },
    };

    private static Transform _root;

    private static Room Make(HouseRoom id, float x0, float z0, float x1, float z1, float y0, float y1, Vector3 door)
    {
        const float inset = 0.65f;
        return new Room
        {
            Id = id,
            Min = new Vector3(x0, y0, z0),
            Max = new Vector3(x1, y1, z1),
            Door = door,
            Corners = new[]
            {
                new Vector3(x0 + inset, y0, z0 + inset), new Vector3(x1 - inset, y0, z0 + inset),
                new Vector3(x0 + inset, y0, z1 - inset), new Vector3(x1 - inset, y0, z1 - inset),
            }
        };
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _root = null;

    private static Transform Root
    {
        get
        {
            if (_root == null)
            {
                GameObject go = GameObject.Find("HouseRoot");
                if (go != null) _root = go.transform;
            }
            return _root;
        }
    }

    /// <summary>Plan metres to world position.</summary>
    public static Vector3 ToWorld(Vector3 plan) => Root != null ? Root.TransformPoint(plan) : plan * 1.25f;

    /// <summary>World position to plan metres.</summary>
    public static Vector3 ToPlan(Vector3 world) => Root != null ? Root.InverseTransformPoint(world) : world / 1.25f;

    /// <summary>The room a world position is in. Yard when outside every room.</summary>
    public static HouseRoom RoomAt(Vector3 world)
    {
        Vector3 p = ToPlan(world);
        for (int i = 0; i < Rooms.Length; i++)
        {
            Room r = Rooms[i];
            if (p.x >= r.Min.x && p.x <= r.Max.x && p.z >= r.Min.z && p.z <= r.Max.z
                && p.y >= r.Min.y - 0.3f && p.y <= r.Max.y) return r.Id;
        }
        return HouseRoom.Yard;
    }

    public static bool TryGet(HouseRoom id, out Room room)
    {
        for (int i = 0; i < Rooms.Length; i++)
            if (Rooms[i].Id == id) { room = Rooms[i]; return true; }
        room = default;
        return false;
    }

    /// <summary>World floor point in the middle of the room's main doorway.</summary>
    public static Vector3 DoorPoint(HouseRoom id) => TryGet(id, out Room r) ? ToWorld(r.Door) : Vector3.zero;

    /// <summary>World floor point at the centre of the room.</summary>
    public static Vector3 Centre(HouseRoom id)
    {
        if (!TryGet(id, out Room r)) return Vector3.zero;
        Vector3 c = (r.Min + r.Max) * 0.5f;
        c.y = r.Min.y;
        return ToWorld(c);
    }

    /// <summary>World floor height of the room.</summary>
    public static float FloorY(HouseRoom id) => TryGet(id, out Room r) ? ToWorld(new Vector3(0f, r.Min.y, 0f)).y : 0f;

    /// <summary>World ceiling height of the room.</summary>
    public static float CeilingY(HouseRoom id) => TryGet(id, out Room r) ? ToWorld(new Vector3(0f, r.Max.y, 0f)).y : 3f;
}
