using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// What the old living-room television shows. A small hidden set far below the house (the front of the same house
/// on a snowy night) is filmed by a camera rendered by hand at a choppy tape rate into a tiny texture; the
/// HauntedTelevision puts that texture through the tube shader. Each act plays one episode of the night of
/// 14 January 1985, in order, the way the house remembers it:
///   1  The doorstep at 02:12. Empty. Between two losses of signal something tall stands at the edge of the light.
///   2  02:41. The door opens; two brothers go out into the storm with a lantern, the younger one behind.
///   3  03:00. One of them comes back alone, running: the short one, Yusuf, with the lantern. The tall thing
///      follows him, closer each time the picture returns, and is standing at the door when it shuts behind him.
///   4  No date, only 03:00. It is still at the door. It knocks (and the real front door is knocked on with it),
///      then turns to the camera and walks into the lens.
/// Later power-ons in an act are short glimpses: mostly snow, the doorstep through it, sometimes not empty.
/// </summary>
public class TVFeedDirector : MonoBehaviour
{
    [Header("Set")]
    [SerializeField, Tooltip("The whole hidden set; active only while the television plays.")]
    private GameObject _set;
    [SerializeField] private Camera _cam;
    [SerializeField] private int _fps = 14;
    [SerializeField] private Vector2Int _resolution = new Vector2Int(256, 192);
    [SerializeField] private TMP_Text _stamp;

    [Header("Actors (holders: forward is where they face)")]
    [SerializeField] private Transform _husrev;
    [SerializeField] private Animator _husrevAnim;
    [SerializeField] private Light _lantern;
    [SerializeField] private Transform _yusuf;
    [SerializeField] private Animator _yusufAnim;
    [SerializeField] private Transform _thing;

    [Header("The brothers' heights (the whole story turns on which of them is short)")]
    [SerializeField, Tooltip("Hüsrev, the elder: his head comes near the lintel.")]
    private float _elderHeight = 1.07f;
    [SerializeField, Tooltip("Yusuf, the younger: a head lower against the same door frame.")]
    private float _youngerHeight = 0.91f;

    [Header("Marks")]
    [SerializeField] private Transform _markInside;   // just behind the door
    [SerializeField] private Transform _markDoor;     // on the doorstep
    [SerializeField] private Transform _markOut;      // off the right edge of the picture, toward the pasture
    [SerializeField] private Transform _markFar;      // the edge of the light, out in the field
    [SerializeField] private Transform _markMid;
    [SerializeField] private Transform _markLens;     // right in front of the camera

    [Header("House front")]
    [SerializeField] private Transform _doorLeaf;     // hinge pivot of the set's door
    [SerializeField] private Light _windowLight;
    [SerializeField] private Renderer _windowGlass;

    [Header("Knock on the real door (episode 4)")]
    [SerializeField] private Transform _realDoor;
    [SerializeField] private AudioClip _knock;

    private static readonly int Walk = Animator.StringToHash("Walk");
    private static readonly int Jog = Animator.StringToHash("Jog");
    private static readonly int Idle = Animator.StringToHash("Idle");

    private RenderTexture _rt;
    private float _renderTimer;
    private bool _playing;
    private float _base = 1f;
    private float _dipUntil;
    private float _dipDepth;
    private float _nextRandomDip;
    private bool _unstable = true;
    private float _windowBase;
    private Color _windowEmission;
    private MaterialPropertyBlock _mpb;
    private TensionDirector _tension;

    // Where the lantern normally hangs (Hüsrev's hand), while episode 3 has lent it to Yusuf.
    private Transform _lanternBody;
    private Transform _lanternHome;
    private Vector3 _lanternHomePosition;
    private Quaternion _lanternHomeRotation;
    private Vector3 _lanternHomeScale;

    /// <summary>0 = only snow, 1 = a clear picture.</summary>
    public float Signal { get; private set; }
    public float Tear { get; private set; }
    public float Roll { get; private set; }
    public RenderTexture Texture => _rt;
    /// <summary>Set by an episode at its end when the picture should die with a bang rather than a click.</summary>
    public bool HardCut { get; private set; }

    private void Awake()
    {
        _rt = new RenderTexture(_resolution.x, _resolution.y, 16, RenderTextureFormat.ARGB32) { name = "TVFeedRT", filterMode = FilterMode.Bilinear };
        _rt.Create();
        if (_cam != null)
        {
            _cam.targetTexture = _rt;
            _cam.enabled = false;
        }
        if (_windowLight != null) _windowBase = _windowLight.intensity;
        if (_husrev != null) _husrev.localScale *= _elderHeight;
        if (_yusuf != null) _yusuf.localScale *= _youngerHeight;
        _mpb = new MaterialPropertyBlock();
        if (_set != null) _set.SetActive(false);
        _tension = FindAnyObjectByType<TensionDirector>();
    }

