using System.Collections;
using UnityEngine;

/// <summary>
/// Sudden oppressive stillness: all ambience ducks, the wall clock stops ticking and the stove
/// goes quiet for 8 to 14 seconds. Half the time the hush ends with a single small sound close
/// behind the player (a lone step, brushing cloth, or one tap); the other half, nothing at all.
/// </summary>
public class LongHush : Encounter
{
    private const float MaxRunSeconds = 20f;

    [Header("Audio")]
    [SerializeField] private AudioClip _stepWood1;
    [SerializeField] private AudioClip _clothDrag;
    [SerializeField] private AudioClip _woodKnockInside;
    [SerializeField] private AudioClip _nailTapGlass;

    private AudioSource _stoveSource;
    private bool _stoveSearched;
    private bool _mutedStove;
    private bool _stoveWasMuted;

    private AudioSource _clockSource;
    private bool _clockSearched;
    private bool _pausedClock;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.Timer | EncounterTrigger.StoodStill
        | EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited;

    public override EncounterWeight Weight => EncounterWeight.Doubt;

    // Reset() populates serialized defaults when EncounterBuilder adds the component in Edit Mode,
    // without Awake() overwriting later Inspector tuning.
    private void Reset() => Configure(minAct: 1, maxAct: 4, maxRuns: 5, cooldown: 110f, chance: 1.1f);

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null) return false;
        if (ctx.Room == HouseRoom.Yard || ctx.Room == HouseRoom.None) return false;
        return true;
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null) yield break;

        CacheSources(ctx);

        float deadline = Time.time + MaxRunSeconds;
        float hushDuration = Random.Range(8f, 14f);

        // Silence stove and clock (Stove.Update overwrites volume each frame, so mute keeps it quiet cleanly).
        if (_stoveSource != null)
        {
            _stoveWasMuted = _stoveSource.mute;
            _stoveSource.mute = true;
            _mutedStove = true;
        }
        if (_clockSource != null && _clockSource.isPlaying)
        {
            _clockSource.Pause();
            _pausedClock = true;
        }

        // Continuously refresh short AmbientAudio ducks so an early interrupt restores ambience within 0.5 s.
        float elapsed = 0f;
        float nextDuckRefresh = 0f;
        while (elapsed < hushDuration && Time.time < deadline - 2.0f)
        {
            if (ctx.Ambient != null && elapsed >= nextDuckRefresh)
            {
                ctx.Ambient.DuckForScare(0.55f);
                nextDuckRefresh = elapsed + 0.25f;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }

        // Half the time, one small sound close behind the player breaks the hush; half the time, nothing.
        if (Random.value < 0.5f && Time.time < deadline - 0.5f)
        {
            if (ctx.Ambient != null) ctx.Ambient.DuckForScare(0.9f);
            PlayOneSmallSoundBehind(ctx);
            float beat = Random.Range(0.75f, 1.25f);
            float endBeat = Mathf.Min(Time.time + beat, deadline);
            while (Time.time < endBeat) yield return null;
        }

        RestoreSources();
    }

    public override void Cleanup(EncounterContext ctx)
    {
        RestoreSources();
    }

    private void CacheSources(EncounterContext ctx)
    {
        if (!_stoveSearched)
        {
            _stoveSearched = true;
            if (ctx.Stove != null) _stoveSource = ctx.Stove.GetComponentInChildren<AudioSource>(true);
        }
        if (!_clockSearched)
        {
            _clockSearched = true;
            ClockDialUI clock = FindAnyObjectByType<ClockDialUI>();
            if (clock != null) _clockSource = clock.GetComponentInChildren<AudioSource>(true);
        }
    }

    private void RestoreSources()
    {
        if (_mutedStove && _stoveSource != null)
            _stoveSource.mute = _stoveWasMuted;
        _mutedStove = false;

        if (_pausedClock && _clockSource != null && !GameFlags.Has("clock_solved"))
            _clockSource.UnPause();
        _pausedClock = false;
    }

    private void PlayOneSmallSoundBehind(EncounterContext ctx)
    {
        Vector3 right = Vector3.Cross(Vector3.up, ctx.LookFlat).normalized;
        float side = (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.22f, 0.62f);
        float back = Random.Range(0.85f, 1.45f);
        Vector3 baseSpot = ctx.Player.position - ctx.LookFlat * back + right * side;

        int kind = Random.Range(0, 3);
        switch (kind)
        {
            case 0:
            {
                // Single soft step on wood behind the player.
                AudioClip step = _stepWood1 != null
                    ? _stepWood1
                    : ProceduralAudio.Footstep(FootstepSurface.Wood, Random.Range(1, 5));
                Sound(step, baseSpot + Vector3.up * 0.1f, Random.Range(0.38f, 0.48f), 0.8f, 10f);
                break;
            }
            case 1:
            {
                // Soft brush of cloth.
                AudioClip cloth = _clothDrag != null ? _clothDrag : ProceduralAudio.Scratch();
                Sound(cloth, baseSpot + Vector3.up * 1.15f, Random.Range(0.30f, 0.40f), 0.7f, 9f);
                break;
            }
            default:
            {
                // One small tap.
                AudioClip tap = _woodKnockInside != null
                    ? _woodKnockInside
                    : (_nailTapGlass != null ? _nailTapGlass : ProceduralAudio.Knock(1, 0.12f));
                Sound(tap, baseSpot + Vector3.up * 1.35f, Random.Range(0.34f, 0.44f), 0.7f, 10f);
                break;
            }
        }
    }
}
