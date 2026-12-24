using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Four long pale fingers with one joint too many lie curled round the jamb of an open inner doorway
/// into a dark room, a little higher than a person would hold it. Resting the torch on them for about
/// half a second makes them slide back out of sight one after another without haste. Seeing them only
/// from the corner of the eye for three seconds makes them drum once softly on the wood. Nobody is
/// behind the frame.
/// </summary>
public class DoorframeFingers : Encounter
{
    private const int FingerCount = 4;
    private const int PhalanxCount = 4; // one joint too many
    private const float MaxRunSeconds = 38f;
    private const float TorchRestSeconds = 0.5f;
    private const float PeripheralDrumSeconds = 3.0f;

    // Length (m), base radius (m), tip radius (m) per phalanx segment along local +Z.
    private static readonly float[] SegLength = { 0.056f, 0.048f, 0.042f, 0.034f };
    private static readonly float[] SegBaseR  = { 0.0086f, 0.0076f, 0.0066f, 0.0056f };
    private static readonly float[] SegTipR   = { 0.0076f, 0.0066f, 0.0056f, 0.0038f };

    // Four fingers stacked vertically: index, middle, ring, little.
    private static readonly float[] FingerYOffset = { 0.044f, 0.015f, -0.015f, -0.043f };
    private static readonly float[] FingerLenScale = { 0.96f, 1.07f, 1.01f, 0.87f };
    private static readonly float[] FingerSplayPitch = { -3.5f, -0.8f, 1.4f, 4.2f };

    // Rest curl angles (degrees around Y toward the wall face) for the 4 phalanges wrapping around the jamb corner.
    private static readonly float[] RestCurlDeg = { 6f, 42f, 38f, 14f };

    [Header("Visual (wired by EncounterBuilder)")]
    [SerializeField] private Material _fingerMaterial;

    [Header("Audio (filled by EncounterBuilder)")]
    [SerializeField] private AudioClip _woodKnockInside;
    [SerializeField] private AudioClip _clothDrag;

    private struct Opening
    {
        public HouseRoom RoomA;
        public HouseRoom RoomB;
        public Vector3 PlanCenter;
        public Vector3 AlongWall; // unit plan vector along the wall
        public Vector3 AToB;      // unit plan vector from RoomA to RoomB
        public string DoorName;
        public int HingeSide;     // -1 = negative AlongWall has hinge, 0 = open archway
    }

    // Inner openings matching HouseMap & HouseBlockoutBuilder (plan metres).
    private static readonly Opening[] Openings =
    {
        new Opening { RoomA = HouseRoom.Corridor, RoomB = HouseRoom.Bedroom,     PlanCenter = new Vector3(2.50f, 0f, 7.00f),  AlongWall = Vector3.right,   AToB = Vector3.forward, DoorName = "Door_Bedroom",     HingeSide = -1 },
        new Opening { RoomA = HouseRoom.Corridor, RoomB = HouseRoom.Pantry,      PlanCenter = new Vector3(6.75f, 0f, 7.00f),  AlongWall = Vector3.right,   AToB = Vector3.forward, DoorName = "Door_Pantry",      HingeSide = -1 },
        new Opening { RoomA = HouseRoom.Corridor, RoomB = HouseRoom.Grandfather, PlanCenter = new Vector3(10.25f, 0f, 7.00f), AlongWall = Vector3.right,   AToB = Vector3.forward, DoorName = "Door_Grandfather", HingeSide = -1 },
        new Opening { RoomA = HouseRoom.Kitchen,  RoomB = HouseRoom.Barn,        PlanCenter = new Vector3(11.00f, 0f, 0.00f), AlongWall = Vector3.right,   AToB = Vector3.back,    DoorName = "Door_Barn",        HingeSide = -1 },
        new Opening { RoomA = HouseRoom.Living,   RoomB = HouseRoom.Corridor,    PlanCenter = new Vector3(3.00f, 0f, 5.00f),  AlongWall = Vector3.right,   AToB = Vector3.forward, DoorName = null,               HingeSide = 0 },
        new Opening { RoomA = HouseRoom.Kitchen,  RoomB = HouseRoom.Corridor,    PlanCenter = new Vector3(9.00f, 0f, 5.00f),  AlongWall = Vector3.right,   AToB = Vector3.forward, DoorName = null,               HingeSide = 0 },
        new Opening { RoomA = HouseRoom.Living,   RoomB = HouseRoom.Kitchen,     PlanCenter = new Vector3(6.00f, 0f, 2.50f),  AlongWall = Vector3.forward, AToB = Vector3.right,   DoorName = null,               HingeSide = 0 },
    };

