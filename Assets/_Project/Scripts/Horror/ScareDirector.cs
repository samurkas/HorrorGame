using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[Serializable] public class SceneAnchor { public string Id; public Transform Target; }
[Serializable] public class LightGroup { public string Id; public Light[] Lights; }
[Serializable] public class DoorRef { public string Id; public Door Door; }

/// <summary>
/// Runs ScareEventData assets: watches the night clock and zone triggers, checks conditions
/// (stove state, once-only, jump-scare budget) and plays each event's actions in order.
/// Scene objects are addressed by id through the anchor / light group / door lists below.
/// </summary>
public class ScareDirector : MonoBehaviour
{
    [Header("Scene hooks (ids used by ScareActions)")]
    [SerializeField] private List<SceneAnchor> _anchors = new List<SceneAnchor>();
    [SerializeField] private List<LightGroup> _lightGroups = new List<LightGroup>();
    [SerializeField] private List<DoorRef> _doors = new List<DoorRef>();

    [Header("Player / systems")]
    [SerializeField] private Flashlight _flashlight;
    [SerializeField] private HandsRig _hands;
    [SerializeField] private Stove _stove;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private DoorVoiceSystem _doorVoice;
    [SerializeField] private InterrogationSystem _interrogation;
    [SerializeField] private PhoneSystem _phone;
    [Header("Optional scare clips (wood/snow footsteps, scrape, organic horror)")]
    [SerializeField] private AudioClip[] _woodStepClips;
    [SerializeField] private AudioClip[] _snowStepClips;
    [SerializeField] private AudioClip _propScrapeClip;
    [SerializeField] private AudioClip _breathClip;
    [SerializeField] private AudioClip _stingClip;
    [SerializeField] private AudioClip _candlePuffClip;
    [SerializeField] private AudioClip _knockClip;
    [SerializeField] private AudioClip _atticDragClip;

    private readonly Dictionary<string, AudioSource> _sources = new Dictionary<string, AudioSource>();
    private readonly Dictionary<string, Transform> _anchorMap = new Dictionary<string, Transform>();
    private readonly Dictionary<string, Door> _doorMap = new Dictionary<string, Door>();
    private readonly Dictionary<string, LightGroup> _lightGroupMap = new Dictionary<string, LightGroup>();
    private readonly Dictionary<Light, float> _originalIntensities = new Dictionary<Light, float>();
    private readonly HashSet<Light> _permanentlyCutLights = new HashSet<Light>();
    private readonly Dictionary<string, Coroutine> _activeLightRoutines = new Dictionary<string, Coroutine>();
    private readonly Dictionary<string, Coroutine> _activeCandleRoutines = new Dictionary<string, Coroutine>();
    private readonly Dictionary<Transform, Vector3> _propOriginalPos = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<ProceduralSound, AudioClip> _clips = new Dictionary<ProceduralSound, AudioClip>();
    private readonly HashSet<string> _fired = new HashSet<string>();
    private readonly HashSet<string> _timedFired = new HashSet<string>();
    // What running events have changed for the time being, so Stop() can put it back.
    private readonly HashSet<Light> _dimmedLights = new HashSet<Light>();
    private readonly Dictionary<string, SnuffedCandle> _snuffedCandles = new Dictionary<string, SnuffedCandle>();
    private readonly HashSet<string> _trembles = new HashSet<string>();
    private readonly HashSet<Transform> _shownFigures = new HashSet<Transform>();

    private struct SnuffedCandle
    {
        public OilLampFlicker Flicker;
        public Light Light;
        public Transform Flame;
        public float Intensity;
    }

    // Lines that only explained what had just been heard or seen. Older event assets still carry them.
    private static readonly HashSet<string> SilentSubtitles = new HashSet<string>
    {
        "#sys.pantry_scratch", "#sys.n07_power", "#sys.n11_trapdoor", "#sys.n12_door"
    };

    private const float StrobeStep = 0.07f;
    private const float CalmSagDepth = 0.25f;   // reduced flashing: never below 0.75
    private const float CalmSagPeriod = 2f;     // one second down, one second back up

    private List<ScareEventData> _events = new List<ScareEventData>();
    private int _jumpScareBudget;
    private int _trembleSeq;
    private float _time;
    private bool _running;
    private HouseMutationDirector _houseMutation;
    private BehindYouDirector _behindYou;
    private PlayerInputReader _input;

    public float NightTime => _time;

