using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Quiet supernatural reaction after Karakoncolos passes behind the player: Deniz raises the left hand to
/// the mouth, coughs, then looks at the palm and finds blood in it. Deliberately restrained: no screen
/// overlay, no camera heave, no slowdown, no floor pool and no HUD text, only the hand, the cough and the
/// blood in the palm, which dries away after a while.
/// </summary>
public class BloodCoughEffect : MonoBehaviour
{
    [Header("Audio")]
    [SerializeField] private AudioClip[] _coughClips;
    [SerializeField, Range(0f, 1f)] private float _coughVolume = 0.55f;

    [Header("Timing")]
    [SerializeField] private float _minCooldownSeconds = 90f;
    [SerializeField, Tooltip("How long the blood stays in the palm before it dries away.")]
    private float _bloodHoldSeconds = 25f;

    // Palm surface of the Hand_L mesh in hand-local space (measured on the rig) and its outward normal.
    private static readonly Vector3 PalmPoint = new Vector3(-0.004f, -0.02f, 0.01f);
    private static readonly Vector3 PalmNormal = new Vector3(0.72f, 0.45f, -0.32f);

    private PlayerInputReader _input;
    private HandsRig _hands;
    private TensionDirector _tension;
    private AmbientAudio _ambient;
    private AudioSource _audio;

    private Transform _bloodRoot;
    private Material _bloodMat;
    private Texture2D _bloodTex;
    private Coroutine _dryRoutine;

    private bool _active;
    private float _nextAllowedAt;
    private int _fitCount;

    public bool IsActive => _active;

    private void Awake()
    {
        _input = GetComponent<PlayerInputReader>();
        _hands = GetComponent<HandsRig>();

        _audio = gameObject.AddComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.spatialBlend = 0f;
        AudioRouting.Route(_audio, AudioRouting.Bus.Sfx);
    }

    private void Start()
    {
        _tension = FindAnyObjectByType<TensionDirector>();
        _ambient = FindAnyObjectByType<AmbientAudio>();
        BuildPalmBlood();
    }

    private void OnEnable()
    {
        NightEvents.NightFailed += OnNightFailed;
        NightEvents.NightCompleted += OnNightCompleted;
    }

    private void OnDisable()
    {
        NightEvents.NightFailed -= OnNightFailed;
        NightEvents.NightCompleted -= OnNightCompleted;
        ClearState();
    }

    private void OnNightFailed(string _, string __) => ClearState();

    private void OnNightCompleted(NightData _) => ClearState();

    /// <summary>Stops any running cough or drying coroutine and restores hands and palm blood.</summary>
    public void ClearState()
    {
        StopAllCoroutines();
        _dryRoutine = null;
        ResetHands();
        SetBlood(false, 0f);
        _active = false;
    }

    private void OnDestroy()
    {
        if (_bloodMat != null) Destroy(_bloodMat);
        if (_bloodTex != null) Destroy(_bloodTex);
    }

    /// <summary>
    /// Called by BehindYouDirector right after a monster sweeps behind the player (and by the 1985 flashback).
    /// The first encounter always triggers; later ones respect the cooldown and a chance roll.
    /// </summary>
    public void TriggerAfterPass(bool intense = false, bool force = false)
    {
        if (_active || !NightEvents.IsRunning) return;
        if (HideSpot.IsPlayerHidden || Flashback1985Director.IsRunning) return;
        if (_input != null && !_input.GameplayEnabled) return;
        if (!force && Time.time < _nextAllowedAt) return;
        if (!force && _fitCount > 0 && Random.value > (intense ? 0.6f : 0.4f)) return;

        _nextAllowedAt = Time.time + _minCooldownSeconds;
        StartCoroutine(CoughRoutine(intense));
    }

    /// <summary>Triggers the cough-and-blood-on-palm reaction once after surviving the first hunt catch.</summary>
    public bool TriggerForFirstCatch()
    {
        if (_active || !NightEvents.IsRunning) return false;
        if (HideSpot.IsPlayerHidden || Flashback1985Director.IsRunning) return false;
        if (_input != null && !_input.GameplayEnabled) return false;

        _nextAllowedAt = Time.time + _minCooldownSeconds;
        StartCoroutine(CoughRoutine(true));
        return true;
    }

    private IEnumerator CoughRoutine(bool intense)
    {
        _active = true;
        _fitCount++;
        if (_tension != null) _tension.AddFright(intense ? 0.3f : 0.22f);
        if (_ambient != null) _ambient.DuckForScare(1.6f);   // let the cough be heard, nothing more
        if (_hands != null) _hands.SetFearSource("blood_cough", 0.6f);

        // 1. Hand to the mouth, cough into it.
        yield return Blend(v => { if (_hands != null) _hands.MouthPose = v; }, 0f, 1f, 0.35f);
        if (!NightEvents.IsRunning) { ClearState(); yield break; }
        AudioClip clip = PickCoughClip();
        if (clip != null)
        {
            _audio.pitch = Random.Range(0.96f, 1.03f);
            _audio.PlayOneShot(clip, _coughVolume);
        }
        float coughHold = clip != null ? Mathf.Clamp(clip.length * 0.8f, 0.9f, 1.8f) : 1.2f;
        yield return Wait(coughHold);
        if (!NightEvents.IsRunning) { ClearState(); yield break; }

        // 2. Lower the hand and look at the palm: the blood is there.
        if (_dryRoutine != null) { StopCoroutine(_dryRoutine); _dryRoutine = null; }
        SetBlood(true, 0.12f);
        if (_hands != null) _hands.PalmPose = 1f;
        yield return Blend(v => { if (_hands != null) _hands.MouthPose = v; }, 1f, 0f, 0.45f);
        if (!NightEvents.IsRunning) { ClearState(); yield break; }
        yield return Wait(intense ? 2.6f : 2.1f);
        if (!NightEvents.IsRunning) { ClearState(); yield break; }

        // 3. Put the hand away; the blood stays until it dries.
        yield return Blend(v => { if (_hands != null) _hands.PalmPose = v; }, 1f, 0f, 0.5f);
        if (!NightEvents.IsRunning) { ClearState(); yield break; }
        ResetHands();
        _dryRoutine = StartCoroutine(DryRoutine());

        PlaytestLog.Write("blood_cough", NightEvents.CurrentAct, NightEvents.NightSeconds, "fit=" + _fitCount);
        _active = false;
    }

