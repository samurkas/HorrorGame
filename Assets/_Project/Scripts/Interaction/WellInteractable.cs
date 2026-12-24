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
/// </summary>
public class WellInteractable : MonoBehaviour, IInteractable
{
    private const string EyesSeenFlag = "well_eyes_seen";
    private const string KeyNoteFlag = "read_well_key";
    // Same flag a PickupItem of this name would set, so objective leads and tools can read it.
    private const string KeyTakenFlag = "picked_Pickup_GrandfatherKey";

    private const float PullSeconds = 3f;
    private const float LetGoDistance = 1.2f;   // metres stepped away from where the pull began

    [SerializeField] private AudioClip _echoClip;
    [SerializeField] private AudioClip _stingClip;
    [SerializeField] private ItemData _keyItem;
    [SerializeField] private GameObject _hangingKey;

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
    }

    private IEnumerator PullRoutine(PlayerInteractor interactor)
    {
        Transform player = interactor.transform;
        Vector3 from = player.position;
        HandsRig hands = FindAnyObjectByType<HandsRig>();
        float nextCreak = 0.5f;
        StartRope();
        for (float t = 0f; t < PullSeconds; t += Time.deltaTime)
        {
            if (!NightEvents.IsRunning || (player.position - from).sqrMagnitude > LetGoDistance * LetGoDistance)
            {
                _pull = null;
                StopRope();
                yield break;
            }
            if (t >= nextCreak)
            {
                nextCreak = t + Random.Range(0.45f, 0.75f);
                if (_rope == null || !_rope.isPlaying)
                    FoleyBank.Play(Foley.CradleCreak, transform.position + Vector3.up, Random.Range(0.4f, 0.65f), ProceduralAudio.Creak());
                if (hands != null) hands.ShowFor(1f);
            }
            yield return null;
        }
        _pull = null;
        TakeKey(interactor);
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