    private struct Placement
    {
        public Vector3 AnchorWorld;
        public Vector3 OutToPlayer;  // horizontal unit vector from dark room toward player's room
        public Vector3 IntoWall;     // horizontal unit vector from doorway opening into the chosen jamb
        public float SideSign;       // +1 if IntoWall is +right of OutToPlayer, else -1
        public Door Door;
    }

    private GameObject _handRoot;
    private readonly Transform[] _fingerBases = new Transform[FingerCount];
    private readonly Transform[,] _joints = new Transform[FingerCount, PhalanxCount];
    private readonly MeshRenderer[,] _renderers = new MeshRenderer[FingerCount, PhalanxCount];
    private readonly Mesh[] _phalanxMeshes = new Mesh[PhalanxCount];
    private readonly float[] _drumLift = new float[FingerCount];
    private readonly bool[] _drumSounded = new bool[FingerCount];
    private readonly float[] _retract = new float[FingerCount];
    private readonly int[] _retractOrder = { 0, 1, 2, 3 };
    private Material _fallbackMaterial;
    private float _currentSideSign = 1f;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.Timer | EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited | EncounterTrigger.StoodStill;

    public override EncounterWeight Weight => EncounterWeight.Doubt;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(minAct: 2, maxAct: 4, maxRuns: 2, cooldown: 165f, chance: 1.0f);

    private void OnDestroy() => DestroyHand();

    public override bool CanRun(EncounterContext ctx)
    {
        if (!IsValidState(ctx)) return false;
        return TryPickPlacement(ctx, out _);
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (!IsValidState(ctx)) yield break;
        if (!TryPickPlacement(ctx, out Placement place)) yield break;

        // Place unseen so the fingers never pop in while directly stared at.
        if (ctx.CanSee(place.AnchorWorld, 0.04f)) yield break;

        EnsureHandBuilt();
        PositionHand(place);

        float deadline = Time.time + MaxRunSeconds;
        float torchTime = 0f;
        float peripheralTime = 0f;
        bool drummed = false;
        bool retractedByTorch = false;
        bool doorClosed = false;
        HouseRoom startRoom = ctx.Room;

        while (Time.time < deadline)
        {
            if (HideSpot.IsPlayerHidden || (ctx.Cold != null && ctx.Cold.IsOutdoors)) break;
            if (place.Door != null && !place.Door.IsOpen)
            {
                doorClosed = true;
                break;
            }

            // If the player walks right up to the doorway or steps through it, slip back cleanly so nobody is behind.
            float dist = FlatDistance(ctx.Player.position, place.AnchorWorld);
            if (dist < 1.35f || ctx.Room != startRoom)
            {
                retractedByTorch = true;
                break;
            }

            // Check if the torch rests directly on the fingers for ~0.5 s.
            bool torchOn = IsTorchOnFingers(ctx, place.AnchorWorld);
            torchTime = torchOn ? torchTime + Time.deltaTime : Mathf.Max(0f, torchTime - Time.deltaTime * 0.8f);
            if (torchTime >= TorchRestSeconds)
            {
                retractedByTorch = true;
                break;
            }

            // Check if seen only from the corner of the eye (outside the inner third of the view) for 3 s.
            if (!drummed && !torchOn && IsInPeripheralView(ctx, place.AnchorWorld))
            {
                peripheralTime += Time.deltaTime;
                if (peripheralTime >= PeripheralDrumSeconds)
                {
                    drummed = true;
                    yield return DrumOnceRoutine(place.AnchorWorld, deadline);
                }
            }
            else if (!drummed)
            {
                peripheralTime = Mathf.Max(0f, peripheralTime - Time.deltaTime * 0.6f);
            }

            yield return null;
        }

        if (doorClosed)
        {
            HideHand();
            yield break;
        }

        if (retractedByTorch)
        {
            yield return RetractUnhurriedRoutine(place.AnchorWorld, deadline);
            HideHand();
            yield break;
        }

        // Timed out without being lit: wait to be unseen, or slip back slowly if still watched.
        if (ctx.CanSee(place.AnchorWorld, -0.02f))
        {
            yield return RetractUnhurriedRoutine(place.AnchorWorld, Time.time + 3.0f);
        }
        HideHand();
    }

