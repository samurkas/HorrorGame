using System;
using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// What happens when the player opens the front door to the voice (the folklore's one rule broken): instead of
/// cutting straight to the ending card, the door is torn inward, the cold comes in, and the Karakoncolos stands
/// in the doorway a breath too long before it comes for the player. The camera is knocked down to the floor
/// with the thing bent over it, then the screen goes black and the normal door ending card follows.
/// Played by DoorVoiceSystem; the camera is taken over from Cinemachine the way the intro does it (the scene
/// reloads after the ending, so nothing has to be handed back).
/// </summary>
public class DoorDeathSequence : MonoBehaviour
{
    private const string LockOwner = "door_death";

    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private HudMessages _hud;
    [SerializeField, Tooltip("The creature figure standing outside the front door (Figure_Door).")]
    private Transform _figure;
    [SerializeField] private RuntimeAnimatorController _runController;

    [Header("Audio")]
    [SerializeField] private AudioClip _doorBurst;
    [SerializeField] private AudioClip _wind;
    [SerializeField] private AudioClip _breath;
    [SerializeField] private AudioClip _sting;
    [SerializeField] private AudioClip _whoosh;
    [SerializeField] private AudioClip _impact;

    [Header("Timing")]
    [SerializeField, Tooltip("Seconds it stands in the doorway before it moves.")]
    private float _stareSeconds = 1.5f;
    [SerializeField] private float _lungeSeconds = 0.3f;
    [SerializeField] private float _fallSeconds = 0.85f;
    [SerializeField] private float _holdOnFloor = 0.7f;

    public bool Running { get; private set; }

    public void Play(Door door, Action onDone)
    {
        if (Running) return;
        Running = true;
        StartCoroutine(Run(door, onDone));
    }

