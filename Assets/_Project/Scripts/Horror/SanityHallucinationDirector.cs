using System.Collections;
using UnityEngine;

/// <summary>
/// Frequent psychological dread & sanity hallucinations (calibrated for "Dengeli Dedektif & Yoğun Korku"):
/// - Phantom delayed footstep right behind the player 1 second after they stop walking
/// - Live cracked mirror reflection lag/freeze glitch
/// - Phantom closed-door latch rattles in adjacent rooms
/// - Sudden icy-cold light colour dip + breath whisper when tension or blood-cough dread is high
/// </summary>
public class SanityHallucinationDirector : MonoBehaviour
{
    private const float QuietAfterEncounter = 20f;

    [SerializeField] private AudioClip _woodStepClip;
    [SerializeField] private AudioClip _whisperBreathClip;

    private FirstPersonController _fpc;
    private PlayerInputReader _input;
    private TensionDirector _tension;
    private ColdSystem _cold;
    private PlanarMirror _mirror;
    private DoorVoiceSystem _doorVoice;
    private PhoneSystem _phone;
    private InterrogationSystem _interrogation;
    private Door[] _interiorDoors;

    private bool _wasMoving;
    private float _stoppedAt;
    private bool _pendingPhantomStep;
    private float _nextPhantomStepAt;
    private float _nextHallucinationAt;
    private float _quietUntil;

    private void Start()
    {
        _fpc = FindAnyObjectByType<FirstPersonController>();
        _input = FindAnyObjectByType<PlayerInputReader>();
        _tension = FindAnyObjectByType<TensionDirector>();
        _cold = FindAnyObjectByType<ColdSystem>();
        _mirror = FindAnyObjectByType<PlanarMirror>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _interrogation = FindAnyObjectByType<InterrogationSystem>();

        Door[] allDoors = FindObjectsByType<Door>(FindObjectsInactive.Include);
        System.Collections.Generic.List<Door> interior = new System.Collections.Generic.List<Door>();
        for (int i = 0; i < allDoors.Length; i++)
            if (allDoors[i] != null && allDoors[i].name != "Door_Front") interior.Add(allDoors[i]);
        _interiorDoors = interior.ToArray();

        _nextPhantomStepAt = Time.time + 38f;
        _nextHallucinationAt = Time.time + 46f;
    }

    private void Update()
    {
        // A real scare needs silence around it: these small ones also stay away for a while afterwards.
        if (EncounterDirector.Busy) _quietUntil = Time.time + QuietAfterEncounter;

        if (!NightEvents.IsRunning || _fpc == null
            || (_input != null && !_input.GameplayEnabled)
            || Time.time < _quietUntil || HuntDirector.IsHunting
            || HideSpot.IsPlayerHidden || Flashback1985Director.IsRunning
            || NightManager.StagedScene || CellarChild.IsPresent
            || (_doorVoice != null && _doorVoice.EncounterActive)
            || (_phone != null && _phone.Busy)
            || InterrogationSystem.IsDawnPlaying
            || (_interrogation != null && _interrogation.IsActive))
        {
            _wasMoving = false;
            _pendingPhantomStep = false;
            return;
        }

        bool moving = _fpc.CurrentSpeed > 0.55f;
        if (_wasMoving && !moving && Time.time >= _nextPhantomStepAt && (_cold == null || !_cold.IsOutdoors))
        {
            _stoppedAt = Time.time;
            _pendingPhantomStep = true;
        }
        if (moving) _pendingPhantomStep = false;
        _wasMoving = moving;

        // 0.85s after stopping in a quiet dark room: ONE unmistakable wooden footstep right behind your heel!
        if (_pendingPhantomStep && Time.time - _stoppedAt >= 0.85f)
        {
            _pendingPhantomStep = false;
            float tension = _tension != null ? _tension.Tension : 0.3f;
            if (Random.value < Mathf.Lerp(0.28f, 0.65f, tension))
            {
                _nextPhantomStepAt = Time.time + Random.Range(34f, 65f);
                Vector3 behind = _fpc.transform.position - _fpc.transform.forward * 1.6f + Vector3.up * 0.1f;
                AudioClip step = _woodStepClip != null ? _woodStepClip : ProceduralAudio.Footstep(FootstepSurface.Wood, 2);
                AudioRouting.PlayOneShotAt(step, behind, AudioRouting.Bus.Sfx, 0.72f);
                if (_tension != null) _tension.AddFright(0.14f);
            }
        }

        // Scheduled sanity hallucinations (mirror lag, phantom door latch rattle, cold breath behind ear)
        if (Time.time >= _nextHallucinationAt)
        {
            float act = Mathf.Clamp(NightEvents.CurrentAct, 1, 5);
            _nextHallucinationAt = Time.time + Random.Range(42f, 76f) * Mathf.Lerp(1.1f, 0.68f, (act - 1f) / 4f);
            TriggerRandomHallucination();
        }
    }

    private void TriggerRandomHallucination()
    {
        float roll = Random.value;
        if (roll < 0.36f && _mirror != null)
        {
            // Freeze live mirror reflection briefly when near corridor
            _mirror.TriggerGlitch(0.65f);
        }
        else if (roll < 0.72f && _interiorDoors != null && _interiorDoors.Length > 0)
        {
            // Rattle a random closed door nearby
            Door best = null;
            float bestD = 99f;
            for (int i = 0; i < _interiorDoors.Length; i++)
            {
                Door d = _interiorDoors[i];
                if (d == null || d.IsOpen) continue;
                float dist = Vector3.Distance(d.transform.position, _fpc.transform.position);
                if (dist > 2.2f && dist < 11f && dist < bestD) { bestD = dist; best = d; }
            }
            if (best != null) best.Rattle(0.9f);
        }
        else if (_whisperBreathClip != null)
        {
            Vector3 ear = _fpc.transform.position - _fpc.transform.right * (Random.value < 0.5f ? 0.9f : -0.9f) + Vector3.up * 1.5f;
            AudioRouting.PlayOneShotAt(_whisperBreathClip, ear, AudioRouting.Bus.Sfx, 0.48f);
        }
    }
}
