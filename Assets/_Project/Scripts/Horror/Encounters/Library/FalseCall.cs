using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// After a phone call ends (or while lingering near the corridor landline), the caller's voice
/// keeps speaking from the dark end of the corridor through a low-volume 3D source while a
/// motionless outline leans out of a doorway there.
/// </summary>
public class FalseCall : Encounter
{
    private const string FearKey = "enc_false_call";
    private const float MaxRunSeconds = 22f;

    // Landline plan position matching Phase6Builder (world ~7.5, 0, 6.69).
    private static readonly Vector3 LandlinePlan = new Vector3(6.0f, 0f, 5.35f);

    [Header("Voice Lines (populated by EncounterBuilder)")]
    [SerializeField] private List<AudioClip> _voiceLines = new List<AudioClip>();
    [SerializeField] private List<AudioClip> _voiceLinesEnglish = new List<AudioClip>();

    [Header("Audio")]
    [SerializeField] private AudioClip _floorCreak;
    [SerializeField] private AudioClip _whisperMany;

    private struct DoorwayLeanSpot
    {
        public Vector3 PeekPlan;
        public Vector3 HiddenPlan;
        public Vector3 DoorPlan;
        public Vector3 FaceDir;
        public float LeanSign;
        public bool HasDoor;
    }

    // Dark corridor doorways at both the west and east ends (plan metres).
    private static readonly DoorwayLeanSpot[] Spots =
    {
        // West end: Bedroom door jambs (north side) & Living arch jambs (south side)
        new DoorwayLeanSpot { PeekPlan = new Vector3(2.18f, 0f, 7.22f), HiddenPlan = new Vector3(1.35f, 0f, 7.35f), DoorPlan = new Vector3(2.5f, 0f, 7.0f), FaceDir = Vector3.back, LeanSign = 1f, HasDoor = true },
        new DoorwayLeanSpot { PeekPlan = new Vector3(2.82f, 0f, 7.22f), HiddenPlan = new Vector3(3.65f, 0f, 7.35f), DoorPlan = new Vector3(2.5f, 0f, 7.0f), FaceDir = Vector3.back, LeanSign = -1f, HasDoor = true },
        new DoorwayLeanSpot { PeekPlan = new Vector3(2.68f, 0f, 4.78f), HiddenPlan = new Vector3(1.85f, 0f, 4.65f), DoorPlan = new Vector3(3.0f, 0f, 5.0f), FaceDir = Vector3.forward, LeanSign = -1f, HasDoor = false },
        new DoorwayLeanSpot { PeekPlan = new Vector3(3.32f, 0f, 4.78f), HiddenPlan = new Vector3(4.15f, 0f, 4.65f), DoorPlan = new Vector3(3.0f, 0f, 5.0f), FaceDir = Vector3.forward, LeanSign = 1f, HasDoor = false },
        // East end: Grandfather door jambs (north side) & Kitchen arch jambs (south side)
        new DoorwayLeanSpot { PeekPlan = new Vector3(9.92f, 0f, 7.22f), HiddenPlan = new Vector3(9.15f, 0f, 7.35f), DoorPlan = new Vector3(10.25f, 0f, 7.0f), FaceDir = Vector3.back, LeanSign = 1f, HasDoor = true },
        new DoorwayLeanSpot { PeekPlan = new Vector3(10.58f, 0f, 7.22f), HiddenPlan = new Vector3(11.30f, 0f, 7.35f), DoorPlan = new Vector3(10.25f, 0f, 7.0f), FaceDir = Vector3.back, LeanSign = -1f, HasDoor = true },
        new DoorwayLeanSpot { PeekPlan = new Vector3(8.68f, 0f, 4.78f), HiddenPlan = new Vector3(7.85f, 0f, 4.65f), DoorPlan = new Vector3(9.0f, 0f, 5.0f), FaceDir = Vector3.forward, LeanSign = -1f, HasDoor = false },
        new DoorwayLeanSpot { PeekPlan = new Vector3(9.32f, 0f, 4.78f), HiddenPlan = new Vector3(10.15f, 0f, 4.65f), DoorPlan = new Vector3(9.0f, 0f, 5.0f), FaceDir = Vector3.forward, LeanSign = 1f, HasDoor = false },
    };

    private EncounterActorId _actorId;
    private bool _actorShown;
    private MonsterPresence _presence;
    private bool _presenceWasEnabled;
    private GameObject _voiceHost;
    private int _plannedSpotIndex = -1;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.CallEnded | EncounterTrigger.Timer;

    public override EncounterWeight Weight => EncounterWeight.Presence;

