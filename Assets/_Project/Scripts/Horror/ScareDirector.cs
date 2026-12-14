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
    [Header("Optional scare clips (wood/snow footsteps, scrape)")]
    [SerializeField] private AudioClip[] _woodStepClips;
    [SerializeField] private AudioClip[] _snowStepClips;
    [SerializeField] private AudioClip _propScrapeClip;

    private readonly Dictionary<string, AudioSource> _sources = new Dictionary<string, AudioSource>();
    private readonly Dictionary<string, Transform> _anchorMap = new Dictionary<string, Transform>();
    private readonly Dictionary<string, Door> _doorMap = new Dictionary<string, Door>();
    private readonly Dictionary<string, LightGroup> _lightGroupMap = new Dictionary<string, LightGroup>();
    private readonly Dictionary<Light, float> _originalIntensities = new Dictionary<Light, float>();
    private readonly Dictionary<string, Coroutine> _activeLightRoutines = new Dictionary<string, Coroutine>();
    private readonly Dictionary<ProceduralSound, AudioClip> _clips = new Dictionary<ProceduralSound, AudioClip>();
    private readonly HashSet<string> _fired = new HashSet<string>();
    private List<ScareEventData> _events = new List<ScareEventData>();
    private int _jumpScareBudget;
    private float _time;
    private bool _running;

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
    }

    private void OnNightCompleted(NightData _) => Stop();

    /// <summary>Start a night: resets the clock and the fired-set and loads its events.</summary>
    public void Begin(NightData night)
    {
        _events = new List<ScareEventData>(night.Events);
        _jumpScareBudget = night.MaxJumpScares;
        _fired.Clear();
        _time = 0f;
        _running = true;
    }

    public void Stop() => _running = false;

    private void Update()
    {
        if (!_running) return;
        _time += Time.deltaTime;
        for (int i = 0; i < _events.Count; i++)
        {
            ScareEventData e = _events[i];
            if (e.Trigger == ScareTrigger.NightTime && _time >= e.TriggerTime) Fire(e);
        }
    }

    /// <summary>Called by ScareZone when the player enters.</summary>
    public void ZoneEntered(string zoneId)
    {
        if (!_running) return;
        for (int i = 0; i < _events.Count; i++)
            if (_events[i].Trigger == ScareTrigger.Zone && _events[i].ZoneId == zoneId) Fire(_events[i]);
    }

    /// <summary>Fire a Manual event by id (also usable from other systems).</summary>
    public void FireById(string id)
    {
        for (int i = 0; i < _events.Count; i++)
            if (_events[i].Id == id) Fire(_events[i]);
    }

    public void Fire(ScareEventData e)
    {
        if (e.Once && _fired.Contains(e.Id)) return;
        if (e.StoveCondition == StoveCondition.Lit && (_stove == null || !_stove.IsLit)) return;
        if (e.StoveCondition == StoveCondition.Out && _stove != null && _stove.IsLit) return;
        if (e.IsJumpScare)
        {
            if (_jumpScareBudget <= 0) return;
            _jumpScareBudget--;
        }
        _fired.Add(e.Id);
        EventFired?.Invoke(e);
        StartCoroutine(Run(e));
    }

    private IEnumerator Run(ScareEventData e)
    {
        for (int i = 0; i < e.Actions.Count; i++)
        {
            ScareAction a = e.Actions[i];
            if (a.Delay > 0f) yield return new WaitForSeconds(a.Delay);
            Execute(a);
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
                PlayAt(a.AnchorId, a.Clip != null ? a.Clip : ProceduralAudio.Knock(Mathf.Max(1, Mathf.RoundToInt(a.Intensity)), 0.42f), ProceduralSound.None, a.Volume);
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
                if (_hud != null) _hud.ShowSubtitle(a.Text, a.Duration, true);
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
                StartCoroutine(ExtinguishCandleRoutine(a.AnchorId, a.Duration, a.Volume));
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
        AudioSource src;
        if (!string.IsNullOrEmpty(anchorId) && _sources.TryGetValue(anchorId, out src)) src.PlayOneShot(clip, volume);
        else if (!string.IsNullOrEmpty(anchorId)) Debug.LogWarning("[ScareDirector] Unknown anchor id: " + anchorId);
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
        yield return new WaitForSeconds(seconds);
        target.gameObject.SetActive(false);
    }

    // Puts the figure on the floor behind the camera, facing the player.
    private bool PlaceBehind(Transform figure, float distance)
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector3 back = -cam.transform.forward; back.y = 0f;
        if (back.sqrMagnitude < 0.01f) return false;
        back.Normalize();
        Vector3 pos = cam.transform.position + back * distance;
        if (Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore)) pos.y = hit.point.y;
        else pos.y = cam.transform.position.y - 1.6f;
        figure.position = pos;
        Vector3 toPlayer = cam.transform.position - pos; toPlayer.y = 0f;
        figure.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
        return true;
    }

    private IEnumerator AppearBehind(string anchorId, float distance, float seconds)
    {
        if (string.IsNullOrEmpty(anchorId) || !_anchorMap.TryGetValue(anchorId, out Transform target) || target == null)
        {
            Debug.LogWarning("[ScareDirector] Unknown figure anchor: " + anchorId);
            yield break;
        }
        if (!PlaceBehind(target, distance)) yield break;
        target.gameObject.SetActive(true);
        if (_hands != null) _hands.SetFearSource("scare_behind", 0.6f);
        Camera cam = Camera.main;
        float t = 0f, seen = 0f;
        while (t < seconds && seen < 0.5f)
        {
            t += Time.deltaTime;
            Vector3 to = (target.position + Vector3.up * 1.4f - cam.transform.position).normalized;
            if (Vector3.Dot(cam.transform.forward, to) > 0.75f) seen += Time.deltaTime;   // it vanishes once the player turns and looks
            yield return null;
        }
        target.gameObject.SetActive(false);
        if (_hands != null) _hands.SetFearSource("scare_behind", 0f);
    }

    private IEnumerator TouchShoulder(string anchorId, float volume)
    {
        Transform target = null;
        if (!string.IsNullOrEmpty(anchorId)) _anchorMap.TryGetValue(anchorId, out target);
        if (target != null && PlaceBehind(target, 0.55f)) target.gameObject.SetActive(true);
        PlayAt(anchorId, null, ProceduralSound.Thump, volume);
        if (_hands != null) _hands.SetFearSource("scare_touch", 1f);
        if (_flashlight != null) _flashlight.FlickerIntensity = 1f;
        yield return new WaitForSeconds(0.45f);
        if (target != null) target.gameObject.SetActive(false);
        yield return new WaitForSeconds(1.6f);
        if (_flashlight != null) _flashlight.FlickerIntensity = 0f;
        if (_hands != null) _hands.SetFearSource("scare_touch", 0f);
    }

    private IEnumerator FlickerFlashlight(float intensity, float seconds)
    {
        if (_flashlight == null) yield break;
        _flashlight.FlickerIntensity = intensity;
        yield return new WaitForSeconds(seconds);
        _flashlight.FlickerIntensity = 0f;
    }

    private IEnumerator Tremble(float intensity, float seconds)
    {
        if (_hands == null) yield break;
        string channel = "scare_tremble_" + Time.frameCount;
        _hands.SetFearSource(channel, intensity);
        yield return new WaitForSeconds(seconds);
        _hands.SetFearSource(channel, 0f);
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

    private IEnumerator FlickerLights(string groupId, LightGroup group, float seconds, bool outOnly)
    {
        // Always read cached Awake intensities so overlapping LightsOut calls never store 0 as the baseline.
        if (outOnly)
        {
            foreach (Light l in group.Lights) if (l != null) l.intensity = 0f;
            if (seconds <= 0f) { _activeLightRoutines.Remove(groupId); yield break; }
            yield return new WaitForSeconds(seconds);
        }
        else
        {
            for (float t = 0f; t < seconds; t += 0.07f)
            {
                bool on = UnityEngine.Random.value > 0.45f;
                for (int i = 0; i < group.Lights.Length; i++)
                {
                    Light l = group.Lights[i];
                    if (l != null) l.intensity = on ? GetOriginalIntensity(l) : 0f;
                }
                yield return new WaitForSeconds(0.07f);
            }
        }
        for (int i = 0; i < group.Lights.Length; i++)
        {
            Light l = group.Lights[i];
            if (l != null) l.intensity = GetOriginalIntensity(l);
        }
        _activeLightRoutines.Remove(groupId);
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
        door.SetOpen(false);
        AudioClip clip = a.Clip != null ? a.Clip : GetPlaceholder(a.Placeholder == ProceduralSound.None ? ProceduralSound.Thump : a.Placeholder);
        if (clip != null) AudioRouting.PlayOneShotAt(clip, door.transform.position + Vector3.up, AudioRouting.Bus.Sfx, a.Volume);
    }

    private IEnumerator ExtinguishCandleRoutine(string anchorId, float seconds, float volume)
    {
        if (string.IsNullOrEmpty(anchorId) || !_anchorMap.TryGetValue(anchorId, out Transform target) || target == null)
        {
            Debug.LogWarning("[ScareDirector] Unknown candle anchor: " + anchorId);
            yield break;
        }

        OilLampFlicker flicker = target.GetComponentInChildren<OilLampFlicker>(true);
        Light light = target.GetComponentInChildren<Light>(true);
        Transform flame = target.Find("Flame");
        float savedIntensity = light != null ? GetOriginalIntensity(light) : 0f;

        if (flicker != null) flicker.SetExtinguished(true);
        else if (light != null) light.intensity = 0f;
        if (flame != null) flame.gameObject.SetActive(false);

        AudioClip puff = GetPlaceholder(ProceduralSound.Creak);
        if (puff != null && volume > 0.01f) AudioRouting.PlayOneShotAt(puff, target.position, AudioRouting.Bus.Sfx, volume * 0.45f);

        if (seconds <= 0f) yield break;
        yield return new WaitForSeconds(seconds);

        if (flicker != null) flicker.SetExtinguished(false);
        else if (light != null) light.intensity = savedIntensity;
        if (flame != null) flame.gameObject.SetActive(true);
    }

    private void ShiftProp(string anchorId, float distance, AudioClip clip, float volume)
    {
        if (string.IsNullOrEmpty(anchorId) || !_anchorMap.TryGetValue(anchorId, out Transform target) || target == null)
        {
            Debug.LogWarning("[ScareDirector] Unknown prop anchor: " + anchorId);
            return;
        }

        float move = Mathf.Clamp(distance > 0.01f ? distance : 0.35f, 0.12f, 0.75f);
        Vector3 dir = target.right;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.right;
        dir.Normalize();

        // Keep the prop grounded on the same Y while subtly shifting and turning it toward the room.
        target.position += dir * move;
        target.Rotate(0f, 34f, 0f, Space.World);

        AudioClip scrape = clip != null ? clip : (_propScrapeClip != null ? _propScrapeClip : GetPlaceholder(ProceduralSound.Creak));
        if (scrape != null) AudioRouting.PlayOneShotAt(scrape, target.position, AudioRouting.Bus.Sfx, Mathf.Clamp01(volume));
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