    private IEnumerator Run(Door door, Action onDone)
    {
        // Called from inside Door.Interact, which still toggles the leaf after its event: act on the next frame.
        yield return null;
        EndingController.ForceCloseActiveModals();
        if (_input == null) _input = FindAnyObjectByType<PlayerInputReader>();
        if (_input != null) _input.PushLock(LockOwner);
        if (_hud == null) _hud = FindAnyObjectByType<HudMessages>();
        if (_hud != null) _hud.ClearSubtitle();

        Camera cam = Camera.main;
        if (cam == null || door == null) { Finish(onDone); yield break; }
        CinemachineBrain brain = cam.GetComponent<CinemachineBrain>();
        if (brain != null) brain.enabled = false;
        Transform camT = cam.transform;
        float baseFov = cam.fieldOfView;
        bool calm = GameSettings.ReducedMotion;

        // Where the doorway is, seen from the player: the middle of the closed door leaf.
        Renderer leaf = door.GetComponentInChildren<Renderer>();
        Vector3 doorCenter = leaf != null ? leaf.bounds.center : door.transform.position;
        FirstPersonController player = FindAnyObjectByType<FirstPersonController>();
        float floorY = player != null ? player.transform.position.y : camT.position.y - 1.6f;
        Vector3 outDir = doorCenter - camT.position;
        outDir.y = 0f;
        outDir = outDir.sqrMagnitude > 0.01f ? outDir.normalized : camT.forward;

        // 1) The door is torn open from outside; wind and snow noise rush in.
        door.ForceOpen(5f);
        PlayAt(_doorBurst, doorCenter, 1f);
        PlayAt(_wind, doorCenter, 0.9f);
        HapticsService.Pulse(0.6f, 0.9f, 0.35f);

        // 2) It stands in the doorway, just past the threshold, facing in.
        MonsterPresence presence = null;
        Transform head = null;
        if (_figure != null)
        {
            Vector3 stand = new Vector3(doorCenter.x, floorY, doorCenter.z) + outDir * 0.75f;
            _figure.SetPositionAndRotation(stand, Quaternion.LookRotation(-outDir, Vector3.up));
            _figure.gameObject.SetActive(true);
            presence = _figure.GetComponentInChildren<MonsterPresence>(true);
            head = presence != null && presence.Skull != null ? presence.Skull : _figure;
        }

        Quaternion startRot = camT.rotation;
        Vector3 startPos = camT.position;
        float t = 0f;
        bool breathed = false;
        while (t < _stareSeconds)
        {
            t += Time.deltaTime;
            if (!breathed && t > 0.45f) { PlayAt(_breath, head != null ? head.position : doorCenter, 0.9f); breathed = true; }
            Vector3 look = head != null ? head.position - camT.position : outDir;
            // The player's head is pulled round to it, slowly, as if they cannot look anywhere else.
            Quaternion want = Quaternion.LookRotation(look);
            camT.rotation = Quaternion.Slerp(startRot, want, Smooth(t / (_stareSeconds * 0.7f)));
            camT.position = startPos + Shake(calm ? 0.002f : 0.006f, 9f);
            yield return null;
        }

        // 3) It comes. Run cycle, steady motion, eyes burning, jaw dropping open.
        if (presence != null) presence.Lunge();
        if (_figure != null && _runController != null)
        {
            Animator a = _figure.GetComponentInChildren<Animator>();
            if (a != null) a.runtimeAnimatorController = _runController;
        }
        PlayAt(_sting, camT.position, 1f);
        PlayAt(_whoosh, camT.position, 0.9f);
        Vector3 from = _figure != null ? _figure.position : Vector3.zero;
        Vector3 to = new Vector3(camT.position.x, floorY, camT.position.z) + outDir * 0.55f;
        t = 0f;
        while (t < _lungeSeconds)
        {
            t += Time.deltaTime;
            float k = t / _lungeSeconds;
            if (_figure != null) _figure.position = Vector3.Lerp(from, to, k * k);
            if (head != null) camT.rotation = Quaternion.Slerp(camT.rotation, Quaternion.LookRotation(head.position - camT.position), 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (!calm) cam.fieldOfView = Mathf.Lerp(baseFov, baseFov + 12f, k);
            camT.position = startPos + Shake(calm ? 0.01f : 0.035f, 30f);
            yield return null;
        }

        // 4) The blow: knocked backwards to the floor, the thing bending over.
        PlayAt(_impact, camT.position, 0.8f);
        HapticsService.Pulse(1f, 1f, 0.5f);
        Vector3 fallFrom = camT.position;
        Vector3 fallTo = new Vector3(camT.position.x, floorY + 0.28f, camT.position.z) - outDir * 0.7f;
        Quaternion rotFrom = camT.rotation;
        t = 0f;
        while (t < _fallSeconds + _holdOnFloor)
        {
            t += Time.deltaTime;
            float k = Smooth(t / _fallSeconds);
            camT.position = Vector3.Lerp(fallFrom, fallTo, k) + Shake(calm ? 0.004f : 0.02f * (1f - k) + 0.003f, 22f);
            if (_figure != null)
            {
                // It follows the fall and leans in over the player.
                _figure.position = Vector3.Lerp(to, fallTo + outDir * 0.55f, k);
                _figure.rotation = Quaternion.LookRotation(-outDir, Vector3.up) * Quaternion.Euler(Mathf.Lerp(0f, 32f, k), 0f, 0f);
            }
            Vector3 lookAt = head != null ? head.position : fallTo + outDir + Vector3.up;
            Quaternion lying = Quaternion.LookRotation(lookAt - camT.position) * Quaternion.Euler(0f, 0f, calm ? 8f : 24f);
            camT.rotation = Quaternion.Slerp(rotFrom, lying, k);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, baseFov, 1f - Mathf.Exp(-4f * Time.deltaTime));
            // Snap to black just before the end of the hold.
            if (_hud != null && t > _fallSeconds + _holdOnFloor * 0.45f) _hud.SetFade(1f);
            yield return null;
        }
        if (_hud != null) _hud.SetFade(1f);
        if (_figure != null) _figure.gameObject.SetActive(false);
        Finish(onDone);
    }

    private void Finish(Action onDone)
    {
        if (_input != null) _input.PopLock(LockOwner);
        Running = false;
        onDone?.Invoke();
    }

    private static void PlayAt(AudioClip clip, Vector3 pos, float volume)
    {
        if (clip != null) AudioRouting.PlayOneShotAt(clip, pos, AudioRouting.Bus.Sfx, volume, 2f, 30f);
    }

    private static Vector3 Shake(float amount, float speed)
    {
        float tt = Time.time * speed;
        return new Vector3(Mathf.PerlinNoise(tt, 0.3f) - 0.5f, Mathf.PerlinNoise(1.7f, tt) - 0.5f, Mathf.PerlinNoise(tt, 4.1f) - 0.5f) * (2f * amount);
    }

    private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
}