    public override void Cleanup(EncounterContext ctx)
    {
        HideHand();
    }

    // ------------------------------------------------------------------ animations

    private IEnumerator DrumOnceRoutine(Vector3 anchorWorld, float deadline)
    {
        // Four sequential finger lifts and taps against the wood frame.
        float stagger = GameSettings.ReducedMotion ? 0.11f : 0.085f;
        float tapDur = GameSettings.ReducedMotion ? 0.17f : 0.13f;
        float total = stagger * (FingerCount - 1) + tapDur;
        for (int f = 0; f < FingerCount; f++) _drumSounded[f] = false;

        for (float t = 0f; t < total && Time.time < deadline; t += Time.deltaTime)
        {
            for (int f = 0; f < FingerCount; f++)
            {
                float local = t - f * stagger;
                if (local < 0f || local > tapDur)
                {
                    _drumLift[f] = 0f;
                }
                else
                {
                    float u = local / tapDur;
                    // Rise softly, then tap back down onto the wood.
                    _drumLift[f] = u < 0.58f ? Mathf.Sin((u / 0.58f) * Mathf.PI * 0.5f) : Mathf.Cos(((u - 0.58f) / 0.42f) * Mathf.PI * 0.5f);
                    if (!_drumSounded[f] && u >= 0.85f)
                    {
                        _drumSounded[f] = true;
                        AudioClip tap = _woodKnockInside != null ? _woodKnockInside : ProceduralAudio.Knock(1, 0.12f);
                        Sound(tap, anchorWorld, f == 0 ? 0.24f : 0.18f, 0.7f, 9f);
                    }
                }
            }
            ApplyFingerPoses();
            yield return null;
        }

        for (int f = 0; f < FingerCount; f++) _drumLift[f] = 0f;
        ApplyFingerPoses();
    }

    private IEnumerator RetractUnhurriedRoutine(Vector3 anchorWorld, float deadline)
    {
        // Slide back one after another, without haste, either top-to-bottom or bottom-to-top.
        bool topDown = Random.value < 0.5f;
        for (int i = 0; i < FingerCount; i++)
            _retractOrder[i] = topDown ? i : (FingerCount - 1 - i);

        float stagger = GameSettings.ReducedMotion ? 0.34f : 0.27f;
        float slideDur = GameSettings.ReducedMotion ? 0.68f : 0.52f;
        float total = stagger * (FingerCount - 1) + slideDur;

        if (_clothDrag != null)
            Sound(_clothDrag, anchorWorld, 0.14f, 0.6f, 7f);

        for (float t = 0f; t < total && Time.time < deadline; t += Time.deltaTime)
        {
            for (int k = 0; k < FingerCount; k++)
            {
                int f = _retractOrder[k];
                float local = t - k * stagger;
                _retract[f] = Mathf.Clamp01(local / slideDur);
            }
            ApplyFingerPoses();
            yield return null;
        }

        for (int f = 0; f < FingerCount; f++) _retract[f] = 1f;
        ApplyFingerPoses();
    }

    private void ApplyFingerPoses()
    {
        if (_handRoot == null) return;
        float liftScale = GameSettings.ReducedMotion ? 9f : 15f;

        for (int f = 0; f < FingerCount; f++)
        {
            float r = _retract[f];
            float smoothR = r * r * (3f - 2f * r);
            float lift = _drumLift[f];

            // Slide back along -Z (into the dark room) and slightly into the wall behind the jamb.
            Vector3 basePos = new Vector3(
                -_currentSideSign * 0.008f + _currentSideSign * smoothR * 0.028f,
                FingerYOffset[f],
                -0.058f - smoothR * 0.22f);
            _fingerBases[f].localPosition = basePos;

            bool show = r < 0.96f;
            float curlMask = 1f - smoothR * 0.82f;
            for (int p = 0; p < PhalanxCount; p++)
            {
                float curl = RestCurlDeg[p] * curlMask;
                if (p >= 2) curl -= lift * liftScale;
                float pitch = p == 0 ? FingerSplayPitch[f] : 0f;
                _joints[f, p].localRotation = Quaternion.Euler(pitch, _currentSideSign * curl, 0f);
                if (_renderers[f, p] != null && _renderers[f, p].enabled != show)
                    _renderers[f, p].enabled = show;
            }
        }
    }

    // ------------------------------------------------------------------ doorway selection & vision