    // Reset() populates serialized defaults when EncounterBuilder adds the component in Edit Mode,
    // without Awake() overwriting later Inspector tuning.
    private void Reset() => Configure(minAct: 1, maxAct: 4, maxRuns: 3, cooldown: 190f, chance: 0.95f);

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null) return false;
        if (ctx.Room != HouseRoom.Corridor && ctx.Room != HouseRoom.Living && ctx.Room != HouseRoom.Kitchen)
            return false;

        Vector3 phoneWorld = HouseMap.ToWorld(LandlinePlan);
        float maxDist = ctx.Trigger == EncounterTrigger.CallEnded ? 7.5f : 5.2f;
        if (FlatDistance(ctx.Player.position, phoneWorld) > maxDist) return false;

        _plannedSpotIndex = PickUnseenDoorwaySpot(ctx);
        return _plannedSpotIndex >= 0;
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null) yield break;

        int spotIdx = _plannedSpotIndex >= 0 ? _plannedSpotIndex : PickUnseenDoorwaySpot(ctx);
        _plannedSpotIndex = -1;
        if (spotIdx < 0 || spotIdx >= Spots.Length) yield break;

        float deadline = Time.time + MaxRunSeconds;

        // Short unsettling pause after hanging up / standing by the landline.
        yield return WaitSimple(Random.Range(0.55f, 1.35f), deadline);

        DoorwayLeanSpot spot = Spots[spotIdx];
        Vector3 peekWorld = HouseMap.ToWorld(spot.PeekPlan);
        Vector3 hiddenWorld = HouseMap.ToWorld(spot.HiddenPlan);

        // Place the figure only if the doorway is currently out of sight.
        Transform fig = null;
        if (!IsSpotVisible(ctx, peekWorld) && TryPickActor(ctx, out _actorId))
        {
            fig = ShowLeaning(ctx, _actorId, peekWorld, spot.FaceDir, spot.LeanSign);
        }

        // Play one of the existing voice lines at low volume from the dark end of the corridor.
        AudioClip voiceClip = PickVoiceClip();
        AudioSource voiceSrc = CreateVoiceSource(peekWorld + Vector3.up * 1.55f);
        float voiceEnd = Time.time + 7.5f;
        if (voiceSrc != null && voiceClip != null)
        {
            voiceSrc.clip = voiceClip;
            voiceSrc.Play();
            voiceEnd = Mathf.Min(deadline - 2.0f, Time.time + Mathf.Clamp(voiceClip.length, 3.0f, 14.0f));
        }

        bool spotted = false;
        while (Time.time < voiceEnd && Time.time < deadline - 1.5f)
        {
            if (fig != null)
            {
                Vector3 head = fig.position + Vector3.up * 1.55f;
                float dist = FlatDistance(ctx.Player.position, fig.position);
                bool directLook = ctx.AngleTo(head) < 22f && ctx.CanSee(head, 0.08f, fig);
                if (directLook || dist < 3.4f)
                {
                    spotted = true;
                    break;
                }
            }
            yield return null;
        }

        if (spotted)
        {
            if (ctx.Tension != null) ctx.Tension.AddFright(0.26f);
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.42f);

            // Hold a split second so the leaning outline registers, then duck back behind the jamb.
            yield return WaitSimple(Random.Range(0.32f, 0.52f), deadline);

            Sound(_floorCreak != null ? _floorCreak : ProceduralAudio.Creak(), peekWorld + Vector3.up * 0.35f, 0.48f, 1.0f, 14f);
            yield return DuckBackAndFade(fig, voiceSrc, peekWorld, hiddenWorld, 0.26f, deadline);
            HideActor(ctx);

            yield return WaitSimple(0.55f, deadline);
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
        }
        else
        {
            yield return DuckBackAndFade(fig, voiceSrc, peekWorld, hiddenWorld, 0.35f, deadline);
            HideActor(ctx);
        }
    }

    public override void Cleanup(EncounterContext ctx)
    {
        HideActor(ctx);
        if (_voiceHost != null)
        {
            Destroy(_voiceHost);
            _voiceHost = null;
        }
        if (ctx != null && ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
        _plannedSpotIndex = -1;
    }

    private AudioSource CreateVoiceSource(Vector3 where)
    {
        _voiceHost = new GameObject("FalseCallVoice");
        _voiceHost.transform.position = where;
        AudioSource src = _voiceHost.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 1.2f;
        src.maxDistance = 14.5f;
        src.volume = Random.Range(0.28f, 0.38f); // low volume from the dark end of the corridor
        src.pitch = Random.Range(0.95f, 1.02f);
        AudioRouting.Route(src, AudioRouting.Bus.Voice);

        AudioLowPassFilter lpf = _voiceHost.AddComponent<AudioLowPassFilter>();
        lpf.cutoffFrequency = 2100f;
        return src;
    }

    private AudioClip PickVoiceClip()
    {
        bool english = LocalizedAudio.ActiveVoiceLocale == "en" && _voiceLinesEnglish != null && _voiceLinesEnglish.Count > 0;
        List<AudioClip> lines = english ? _voiceLinesEnglish : _voiceLines;
        if (lines != null && lines.Count > 0)
        {
            int valid = 0;
            AudioClip pick = null;
            for (int i = 0; i < lines.Count; i++)
            {
                AudioClip c = lines[i];
                if (c == null) continue;
                valid++;
                if (Random.Range(0, valid) == 0) pick = c;
            }
            if (pick != null) return pick;
        }
        return _whisperMany != null ? _whisperMany : ProceduralAudio.Whisper();
    }

    private Transform ShowLeaning(EncounterContext ctx, EncounterActorId id, Vector3 floor, Vector3 faceDir, float leanSign)
    {
        Transform fig = ctx.Actors.Show(id, floor, faceDir);
        if (fig == null) return null;

        Quaternion baseRot = Quaternion.LookRotation(faceDir, Vector3.up);
        fig.rotation = baseRot * Quaternion.Euler(0f, 0f, leanSign * Random.Range(13f, 18f));
        _actorShown = true;

        _presence = fig.GetComponentInChildren<MonsterPresence>(true);
        if (_presence != null)
        {
            _presenceWasEnabled = _presence.enabled;
            _presence.enabled = false;
        }
        ctx.Actors.SetAnimationSpeed(id, 0f);
        return fig;
    }

    private void HideActor(EncounterContext ctx)
    {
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
    }

    private static IEnumerator DuckBackAndFade(Transform fig, AudioSource voiceSrc, Vector3 from, Vector3 to, float duration, float deadline)
    {
        float startVol = voiceSrc != null ? voiceSrc.volume : 0f;
        float t = 0f;
        while (t < duration && Time.time < deadline)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            if (fig != null) fig.position = Vector3.Lerp(from, to, k * k);
            if (voiceSrc != null) voiceSrc.volume = Mathf.Lerp(startVol, 0f, k);
            yield return null;
        }
        if (voiceSrc != null) voiceSrc.Stop();
    }

    private static int PickUnseenDoorwaySpot(EncounterContext ctx)
    {
        int best = -1;
        int count = 0;
        int offset = Random.Range(0, Spots.Length);
        for (int n = 0; n < Spots.Length; n++)
        {
            int i = (n + offset) % Spots.Length;
            DoorwayLeanSpot s = Spots[i];

            Vector3 peekW = HouseMap.ToWorld(s.PeekPlan);
            float dist = FlatDistance(ctx.Player.position, peekW);
            if (dist < 3.6f || dist > 11.5f) continue;

            if (s.HasDoor)
            {
                Door d = ctx.NearestDoor(HouseMap.ToWorld(s.DoorPlan), 1.2f);
                if (d != null && !d.IsOpen) continue;
            }

            if (IsSpotVisible(ctx, peekW)) continue;

            count++;
            if (Random.Range(0, count) == 0) best = i;
        }
        return best;
    }

    private static bool TryPickActor(EncounterContext ctx, out EncounterActorId id)
    {
        if (ctx.Actors == null) { id = EncounterActorId.Frozen; return false; }
        bool hasF = ctx.Actors.MayAppear(EncounterActorId.Frozen);
        bool hasK = ctx.Actors.MayAppear(EncounterActorId.Karakoncolos);
        if (hasF && hasK)
        {
            id = Random.value < 0.55f ? EncounterActorId.Frozen : EncounterActorId.Karakoncolos;
            return true;
        }
        if (hasF) { id = EncounterActorId.Frozen; return true; }
        if (hasK) { id = EncounterActorId.Karakoncolos; return true; }
        id = EncounterActorId.Frozen;
        return false;
    }

    private static bool IsSpotVisible(EncounterContext ctx, Vector3 floorPos) =>
        ctx.CanSee(floorPos + Vector3.up * 1.55f) || ctx.CanSee(floorPos + Vector3.up * 0.8f);

    private static IEnumerator WaitSimple(float duration, float deadline)
    {
        float end = Mathf.Min(Time.time + duration, deadline);
        while (Time.time < end) yield return null;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
