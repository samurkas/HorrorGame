using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

/// <summary>
/// The child in the cellar (fourth rule: do not speak to the child). It asks from the dark, with bare feet and a
/// far music box instead of a voice: its lines are subtitles only. While it speaks it stands there, quite still, and
/// is gone once looked at for a while or walked up to; its last line comes from right behind the player. It never
/// stays in the beam of the torch: while it asks, its feet run unseen to another corner. Its breath can be seen. Until
/// the player answers, loose stones bury the lockbox. It keeps asking from another corner every 20-30 seconds and a
/// quiet answer prompt stays under the crosshair while the player is down there, so nobody can get stuck.
/// </summary>
public class CellarChild : MonoBehaviour
{
    public const string TalkedFlag = "talked_to_child";
    private const string AskedFlag = "child_asked";
    private const float ChildHeight = 1.15f;
    private const float AnswerSilence = 2f;
    private const float BeamPatience = 1.1f;    // seconds it bears the torch
    private const float BeamHalfAngle = 24f;
    private const int RunsPerQuestion = 2;

    /// <summary>True while its figure stands in the cellar. Encounters share that figure and wait.</summary>
    public static bool IsPresent { get; private set; }

    /// <summary>True from the player's answer until the child has said its last line: nothing else should start now.</summary>
    public static bool IsTalking { get; private set; }

    /// <summary>Raised the moment the player answers the child.</summary>
    public static event Action Answered;