    private bool TryPickPlacement(EncounterContext ctx, out Placement chosen)
    {
        chosen = default;
        float floorY = HouseMap.FloorY(ctx.Room);
        int validCount = 0;

        int offset = Random.Range(0, Openings.Length);
        for (int n = 0; n < Openings.Length; n++)
        {
            Opening op = Openings[(n + offset) % Openings.Length];
            HouseRoom otherRoom;
            Vector3 intoDarkPlan;
            if (op.RoomA == ctx.Room) { otherRoom = op.RoomB; intoDarkPlan = op.AToB; }
            else if (op.RoomB == ctx.Room) { otherRoom = op.RoomA; intoDarkPlan = -op.AToB; }
            else continue;

            if (!IsDarkRoom(ctx, otherRoom)) continue;

            Door doorComp = null;
            if (!string.IsNullOrEmpty(op.DoorName))
            {
                doorComp = FindDoor(ctx, op.DoorName, HouseMap.ToWorld(op.PlanCenter));
                if (doorComp == null || !doorComp.IsOpen || doorComp.IsLocked) continue;
            }

            // Pick the jamb edge that hides the owner behind the wall (and away from an open door leaf's hinge).
            int firstSide = op.HingeSide != 0 ? -op.HingeSide : (Random.value < 0.5f ? 1 : -1);
            int tries = op.HingeSide != 0 ? 1 : 2;
            for (int t = 0; t < tries; t++)
            {
                int side = t == 0 ? firstSide : -firstSide;
                Vector3 intoWallPlan = op.AlongWall * side;

                // Exact player-side front corner of the wooden jamb trim (HouseBlockoutBuilder: opening +/-0.465, jamb face +/-0.12 plan).
                Vector3 cornerPlan = op.PlanCenter + intoWallPlan * 0.465f - intoDarkPlan * 0.12f;
                Vector3 anchor = HouseMap.ToWorld(cornerPlan);
                float gripHeight = Random.Range(1.86f, 2.04f); // higher than a person naturally grips a doorframe
                anchor.y = floorY + gripHeight;

                float dist = FlatDistance(ctx.Player.position, anchor);
                if (dist < 2.2f || dist > 9.5f) continue;

                Vector3 outToPlayer = WorldHorizontalDir(-intoDarkPlan);
                Vector3 intoWall = WorldHorizontalDir(intoWallPlan);

                // Player must be on the room side facing this jamb so the owner is hidden behind the wall.
                Vector3 anchorToPlayer = ctx.Player.position - anchor;
                anchorToPlayer.y = 0f;
                if (Vector3.Dot(anchorToPlayer, outToPlayer) < 0.45f) continue;

                // Verify with rays that the player can see the jamb edge (where the fingers curl out),
                // and cannot see behind the wall where the owner would stand.
                Vector3 visibleTip = anchor + outToPlayer * 0.03f + intoWall * 0.04f;
                if (!ctx.Clear(ctx.Eye, visibleTip)) continue;

                Vector3 hiddenOwner = anchor - outToPlayer * 0.65f + intoWall * 0.48f;
                if (ctx.Clear(ctx.Eye, hiddenOwner)) continue;

                float sideSign = Vector3.Dot(Vector3.Cross(Vector3.up, outToPlayer), intoWall) >= 0f ? 1f : -1f;

                validCount++;
                if (Random.Range(0, validCount) == 0)
                {
                    chosen = new Placement
                    {
                        AnchorWorld = anchor,
                        OutToPlayer = outToPlayer,
                        IntoWall = intoWall,
                        SideSign = sideSign,
                        Door = doorComp
                    };
                }
            }
        }
        return validCount > 0;
    }

    private static bool IsTorchOnFingers(EncounterContext ctx, Vector3 point)
    {
        if (ctx.Flashlight == null || !ctx.Flashlight.IsOn || ctx.Flashlight.Beam == null) return false;
        Light beam = ctx.Flashlight.Beam;
        Vector3 to = point - beam.transform.position;
        float dist = to.magnitude;
        if (dist > beam.range || dist < 0.1f) return false;
        if (Vector3.Angle(beam.transform.forward, to) > beam.spotAngle * 0.40f) return false;
        return ctx.Clear(beam.transform.position, point);
    }

