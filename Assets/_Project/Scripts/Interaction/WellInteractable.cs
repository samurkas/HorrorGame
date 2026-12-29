using System;
using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Interactive snowy exterior well (Yard_Well):
/// Leaning over the dark frozen shaft triggers an eerie cavern echo of the player's own breath.
/// Once the slip from the strongbox has told of the key, the first look also brings up two pale sunken eyes from
/// the bottom; before that there is only the echo, so an early walk for firewood does not waste them.
/// Grandfather hung the key to his room here: after that look the string can be pulled up. It takes a few seconds
/// of creaking rope, and the player may let go (Interact again, or step away).
/// Halfway up, once in a night, the string is pulled the other way, and what holds it answers like a man who has
/// been called.
/// </summary>
public class WellInteractable : MonoBehaviour, IInteractable
{
    private const string EyesSeenFlag = "well_eyes_seen";
    private const string KeyNoteFlag = "read_well_key";
    // Same flag a PickupItem of this name would set, so objective leads and tools can read it.
    private const string KeyTakenFlag = "picked_Pickup_GrandfatherKey";

    private const float PullSeconds = 3f;
    private const float LetGoDistance = 1.2f;   // metres stepped away from where the pull began

    private const string TugFlag = "well_tugged";
    private const float TugAt = 1.6f;            // seconds of pulling before something pulls back
    private const float SlipsBackTo = 0.9f;      // that much of the string is still up afterwards
    private const float AnswerAfter = 1.7f;      // the string hangs taut and nothing happens
    private const float AfterAnswer = 1.1f;
    private const float ShaftDepth = 2.4f;

    [SerializeField] private AudioClip _echoClip;
    [SerializeField] private AudioClip _stingClip;
    [SerializeField] private ItemData _keyItem;
    [SerializeField] private GameObject _hangingKey;
    [SerializeField] private FinaleVoice _answer;

    private bool _busy;
    private Coroutine _pull;

    /// <summary>True while the look into the shaft plays.</summary>
    public static bool AnyBusy { get; private set; }