    /// <summary>Raised when the last stone is down and the lockbox is free.</summary>
    public static event Action StonesFell;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        Answered = null;
        StonesFell = null;
        IsPresent = false;
        IsTalking = false;
    }

    /// <summary>The box under the stones, or null.</summary>
    public Transform Lockbox => _lockbox != null ? _lockbox.transform : null;

    /// <summary>The thing is one of the stones that still bury the box.</summary>
    public bool Buries(Transform thing)
    {
        if (_done || _answering || thing == null || _stones == null) return false;
        for (int i = 0; i < _stones.Length; i++)
            if (_stones[i] != null && thing.IsChildOf(_stones[i])) return true;
        return false;
    }

    [Header("Scene")]
    [SerializeField] private Transform[] _corners;            // where the lines come from
    [SerializeField] private Transform[] _stones;             // heaped in front of the lockbox
    [SerializeField] private Vector3[] _stoneRestPositions;   // local, one per stone: where each ends up on the floor
    [SerializeField] private GameObject _lockbox;

    [Header("Prompt")]
    [SerializeField] private Transform _hudRoot;
    [SerializeField] private TMP_FontAsset _font;

    [Header("Sounds (none of them speech)")]
    [SerializeField] private AudioClip[] _childRunWood;
    [SerializeField] private AudioClip[] _childHum;

    private Transform _player;
    private PlayerInputReader _input;
    private HudMessages _hud;
    private DoorVoiceSystem _doorVoice;
    private PhoneSystem _phone;
    private AmbientAudio _ambient;
    private GameObject _prompt;
    private TMP_Text _promptLabel;
    private RectTransform _promptPlate;
    private int _corner = -1;
    private float _nextAskAt;
    private float _nextLabelAt;
    private bool _inCellar;
    private bool _hasAsked;
    private bool _answering;
    private bool _done;
    private readonly EncounterContext _ctx = new EncounterContext();
    private Transform _figure;
    private Coroutine _standing;
    private ChildBreath _breath;

    private void Start()
    {
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) _player = fpc.transform;
        _input = FindAnyObjectByType<PlayerInputReader>();
        _hud = FindAnyObjectByType<HudMessages>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _ambient = FindAnyObjectByType<AmbientAudio>();
        _ctx.Player = _player;
        _ctx.Input = _input;
        _ctx.Flashlight = FindAnyObjectByType<Flashlight>();
        _ctx.Actors = FindAnyObjectByType<EncounterActors>();
        IsPresent = false;

        if (GameFlags.Has(TalkedFlag))
        {
            _done = true;
            DisableStoneColliders();
            for (int i = 0; i < StoneCount; i++)
                if (_stones[i] != null) PoseStone(i, 1f, _stones[i].localPosition, RestRotation(i));
            return;
        }

        SetLockboxReachable(false);
        BuildPrompt();
        _breath = new ChildBreath(transform);
        if (_input != null) _input.AnswerPressed += OnAnswer;
    }

    private void OnDisable()
    {
        Leave();
        IsTalking = false;
    }

    private void OnDestroy()
    {
        if (_input != null) _input.AnswerPressed -= OnAnswer;
        if (_prompt != null) Destroy(_prompt);
        _breath?.Dispose();
    }

    private void Update()
    {
        if (_done || _player == null) return;

        bool inCellar = NightEvents.IsRunning && HouseMap.RoomAt(_player.position) == HouseRoom.Cellar;
        if (inCellar && !_inCellar) _nextAskAt = Mathf.Max(_nextAskAt, Time.time + 2.5f);
        if (!inCellar && IsPresent) Leave();
        _inCellar = inCellar;

        bool free = _input == null || _input.GameplayEnabled;
        bool busy = (_doorVoice != null && _doorVoice.EncounterActive)
            || (_phone != null && _phone.State == PhoneState.Talking);

        if (inCellar && free && !busy && !_answering && Time.time >= _nextAskAt) Ask();

        ShowPrompt(inCellar && free && _hasAsked && !_answering && !(_doorVoice != null && _doorVoice.EncounterActive));
    }

    private void Ask()
    {
        _hasAsked = true;
        _nextAskAt = Time.time + Random.Range(20f, 30f);
        GameFlags.Set(AskedFlag);
        Vector3 corner = NextCorner();
        Say("#voice.CHILD_01", corner);
        Stand(corner, 9f, 2.3f, RunsPerQuestion);
    }

    private void OnAnswer()
    {
        if (_done || _answering || !_hasAsked || !_inCellar) return;
        if (_doorVoice != null && _doorVoice.EncounterActive) return;   // that answer belongs to the door
        _answering = true;
        IsTalking = true;
        ShowPrompt(false);
        StartCoroutine(AnswerRoutine());
        Answered?.Invoke();
    }

    private IEnumerator AnswerRoutine()
    {
        // Deniz has answered. Nothing comes back for a while.
        if (_hud != null) _hud.ClearSubtitle();
        if (_ambient != null) _ambient.DuckForScare(AnswerSilence);
        yield return new WaitForSeconds(AnswerSilence);
        yield return WaitForCellar();

        Vector3 corner = NextCorner();
        float seconds = Say("#voice.CHILD_02", corner);
        Stand(corner, seconds, 1.6f);
        yield return new WaitForSeconds(seconds + 0.6f);
        yield return WaitForCellar();

        // The last one comes from right behind them.
        if (_ctx.Cam == null) _ctx.Cam = Camera.main;
        bool behind = _ctx.TryBehind(1.35f, out Vector3 spot, 35f);
        if (!behind) spot = NextCorner();
        seconds = Say("#voice.CHILD_03", behind ? spot + Vector3.up * ChildHeight : spot);
        Stand(spot, seconds, behind ? 0.6f : 1.6f);
        yield return new WaitForSeconds(seconds + 0.2f);
        Leave();

        _done = true;
        IsTalking = false;
        GameFlags.Set(TalkedFlag);
        yield return FallRoutine();
        SetLockboxReachable(true);
        StonesFell?.Invoke();
    }

    // It does not call after somebody who has run upstairs, and the rest of the night does not wait for them either.
    private IEnumerator WaitForCellar()
    {
        if (_inCellar) yield break;
        IsTalking = false;
        while (!_inCellar) yield return null;
        IsTalking = true;
    }

    /// <summary>Shows the line as a subtitle, with footsteps and the music box from its corner. Returns its duration.</summary>
    private float Say(string key, Vector3 from)
    {
        string line = Loc.T(key);
        float seconds = Mathf.Clamp(1.8f + line.Length * 0.06f, 2.5f, 5f);
        if (_hud != null) _hud.ShowVoiceSubtitle(Loc.T("#speaker.child") + ": " + line, seconds, null, false);
        PlayRandom(_childRunWood, from, 0.9f);
        PlayRandom(_childHum, from, 0.45f);
        return seconds;
    }

    private Vector3 NextCorner()
    {
        if (_corners == null || _corners.Length == 0) return transform.position;
        if (_ctx.Cam == null) _ctx.Cam = Camera.main;
        int next = Random.Range(0, _corners.Length);
        // Rather one the player is not looking at, so that it is simply there when they turn.
        for (int i = 0; i < _corners.Length; i++, next = (next + 1) % _corners.Length)
            if (next != _corner && _corners[next] != null && !_ctx.CanSee(_corners[next].position)) break;
        if (next == _corner) next = (next + 1) % _corners.Length;
        _corner = next;
        return _corners[next] != null ? _corners[next].position : transform.position;
    }

    private static void PlayRandom(AudioClip[] clips, Vector3 at, float volume)
    {
        if (clips == null || clips.Length == 0) return;
        AudioRouting.PlayOneShotAt(clips[Random.Range(0, clips.Length)], at, AudioRouting.Bus.Sfx, volume, 1.2f, 16f);
    }

    // ---------- Figure ----------

    private void Stand(Vector3 near, float seconds, float keepAway, int runs = 0)
    {
        Leave();
        if (_ctx.Actors == null || !_ctx.Actors.Has(EncounterActorId.Child)) return;
        if (EncounterDirector.Busy || HuntDirector.IsHunting) return;   // the line alone has to do
        if (_ctx.Cam == null) _ctx.Cam = Camera.main;
        _standing = StartCoroutine(StandRoutine(near, seconds, keepAway, runs));
    }

    private IEnumerator StandRoutine(Vector3 near, float seconds, float keepAway, int runs)
    {
        IsPresent = true;
        Vector3 floor = FreeFloor(near);
        float until = Time.time + seconds;
        while (true)
        {
            bool watched = _ctx.CanSee(floor + Vector3.up * ChildHeight) || _ctx.CanSee(floor + Vector3.up * 0.5f);
            if (watched)
            {
                _ctx.BeginDip(0.3f);
                yield return new WaitForSeconds(0.15f);
            }
            _figure = _ctx.Actors.Show(EncounterActorId.Child, floor, _player.position - floor);
            _ctx.Actors.SetAnimationSpeed(EncounterActorId.Child, 0f);
            if (watched)
            {
                yield return new WaitForSeconds(0.15f);
                _ctx.EndDip();
            }

            float lit = 0f;
            while (Time.time < until && lit < BeamPatience && Flat(_player.position - floor) > keepAway)
            {
                lit = InBeam(floor) ? lit + Time.deltaTime : 0f;
                _breath?.Tick(_figure, Time.deltaTime);
                yield return null;
            }
            if (lit < BeamPatience) break;   // its time is up, or walked up to

            // Gone out of the light.
            yield return _ctx.VanishUnseen(() => _ctx.InSight(_figure, ChildHeight), HideFigure, 0f, 0.3f);
            if (runs-- <= 0)
            {
                _standing = null;
                IsPresent = false;
                yield break;
            }

            // Bare feet cross the floor and it stands somewhere else.
            Vector3 next = NextCorner();
            PlayRandom(_childRunWood, Vector3.Lerp(floor, next, 0.5f), 0.85f);
            float arrives = Time.time + 0.9f;
            while (Time.time < arrives) yield return null;
            floor = FreeFloor(next);
            until = Mathf.Max(until, Time.time + 4f);
        }

        yield return _ctx.VanishUnseen(() => _ctx.InSight(_figure, ChildHeight), HideFigure, 0.7f, 0.3f);
        _standing = null;
        IsPresent = false;
    }

    private bool InBeam(Vector3 floor)
    {
        if (_ctx.Flashlight == null || !_ctx.Flashlight.IsOn) return false;
        Vector3 chest = floor + Vector3.up * (ChildHeight * 0.65f);
        return _ctx.AngleTo(chest) < BeamHalfAngle
            && (_ctx.CanSee(chest) || _ctx.CanSee(floor + Vector3.up * (ChildHeight * 0.9f)));
    }

    private void Leave()
    {
        if (_standing != null) StopCoroutine(_standing);
        _standing = null;
        if (!IsPresent) return;
        _ctx.EndDip();
        HideFigure();
        IsPresent = false;
    }

    private void HideFigure()
    {
        _breath?.Clear();
        if (_figure == null) return;
        _figure = null;
        _ctx.Actors.SetAnimationSpeed(EncounterActorId.Child, 1f);
        _ctx.Actors.Hide(EncounterActorId.Child);
    }

    // The corners sit close to the walls: step inward until a child fits.
    private Vector3 FreeFloor(Vector3 near)
    {
        Vector3 centre = HouseMap.Centre(HouseRoom.Cellar);
        near.y = centre.y = HouseMap.FloorY(HouseRoom.Cellar);
        for (int i = 0; i < 6; i++)
        {
            Vector3 p = Vector3.MoveTowards(near, centre, i * 0.25f);
            if (_ctx.Fits(p, 0.2f, ChildHeight)) return p;
        }
        return near;
    }

    private static float Flat(Vector3 v)
    {
        v.y = 0f;
        return v.magnitude;
    }

    // ---------- Stones ----------

    private int StoneCount => _stones != null && _stoneRestPositions != null
        ? Mathf.Min(_stones.Length, _stoneRestPositions.Length) : 0;

    private static readonly float[] WaveStarts = { 0f, 0.75f, 1.7f };

    // Three uneven waves, the highest stones first, about two and a half seconds in all. Each lands on its own.
    private IEnumerator FallRoutine()
    {
        DisableStoneColliders();
        int count = StoneCount;
        List<int> order = new List<int>(count);
        for (int i = 0; i < count; i++)
            if (_stones[i] != null) order.Add(i);
        order.Sort((a, b) => _stones[b].localPosition.y.CompareTo(_stones[a].localPosition.y));

        Vector3[] from = new Vector3[count];
        Quaternion[] turn = new Quaternion[count];
        float[] start = new float[count];
        float[] length = new float[count];
        bool[] landed = new bool[count];
        int firstWave = Mathf.CeilToInt(order.Count * 0.25f);
        int secondWave = firstWave + Mathf.CeilToInt(order.Count * 0.45f);
        for (int n = 0; n < order.Count; n++)
        {
            int i = order[n];
            from[i] = _stones[i].localPosition;
            turn[i] = _stones[i].localRotation;
            float wave = WaveStarts[n < firstWave ? 0 : n < secondWave ? 1 : 2];
            start[i] = wave + Random.Range(0f, 0.22f);
            length[i] = Random.Range(0.42f, 0.62f);
        }

        ParticleSystem dust = CreateDust();
        int falling = order.Count, wavesHeard = 0;
        for (float t = 0f; falling > 0; t += Time.deltaTime)
        {
            if (wavesHeard < WaveStarts.Length && t >= WaveStarts[wavesHeard] + 0.3f)
            {
                wavesHeard++;
                FoleyBank.Play(Foley.StonesFall, transform.position, 0.4f + 0.2f * wavesHeard, ProceduralAudio.Thump(), 18f);
            }
            for (int n = 0; n < order.Count; n++)
            {
                int i = order[n];
                if (landed[i] || t < start[i]) continue;
                float k = Mathf.Clamp01((t - start[i]) / length[i]);
                PoseStone(i, k, from[i], turn[i]);
                if (k < 1f) continue;
                landed[i] = true;
                falling--;
                Land(n, _stones[i].position, dust);
            }
            yield return null;
        }
    }

    private static void Land(int n, Vector3 at, ParticleSystem dust)
    {
        if (n % 4 == 0) AudioRouting.PlayOneShotAt(ProceduralAudio.Thump(), at, AudioRouting.Bus.Sfx, Random.Range(0.3f, 0.5f), 1.2f, 16f);
        if (dust == null) return;
        dust.transform.position = at;
        dust.Emit(7);
    }

    private ParticleSystem CreateDust()
    {
        Material material = RuntimeParticleMaterial.CreateSoftAlpha(new Color(0.27f, 0.25f, 0.22f, 0.4f));
        if (material == null) return null;

        GameObject go = new GameObject("StoneDust");
        go.transform.SetParent(transform, false);
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);   // the cone opens upwards
        ParticleSystem dust = go.AddComponent<ParticleSystem>();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = dust.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.35f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
        main.maxParticles = 160;

        ParticleSystem.EmissionModule emission = dust.emission;
        emission.enabled = false;   // only the bursts asked for where a stone lands

        ParticleSystem.ShapeModule shape = dust.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 70f;
        shape.radius = 0.12f;

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule fade = dust.colorOverLifetime;
        fade.enabled = true;
        fade.color = gradient;

        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        dust.Play();
        Destroy(go, 8f);
        Destroy(material, 8f);
        return dust;
    }

    private static Quaternion RestRotation(int i) =>
        Quaternion.Euler((i * 37) % 30 - 15f, (i * 71) % 90 - 45f, (i * 53) % 30 - 15f);

    private void PoseStone(int i, float t, Vector3 from, Quaternion turn)
    {
        Vector3 end = _stoneRestPositions[i];
        Vector3 p = Vector3.Lerp(from, end, t);
        p.y = Mathf.Lerp(from.y, end.y, t * t);
        _stones[i].localPosition = p;
        _stones[i].localRotation = Quaternion.Slerp(turn, RestRotation(i), t);
    }

    private void DisableStoneColliders()
    {
        if (_stones == null) return;
        for (int i = 0; i < _stones.Length; i++)
        {
            if (_stones[i] == null) continue;
            foreach (Collider c in _stones[i].GetComponentsInChildren<Collider>()) c.enabled = false;
        }
    }

    private void SetLockboxReachable(bool reachable)
    {
        if (_lockbox == null) return;
        foreach (Collider c in _lockbox.GetComponentsInChildren<Collider>(true)) c.enabled = reachable;
    }

    // ---------- Prompt ----------

    // Looks like the crosshair prompt, but has its own line: it has to be there wherever the player is looking.
    private void BuildPrompt()
    {
        Transform hud = _hudRoot;
        if (hud == null)
        {
            GameObject found = GameObject.Find("HUD");
            if (found != null) hud = found.transform;
        }
        if (hud == null) return;
        Canvas canvas = hud.GetComponentInParent<Canvas>();
        if (canvas != null && canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();

        _prompt = new GameObject("CellarAnswerPrompt", typeof(RectTransform), typeof(Image), typeof(Button));
        _prompt.transform.SetParent(hud, false);
        RectTransform rt = (RectTransform)_prompt.transform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, -104f);
        rt.sizeDelta = new Vector2(420f, 64f);
        _prompt.GetComponent<Image>().color = Color.clear;   // unseen: only the touch target (there is no other answer button down here)

        Button button = _prompt.GetComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(OnAnswer);

        // The same dark plate as behind the crosshair prompt; cut to the words when they are set.
        _promptPlate = (RectTransform)new GameObject("Plate", typeof(RectTransform), typeof(Image)).transform;
        _promptPlate.SetParent(_prompt.transform, false);
        Image plate = _promptPlate.GetComponent<Image>();
        plate.color = new Color(0.02f, 0.02f, 0.03f, 0.72f);
        plate.raycastTarget = false;

        GameObject text = new GameObject("Label", typeof(RectTransform));
        text.transform.SetParent(_prompt.transform, false);
        TextMeshProUGUI label = text.AddComponent<TextMeshProUGUI>();
        if (_font != null) label.font = _font;
        label.fontSize = 28f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(1f, 1f, 1f, 0.85f);
        label.raycastTarget = false;
        RectTransform lrt = label.rectTransform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = Vector2.zero;
        lrt.offsetMax = Vector2.zero;
        _promptLabel = label;
        _prompt.SetActive(false);
    }

    private void ShowPrompt(bool show)
    {
        if (_prompt == null) return;
        if (_prompt.activeSelf != show)
        {
            _prompt.SetActive(show);
            _nextLabelAt = 0f;
            if (show) PlaceUnderFade();
        }
        if (!show || Time.unscaledTime < _nextLabelAt) return;
        _nextLabelAt = Time.unscaledTime + 0.5f;   // follows device and language changes
        InputDeviceKind device = _input != null ? _input.ActiveDevice : InputDeviceKind.KeyboardMouse;
        string text = Loc.T(Loc.ForDevice("#prompt.answer_child", device));
        int close = text.IndexOf(']');
        if (text.StartsWith("[") && close > 0)
            text = "<color=#E6B86A>" + text.Substring(0, close + 1) + "</color>" + text.Substring(close + 1);
        if (_promptLabel.text == text) return;
        _promptLabel.text = text;
        _promptPlate.sizeDelta = _promptLabel.GetPreferredValues(text, 420f, 2000f) + new Vector2(32f, 12f);
    }

    // Above everything on the HUD (including the touch look pad) but still under the screen fade.
    private void PlaceUnderFade()
    {
        Transform parent = _prompt.transform.parent;
        Transform fade = parent.Find("Fade");
        if (fade == null) { _prompt.transform.SetAsLastSibling(); return; }
        int index = fade.GetSiblingIndex();
        if (_prompt.transform.GetSiblingIndex() < index) index--;
        _prompt.transform.SetSiblingIndex(index);
    }
}

