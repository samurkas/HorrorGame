using System.Collections;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

/// <summary>
/// 40-second playable 1985 Flashback ("14 Ocak Gecesi — Tipinin İçi") triggered once right after
/// the player lifts Yusuf's Seventh Comb in the cellar!
/// Teleports the player temporarily into an isolated blinding snowfield memory from Hüsrev's POV,
/// plays Hüsrev's real TAPE_02 confession & Karakoncolos's echoing "Adın ne?", then snaps Deniz back
/// into the 2025 cellar gasping & coughing blood!
/// </summary>
[NoAutoStaticsCleanup]
public class Flashback1985Director : MonoBehaviour
{
    public static bool IsRunning { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain() => IsRunning = false;

    [SerializeField] private AudioClip _tapeConfessionClip;
    [SerializeField] private AudioClip _questionNameClip;
    [SerializeField] private AudioClip _mirrorCrackClip;
    [SerializeField] private AudioClip _stingClip;

    private bool _triggered;
    private PlayerInputReader _activeInput;

    private void OnDisable()
    {
        if (_activeInput != null) { _activeInput.PopLock("flashback_leadin"); _activeInput = null; }
        IsRunning = false;
    }

    private void OnDestroy()
    {
        if (_activeInput != null) { _activeInput.PopLock("flashback_leadin"); _activeInput = null; }
        IsRunning = false;
    }

    private void Update()
    {
        if (_triggered || IsRunning || !NightEvents.IsRunning) return;
        if (GameFlags.Has("flashback_1985_seen")) { _triggered = true; return; }
        if (GameFlags.Has("picked_Pickup_SeventhComb") && !HideSpot.IsPlayerHidden)
        {
            _triggered = true;
            StartCoroutine(FlashbackRoutine());
        }
    }

    private IEnumerator FlashbackRoutine()
    {
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        HudMessages hud = FindAnyObjectByType<HudMessages>();
        ColdSystem cold = FindAnyObjectByType<ColdSystem>();
        PlayerInputReader input = FindAnyObjectByType<PlayerInputReader>();
        if (fpc == null || hud == null) yield break;

        IsRunning = true;
        GameFlags.Set("flashback_1985_seen");
        EndingController.ForceCloseActiveModals();
        _activeInput = input;
        if (input != null) input.PushLock("flashback_leadin");

        yield return new WaitForSeconds(1.1f);
        if (!NightEvents.IsRunning)
        {
            if (input != null) input.PopLock("flashback_leadin");
            _activeInput = null;
            IsRunning = false;
            yield break;
        }

        // Save 2025 cellar state
        Vector3 savedPos = fpc.transform.position;
        Quaternion savedRot = fpc.transform.rotation;
        Color savedFogCol = RenderSettings.fogColor;
        float savedFogDens = RenderSettings.fogDensity;
        Color savedSky = RenderSettings.ambientSkyColor;
        float savedWarmth = cold != null ? cold.Warmth : 0.8f;

        // Cold white-out memory transition
        AudioClip st = _stingClip != null ? _stingClip : ProceduralAudio.HorrorSting();
        AudioRouting.PlayOneShotAt(st, fpc.transform.position, AudioRouting.Bus.Sfx, 0.85f);
        yield return hud.FadeTo(1f, 0.85f);

        hud.SetCard("#fb.title", "#fb.subtitle");
        yield return new WaitForSeconds(3.2f);
        hud.SetCard(string.Empty, string.Empty);

        // Build temporary isolated 1985 snowy memory props far out on the west snowfield (-26, 0, -24)
        Vector3 memOrigin = new Vector3(-26f, 0.05f, -24f);
        GameObject memSet = new GameObject("Flashback1985_TempSet");
        memSet.transform.position = memOrigin;

        // Faint warm flickering lantern 11m ahead to guide player forward through the blinding snowstorm
        GameObject lanternLight = new GameObject("FB_Lantern");
        lanternLight.transform.SetParent(memSet.transform, false);
        lanternLight.transform.localPosition = new Vector3(0f, 1.3f, 11.5f);
        Light ll = lanternLight.AddComponent<Light>();
        ll.type = LightType.Point; ll.color = new Color(1f, 0.62f, 0.25f); ll.intensity = 3.2f; ll.range = 10f;

        // Towering Karakoncolos silhouette waiting 14m ahead in the blizzard!
        Transform figSrc = null;
        foreach (Transform tr in Resources.FindObjectsOfTypeAll<Transform>())
            if (tr != null && tr.name == "Figure_Stalker" && tr.gameObject.scene.IsValid()) { figSrc = tr; break; }
        Vector3 savedFigPos = Vector3.zero;
        bool savedFigActive = false;
        if (figSrc != null)
        {
            savedFigPos = figSrc.position;
            savedFigActive = figSrc.gameObject.activeSelf;
            figSrc.position = memOrigin + new Vector3(0f, 0f, 14.5f);
            figSrc.rotation = Quaternion.Euler(0f, 180f, 0f);
            figSrc.gameObject.SetActive(true);
        }

        // Teleport player into the 1985 snowfield facing North toward the looming silhouette
        CharacterController cc = fpc.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        fpc.transform.position = memOrigin;
        fpc.transform.rotation = Quaternion.identity;
        PlayerLook look = fpc.GetComponent<PlayerLook>();
        if (look != null) look.ResetPitch();
        if (cc != null) cc.enabled = true;

        // Blinding 1985 winter blizzard atmosphere
        RenderSettings.fogColor = new Color(0.14f, 0.18f, 0.26f);
        RenderSettings.fogDensity = 0.088f;
        RenderSettings.ambientSkyColor = new Color(0.16f, 0.20f, 0.28f);

        yield return hud.FadeTo(0f, 1.1f);
        if (input != null) input.PopLock("flashback_leadin");
        _activeInput = null;

        // --- Playable 1985 Sequence (~32 seconds) ---
        hud.ShowSystemMessage("#fb.line1", 5.5f, true);
        float t = 0f;
        bool playedTape = false;
        bool playedQ1 = false;
        bool playedYusufLine = false;

        while (t < 31f && NightEvents.IsRunning)
        {
            t += Time.deltaTime;
            // Keep player alive inside the memory (prevent outdoor cold death during flashback!)
            if (cold != null && cold.Warmth < 0.7f) cold.Comfort(0.25f);

            // Keep player bounded within memory snowfield
            Vector3 offset = fpc.transform.position - memOrigin;
            if (offset.magnitude > 16f)
            {
                Vector3 clamped = memOrigin + offset.normalized * 16f;
                clamped.y = memOrigin.y;
                if (cc != null) cc.enabled = false;
                fpc.transform.position = clamped;
                if (cc != null) cc.enabled = true;
            }

            // Slowly glide the towering shadow closer as memory reaches climax
            if (figSrc != null)
            {
                float approach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 28f, t));
                Vector3 targetPos = fpc.transform.position + fpc.transform.forward * Mathf.Lerp(13.5f, 3.2f, approach);
                targetPos.y = memOrigin.y;
                figSrc.position = Vector3.Lerp(figSrc.position, targetPos, Time.deltaTime * 1.4f);
                Vector3 lookP = fpc.transform.position - figSrc.position; lookP.y = 0f;
                if (lookP.sqrMagnitude > 0.01f) figSrc.rotation = Quaternion.LookRotation(lookP.normalized, Vector3.up);
            }

            if (!playedTape && t >= 6.5f)
            {
                playedTape = true;
                if (_tapeConfessionClip != null)
                    AudioRouting.PlayOneShotAt(_tapeConfessionClip, fpc.transform.position, AudioRouting.Bus.Voice, 0.96f);
                hud.ShowSystemMessage("#tape.2", 8.5f, true);
            }

            if (!playedQ1 && t >= 19.5f)
            {
                playedQ1 = true;
                if (_questionNameClip != null)
                    AudioRouting.PlayOneShotAt(_questionNameClip, figSrc != null ? figSrc.position + Vector3.up * 1.8f : fpc.transform.position + fpc.transform.forward * 4f, AudioRouting.Bus.Voice, 1.0f);
                hud.ShowSystemMessage("#fb.question", 4.5f, true);
            }

            if (!playedYusufLine && t >= 25.5f)
            {
                playedYusufLine = true;
                hud.ShowSystemMessage("#fb.yusuf_cry", 4.8f, true);
                if (_mirrorCrackClip != null)
                    AudioRouting.PlayOneShotAt(_mirrorCrackClip, fpc.transform.position, AudioRouting.Bus.Sfx, 1.0f);
            }

            yield return null;
        }