    /// <summary>Raised whenever an event actually starts (scripted or from the ambient pool).</summary>
    public event Action<ScareEventData> EventFired;

    private void Awake()
    {
        for (int i = 0; i < _anchors.Count; i++)
        {
            SceneAnchor a = _anchors[i];
            if (a.Target == null || string.IsNullOrEmpty(a.Id)) continue;
            _anchorMap[a.Id] = a.Target;
            AudioSource src = a.Target.GetComponent<AudioSource>();
            if (src == null) src = a.Target.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.minDistance = 1.5f;
            src.maxDistance = 32f;   // the house is ~15 m x 1.25 across; a far room must still be audible (was 14 m: baby cry inaudible from the spawn)
            src.rolloffMode = AudioRolloffMode.Linear;
            AudioRouting.Route(src, AudioRouting.Bus.Sfx);
            _sources[a.Id] = src;
        }

        for (int i = 0; i < _doors.Count; i++)
        {
            DoorRef d = _doors[i];
            if (d != null && d.Door != null && !string.IsNullOrEmpty(d.Id))
                _doorMap[d.Id] = d.Door;
        }

        for (int i = 0; i < _lightGroups.Count; i++)
        {
            LightGroup g = _lightGroups[i];
            if (g == null || string.IsNullOrEmpty(g.Id)) continue;
            _lightGroupMap[g.Id] = g;
            if (g.Lights == null) continue;
            for (int k = 0; k < g.Lights.Length; k++)
            {
                Light l = g.Lights[k];
                if (l != null && !_originalIntensities.ContainsKey(l))
                    _originalIntensities[l] = l.intensity;
            }
        }
        _houseMutation = FindAnyObjectByType<HouseMutationDirector>();
        _behindYou = FindAnyObjectByType<BehindYouDirector>();
        _input = FindAnyObjectByType<PlayerInputReader>();
    }

    private void OnEnable()
    {
        NightEvents.NightStarted += Begin;
        NightEvents.NightCompleted += OnNightCompleted;
    }

    private void OnDisable()
    {
        NightEvents.NightStarted -= Begin;
        NightEvents.NightCompleted -= OnNightCompleted;
        Stop();
    }

    private void OnNightCompleted(NightData _) => Stop();

    /// <summary>Start a night: resets the clock and the fired-set and loads its events.</summary>
    public void Begin(NightData night)
    {
        Stop();
        _permanentlyCutLights.Clear();
        _events = (night != null && night.Events != null) ? new List<ScareEventData>(night.Events) : new List<ScareEventData>();
        _jumpScareBudget = night != null ? night.MaxJumpScares : 0;
        _fired.Clear();
        _timedFired.Clear();
        _time = 0f;
        _running = night != null;
    }

    /// <summary>
    /// Ends every running event and leaves the house as if each had run its course. Lasting changes
    /// (permanent LightsOut, candles put out for good) stay. Safe to call at any time.
    /// </summary>
    public void Stop()
    {
        _running = false;
        StopAllCoroutines();
        _activeLightRoutines.Clear();
        _activeCandleRoutines.Clear();

        foreach (Light l in _dimmedLights) RestoreLight(l);
        _dimmedLights.Clear();

        foreach (SnuffedCandle c in _snuffedCandles.Values) Relight(c);
        _snuffedCandles.Clear();

        foreach (Transform figure in _shownFigures)
            if (figure != null) figure.gameObject.SetActive(false);
        _shownFigures.Clear();

        if (_flashlight != null) _flashlight.SetFlickerSource("scare_director", 0f);
        if (_hands != null)
        {
            _hands.SetFearSource("scare_behind", 0f);
            _hands.SetFearSource("scare_touch", 0f);
            foreach (string channel in _trembles) _hands.SetFearSource(channel, 0f);
        }
        _trembles.Clear();
    }

    private void Update()
    {
        if (!_running) return;
        _time += Time.deltaTime;
        for (int i = 0; i < _events.Count; i++)
        {
            ScareEventData e = _events[i];
            if (e != null && e.Trigger == ScareTrigger.NightTime && _time >= e.TriggerTime && !_timedFired.Contains(e.Id))
            {
                _timedFired.Add(e.Id);
                FireByItself(e);
            }
        }
    }