    private static bool IsInPeripheralView(EncounterContext ctx, Vector3 point)
    {
        if (ctx.Cam == null) return false;
        Vector3 v = ctx.Cam.WorldToViewportPoint(point);
        if (v.z <= 0.25f || v.x < 0.02f || v.x > 0.98f || v.y < 0.02f || v.y > 0.98f) return false;
        // Inner third of the view is [1/3, 2/3] horizontally and vertically.
        bool inInnerThird = v.x >= 0.333f && v.x <= 0.667f && v.y >= 0.333f && v.y <= 0.667f;
        if (inInnerThird) return false;
        return ctx.Clear(ctx.Eye, point);
    }

    private static bool IsDarkRoom(EncounterContext ctx, HouseRoom room)
    {
        if (room == HouseRoom.None || room == HouseRoom.Yard || room == HouseRoom.Attic) return false;
        if (room == HouseRoom.Living && ctx.Stove != null && ctx.Stove.IsLit) return false;
        return true;
    }

    // ------------------------------------------------------------------ procedural tapered capsule fingers (built once)

    private void EnsureHandBuilt()
    {
        if (_handRoot != null) return;

        Material mat = _fingerMaterial;
        if (mat == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            _fallbackMaterial = new Material(s);
            Color pale = new Color(0.68f, 0.66f, 0.62f, 1f);
            if (_fallbackMaterial.HasProperty("_BaseColor")) _fallbackMaterial.SetColor("_BaseColor", pale);
            else _fallbackMaterial.color = pale;
            if (_fallbackMaterial.HasProperty("_Smoothness")) _fallbackMaterial.SetFloat("_Smoothness", 0.22f);
            mat = _fallbackMaterial;
        }

        for (int p = 0; p < PhalanxCount; p++)
            _phalanxMeshes[p] = BuildTaperedCapsuleMesh(SegBaseR[p], SegTipR[p], SegLength[p]);

        _handRoot = new GameObject("DoorframeFingersRig");
        _handRoot.SetActive(false);

        for (int f = 0; f < FingerCount; f++)
        {
            GameObject baseGo = new GameObject("Finger_" + f);
            baseGo.transform.SetParent(_handRoot.transform, false);
            baseGo.transform.localScale = Vector3.one * FingerLenScale[f];
            _fingerBases[f] = baseGo.transform;

            Transform parent = baseGo.transform;
            for (int p = 0; p < PhalanxCount; p++)
            {
                GameObject segGo = new GameObject("Phalanx_" + p);
                segGo.transform.SetParent(parent, false);
                segGo.transform.localPosition = p == 0 ? Vector3.zero : new Vector3(0f, 0f, SegLength[p - 1]);
                segGo.transform.localScale = Vector3.one;

                MeshFilter mf = segGo.AddComponent<MeshFilter>();
                mf.sharedMesh = _phalanxMeshes[p];
                MeshRenderer mr = segGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;

                _joints[f, p] = segGo.transform;
                _renderers[f, p] = mr;
                parent = segGo.transform;
            }
        }
    }

    private void PositionHand(Placement place)
    {
        _currentSideSign = place.SideSign;
        _handRoot.transform.SetPositionAndRotation(place.AnchorWorld, Quaternion.LookRotation(place.OutToPlayer, Vector3.up));
        for (int f = 0; f < FingerCount; f++)
        {
            _drumLift[f] = 0f;
            _retract[f] = 0f;
        }
        ApplyFingerPoses();
        _handRoot.SetActive(true);
    }

    private void HideHand()
    {
        if (_handRoot != null && _handRoot.activeSelf)
            _handRoot.SetActive(false);
    }

    private void DestroyHand()
    {
        if (_handRoot != null)
        {
            Destroy(_handRoot);
            _handRoot = null;
        }
        for (int p = 0; p < PhalanxCount; p++)
        {
            if (_phalanxMeshes[p] != null)
            {
                Destroy(_phalanxMeshes[p]);
                _phalanxMeshes[p] = null;
            }
        }
        if (_fallbackMaterial != null)
        {
            Destroy(_fallbackMaterial);
            _fallbackMaterial = null;
        }
    }

    // Builds one tapered capsule aligned along +Z from z=0 (r0) to z=length (r1), with knuckle swelling at the ends.
    private static Mesh BuildTaperedCapsuleMesh(float r0, float r1, float length)
    {
        const int sides = 8;
        const int capRings = 2;
        int ringCount = capRings * 2 + 2; // start cap -> base -> tip -> end cap
        int vertCount = 2 + ringCount * sides;
        Vector3[] verts = new Vector3[vertCount];
        Vector3[] norms = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];

