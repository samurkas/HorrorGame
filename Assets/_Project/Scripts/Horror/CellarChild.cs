using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The child in the cellar (fourth rule: do not speak to the child). It asks from the dark, with bare feet and a
/// far music box instead of a voice: its lines are subtitles only. While it speaks it stands there, quite still, and
/// is gone once looked at for a while or walked up to; its last line comes from right behind the player. Until the
/// player answers, loose stones bury the lockbox. It keeps asking from another corner every 20-30 seconds and a large
/// answer prompt stays on screen while the player is down there, so nobody can get stuck.
/// </summary>
public class CellarChild : MonoBehaviour
{
    public const string TalkedFlag = "talked_to_child";
    private const string AskedFlag = "child_asked";
    private const float ChildHeight = 1.15f;

    /// <summary>True while its figure stands in the cellar. Encounters share that figure and wait.</summary>
    public static bool IsPresent { get; private set; }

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
    private GameObject _prompt;
    private TMP_Text _promptLabel;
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

    private void Start()
    {
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) _player = fpc.transform;
        _input = FindAnyObjectByType<PlayerInputReader>();
        _hud = FindAnyObjectByType<HudMessages>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _ctx.Player = _player;
        _ctx.Input = _input;
        _ctx.Flashlight = FindAnyObjectByType<Flashlight>();
        _ctx.Actors = FindAnyObjectByType<EncounterActors>();
        IsPresent = false;

        if (GameFlags.Has(TalkedFlag))
        {
            _done = true;
            DisableStoneColliders();
            PoseStones(1f, null, null);
            return;
        }