    /// <summary>Called by ScareZone when the player enters.</summary>
    public void ZoneEntered(string zoneId)
    {
        if (!_running) return;
        for (int i = 0; i < _events.Count; i++)
            if (_events[i] != null && _events[i].Trigger == ScareTrigger.Zone && _events[i].ZoneId == zoneId) FireByItself(_events[i]);
    }

    // What the house does on its own only once stays spent after Continue. Beats fired by id have flags of their own.
    private void FireByItself(ScareEventData e)
    {
        string spentFlag = "scare_" + e.Id;
        if (e.Once && GameFlags.Has(spentFlag)) return;
        bool before = _fired.Contains(e.Id);
        Fire(e);
        if (e.Once && !before && _fired.Contains(e.Id)) GameFlags.Set(spentFlag);
    }

    /// <summary>Fire a Manual event by id (also usable from other systems).</summary>
    public void FireById(string id, bool narrate = true)
    {
        for (int i = 0; i < _events.Count; i++)
            if (_events[i] != null && _events[i].Id == id) Fire(_events[i], narrate);
    }

    /// <summary>
    /// True while one of the shared creature figures is in use (indoor hunt, behind-you encounter,
    /// 1985 flashback) or the player is hiding. Scripted beats that place a figure should wait for this.
    /// </summary>
    public bool FigureBusy => IsFigureBusy();

    /// <summary>
    /// Re-applies the lasting result of an event that already played before the scene was reloaded
    /// (a death retry restores flags, not the scene): its permanent LightsOut actions run silently,
    /// with no sound or subtitle, and the event is marked as fired so it cannot replay.
    /// Safe to call more than once.
    /// </summary>
    public void RestoreLastingEffects(string id)
    {
        // Before the night starts (screen still black) Begin() has not loaded the event list yet.
        IReadOnlyList<ScareEventData> events = _events.Count > 0 ? _events
            : (NightEvents.CurrentNight != null ? NightEvents.CurrentNight.Events : null);
        if (events == null) return;
        for (int i = 0; i < events.Count; i++)
        {
            ScareEventData e = events[i];
            if (e == null || e.Id != id) continue;
            _fired.Add(e.Id);
            for (int k = 0; k < e.Actions.Count; k++)
            {
                ScareAction a = e.Actions[k];
                if (a.Type != ScareActionType.LightsOut || a.Duration > 0f) continue;
                if (string.IsNullOrEmpty(a.AnchorId) || !_lightGroupMap.TryGetValue(a.AnchorId, out LightGroup group) || group.Lights == null) continue;
                for (int l = 0; l < group.Lights.Length; l++)
                {
                    Light light = group.Lights[l];
                    if (light == null) continue;
                    SetLightOut(light, true);
                    _permanentlyCutLights.Add(light);
                }
            }
        }
    }

    /// <summary>Plays an event. Without narration its on-screen text is left out: a sound that explains itself is not frightening.</summary>
    public void Fire(ScareEventData e, bool narrate = true)
    {
        if (e == null) return;
        if (e.Once && _fired.Contains(e.Id)) return;
        if (e.StoveCondition == StoveCondition.Lit && (_stove == null || !_stove.IsLit)) return;
        if (e.StoveCondition == StoveCondition.Out && _stove != null && _stove.IsLit) return;
        if (e.IsJumpScare)
        {
            if (_jumpScareBudget <= 0) return;
            _jumpScareBudget--;
            HapticsService.Pulse(1f, 0.8f, 0.4f);
        }
        _fired.Add(e.Id);
        EventFired?.Invoke(e);
        StartCoroutine(Run(e, narrate));
    }

    private IEnumerator Run(ScareEventData e, bool narrate)
    {
        for (int i = 0; i < e.Actions.Count; i++)
        {
            ScareAction a = e.Actions[i];
            if (a.Delay > 0f) yield return new WaitForSeconds(a.Delay);
            if (narrate || a.Type != ScareActionType.Subtitle) Execute(a);
        }
    }