/// <summary>
/// The child's breath, which can be seen: a small pale cloud from its mouth every three or four seconds. One particle
/// system, built on first use and reused. (The player's own breath is never seen: see BreathVapor.)
/// </summary>
public sealed class ChildBreath
{
    private const float ExhaleSeconds = 0.7f;
    private const float PerSecond = 26f;

    private readonly Transform _host;
    private ParticleSystem _cloud;
    private Material _material;
    private Transform _figure;
    private Transform _head;
    private float _nextAt = -1f;
    private float _exhaleLeft;
    private float _owed;

    public ChildBreath(Transform host) => _host = host;

    /// <summary>Where the mouth of the last figure given to <see cref="Tick"/> is.</summary>
    public Vector3 Mouth
    {
        get
        {
            if (_figure == null) return _host.position;
            Vector3 face = _figure.forward * 0.11f;
            return _head != null ? _head.position + face + Vector3.up * 0.05f : _figure.position + face + Vector3.up * 0.95f;
        }
    }

    /// <summary>Call every frame the child stands there. True on the frame a new breath leaves it.</summary>
    public bool Tick(Transform figure, float deltaTime)
    {
        if (figure == null) return false;
        if (figure != _figure)
        {
            _figure = figure;
            _head = null;
            foreach (Transform part in figure.GetComponentsInChildren<Transform>(true))
                if (part.name == "Head") { _head = part; break; }
        }

        bool started = false;
        if (_nextAt < 0f) _nextAt = Time.time + 0.5f;
        else if (Time.time >= _nextAt)
        {
            _nextAt = Time.time + Random.Range(3f, 4f);
            _exhaleLeft = ExhaleSeconds;
            started = true;
        }
        if (_exhaleLeft <= 0f) return started;
        _exhaleLeft -= deltaTime;
        if (_cloud == null && !Build()) return started;

        _cloud.transform.SetPositionAndRotation(Mouth, Quaternion.LookRotation(figure.forward + Vector3.down * 0.15f));
        _owed += PerSecond * deltaTime;
        int count = (int)_owed;
        if (count > 0)
        {
            _owed -= count;
            _cloud.Emit(count);
        }
        return started;
    }