        // Start pole (index 0) and end pole (index vertCount - 1).
        verts[0] = new Vector3(0f, 0f, -r0);
        norms[0] = Vector3.back;
        uvs[0] = new Vector2(0.5f, 0f);

        int v = 1;
        for (int ring = 0; ring < ringCount; ring++)
        {
            float z, rad, nz;
            if (ring < capRings)
            {
                float a = ((ring + 1f) / (capRings + 1f)) * (Mathf.PI * 0.5f);
                z = -Mathf.Cos(a) * r0;
                rad = Mathf.Sin(a) * r0;
                nz = -Mathf.Cos(a);
            }
            else if (ring == capRings)
            {
                z = 0f;
                rad = r0 * 1.06f; // faint bony knuckle ridge
                nz = 0f;
            }
            else if (ring == capRings + 1)
            {
                z = length;
                rad = r1 * 1.05f;
                nz = 0f;
            }
            else
            {
                int k = ring - (capRings + 1);
                float a = (k / (float)(capRings + 1)) * (Mathf.PI * 0.5f);
                z = length + Mathf.Sin(a) * r1;
                rad = Mathf.Cos(a) * r1;
                nz = Mathf.Sin(a);
            }

            float vCoord = Mathf.Clamp01((z + r0) / (length + r0 + r1));
            for (int s = 0; s < sides; s++)
            {
                float phi = s * (Mathf.PI * 2f / sides);
                float cx = Mathf.Cos(phi);
                float cy = Mathf.Sin(phi);
                verts[v] = new Vector3(cx * rad, cy * rad, z);
                norms[v] = new Vector3(cx, cy, nz).normalized;
                uvs[v] = new Vector2(s / (float)sides, vCoord);
                v++;
            }
        }

        verts[v] = new Vector3(0f, 0f, length + r1);
        norms[v] = Vector3.forward;
        uvs[v] = new Vector2(0.5f, 1f);
        int endPole = v;

        int triCount = sides * 2 + (ringCount - 1) * sides * 2;
        int[] tris = new int[triCount * 3];
        int ti = 0;

        // Start cap fan
        for (int s = 0; s < sides; s++)
        {
            int next = (s + 1) % sides;
            tris[ti++] = 0;
            tris[ti++] = 1 + next;
            tris[ti++] = 1 + s;
        }

        // Body & cap quads
        for (int ring = 0; ring < ringCount - 1; ring++)
        {
            int rowA = 1 + ring * sides;
            int rowB = 1 + (ring + 1) * sides;
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                tris[ti++] = rowA + s;
                tris[ti++] = rowA + next;
                tris[ti++] = rowB + next;

                tris[ti++] = rowA + s;
                tris[ti++] = rowB + next;
                tris[ti++] = rowB + s;
            }
        }

        // End cap fan
        int lastRow = 1 + (ringCount - 1) * sides;
        for (int s = 0; s < sides; s++)
        {
            int next = (s + 1) % sides;
            tris[ti++] = lastRow + s;
            tris[ti++] = lastRow + next;
            tris[ti++] = endPole;
        }

        Mesh m = new Mesh();
        m.name = "DoorframePhalanx";
        m.vertices = verts;
        m.normals = norms;
        m.uv = uvs;
        m.triangles = tris;
        m.RecalculateBounds();
        return m;
    }

    // ------------------------------------------------------------------ helpers

    private static Door FindDoor(EncounterContext ctx, string doorName, Vector3 worldPos)
    {
        if (ctx.Doors != null)
        {
            for (int i = 0; i < ctx.Doors.Length; i++)
                if (ctx.Doors[i] != null && ctx.Doors[i].name == doorName) return ctx.Doors[i];
        }
        return ctx.NearestDoor(worldPos, 1.3f);
    }

    private static bool IsValidState(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || ctx.Cam == null) return false;
        if (HideSpot.IsPlayerHidden) return false;
        if (ctx.Cold != null && ctx.Cold.IsOutdoors) return false;
        return ctx.Room != HouseRoom.None && ctx.Room != HouseRoom.Yard && ctx.Room != HouseRoom.Attic;
    }

    private static Vector3 WorldHorizontalDir(Vector3 planDir)
    {
        Vector3 a = HouseMap.ToWorld(Vector3.zero);
        Vector3 b = HouseMap.ToWorld(planDir);
        Vector3 d = b - a;
        d.y = 0f;
        return d.sqrMagnitude > 0.0001f ? d.normalized : planDir.normalized;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