    private void OnDestroy()
    {
        if (_cam != null) _cam.targetTexture = null;
        if (_rt != null) { _rt.Release(); Destroy(_rt); }
    }

    public bool IsPlaying => _playing;

    /// <summary>Starts one episode (or a glimpse); IsPlaying stays true until it has ended.</summary>
    public void Begin(int act, bool glimpse)
    {
        StopAllCoroutines();
        StartCoroutine(Play(act, glimpse));
    }

    private IEnumerator Play(int act, bool glimpse)
    {
        ResetStage();
        if (glimpse) yield return Glimpse(act);
        else
        {
            switch (act)
            {
                case 1: yield return Episode1(); break;
                case 2: yield return Episode2(); break;
                case 3: yield return Episode3(); break;
                default: yield return Episode4(); break;
            }
        }
        ReturnLantern();
        _playing = false;
    }

    /// <summary>Stops the picture at once (the player switched it off, or the act ended).</summary>
    public void Stop()
    {
        StopAllCoroutines();
        _playing = false;
        ReturnLantern();
        if (_set != null) _set.SetActive(false);
    }

    /// <summary>Hides the set again once the television is dark.</summary>
    public void Park()
    {
        _playing = false;
        ReturnLantern();
        if (_set != null) _set.SetActive(false);
    }

    private void ResetStage()
    {
        ReturnLantern();
        HardCut = false;
        _base = 1f;
        _unstable = true;
        _dipUntil = 0f;
        _nextRandomDip = Time.time + Random.Range(1.2f, 3f);
        if (_set != null) _set.SetActive(true);
        // Everyone off the stage until an episode places them.
        Place(_husrev, _markInside, false);
        Place(_yusuf, _markInside, false);
        Place(_thing, _markFar, false);
        if (_lantern != null) _lantern.enabled = false;
        SetDoor(0f);
        SetWindow(1f);
        _playing = true;
        _renderTimer = 0f;
    }

    private void Update()
    {
        if (!_playing) return;
        // The picture is never quite steady: short random losses on top of whatever the episode asks for.
        if (_unstable && Time.time >= _nextRandomDip)
        {
            _nextRandomDip = Time.time + Random.Range(1.6f, 4.2f);
            Dip(Random.Range(0.08f, 0.35f), Random.Range(0.35f, 0.8f));
        }
        float dip = Time.time < _dipUntil ? _dipDepth : 0f;
        float shimmer = (Mathf.PerlinNoise(Time.time * 1.7f, 3.1f) - 0.5f) * 0.18f;
        Signal = Mathf.Clamp01(_base - dip + shimmer);
        Tear = Mathf.Clamp01((1f - Signal) * 1.3f);
        Roll = Signal < 0.35f ? Roll + Time.deltaTime * (0.35f - Signal) * 2.5f : Mathf.Lerp(Roll, Mathf.Round(Roll), 1f - Mathf.Exp(-6f * Time.deltaTime));
    }

    private void LateUpdate()
    {
        if (!_playing || _cam == null) return;
        _renderTimer -= Time.deltaTime;
        if (_renderTimer > 0f) return;
        _renderTimer = 1f / Mathf.Max(1, _fps);
        _cam.Render();
    }

    // ---------------------------------------------------------------- episodes

    private IEnumerator Episode1()
    {
        Stamp("14.01.1985  02:12");
        _base = 0.85f;
        yield return Wait(4.5f);
        // Lost... and when it comes back, something is standing out there.
        Dip(0.6f, 1f);
        yield return Wait(0.45f);
        Place(_thing, _markFar, true, _markDoor.position);
        yield return Wait(3.2f);
        Fright(0.12f);
        Dip(0.5f, 1f);
        yield return Wait(0.4f);
        Place(_thing, _markFar, false);
        yield return Wait(3f);
        _base = 0.35f;
        yield return Wait(1.2f);
    }

    private IEnumerator Episode2()
    {
        Stamp("14.01.1985  02:41");
        _base = 0.9f;
        yield return Wait(2f);
        yield return Door(1f, 0.9f);
        // Hüsrev first with the lantern, Yusuf a step behind. They stop side by side before the door, so that
        // the frame shows which of them is the short one.
        Vector3 side = _markDoor.right * 0.36f;
        Place(_husrev, _markInside, true, _markOut.position);
        if (_lantern != null) _lantern.enabled = true;
        StartCoroutine(Move(_husrev, _husrevAnim, _markDoor.position + side, 1.1f, Walk));
        yield return Wait(1.1f);
        Place(_yusuf, _markInside, true, _markOut.position);
        StartCoroutine(Move(_yusuf, _yusufAnim, _markDoor.position - side, 1.1f, Walk));
        yield return Wait(2.6f);
        yield return Door(0f, 1.2f);
        // Out into the storm, toward the pasture. Hüsrev looks back at the house once.
        StartCoroutine(Move(_husrev, _husrevAnim, _markOut.position, 1.05f, Walk));
        yield return Wait(0.9f);
        StartCoroutine(Move(_yusuf, _yusufAnim, _markOut.position, 1.05f, Walk));
        yield return Wait(2.2f);
        yield return Turn(_husrev, _markDoor.position, 0.6f);
        yield return Wait(0.9f);
        yield return Turn(_husrev, _markOut.position, 0.5f);
        yield return Wait(4f);
        _base = 0.5f;
        yield return Wait(2f);
    }