    private void Execute(ScareAction a)
    {
        switch (a.Type)
        {
            case ScareActionType.PlaySound:
                PlayAt(a.AnchorId, a.Clip, a.Placeholder, a.Volume);
                break;
            case ScareActionType.Knock:
                PlayAt(a.AnchorId, a.Clip != null ? a.Clip : (_knockClip != null ? _knockClip : ProceduralAudio.Knock(Mathf.Max(1, Mathf.RoundToInt(a.Intensity)), 0.42f)), ProceduralSound.None, a.Volume);
                break;
            case ScareActionType.FlickerFlashlight:
                StartCoroutine(FlickerFlashlight(a.Intensity, a.Duration));
                break;
            case ScareActionType.FlickerLights:
                StartLightEffect(a.AnchorId, a.Duration, false);
                break;
            case ScareActionType.LightsOut:
                StartLightEffect(a.AnchorId, a.Duration, true);
                break;
            case ScareActionType.DoorSlam:
                DoorSlam(a);
                break;
            case ScareActionType.Tremble:
                StartCoroutine(Tremble(a.Intensity, a.Duration));
                break;
            case ScareActionType.Subtitle:
                if (_hud != null && !SilentSubtitles.Contains(a.Text ?? string.Empty)) _hud.ShowSubtitle(a.Text, a.Duration, true);
                break;
            case ScareActionType.StartDoorVoice:
                if (_doorVoice != null && a.Voice != null) _doorVoice.Begin(a.Voice);
                break;
            case ScareActionType.Apparition:
                StartCoroutine(Apparition(a.AnchorId, a.Duration));
                break;
            case ScareActionType.OpenDoor:
            {
                if (!string.IsNullOrEmpty(a.AnchorId) && _doorMap.TryGetValue(a.AnchorId, out Door door) && door != null)
                    door.SetOpen(true);
                else
                    Debug.LogWarning("[ScareDirector] Unknown door id: " + a.AnchorId);
                break;
            }
            case ScareActionType.AppearBehind:
                StartCoroutine(AppearBehind(a.AnchorId, Mathf.Max(1f, a.Intensity), a.Duration));
                break;
            case ScareActionType.Touch:
                StartCoroutine(TouchShoulder(a.AnchorId, a.Volume));
                break;
            case ScareActionType.StartInterrogation:
                if (_interrogation != null) _interrogation.Begin();
                break;
            case ScareActionType.RingPhone:
                if (_phone != null && a.Call != null) _phone.Ring(a.Call);
                break;
            case ScareActionType.ExtinguishCandle:
                StartCandleExtinguish(a.AnchorId, a.Duration, a.Volume);
                break;
            case ScareActionType.ShiftProp:
                ShiftProp(a.AnchorId, a.Intensity, a.Clip, a.Volume);
                break;
            case ScareActionType.DistantFootsteps:
                StartCoroutine(DistantFootstepsRoutine(a.AnchorId, Mathf.Max(2, Mathf.RoundToInt(a.Intensity)), a.Clip, a.Volume, a.Duration));
                break;
        }
    }

    /// <summary>Play a clip (or placeholder) at an anchor; used by other horror systems too.</summary>
    public void PlayAt(string anchorId, AudioClip clip, ProceduralSound placeholder, float volume)
    {
        if (clip == null) clip = GetPlaceholder(placeholder);
        if (clip == null) return;
        if (!string.IsNullOrEmpty(anchorId) && _sources.TryGetValue(anchorId, out AudioSource src) && src != null)
        {
            if (src.gameObject.activeInHierarchy && src.enabled)
                src.PlayOneShot(clip, volume);
            else
                AudioRouting.PlayOneShotAt(clip, src.transform.position, AudioRouting.Bus.Sfx, volume, 1.5f, 32f);
        }
        else if (!string.IsNullOrEmpty(anchorId))
        {
            Debug.LogWarning("[ScareDirector] Unknown anchor id: " + anchorId);
        }
    }

    private AudioClip GetPlaceholder(ProceduralSound s)
    {
        if (s == ProceduralSound.None) return null;
        AudioClip c;
        if (!_clips.TryGetValue(s, out c)) { c = ProceduralAudio.Create(s); _clips[s] = c; }
        return c;
    }

    private IEnumerator Apparition(string anchorId, float seconds)
    {
        if (string.IsNullOrEmpty(anchorId) || !_anchorMap.TryGetValue(anchorId, out Transform target) || target == null)
        {
            Debug.LogWarning("[ScareDirector] Unknown apparition anchor: " + anchorId);
            yield break;
        }
        target.gameObject.SetActive(true);
        _shownFigures.Add(target);
        yield return new WaitForSeconds(seconds);
        target.gameObject.SetActive(false);
        _shownFigures.Remove(target);
    }

    // Puts the figure on the floor behind the camera, raycast-checked so it never spawns inside walls.
    private bool PlaceBehind(Transform figure, float distance)
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector3 back = -cam.transform.forward; back.y = 0f;
        if (back.sqrMagnitude < 0.01f) return false;
        back.Normalize();