    /// <summary>Takes the cloud away with the child.</summary>
    public void Clear()
    {
        _nextAt = -1f;
        _exhaleLeft = 0f;
        if (_cloud != null) _cloud.Clear();
    }

    public void Dispose()
    {
        if (_cloud != null) UnityEngine.Object.Destroy(_cloud.gameObject);
        if (_material != null) UnityEngine.Object.Destroy(_material);
        _cloud = null;
        _material = null;
    }

    private bool Build()
    {
        _material = RuntimeParticleMaterial.CreateSoftAlpha(new Color(0.55f, 0.6f, 0.68f, 0.22f));
        if (_material == null) return false;

        GameObject go = new GameObject("ChildBreath");
        go.transform.SetParent(_host, false);
        _cloud = go.AddComponent<ParticleSystem>();
        _cloud.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = _cloud.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;   // behind the player only the hand mirror sees it
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.16f);
        main.gravityModifier = -0.008f;
        main.maxParticles = 80;

        ParticleSystem.EmissionModule emission = _cloud.emission;
        emission.enabled = false;   // only what Tick asks for

        ParticleSystem.ShapeModule shape = _cloud.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 14f;
        shape.radius = 0.012f;

        ParticleSystem.SizeOverLifetimeModule grow = _cloud.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.35f, 1f, 1f));

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule fade = _cloud.colorOverLifetime;
        fade.enabled = true;
        fade.color = gradient;

        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = _material;
        _cloud.Play();
        return true;
    }
}