        // Clean up temporary flashback set before deciding whether to fade back in
        bool nightStillRunning = NightEvents.IsRunning;
        if (nightStillRunning)
        {
            AudioRouting.PlayOneShotAt(st, fpc.transform.position, AudioRouting.Bus.Sfx, 0.95f);
            yield return hud.FadeTo(1f, 0.45f);
        }

        if (figSrc != null)
        {
            figSrc.position = savedFigPos;
            figSrc.gameObject.SetActive(savedFigActive);
        }
        if (memSet != null) Destroy(memSet);

        if (cc != null) cc.enabled = false;
        fpc.transform.position = savedPos;
        fpc.transform.rotation = savedRot;
        if (look != null) look.ResetPitch();
        if (cc != null) cc.enabled = true;

        RenderSettings.fogColor = savedFogCol;
        RenderSettings.fogDensity = savedFogDens;
        RenderSettings.ambientSkyColor = savedSky;
        if (cold != null && cold.Warmth < savedWarmth) cold.Comfort(savedWarmth - cold.Warmth);

        // Never fade back to transparent if an ending/death card took over mid-flashback!
        if (nightStillRunning && NightEvents.IsRunning)
            yield return hud.FadeTo(0f, 0.95f);
        IsRunning = false;

        if (nightStillRunning && NightEvents.IsRunning)
        {
            // Immediately trigger visceral blood cough as Deniz wakes from Hüsrev's nightmare clutching the 7th Comb!
            BloodCoughEffect cough = FindAnyObjectByType<BloodCoughEffect>();
            if (cough != null) cough.TriggerAfterPass(true, true);
            PlaytestLog.Write("flashback_1985_completed", NightEvents.CurrentAct, NightEvents.NightSeconds);
        }
    }
}