        Vector3 eye = cam.transform.position;
        float[] angles = { 0f, 22f, -22f, 45f, -45f };
        Vector3 bestPos = Vector3.zero;
        bool found = false;
        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, angles[i], 0f) * back;
            float usable = distance;
            if (Physics.SphereCast(eye, 0.32f, dir, out RaycastHit wallHit, distance + 0.35f, ~0, QueryTriggerInteraction.Ignore))
                usable = Mathf.Max(0f, wallHit.distance - 0.35f);
            if (usable < 0.85f) continue;

            Vector3 cand = eye + dir * usable;
            if (Physics.Raycast(cand + Vector3.up * 0.5f, Vector3.down, out RaycastHit floorHit, 4f, ~0, QueryTriggerInteraction.Ignore))
                cand.y = floorHit.point.y;
            else
                cand.y = eye.y - 1.55f;

            bestPos = cand;
            found = true;
            break;
        }
        if (!found) return false;

        figure.position = bestPos;
        Vector3 toPlayer = eye - bestPos; toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude > 0.001f) figure.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
        return true;
    }

    private bool IsFigureBusy()
    {
        if (_houseMutation == null) _houseMutation = FindAnyObjectByType<HouseMutationDirector>();
        if (_behindYou == null) _behindYou = FindAnyObjectByType<BehindYouDirector>();
        return (_houseMutation != null && _houseMutation.IsHunting)
            || (_behindYou != null && _behindYou.EncounterActive)
            || EncounterDirector.Busy || NightManager.StagedScene
            || Flashback1985Director.IsRunning
            || HideSpot.IsPlayerHidden;
    }

    private IEnumerator AppearBehind(string anchorId, float distance, float seconds)
    {
        if (IsFigureBusy() || !NightEvents.IsRunning) yield break;
        if (string.IsNullOrEmpty(anchorId) || !_anchorMap.TryGetValue(anchorId, out Transform target) || target == null)
        {
            Debug.LogWarning("[ScareDirector] Unknown figure anchor: " + anchorId);
            yield break;
        }
        if (!PlaceBehind(target, distance)) yield break;
        target.gameObject.SetActive(true);
        _shownFigures.Add(target);
        AudioClip br = _breathClip != null ? _breathClip : ProceduralAudio.CloseBreath();
        AudioRouting.PlayOneShotAt(br, target.position + Vector3.up * 1.4f, AudioRouting.Bus.Sfx, 0.85f);
        if (_hands != null) _hands.SetFearSource("scare_behind", 0.85f);
        Camera cam = Camera.main;
        float t = 0f, seen = 0f;
        bool stingPlayed = false;
        while (t < seconds && seen < 0.72f && NightEvents.IsRunning)
        {
            if (_input != null && !_input.GameplayEnabled) { yield return null; continue; }
            if (cam == null) cam = Camera.main;
            if (cam == null) break;
            t += Time.deltaTime;
            Vector3 to = (target.position + Vector3.up * 1.4f - cam.transform.position).normalized;
            if (Vector3.Dot(cam.transform.forward, to) > 0.64f)
            {
                if (!stingPlayed)
                {
                    stingPlayed = true;
                    AudioClip st = _stingClip != null ? _stingClip : ProceduralAudio.HorrorSting();
                    AudioRouting.PlayOneShotAt(st, target.position + Vector3.up * 1.4f, AudioRouting.Bus.Sfx, 0.98f);
                    TensionDirector td = FindAnyObjectByType<TensionDirector>();
                    if (td != null) td.AddFright(0.75f);
                    if (_flashlight != null) StartCoroutine(FlickerFlashlight(0.95f, 1.6f));
                }
                seen += Time.deltaTime;
            }
            yield return null;
        }
        target.gameObject.SetActive(false);
        _shownFigures.Remove(target);
        if (_hands != null) _hands.SetFearSource("scare_behind", 0f);
        if (NightEvents.IsRunning && !HideSpot.IsPlayerHidden)
        {
            BloodCoughEffect cough = FindAnyObjectByType<BloodCoughEffect>();
            if (cough != null) cough.TriggerAfterPass(true, false);
        }
    }

    private IEnumerator TouchShoulder(string anchorId, float volume)
    {
        if (IsFigureBusy() || !NightEvents.IsRunning) yield break;
        Transform target = null;
        if (!string.IsNullOrEmpty(anchorId)) _anchorMap.TryGetValue(anchorId, out target);
        if (target != null && PlaceBehind(target, 0.95f))
        {
            target.gameObject.SetActive(true);
            _shownFigures.Add(target);
        }
        AudioClip st = _stingClip != null ? _stingClip : ProceduralAudio.HorrorSting();
        AudioRouting.PlayOneShotAt(st, target != null ? target.position + Vector3.up : transform.position, AudioRouting.Bus.Sfx, Mathf.Max(0.9f, volume));
        TensionDirector td = FindAnyObjectByType<TensionDirector>();
        if (td != null) td.AddFright(0.85f);
        if (_hands != null) _hands.SetFearSource("scare_touch", 1f);
        if (_flashlight != null) _flashlight.SetFlickerSource("scare_director", 0.96f);
        yield return new WaitForSeconds(0.95f);
        if (target != null)
        {
            target.gameObject.SetActive(false);
            _shownFigures.Remove(target);
        }
        yield return new WaitForSeconds(1.4f);
        if (_flashlight != null) _flashlight.SetFlickerSource("scare_director", 0f);
        if (_hands != null) _hands.SetFearSource("scare_touch", 0f);
    }

    private IEnumerator FlickerFlashlight(float intensity, float seconds)
    {
        if (_flashlight == null) yield break;
        _flashlight.SetFlickerSource("scare_director", intensity);
        yield return new WaitForSeconds(seconds);
        _flashlight.SetFlickerSource("scare_director", 0f);
    }

    private IEnumerator Tremble(float intensity, float seconds)
    {
        if (_hands == null) yield break;
        string channel = "scare_tremble_" + (++_trembleSeq);
        _hands.SetFearSource(channel, intensity);
        _trembles.Add(channel);
        yield return new WaitForSeconds(seconds);
        _hands.SetFearSource(channel, 0f);
        _trembles.Remove(channel);
    }

    private void StartLightEffect(string groupId, float seconds, bool outOnly)
    {
        if (string.IsNullOrEmpty(groupId) || !_lightGroupMap.TryGetValue(groupId, out LightGroup group) || group.Lights == null)
        {
            Debug.LogWarning("[ScareDirector] Unknown light group: " + groupId);
            return;
        }
        if (_activeLightRoutines.TryGetValue(groupId, out Coroutine running) && running != null)
            StopCoroutine(running);
        _activeLightRoutines[groupId] = StartCoroutine(FlickerLights(groupId, group, seconds, outOnly));
    }

    private static void SetLightOut(Light l, bool extinguished)
    {
        if (l == null) return;
        OilLampFlicker fl = l.GetComponent<OilLampFlicker>();
        if (fl != null) fl.SetExtinguished(extinguished);
        else if (extinguished) l.intensity = 0f;
    }

    private void SetLightScale(Light l, float mul)
    {
        if (l == null) return;
        OilLampFlicker fl = l.GetComponent<OilLampFlicker>();
        if (fl != null) fl.SetScareMultiplier(mul);
        else l.intensity = GetOriginalIntensity(l) * mul;
    }

    private IEnumerator FlickerLights(string groupId, LightGroup group, float seconds, bool outOnly)
    {
        if (outOnly)
        {
            foreach (Light l in group.Lights)
            {
                if (l == null) continue;
                SetLightOut(l, true);
                if (seconds <= 0f)
                {
                    _permanentlyCutLights.Add(l);
                    _dimmedLights.Remove(l);
                }
                else if (!_permanentlyCutLights.Contains(l)) _dimmedLights.Add(l);
            }
            if (seconds <= 0f) { _activeLightRoutines.Remove(groupId); yield break; }
            yield return new WaitForSeconds(seconds);
        }
        else if (seconds > 0f && GameSettings.ReducedFlashing)
        {
            // No switching at all: a slow, shallow sag and recovery, in whole cycles so it ends at full.
            float length = Mathf.Max(seconds, CalmSagPeriod);
            float period = length / Mathf.Floor(length / CalmSagPeriod);
            for (float start = Time.time; Time.time - start < length;)
            {
                float sag = 0.5f - 0.5f * Mathf.Cos((Time.time - start) / period * 2f * Mathf.PI);
                ScaleGroup(group, 1f - CalmSagDepth * sag);
                yield return null;
            }
        }
        else
        {
            // Timed against the clock: waiting step by step would stretch the effect at low frame rates.
            float end = Time.time + seconds;
            float next = Time.time;
            while (Time.time < end)
            {
                if (Time.time >= next)
                {
                    ScaleGroup(group, UnityEngine.Random.value > 0.45f ? 1f : 0.15f);
                    next = Mathf.Max(next + StrobeStep, Time.time);
                }
                yield return null;
            }
        }
        for (int i = 0; i < group.Lights.Length; i++)
        {
            Light l = group.Lights[i];
            RestoreLight(l);
            if (l != null) _dimmedLights.Remove(l);
        }
        _activeLightRoutines.Remove(groupId);
    }

    private void ScaleGroup(LightGroup group, float mul)
    {
        for (int i = 0; i < group.Lights.Length; i++)
        {
            Light l = group.Lights[i];
            if (l == null || _permanentlyCutLights.Contains(l)) continue;
            SetLightScale(l, mul);
            _dimmedLights.Add(l);
        }
    }

    private void RestoreLight(Light l)
    {
        if (l == null || _permanentlyCutLights.Contains(l)) return;
        SetLightOut(l, false);
        SetLightScale(l, 1f);
    }

    private float GetOriginalIntensity(Light l)
    {
        if (_originalIntensities.TryGetValue(l, out float val)) return val;
        _originalIntensities[l] = l.intensity;
        return l.intensity;
    }

    private void DoorSlam(ScareAction a)
    {
        if (string.IsNullOrEmpty(a.AnchorId) || !_doorMap.TryGetValue(a.AnchorId, out Door door) || door == null)
        {
            Debug.LogWarning("[ScareDirector] Unknown door id: " + a.AnchorId);
            return;
        }
        // An open door brings its own slam. One that is shut already is hit from the other side.
        bool wasOpen = door.IsOpen;
        door.SlamShut();
        ProceduralSound extra = !wasOpen && a.Placeholder == ProceduralSound.None ? ProceduralSound.Thump : a.Placeholder;
        AudioClip clip = a.Clip != null ? a.Clip : GetPlaceholder(extra);
        if (clip != null) AudioRouting.PlayOneShotAt(clip, door.transform.position + Vector3.up, AudioRouting.Bus.Sfx, a.Volume);
    }

    private void StartCandleExtinguish(string anchorId, float seconds, float volume)
    {
        if (string.IsNullOrEmpty(anchorId)) return;
        if (_activeCandleRoutines.TryGetValue(anchorId, out Coroutine running) && running != null)
            StopCoroutine(running);
        _activeCandleRoutines[anchorId] = StartCoroutine(ExtinguishCandleRoutine(anchorId, seconds, volume));
    }

    private IEnumerator ExtinguishCandleRoutine(string anchorId, float seconds, float volume)
    {
        if (string.IsNullOrEmpty(anchorId) || !_anchorMap.TryGetValue(anchorId, out Transform target) || target == null)
        {
            Debug.LogWarning("[ScareDirector] Unknown candle anchor: " + anchorId);
            _activeCandleRoutines.Remove(anchorId);
            yield break;
        }

        OilLampFlicker flicker = target.GetComponentInChildren<OilLampFlicker>(true);
        Light light = target.GetComponentInChildren<Light>(true);
        Transform flame = target.Find("Flame");
        float savedIntensity = light != null ? GetOriginalIntensity(light) : 0f;

        if (flicker != null) flicker.SetExtinguished(true);
        else if (light != null) light.intensity = 0f;
        if (flame != null) flame.gameObject.SetActive(false);

        AudioClip puff = _candlePuffClip != null ? _candlePuffClip : GetPlaceholder(ProceduralSound.CloseBreath);
        if (puff != null && volume > 0.01f) AudioRouting.PlayOneShotAt(puff, target.position, AudioRouting.Bus.Sfx, volume * 0.72f);

        if (seconds <= 0f)
        {
            // Out for good: no flicker, temporary snuff or Stop() may light it again.
            if (light != null)
            {
                _permanentlyCutLights.Add(light);
                _dimmedLights.Remove(light);
            }
            _snuffedCandles.Remove(anchorId);
            _activeCandleRoutines.Remove(anchorId);
            yield break;
        }
        if (light == null || !_permanentlyCutLights.Contains(light))
            _snuffedCandles[anchorId] = new SnuffedCandle { Flicker = flicker, Light = light, Flame = flame, Intensity = savedIntensity };
        yield return new WaitForSeconds(seconds);

        if (_snuffedCandles.TryGetValue(anchorId, out SnuffedCandle candle))
        {
            Relight(candle);
            _snuffedCandles.Remove(anchorId);
        }
        _activeCandleRoutines.Remove(anchorId);
    }

    private static void Relight(SnuffedCandle c)
    {
        if (c.Flicker != null) c.Flicker.SetExtinguished(false);
        else if (c.Light != null) c.Light.intensity = c.Intensity;
        if (c.Flame != null) c.Flame.gameObject.SetActive(true);
    }

    private void ShiftProp(string anchorId, float distance, AudioClip clip, float volume)
    {
        if (string.IsNullOrEmpty(anchorId) || !_anchorMap.TryGetValue(anchorId, out Transform target) || target == null)
        {
            Debug.LogWarning("[ScareDirector] Unknown prop anchor: " + anchorId);
            return;
        }
        StartCoroutine(ShiftPropRoutine(target, distance, clip, volume));
    }

    private IEnumerator ShiftPropRoutine(Transform target, float distance, AudioClip clip, float volume)
    {
        if (!_propOriginalPos.ContainsKey(target))
            _propOriginalPos[target] = target.position;

        float move = Mathf.Clamp(distance > 0.01f ? distance : 0.35f, 0.12f, 0.45f);
        Vector3 dir = target.right;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.right;
        dir.Normalize();

        // Keep shifted props within 0.55m of their original placement so repeated ambient scares never push chairs through walls.
        Vector3 origin = _propOriginalPos[target];
        if (Vector3.Distance(target.position, origin) > 0.40f)
            dir = (origin - target.position).normalized;

        AudioClip scrape = clip != null ? clip : (_propScrapeClip != null ? _propScrapeClip : GetPlaceholder(ProceduralSound.Creak));
        if (scrape != null) AudioRouting.PlayOneShotAt(scrape, target.position, AudioRouting.Bus.Sfx, Mathf.Clamp01(volume));

        // Also move sibling *_Collider generated by ModelDecorBuilder so invisible colliders never stay behind!
        Transform siblingCol = target.parent != null ? target.parent.Find(target.name + "_Collider") : null;
        Vector3 colStartPos = siblingCol != null ? siblingCol.position : Vector3.zero;
        Vector3 delta = dir * move;

        Vector3 startPos = target.position;
        Vector3 endPos = startPos + delta;
        Quaternion startRot = target.rotation;
        Quaternion endRot = Quaternion.Euler(0f, 28f, 0f) * startRot;
        float dur = 0.38f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / dur);
            target.position = Vector3.Lerp(startPos, endPos, k);
            target.rotation = Quaternion.Slerp(startRot, endRot, k);
            if (siblingCol != null) siblingCol.position = Vector3.Lerp(colStartPos, colStartPos + delta, k);
            yield return null;
        }
        target.position = endPos;
        target.rotation = endRot;
        if (siblingCol != null) siblingCol.position = colStartPos + delta;
    }

    private IEnumerator DistantFootstepsRoutine(string anchorId, int stepCount, AudioClip overrideClip, float volume, float totalDuration)
    {
        if (string.IsNullOrEmpty(anchorId) || !_anchorMap.TryGetValue(anchorId, out Transform target) || target == null)
        {
            Debug.LogWarning("[ScareDirector] Unknown footsteps anchor: " + anchorId);
            yield break;
        }

        bool outdoors = anchorId.Contains("Door_Front") || anchorId.Contains("Window") || anchorId.Contains("Yard");
        AudioClip[] pool = outdoors ? _snowStepClips : _woodStepClips;
        float interval = totalDuration > 0.5f ? totalDuration / stepCount : 0.72f;
        interval = Mathf.Clamp(interval, 0.45f, 1.35f);

        for (int i = 0; i < stepCount; i++)
        {
            AudioClip clip = overrideClip;
            if (clip == null && pool != null && pool.Length > 0)
                clip = pool[i % pool.Length];
            if (clip == null) clip = GetPlaceholder(ProceduralSound.Thump);
            if (clip != null)
            {
                float stepVol = Mathf.Clamp01(volume * UnityEngine.Random.Range(0.75f, 1.0f));
                PlayAt(anchorId, clip, ProceduralSound.None, stepVol);
            }
            if (i < stepCount - 1) yield return new WaitForSeconds(interval);
        }
    }
}
