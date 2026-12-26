#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

/// <summary>
/// Development only, never in a release build. Plays the game by itself through a virtual gamepad, following a plain
/// text plan (see PlayBot.Plan.cs), and writes a log and screenshots. It walks, looks and presses buttons like a player
/// and calls no game code to get past anything, so what it cannot reach, aim at or finish, a player cannot either.
/// Started by the editor menu (Zemheri / Debug / Play Bot) or by "-playbot plan.txt" on a development build.
/// </summary>
[NoAutoStaticsCleanup]
[DefaultExecutionOrder(-1000)]
public partial class PlayBot : MonoBehaviour
{
    /// <summary>The editor menu leaves the plan's path here; it is read once and deleted.</summary>
    public const string RequestFile = "Logs/Bot/request.txt";
    /// <summary>The bot leaves the folder of its last run here.</summary>
    public const string LastRunFile = "Logs/Bot/last.txt";

    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const float EyeHeight = 1.58f;
    private const float LookSpeed = 140f;   // PlayerInputReader's degrees per second at full stick
    private static readonly string[] WatchedHud = { "Subtitle", "ObjectiveHud", "CardTitle", "CardBody" };
    private static readonly float[] ColdStages = { 0.15f, 0.38f, 0.6f, 0.82f };   // matches ColdUI.Steps

    private string _folder;
    private StreamWriter _log;
    private float _startedAt;
    private int _shots;
    private int _fails;

    // The virtual pad
    private Gamepad _pad;
    private Vector2 _leftStick;
    private Vector2 _rightStick;
    private uint _buttons;
    private InputSettings.BackgroundBehavior _oldBackground;
#if UNITY_EDITOR
    private InputSettings.EditorInputBehaviorInPlayMode _oldEditorInput;
#endif

    // The game
    private FirstPersonController _fpc;
    private CharacterController _body;
    private Transform _eye;
    private PlayerInputReader _input;
    private PlayerInteractor _interactor;
    private Inventory _inventory;
    private PhoneSystem _phone;
    private CassettePlayer _tapes;
    private ColdSystem _cold;
    private Stove _stove;
    private EncounterDirector _encounters;
    private HudMessages _hud;
    private readonly Dictionary<string, TMP_Text> _texts = new Dictionary<string, TMP_Text>();
    private readonly Dictionary<string, string> _lastTexts = new Dictionary<string, string>();

    // Frame times, without the frames in which the bot itself did something heavy
    private readonly List<float> _frames = new List<float>(4096);
    private int _heavyFrame = -10;
    private int _collections;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void StartWhenAsked()
    {
        string plan = null;
        string[] args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, "-playbot");
        if (at >= 0 && at + 1 < args.Length) plan = args[at + 1];
        else if (Application.isEditor && File.Exists(RequestFile))
        {
            plan = File.ReadAllText(RequestFile).Trim();
            File.Delete(RequestFile);
        }
        if (string.IsNullOrEmpty(plan) || !File.Exists(plan)) return;