    private IEnumerator Episode3()
    {
        Stamp("14.01.1985  03:00");
        _base = 0.8f;
        // One lantern comes back out of the dark, fast. It is the short one who carries it.
        Place(_yusuf, _markOut, true, _markDoor.position);
        LendLantern();
        if (_lantern != null) _lantern.enabled = true;
        Place(_thing, _markFar, true, _markDoor.position);
        Coroutine run = StartCoroutine(Move(_yusuf, _yusufAnim, Vector3.Lerp(_markOut.position, _markDoor.position, 0.55f), 2.3f, Jog));
        yield return Wait(2.4f);
        StopCoroutine(run);
        // He stops and looks back at what is following him.
        if (_yusufAnim != null) _yusufAnim.CrossFade(Idle, 0.15f);
        yield return Turn(_yusuf, _markFar.position, 0.35f);
        yield return Wait(1.1f);
        Fright(0.1f);
        Dip(0.55f, 1f);
        yield return Wait(0.4f);
        Place(_thing, _markMid, true, _markDoor.position);
        yield return Move(_yusuf, _yusufAnim, _markDoor.position, 2.4f, Jog);
        // For a moment he stands against the closed door, far under the lintel.
        yield return Turn(_yusuf, _cam.transform.position, 0.3f);
        yield return Wait(0.8f);
        yield return Door(1f, 0.35f);
        StartCoroutine(Move(_yusuf, _yusufAnim, _markInside.position, 2f, Jog));
        yield return Wait(0.7f);
        if (_lantern != null) _lantern.enabled = false;
        Place(_yusuf, _markInside, false);
        ReturnLantern();
        yield return Door(0f, 0.3f);
        yield return Wait(1.2f);
        SetWindow(0f);
        yield return Wait(1.4f);
        Dip(0.7f, 1f);
        yield return Wait(0.5f);
        // It is at the door now, facing it.
        Place(_thing, _markDoor, true, _markInside.position);
        Fright(0.16f);
        yield return Wait(3.5f);
        _base = 0.4f;
        yield return Wait(1.2f);
    }

    private IEnumerator Episode4()
    {
        StartCoroutine(BlinkStamp("--.--.----  03:00"));
        _base = 0.85f;
        SetWindow(0.35f);
        Place(_thing, _markDoor, true, _markInside.position);
        yield return Wait(2.5f);
        // Three slow knocks: on the screen, and on the real front door behind the player.
        for (int i = 0; i < 3; i++)
        {
            if (_knock != null && _realDoor != null)
                AudioRouting.PlayOneShotAt(_knock, _realDoor.position, AudioRouting.Bus.Sfx, 0.9f, 2f, 18f);
            Dip(0.12f, 0.45f);
            yield return Wait(1.15f);
        }
        yield return Wait(1.5f);
        // It turns round to the camera, and comes.
        _unstable = false;
        yield return Turn(_thing, _cam.transform.position, 1.6f);
        yield return Wait(1f);
        MonsterPresence presence = _thing != null ? _thing.GetComponentInChildren<MonsterPresence>(true) : null;
        if (presence != null) presence.Lunge();
        Fright(0.2f);
        yield return Move(_thing, null, _markLens.position, 2.6f, 0);
        _base = 0.75f;
        Dip(0.3f, 0.6f);
        yield return Wait(0.9f);
        HardCut = true;
        Fright(0.25f);
    }

    private IEnumerator Glimpse(int act)
    {
        Stamp(act >= 4 ? "--.--.----  03:00" : "14.01.1985  03:00");
        _base = 0.25f;
        float r = Random.value;
        if (act >= 3 || r < 0.35f) Place(_thing, act >= 3 && r < 0.6f ? _markDoor : _markFar, true, _cam.transform.position);
        if (act >= 3) SetWindow(0f);
        float end = Time.time + Random.Range(6f, 9f);
        while (Time.time < end)
        {
            // The picture fights through the snow for a second or two at a time.
            _base = Random.value < 0.45f ? Random.Range(0.6f, 0.9f) : Random.Range(0.05f, 0.3f);
            yield return Wait(Random.Range(0.6f, 1.8f));
        }
    }

