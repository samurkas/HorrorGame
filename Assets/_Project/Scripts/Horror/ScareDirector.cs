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

    private readonly Dictionary<string, AudioSource> _sources = new Dictionary<string, AudioSource>();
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
        foreach (SceneAnchor a in _anchors)
        {
            if (a.Target == null || string.IsNullOrEmpty(a.Id)) continue;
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
                StartCoroutine(FlickerLights(a.AnchorId, a.Duration, false));
                break;
            case ScareActionType.LightsOut:
                StartCoroutine(FlickerLights(a.AnchorId, a.Duration, true));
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
                DoorRef d = _doors.Find(x => x.Id == a.AnchorId);
                if (d != null && d.Door != null) d.Door.SetOpen(true);
                else Debug.LogWarning("[ScareDirector] Unknown door id: " + a.AnchorId);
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
        SceneAnchor a = _anchors.Find(x => x.Id == anchorId);
        if (a == null || a.Target == null) { Debug.LogWarning("[ScareDirector] Unknown apparition anchor: " + anchorId); yield break; }
        a.Target.gameObject.SetActive(true);
        yield return new WaitForSeconds(seconds);
        a.Target.gameObject.SetActive(false);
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
        SceneAnchor a = _anchors.Find(x => x.Id == anchorId);
        if (a == null || a.Target == null) { Debug.LogWarning("[ScareDirector] Unknown figure anchor: " + anchorId); yield break; }
        if (!PlaceBehind(a.Target, distance)) yield break;
        a.Target.gameObject.SetActive(true);
        if (_hands != null) _hands.FearTremble = Mathf.Max(_hands.FearTremble, 0.6f);
        Camera cam = Camera.main;
        float t = 0f, seen = 0f;
        while (t < seconds && seen < 0.5f)
        {
            t += Time.deltaTime;
            Vector3 to = (a.Target.position + Vector3.up * 1.4f - cam.transform.position).normalized;
            if (Vector3.Dot(cam.transform.forward, to) > 0.75f) seen += Time.deltaTime;   // it vanishes once the player turns and looks
            yield return null;
        }
        a.Target.gameObject.SetActive(false);
        if (_hands != null) _hands.FearTremble = 0f;
    }

    private IEnumerator TouchShoulder(string anchorId, float volume)
    {
        SceneAnchor a = _anchors.Find(x => x.Id == anchorId);
        if (a != null && a.Target != null && PlaceBehind(a.Target, 0.55f)) a.Target.gameObject.SetActive(true);
        PlayAt(anchorId, null, ProceduralSound.Thump, volume);
        if (_hands != null) _hands.FearTremble = 1f;
        if (_flashlight != null) _flashlight.FlickerIntensity = 1f;
        yield return new WaitForSeconds(0.45f);
        if (a != null && a.Target != null) a.Target.gameObject.SetActive(false);
        yield return new WaitForSeconds(1.6f);
        if (_flashlight != null) _flashlight.FlickerIntensity = 0f;
        if (_hands != null) _hands.FearTremble = 0f;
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
        _hands.FearTremble = Mathf.Max(_hands.FearTremble, intensity);
        yield return new WaitForSeconds(seconds);
        _hands.FearTremble = 0f;
    }

    private IEnumerator FlickerLights(string groupId, float seconds, bool outOnly)
    {
        LightGroup group = _lightGroups.Find(g => g.Id == groupId);
        if (group == null || group.Lights == null) { Debug.LogWarning("[ScareDirector] Unknown light group: " + groupId); yield break; }

        float[] original = new float[group.Lights.Length];
        for (int i = 0; i < original.Length; i++) original[i] = group.Lights[i] != null ? group.Lights[i].intensity : 0f;

        if (outOnly)
        {
            foreach (Light l in group.Lights) if (l != null) l.intensity = 0f;
            if (seconds <= 0f) yield break;
            yield return new WaitForSeconds(seconds);
        }
        else
        {
            for (float t = 0f; t < seconds; t += 0.07f)
            {
                bool on = UnityEngine.Random.value > 0.45f;
                for (int i = 0; i < original.Length; i++) if (group.Lights[i] != null) group.Lights[i].intensity = on ? original[i] : 0f;
                yield return new WaitForSeconds(0.07f);
            }
        }
        for (int i = 0; i < original.Length; i++) if (group.Lights[i] != null) group.Lights[i].intensity = original[i];
    }

    private void DoorSlam(ScareAction a)
    {
        DoorRef d = _doors.Find(x => x.Id == a.AnchorId);
        if (d == null || d.Door == null) { Debug.LogWarning("[ScareDirector] Unknown door id: " + a.AnchorId); return; }
        d.Door.SetOpen(false);
        AudioClip clip = a.Clip != null ? a.Clip : GetPlaceholder(a.Placeholder == ProceduralSound.None ? ProceduralSound.Thump : a.Placeholder);
        if (clip != null) AudioSource.PlayClipAtPoint(clip, d.Door.transform.position + Vector3.up, a.Volume);
    }
}