        GameObject host = new GameObject("PlayBot");
        DontDestroyOnLoad(host);
        host.AddComponent<PlayBot>().Load(plan);
    }

    private void Awake()
    {
        _startedAt = Time.realtimeSinceStartup;
        _oldBackground = InputSystem.settings.backgroundBehavior;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        PauseMenu.StayWithoutFocus = true;
#if UNITY_EDITOR
        _oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        // Whoever is working at the computer must not steer the test by accident.
        if (Mouse.current != null) InputSystem.DisableDevice(Mouse.current);
        if (Keyboard.current != null) InputSystem.DisableDevice(Keyboard.current);
        _pad = InputSystem.AddDevice<Gamepad>("PlayBotPad");
        Application.logMessageReceived += OnUnityLog;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        Application.logMessageReceived -= OnUnityLog;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (_pad != null && _pad.added) InputSystem.RemoveDevice(_pad);
        if (Mouse.current != null) InputSystem.EnableDevice(Mouse.current);
        if (Keyboard.current != null) InputSystem.EnableDevice(Keyboard.current);
        InputSystem.settings.backgroundBehavior = _oldBackground;
        PauseMenu.StayWithoutFocus = false;
#if UNITY_EDITOR
        InputSystem.settings.editorInputBehaviorInPlayMode = _oldEditorInput;
#endif
        AudioListener.volume = PlayerPrefs.GetFloat("zemheri_volume", 1f);
        Time.timeScale = 1f;
        RestorePrefs();
        _log?.Dispose();
        _log = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Say("scene " + scene.name);
        _fpc = null;
        _texts.Clear();
        _lastTexts.Clear();
    }

    private void OnUnityLog(string text, string stack, LogType type)
    {
        if (type == LogType.Log) return;
        if (type == LogType.Warning)
        {
            if (!text.Contains("): warning ")) Say("warning: " + FirstLine(text));   // the compiler's own are not the game's
            return;
        }
        Fail("console " + type + ": " + FirstLine(text) + " | " + FirstLine(stack));
    }

    // Always with a dot: on a Turkish system a comma would run into the commas of the coordinates.
    private static string F(float value, int digits) => value.ToString("F" + digits, System.Globalization.CultureInfo.InvariantCulture);

    private static string FirstLine(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        int end = text.IndexOf('\n');
        return end < 0 ? text : text.Substring(0, end);
    }

    private void Update()
    {
        if (_mute) AudioListener.volume = 0f;
        if (_pad == null || !_pad.added) return;
        GamepadState state = new GamepadState { leftStick = _leftStick, rightStick = _rightStick, leftTrigger = _mirrorUp ? 1f : 0f, buttons = _buttons };
        InputSystem.QueueStateEvent(_pad, state);

        int collections = GC.CollectionCount(0);
        if (Time.frameCount > _heavyFrame + 1 && Time.timeScale > 0f)
        {
            float ms = Time.unscaledDeltaTime * 1000f;
            _frames.Add(ms);
            // The moment matters more than the average: a player feels a stall in the middle of a scare.
            if (ms > 100f) Say("stall of " + F(ms, 0) + " ms" + (collections != _collections ? ", garbage collected" : string.Empty));
        }
        _collections = collections;
        if (_plan.Count > 0 && Time.realtimeSinceStartup - _startedAt > _realTimeLimit)
        {
            Fail("time limit of " + F(_realTimeLimit, 0) + " s reached at plan line " + _line);
            End();
        }
    }

    // ---------------------------------------------------------------- log and pictures

    private void Say(string text)
    {
        if (_log == null) return;
        string where = string.Empty;
        if (_fpc != null)
        {
            Vector3 p = HouseMap.ToPlan(_fpc.transform.position);
            where = " a" + NightEvents.CurrentAct + " " + HouseMap.RoomAt(_fpc.transform.position) + "(" + F(p.x, 1) + "," + F(p.z, 1) + ")";
        }
        _log.WriteLine(F(Time.realtimeSinceStartup - _startedAt, 1).PadLeft(6) + where + "  " + text);
        _log.Flush();
    }

    private void Fail(string text)
    {
        _fails++;
        Say("FAIL " + text);
    }

    private IEnumerator Shot(string label)
    {
        yield return new WaitForEndOfFrame();
        _heavyFrame = Time.frameCount;
        Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
        if (picture == null) yield break;
        StringBuilder name = new StringBuilder();
        foreach (char c in label) name.Append(char.IsLetterOrDigit(c) || c == '-' ? c : '_');
        string file = (++_shots).ToString("000") + "_" + name + ".jpg";
        File.WriteAllBytes(Path.Combine(_folder, file), picture.EncodeToJPG(82));
        Destroy(picture);
        Say("shot " + file);
    }

    private void ReportFrames(string label)
    {
        if (_frames.Count < 30) return;
        _frames.Sort();
        float sum = 0f;
        int slow = 0;
        foreach (float f in _frames) { sum += f; if (f > 50f) slow++; }
        float mean = sum / _frames.Count;
        Say("frames " + label + ": " + _frames.Count + ", mean " + F(mean, 1) + " ms (" + F(1000f / mean, 0) + " fps), 95% under "
            + F(_frames[(int)(_frames.Count * 0.95f)], 1) + ", 99% under " + F(_frames[(int)(_frames.Count * 0.99f)], 1)
            + ", worst " + F(_frames[_frames.Count - 1], 0) + ", over 50 ms: " + slow);
        _frames.Clear();
    }

    // ---------------------------------------------------------------- the game's own state

    private bool Ready
    {
        get
        {
            if (_fpc != null) return true;
            _fpc = FindAnyObjectByType<FirstPersonController>();
            if (_fpc == null) return false;
            _body = _fpc.GetComponent<CharacterController>();
            _eye = _fpc.transform.Find("CameraRoot");
            _input = _fpc.GetComponent<PlayerInputReader>();
            _interactor = _fpc.GetComponent<PlayerInteractor>();
            _inventory = _fpc.GetComponent<Inventory>();
            _phone = FindAnyObjectByType<PhoneSystem>();
            _tapes = FindAnyObjectByType<CassettePlayer>();
            _cold = FindAnyObjectByType<ColdSystem>();
            _stove = FindAnyObjectByType<Stove>();
            _encounters = FindAnyObjectByType<EncounterDirector>();
            _hud = FindAnyObjectByType<HudMessages>();
            _passable.Clear();
            return true;
        }
    }

    private static T Peek<T>(object owner, string field)
    {
        if (owner == null) return default;
        FieldInfo info = owner.GetType().GetField(field, Hidden);
        return info != null && info.GetValue(owner) is T value ? value : default;
    }

    private static void Poke(object owner, string field, object value)
    {
        if (owner == null) return;
        FieldInfo info = owner.GetType().GetField(field, Hidden);
        if (info != null) info.SetValue(owner, value);
    }

    private IInteractable LookedAt => Peek<IInteractable>(_interactor, "_current");

    /// <summary>The hunter's figure while it is in the house, otherwise null.</summary>
    private static Transform Hunter => HuntDirector.IsHunting && Peek<bool>(HuntDirector.Instance, "_present") ? Peek<Transform>(HuntDirector.Instance, "_body") : null;

    private bool InControl => _input != null && _input.GameplayEnabled && NightEvents.IsRunning;

    private string Text(string hudObject)
    {
        if (!_texts.TryGetValue(hudObject, out TMP_Text label) || label == null)
        {
            GameObject hud = GameObject.Find("HUD");
            Transform t = hud != null ? hud.transform.Find(hudObject) : null;
            label = t != null ? t.GetComponentInChildren<TMP_Text>(true) : null;
            _texts[hudObject] = label;
        }
        return label != null && label.isActiveAndEnabled && label.color.a > 0.02f ? label.text : string.Empty;
    }

    private bool InPicture(Vector3 point)
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector3 v = cam.WorldToViewportPoint(point);
        if (v.z <= 0f || v.x < 0.02f || v.x > 0.98f || v.y < 0.02f || v.y > 0.98f) return false;
        return !Physics.Linecast(cam.transform.position, point, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore)
            || hit.distance > Vector3.Distance(cam.transform.position, point) - 0.5f;
    }

    // ---------------------------------------------------------------- what happens on screen, by itself

    // Everything a player would read or be startled by goes into the log, with pictures of the frights.
    private IEnumerator Watch()
    {
        Encounter seen = null;
        bool hunting = false;
        int act = 0;
        float nextHuntShot = 0f, nextState = 0f;
        float nearest = float.MaxValue, onScreen = 0f;
        EncounterActors actors = null;
        Stove trackedStove = null;
        bool stoveWasLit = true;
        float stoveOutAt = -1f;
        int coldStage = 0;
        bool wasFrozen = false;
        PhoneCallData lastCall = null;
        bool tapePlaying = false;
        while (true)
        {
            yield return null;
            if (!Ready) continue;

            foreach (string id in WatchedHud)
            {
                string text = Text(id);
                if (_lastTexts.TryGetValue(id, out string last) && last == text) continue;
                _lastTexts[id] = text;
                if (!string.IsNullOrEmpty(text)) Say(id + ": " + text.Replace("\n", " / "));
            }

            if (_stove != trackedStove)
            {
                trackedStove = _stove;
                stoveWasLit = _stove == null || _stove.IsLit;
                stoveOutAt = stoveWasLit ? -1f : Time.time;
                coldStage = 0;
                wasFrozen = false;
            }
            if (_stove != null)
            {
                if (stoveWasLit && !_stove.IsLit)
                {
                    stoveWasLit = false;
                    stoveOutAt = Time.time;
                    coldStage = 0;
                    Say("stove out (cold " + (_cold != null ? F(_cold.Coldness, 2) : "?") + ")");
                }
                else if (!stoveWasLit && _stove.IsLit)
                {
                    stoveWasLit = true;
                    stoveOutAt = -1f;
                    coldStage = 0;
                    Say("stove lit");
                }
            }
            if (_cold != null && stoveOutAt >= 0f)
            {
                while (coldStage < ColdStages.Length && _cold.Coldness >= ColdStages[coldStage])
                {
                    coldStage++;
                    Say("cold stage " + coldStage + " (" + F(_cold.Coldness, 2) + ") at " + F(Time.time - stoveOutAt, 1) + " s");
                }
                if (!wasFrozen && Peek<bool>(_cold, "_frozen"))
                {
                    wasFrozen = true;
                    Say("cold frozen ending at " + F(Time.time - stoveOutAt, 1) + " s");
                }
            }

            if (_phone != null && _phone.State == PhoneState.Talking && _phone.CurrentCall != null)
            {
                if (_phone.CurrentCall != lastCall)
                {
                    lastCall = _phone.CurrentCall;
                    if (lastCall.Lines != null && lastCall.Lines.Count > 0)
                    {
                        AudioClip clip = lastCall.Lines[0].ResolveClip(out string loc);
                        Say("phone call " + lastCall.Id + " voice=" + (string.IsNullOrEmpty(loc) ? "none" : loc)
                            + " clip=" + (clip != null ? clip.name : "none"));
                    }
                }
            }
            else lastCall = null;

            bool playingTape = _tapes != null && _tapes.IsPlaying;
            if (playingTape != tapePlaying)
            {
                tapePlaying = playingTape;
                if (tapePlaying)
                {
                    List<int> queue = Peek<List<int>>(_tapes, "_queue");
                    AudioClip[] clips = Peek<AudioClip[]>(_tapes, "_clips");
                    LocalizedVoiceClip[] locClips = Peek<LocalizedVoiceClip[]>(_tapes, "_localizedClips");
                    if (queue != null && queue.Count > 0)
                    {
                        int idx = queue[0];
                        AudioClip baseClip = clips != null && idx < clips.Length ? clips[idx] : null;
                        LocalizedVoiceClip locClip = locClips != null && idx < locClips.Length ? locClips[idx] : null;
                        AudioClip clip = LocalizedAudio.Resolve(baseClip, locClip, out string loc);
                        Say("tape #" + (idx + 1) + " voice=" + (string.IsNullOrEmpty(loc) ? "none" : loc)
                            + " clip=" + (clip != null ? clip.name : "none"));
                    }
                }
            }

            if (NightEvents.CurrentAct != act)
            {
                act = NightEvents.CurrentAct;
                Say("=== act " + act);
            }

            Encounter now = _encounters != null ? _encounters.Running : null;
            if (now != null)
            {
                // How near the figure came and how long it could be seen: a body inside the player or one that
                // nobody can see are both faults.
                if (actors == null) actors = FindAnyObjectByType<EncounterActors>();
                for (int i = 0; actors != null && i < 3; i++)
                {
                    GameObject body = actors.Get((EncounterActorId)i);
                    if (body == null || !body.activeInHierarchy) continue;
                    Vector3 off = body.transform.position - _fpc.transform.position;
                    off.y = 0f;
                    nearest = Mathf.Min(nearest, off.magnitude);
                    if (InPicture(body.transform.position + Vector3.up * 1.5f) || InPicture(body.transform.position + Vector3.up * 0.8f)) onScreen += Time.deltaTime;
                }
            }
            if (now != seen)
            {
                if (seen != null)
                    Say("encounter over: " + seen.GetType().Name + (nearest < float.MaxValue
                        ? ", figure as near as " + F(nearest, 1) + " m, on screen " + F(onScreen, 1) + " s" : ", no figure"));
                nearest = float.MaxValue;
                onScreen = 0f;
                seen = now;
                if (now != null)
                {
                    Say("encounter " + now.GetType().Name);
                    if (_autoShots) StartCoroutine(Burst(now.GetType().Name, new[] { 0.3f, 0.5f, 0.8f, 1.2f, 2f }));
                }
            }

            if (HuntDirector.IsHunting != hunting)
            {
                hunting = HuntDirector.IsHunting;
                Say(hunting ? "hunt begins" : "hunt over");
            }
            Transform hunter = Hunter;
            if (hunter != null && Time.time >= nextHuntShot && _autoShots
                && (InPicture(hunter.position + Vector3.up * 1.6f) || InPicture(hunter.position + Vector3.up * 0.9f)))
            {
                nextHuntShot = Time.time + 1.6f;
                StartCoroutine(Shot("hunt_" + hunter.name + "_" + F(Vector3.Distance(hunter.position, _fpc.transform.position), 1) + "m"));
            }

            if (Time.time >= nextState)
            {
                nextState = Time.time + 20f;
                HuntDirector hunt = HuntDirector.Instance;
                Say("state cold " + (_cold != null ? F(_cold.Coldness, 2) : "?") + " stove " + (_stove != null ? F(_stove.Fuel, 2) : "?")
                    + " pressure " + F(Peek<float>(hunt, "_pressure"), 2) + "/" + F(Peek<float>(hunt, "_threshold"), 2)
                    + (hunter != null ? " hunter " + F(Vector3.Distance(hunter.position, _fpc.transform.position), 1) + " m" : string.Empty));
                ReportFrames("last 20 s");
            }
        }
    }

    private IEnumerator Burst(string label, float[] waits)
    {
        foreach (float wait in waits)
        {
            yield return new WaitForSeconds(wait);
            yield return Shot(label);
        }
    }

    // ---------------------------------------------------------------- the pad

    private IEnumerator Press(GamepadButton button, float seconds = 0.09f)
    {
        _buttons |= 1u << (int)button;
        yield return new WaitForSecondsRealtime(seconds);
        yield return null;
        _buttons &= ~(1u << (int)button);
        yield return new WaitForSecondsRealtime(0.07f);
        yield return null;
    }

    private void LetGo()
    {
        _leftStick = _rightStick = Vector2.zero;
        _buttons = 0;
    }

    // The game reads the right stick through two dead zones (the control's and the binding's); this undoes both.
    private static Vector2 StickFor(Vector2 degreesPerSecond)
    {
        Vector2 value = Vector2.ClampMagnitude(degreesPerSecond / LookSpeed, 1f);
        float size = value.magnitude;
        return size < 0.004f ? Vector2.zero : value / size * Mathf.Min(1f, 0.225f + 0.64f * size);
    }

    /// <summary>Turns the view towards a direction for this frame. Returns how many degrees are left.</summary>
    private float Steer(Vector3 direction, float eagerness = 7f)
    {
        Vector3 local = Quaternion.Euler(0f, -_fpc.transform.eulerAngles.y, 0f) * direction;
        float yawError = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        float wantedPitch = -Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
        float pitchError = Mathf.DeltaAngle(_eye.localEulerAngles.x, wantedPitch);
        float sensitivity = Mathf.Max(0.1f, GameSettings.Sensitivity);
        float up = GameSettings.InvertY ? 1f : -1f;
        _rightStick = StickFor(new Vector2(yawError, up * pitchError) * eagerness / sensitivity);
        return new Vector2(yawError, pitchError).magnitude;
    }

    private IEnumerator Face(Func<Vector3> point, float tolerance, float timeout)
    {
        float until = Time.time + timeout;
        while (Time.time < until && Ready)
        {
            if (Steer(point() - _eye.position) < tolerance) break;
            yield return null;
        }
        _rightStick = Vector2.zero;
        yield return null;
    }
}
#endif