    private IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            if (!NightEvents.IsRunning || (_input != null && !_input.GameplayEnabled)) yield break;
            yield return null;
        }
    }

    private static IEnumerator Blend(System.Action<float> set, float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            set(Mathf.Lerp(from, to, t / seconds));
            yield return null;
        }
        set(to);
    }

    private IEnumerator DryRoutine()
    {
        yield return new WaitForSeconds(_bloodHoldSeconds);
        // Alpha-clip erosion: the stain breaks up and disappears instead of fading like a sticker.
        for (float t = 0f; t < 6f; t += Time.deltaTime)
        {
            SetBlood(true, Mathf.Lerp(0.12f, 1f, t / 6f));
            yield return null;
        }
        SetBlood(false, 0f);
        _dryRoutine = null;
    }

    private void ResetHands()
    {
        if (_hands == null) return;
        _hands.MouthPose = 0f;
        _hands.PalmPose = 0f;
        _hands.SetFearSource("blood_cough", 0f);
    }

    private AudioClip PickCoughClip()
    {
        if (_coughClips == null || _coughClips.Length == 0) return null;
        return _coughClips[(_fitCount - 1) % _coughClips.Length];
    }

    private void SetBlood(bool visible, float cutoff)
    {
        if (_bloodRoot == null) return;
        if (_bloodRoot.gameObject.activeSelf != visible) _bloodRoot.gameObject.SetActive(visible);
        if (_bloodMat != null) _bloodMat.SetFloat("_Cutoff", Mathf.Clamp01(cutoff));
    }

    // Three small alpha-clipped stains on the left palm. Parented to the hand, so they only show when it does.
    private void BuildPalmBlood()
    {
        Transform hand = _hands != null ? _hands.LeftHand : null;
        if (hand == null) return;

        _bloodTex = MakeStainTexture(128);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) return;
        _bloodMat = new Material(lit) { name = "PalmBlood (runtime)" };
        _bloodMat.SetTexture("_BaseMap", _bloodTex);
        _bloodMat.SetColor("_BaseColor", Color.white);
        _bloodMat.SetFloat("_Smoothness", 0.86f);   // wet
        _bloodMat.SetFloat("_Metallic", 0f);
        _bloodMat.SetFloat("_AlphaClip", 1f);
        _bloodMat.SetFloat("_Cutoff", 0.12f);
        _bloodMat.SetFloat("_Cull", (float)CullMode.Off);
        _bloodMat.EnableKeyword("_ALPHATEST_ON");
        _bloodMat.renderQueue = (int)RenderQueue.AlphaTest;

        GameObject root = new GameObject("PalmBlood");
        _bloodRoot = root.transform;
        _bloodRoot.SetParent(hand, false);
        Vector3 n = PalmNormal.normalized;
        AddStain(PalmPoint, n, new Vector2(0.075f, 0.065f), 20f);
        AddStain(PalmPoint + new Vector3(0.010f, -0.025f, 0.020f), n, new Vector2(0.040f, 0.050f), 75f);
        AddStain(PalmPoint + new Vector3(-0.008f, 0.030f, -0.020f), n, new Vector2(0.035f, 0.040f), 140f);
        root.SetActive(false);
    }

    private void AddStain(Vector3 localPos, Vector3 normal, Vector2 size, float roll)
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "Stain";
        Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(_bloodRoot, false);
        q.transform.localPosition = localPos + normal * 0.006f;
        q.transform.localRotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, roll);
        q.transform.localScale = new Vector3(size.x, size.y, 1f);
        Renderer r = q.GetComponent<Renderer>();
        r.sharedMaterial = _bloodMat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    private static float Smooth01(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static Texture2D MakeStainTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        System.Random rng = new System.Random(7);
        Vector3[] blobs = new Vector3[16];
        blobs[0] = new Vector3(0f, 0f, 0.42f);
        for (int i = 1; i < blobs.Length; i++)
        {
            float a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float d = 0.15f + (float)rng.NextDouble() * 0.6f;
            blobs[i] = new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0.05f + (float)rng.NextDouble() * 0.12f);
        }
        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float n = Mathf.PerlinNoise(u * 5f + 3f, v * 5f + 9f);
                float mask = 0f;
                for (int i = 0; i < blobs.Length; i++)
                {
                    float dist = Vector2.Distance(new Vector2(u, v), new Vector2(blobs[i].x, blobs[i].y));
                    // 1 inside the blob, 0 outside, with a noisy edge.
                    mask = Mathf.Max(mask, 1f - Smooth01(blobs[i].z * 0.7f, blobs[i].z + 0.04f, dist + (n - 0.5f) * 0.08f));
                }
                // Interior noise lets the alpha-clip erode the stain unevenly as it dries.
                float alpha = mask * Mathf.Lerp(0.55f, 1f, n);
                Color c = Color.Lerp(new Color(0.16f, 0.005f, 0.008f), new Color(0.34f, 0.02f, 0.02f), n);
                px[y * size + x] = new Color(c.r, c.g, c.b, alpha);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