    // ---------------------------------------------------------------- the lantern

    // The lantern (with its light) hangs from Hüsrev's hand. The two men share a rig, so the same local pose fits
    // Yusuf's hand; only the difference in their size has to be taken out again.
    private void LendLantern()
    {
        if (_lanternBody != null || _lantern == null || _yusuf == null) return;
        Transform body = _lantern.transform.parent;
        if (body == null || body.parent == null) return;
        Transform home = body.parent;
        Transform hand = FindChild(_yusuf, home.name) ?? _yusuf;

        _lanternBody = body;
        _lanternHome = home;
        _lanternHomePosition = body.localPosition;
        _lanternHomeRotation = body.localRotation;
        _lanternHomeScale = body.localScale;

        float ratio = home.lossyScale.x / Mathf.Max(0.0001f, hand.lossyScale.x);
        body.SetParent(hand, false);
        body.localPosition = _lanternHomePosition * ratio;
        body.localRotation = _lanternHomeRotation;
        body.localScale = _lanternHomeScale * ratio;
    }

    private void ReturnLantern()
    {
        if (_lanternBody == null) return;
        if (_lanternHome != null)
        {
            _lanternBody.SetParent(_lanternHome, false);
            _lanternBody.localPosition = _lanternHomePosition;
            _lanternBody.localRotation = _lanternHomeRotation;
            _lanternBody.localScale = _lanternHomeScale;
        }
        _lanternBody = null;
    }

    private static Transform FindChild(Transform root, string childName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == childName) return t;
        return null;
    }

    // ---------------------------------------------------------------- helpers

    private static IEnumerator Wait(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end) yield return null;
    }

    private void Dip(float seconds, float depth)
    {
        _dipUntil = Time.time + seconds;
        _dipDepth = depth;
    }

    private void Fright(float amount)
    {
        if (_tension != null) _tension.AddFright(amount);
    }

    private void Stamp(string text)
    {
        if (_stamp != null) _stamp.text = text;
    }

    private IEnumerator BlinkStamp(string text)
    {
        while (_playing)
        {
            Stamp(text);
            yield return Wait(0.6f);
            Stamp(text.Substring(0, text.Length - 5) + "     ");
            yield return Wait(0.4f);
        }
    }

    private static void Place(Transform who, Transform mark, bool visible, Vector3 lookAt = default)
    {
        if (who == null) return;
        who.gameObject.SetActive(visible);
        if (mark == null) return;
        who.position = mark.position;
        Vector3 d = lookAt - mark.position;
        d.y = 0f;
        if (lookAt != default && d.sqrMagnitude > 0.01f) who.rotation = Quaternion.LookRotation(d, Vector3.up);
    }

    private static IEnumerator Move(Transform who, Animator anim, Vector3 to, float speed, int state)
    {
        if (who == null) yield break;
        if (anim != null && state != 0) anim.CrossFade(state, 0.2f);
        Vector3 d = to - who.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.01f) who.rotation = Quaternion.LookRotation(d, Vector3.up);
        while (who != null && (who.position - to).sqrMagnitude > 0.0025f)
        {
            who.position = Vector3.MoveTowards(who.position, to, speed * Time.deltaTime);
            yield return null;
        }
        if (anim != null && state != 0) anim.CrossFade(Idle, 0.25f);
    }

    private static IEnumerator Turn(Transform who, Vector3 target, float seconds)
    {
        if (who == null) yield break;
        Vector3 d = target - who.position;
        d.y = 0f;
        if (d.sqrMagnitude < 0.01f) yield break;
        Quaternion from = who.rotation, to = Quaternion.LookRotation(d, Vector3.up);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            who.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }
        who.rotation = to;
    }

    private IEnumerator Door(float open, float seconds)
    {
        if (_doorLeaf == null) yield break;
        float from = Mathf.InverseLerp(0f, -100f, _doorLeaf.localEulerAngles.y > 180f ? _doorLeaf.localEulerAngles.y - 360f : _doorLeaf.localEulerAngles.y);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            SetDoor(Mathf.Lerp(from, open, Mathf.SmoothStep(0f, 1f, t / seconds)));
            yield return null;
        }
        SetDoor(open);
    }

    private void SetDoor(float open)
    {
        if (_doorLeaf != null) _doorLeaf.localRotation = Quaternion.Euler(0f, -100f * open, 0f);
    }

    private void SetWindow(float amount)
    {
        if (_windowLight != null) _windowLight.intensity = _windowBase * amount;
        if (_windowGlass != null)
        {
            _windowGlass.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", new Color(1f, 0.72f, 0.4f) * Mathf.Lerp(0.04f, 1.6f, amount));
            _windowGlass.SetPropertyBlock(_mpb);
        }
    }
}