        SetLockboxReachable(false);
        BuildPrompt();
        if (_input != null) _input.AnswerPressed += OnAnswer;
    }

    private void OnDisable() => Leave();

    private void OnDestroy()
    {
        if (_input != null) _input.AnswerPressed -= OnAnswer;
        if (_prompt != null) Destroy(_prompt);
    }

    private void Update()
    {
        if (_done || _player == null) return;

        bool inCellar = NightEvents.IsRunning && HouseMap.RoomAt(_player.position) == HouseRoom.Cellar;
        if (inCellar && !_inCellar) _nextAskAt = Mathf.Max(_nextAskAt, Time.time + 2.5f);
        if (!inCellar && IsPresent && !_answering) Leave();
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
        Stand(corner, 9f, 2.3f);
    }

    private void OnAnswer()
    {
        if (_done || _answering || !_hasAsked || !_inCellar) return;
        if (_doorVoice != null && _doorVoice.EncounterActive) return;   // that answer belongs to the door
        _answering = true;
        ShowPrompt(false);
        StartCoroutine(AnswerRoutine());
    }

    private IEnumerator AnswerRoutine()
    {
        yield return new WaitForSeconds(0.9f);
        Vector3 corner = NextCorner();
        float seconds = Say("#voice.CHILD_02", corner);
        Stand(corner, seconds, 1.6f);
        yield return new WaitForSeconds(seconds + 0.6f);

        // The last one comes from right behind them.
        if (_ctx.Cam == null) _ctx.Cam = Camera.main;
        bool behind = _ctx.TryBehind(1.35f, out Vector3 spot, 35f);
        if (!behind) spot = NextCorner();
        seconds = Say("#voice.CHILD_03", behind ? spot + Vector3.up * ChildHeight : spot);
        Stand(spot, seconds, behind ? 0.6f : 1.6f);
        yield return new WaitForSeconds(seconds + 0.2f);
        Leave();

        _done = true;
        GameFlags.Set(TalkedFlag);
        yield return FallRoutine();
        SetLockboxReachable(true);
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

    private void Stand(Vector3 near, float seconds, float keepAway)
    {
        Leave();
        if (_ctx.Actors == null || !_ctx.Actors.Has(EncounterActorId.Child)) return;
        if (EncounterDirector.Busy || HuntDirector.IsHunting) return;   // the line alone has to do
        if (_ctx.Cam == null) _ctx.Cam = Camera.main;
        _standing = StartCoroutine(StandRoutine(near, seconds, keepAway));
    }

    private IEnumerator StandRoutine(Vector3 near, float seconds, float keepAway)
    {
        IsPresent = true;
        Vector3 floor = FreeFloor(near);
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

        float until = Time.time + seconds;
        while (Time.time < until && Flat(_player.position - floor) > keepAway) yield return null;
        yield return _ctx.VanishUnseen(() => _ctx.InSight(_figure, ChildHeight), HideFigure, 0.7f, 0.3f);
        _standing = null;
        IsPresent = false;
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

    private IEnumerator FallRoutine()
    {
        DisableStoneColliders();
        int count = _stones != null ? _stones.Length : 0;
        Vector3[] from = new Vector3[count];
        Quaternion[] turn = new Quaternion[count];
        for (int i = 0; i < count; i++)
        {
            if (_stones[i] == null) continue;
            from[i] = _stones[i].localPosition;
            turn[i] = _stones[i].localRotation;
        }

        AudioRouting.PlayOneShotAt(ProceduralAudio.Thump(), transform.position, AudioRouting.Bus.Sfx, 1f);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.7f;
            PoseStones(Mathf.Clamp01(t), from, turn);
            yield return null;
        }
        AudioRouting.PlayOneShotAt(ProceduralAudio.Thump(), transform.position, AudioRouting.Bus.Sfx, 0.7f);
    }

    private void PoseStones(float t, Vector3[] from, Quaternion[] turn)
    {
        if (_stones == null || _stoneRestPositions == null) return;
        for (int i = 0; i < _stones.Length && i < _stoneRestPositions.Length; i++)
        {
            if (_stones[i] == null) continue;
            Vector3 start = from != null ? from[i] : _stones[i].localPosition;
            Vector3 end = _stoneRestPositions[i];
            Vector3 p = Vector3.Lerp(start, end, t);
            p.y = Mathf.Lerp(start.y, end.y, t * t);
            _stones[i].localPosition = p;
            Quaternion rest = Quaternion.Euler((i * 37) % 30 - 15f, (i * 71) % 90 - 45f, (i * 53) % 30 - 15f);
            _stones[i].localRotation = turn != null ? Quaternion.Slerp(turn[i], rest, t) : rest;
        }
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

    // Its own panel rather than the crosshair prompt: it has to be seen wherever the player is looking.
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

        _prompt = new GameObject("CellarAnswerPrompt", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        _prompt.transform.SetParent(hud, false);
        RectTransform rt = (RectTransform)_prompt.transform;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, 340f);
        rt.sizeDelta = new Vector2(520f, 92f);
        _prompt.GetComponent<Image>().color = new Color(0.05f, 0.04f, 0.03f, 0.85f);

        Outline border = _prompt.GetComponent<Outline>();
        border.effectColor = new Color(0.95f, 0.72f, 0.35f, 0.95f);
        border.effectDistance = new Vector2(3f, 3f);

        Button button = _prompt.GetComponent<Button>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(OnAnswer);   // touch: the panel is the button

        GameObject text = new GameObject("Label", typeof(RectTransform));
        text.transform.SetParent(_prompt.transform, false);
        TextMeshProUGUI label = text.AddComponent<TextMeshProUGUI>();
        if (_font != null) label.font = _font;
        label.fontSize = 40f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(1f, 0.93f, 0.78f, 1f);
        label.raycastTarget = false;
        RectTransform lrt = label.rectTransform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(12f, 6f);
        lrt.offsetMax = new Vector2(-12f, -6f);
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
        if (!show) return;

        _prompt.transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 4.5f) * 0.045f);
        if (Time.unscaledTime < _nextLabelAt) return;
        _nextLabelAt = Time.unscaledTime + 0.5f;   // follows device and language changes
        InputDeviceKind device = _input != null ? _input.ActiveDevice : InputDeviceKind.KeyboardMouse;
        _promptLabel.text = Loc.T(Loc.ForDevice("#prompt.answer_child", device));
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