    /// <summary>Raised when the player has the key.</summary>
    public static event Action KeyTaken;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        KeyTaken = null;
        AnyBusy = false;
    }

    private GameObject _wellEyes;
    private Material _eyeMat;
    private HandsRig _activeHands;

    private bool KeyWaiting => _keyItem != null && GameFlags.Has(KeyNoteFlag) && !GameFlags.Has(KeyTakenFlag);

    private void Start()
    {
        if (_hangingKey != null) StartCoroutine(HangKeyWhenKnown());

        // Create two faint pale eyes staring straight up from the dark water surface of the frozen well shaft
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        if (sh == null) return;

        _wellEyes = new GameObject("WellEyes");
        _wellEyes.transform.SetParent(transform, false);
        _wellEyes.transform.localPosition = new Vector3(0f, 0.535f, 0f);
        _eyeMat = new Material(sh);
        _eyeMat.SetColor("_BaseColor", new Color(0.80f, 0.92f, 1.0f, 1f) * 1.5f);
        foreach (float x in new[] { -0.065f, 0.065f })
        {
            GameObject e = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(e.GetComponent<Collider>());
            e.transform.SetParent(_wellEyes.transform, false);
            e.transform.localPosition = new Vector3(x, 0f, 0f);
            e.transform.localScale = new Vector3(0.036f, 0.036f, 0.036f);
            e.GetComponent<MeshRenderer>().sharedMaterial = _eyeMat;
        }
        _wellEyes.SetActive(false);
    }

    // The string is only there once the note has told of it: before that it could be seen but not pulled.
    private IEnumerator HangKeyWhenKnown()
    {
        _hangingKey.SetActive(false);
        WaitForSeconds poll = new WaitForSeconds(1f);
        while (!GameFlags.Has(KeyNoteFlag)) yield return poll;
        _hangingKey.SetActive(!GameFlags.Has(KeyTakenFlag));
    }

    private void OnDisable()
    {
        if (_wellEyes != null) _wellEyes.SetActive(false);
        if (_activeHands != null) { _activeHands.SetFearSource("well_eyes", 0f); _activeHands = null; }
        LetGo();
        EndTug();   // also when the pull itself was already over
        SetBusy(false);
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        AnyBusy = busy;
    }

    private void OnDestroy()
    {
        AnyBusy = false;
        if (_eyeMat != null) Destroy(_eyeMat);
    }

    public string GetPrompt()
    {
        if (_pull != null) return "#prompt.well_let_go";
        if (_busy) return string.Empty;
        return KeyWaiting && GameFlags.Has(EyesSeenFlag) ? "#prompt.take_well_key" : "#ui.well_inspect";
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (_pull != null) { LetGo(); return; }
        if (_busy) return;
        // The first look down always comes before the key; after that the string can be pulled at once.
        if (KeyWaiting && GameFlags.Has(EyesSeenFlag))
        {
            if (interactor != null && interactor.Inventory != null) _pull = StartCoroutine(PullRoutine(interactor));
        }
        else StartCoroutine(InspectRoutine());
    }

    private AudioSource _rope;

    private void LetGo()
    {
        if (_pull == null) return;
        StopCoroutine(_pull);
        _pull = null;
        StopRope();
        EndTug();
    }

    private IEnumerator PullRoutine(PlayerInteractor interactor)
    {
        Transform player = interactor.transform;
        Vector3 from = player.position;
        HandsRig hands = FindAnyObjectByType<HandsRig>();
        float nextCreak = 0.5f;
        float tug = -1f, answerEnds = float.MaxValue;   // below zero: nothing holds the string
        StartRope();
        float t = 0f;
        while (t < PullSeconds)
        {
            if (!NightEvents.IsRunning || (player.position - from).sqrMagnitude > LetGoDistance * LetGoDistance)
            {
                _pull = null;
                StopRope();
                EndTug();
                yield break;
            }

            // Kept in this loop and not in a coroutine of its own, so that letting go ends both at once.
            if (t >= TugAt && tug < 0f && !GameFlags.Has(TugFlag))
            {
                tug = 0f;
                StopRope();
                BeginTug(player, hands);
            }
            if (tug >= 0f)
            {
                Jolt(tug);
                if (answerEnds == float.MaxValue && tug >= AnswerAfter)
                {
                    // Only now: letting go before the voice came must not lose it for good.
                    GameFlags.Set(TugFlag);
                    answerEnds = tug + Answer() + AfterAnswer;
                }
                tug += Time.deltaTime;
                yield return null;
                if (tug < answerEnds) continue;
                tug = -1f;
                EndTug();
                t = SlipsBackTo;
                nextCreak = t;
                StartRope();
            }

            if (t >= nextCreak)
            {
                nextCreak = t + Random.Range(0.45f, 0.75f);
                if (_rope == null || !_rope.isPlaying)
                    FoleyBank.Play(Foley.CradleCreak, transform.position + Vector3.up, Random.Range(0.4f, 0.65f), ProceduralAudio.Creak());
                if (hands != null) hands.ShowFor(1f);
            }
            t += Time.deltaTime;
            yield return null;
        }
        _pull = null;
        StopRope();
        TakeKey(interactor);
    }

    // ---------- What holds the other end ----------

    private PlayerLook _look;
    private HandsRig _tuggedHands;
    private Vector3 _keyRest;
    private bool _tugging;

    private void BeginTug(Transform player, HandsRig hands)
    {
        _tugging = true;
        AnyBusy = true;   // whoever walks the yard stands still for as long as this lasts
        _look = player.GetComponentInParent<PlayerLook>();
        _tuggedHands = hands;
        if (_hangingKey != null) _keyRest = _hangingKey.transform.localPosition;
        if (hands != null)
        {
            hands.SetFearSource("well_tug", 0.7f);
            hands.ShowFor(AnswerAfter + 3f);
        }
        Vector3 rim = transform.position + Vector3.up;
        FoleyBank.Play(Foley.WoodKnockInside, rim, 0.95f, ProceduralAudio.Thump());
        FoleyBank.Play(Foley.CradleCreak, rim, 0.9f, ProceduralAudio.Creak());
        HapticsService.Pulse(0.7f, 0.35f, 0.3f);
        TensionDirector tension = FindAnyObjectByType<TensionDirector>();
        if (tension != null) tension.AddFright(0.3f);
    }

    // Down and to the side in a blink, back up slowly; the string goes on trembling.
    private void Jolt(float t)
    {
        float pull = t < 0.07f ? t / 0.07f : Mathf.Exp(-(t - 0.07f) * 4.5f);
        if (_look != null)
            _look.AdditiveRotation = GameSettings.ReducedMotion ? Vector3.zero : new Vector3(13f * pull, 0f, 4f * pull);
        if (_hangingKey != null)
            _hangingKey.transform.localPosition = _keyRest + new Vector3(0f, -0.012f * pull, 0.006f * Mathf.Sin(t * 70f) * Mathf.Exp(-t * 1.4f));
    }

    /// <summary>Seconds the answer takes.</summary>
    private float Answer()
    {
        string locale = string.Empty;
        AudioClip clip = _answer != null ? _answer.Resolve(out locale) : null;
        float seconds = clip != null ? clip.length : 2.5f;
        if (clip != null)
        {
            GameObject host = new GameObject("WellAnswer");
            host.transform.position = transform.position + Vector3.down * ShaftDepth;
            AudioSource voice = host.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 3f;
            voice.maxDistance = 16f;
            voice.pitch = 0.94f;
            host.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1900f;
            host.AddComponent<AudioReverbFilter>().reverbPreset = AudioReverbPreset.Stoneroom;
            AudioRouting.Route(voice, AudioRouting.Bus.Voice);
            voice.clip = clip;
            voice.Play();
            Destroy(host, seconds / voice.pitch + 3f);   // the shaft rings on
        }
        HudMessages hud = FindAnyObjectByType<HudMessages>();
        if (hud != null) hud.ShowVoiceSubtitle("#voice.WELL_GRANDFATHER_01", seconds + 0.8f, locale, clip != null);
        return seconds;
    }

    private void EndTug()
    {
        if (!_tugging) return;
        _tugging = false;
        AnyBusy = _busy;
        if (_look != null) _look.AdditiveRotation = Vector3.zero;
        if (_hangingKey != null) _hangingKey.transform.localPosition = _keyRest;
        if (_tuggedHands != null) _tuggedHands.SetFearSource("well_tug", 0f);
        _look = null;
        _tuggedHands = null;
    }

    private void TakeKey(PlayerInteractor interactor)
    {
        GameFlags.Set(KeyTakenFlag);
        interactor.Inventory.Add(_keyItem);
        if (_hangingKey != null) _hangingKey.SetActive(false);
        FoleyBank.Play(Foley.IronSetDown, transform.position + Vector3.up, 0.6f, ProceduralAudio.Creak());
        KeyTaken?.Invoke();
    }

    // A source of its own, so letting go of the string silences it.
    private void StartRope()
    {
        AudioClip rope = FoleyBank.Get(Foley.RopePull);
        if (rope == null) return;
        if (_rope == null)
        {
            _rope = gameObject.AddComponent<AudioSource>();
            _rope.playOnAwake = false;
            _rope.spatialBlend = 1f;
            _rope.minDistance = 1.5f;
            _rope.maxDistance = 18f;
            AudioRouting.Route(_rope, AudioRouting.Bus.Sfx);
        }
        _rope.clip = rope;
        _rope.Play();
    }

    private void StopRope()
    {
        if (_rope != null) _rope.Stop();
    }

    private IEnumerator InspectRoutine()
    {
        SetBusy(true);
        GameFlags.Set("inspected_well_shaft");
        TensionDirector td = FindAnyObjectByType<TensionDirector>();
        HandsRig hands = FindAnyObjectByType<HandsRig>();
        _activeHands = hands;
        ColdSystem cold = FindAnyObjectByType<ColdSystem>();

        bool showEyes = !GameFlags.Has(EyesSeenFlag) && GameFlags.Has(KeyNoteFlag);
        if (_echoClip != null) AudioRouting.PlayOneShotAt(_echoClip, transform.position + Vector3.up * 0.8f, AudioRouting.Bus.Sfx, 0.92f);
        if (td != null) td.AddFright(showEyes ? 0.32f : 0.12f);

        if (!showEyes)
        {
            yield return new WaitForSeconds(2.5f);
            _activeHands = null;
            SetBusy(false);
            yield break;
        }

        yield return new WaitForSeconds(1.25f);

        // Chilling flash of two pale eyes staring up from the bottom of the frozen well!
        GameFlags.Set(EyesSeenFlag);
        if (_wellEyes != null) _wellEyes.SetActive(true);
        if (_stingClip != null) AudioRouting.PlayOneShotAt(_stingClip, transform.position + Vector3.up * 0.6f, AudioRouting.Bus.Sfx, 0.72f);
        if (hands != null) hands.SetFearSource("well_eyes", 0.75f);
        if (cold != null) cold.ApplyColdShock(0.05f, 0f);

        yield return new WaitForSeconds(0.75f);
        if (_wellEyes != null) _wellEyes.SetActive(false);
        if (hands != null) hands.SetFearSource("well_eyes", 0f);
        _activeHands = null;

        yield return new WaitForSeconds(0.4f);   // the string to the key is in view: let them grab it and run
        SetBusy(false);
    }
}
