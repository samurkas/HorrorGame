using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Visceral supernatural reaction triggered immediately after Karakoncolos passes behind the player:
/// the player doubles over coughing/vomiting dark blood — camera heave, movement stumble, realistic
/// coughing/retching audio, mouth-level crimson spray, persistent wet blood puddle decal on the floor,
/// and a pulsing arterial-crimson screen vignette that slowly recedes.
/// </summary>
public class BloodCoughEffect : MonoBehaviour
{
    [Header("Audio")]
    [SerializeField] private AudioClip[] _coughClips;
    [SerializeField] private AudioClip _splatClip;

    [Header("Timing")]
    [SerializeField] private float _minCooldownSeconds = 42f;

    private FirstPersonController _fpc;
    private PlayerLook _look;
    private PlayerInputReader _input;
    private HandsRig _hands;
    private ColdSystem _cold;
    private TensionDirector _tension;
    private AmbientAudio _ambient;
    private HudMessages _hud;
    private Transform _cameraRoot;

    private AudioSource _audio;
    private Image _bloodOverlay;
    private Texture2D _overlayTex;
    private Sprite _overlaySprite;
    private Volume _bloodVolume;
    private VolumeProfile _bloodProfile;
    private ParticleSystem _bloodSpray;
    private Material _bloodDropMat;
    private Material _floorDecalMat;
    private Texture2D _floorDecalTex;
    private readonly List<GameObject> _spawnedDecals = new List<GameObject>();

    private bool _active;
    private float _nextAllowedAt;
    private int _fitCount;

    public bool IsActive => _active;

    private void Awake()
    {
        _fpc = GetComponent<FirstPersonController>();
        _look = GetComponent<PlayerLook>();
        _input = GetComponent<PlayerInputReader>();
        _hands = GetComponent<HandsRig>();
        _cold = GetComponent<ColdSystem>();
        _cameraRoot = transform.Find("CameraRoot");

        _audio = gameObject.AddComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.spatialBlend = 0f;
        AudioRouting.Route(_audio, AudioRouting.Bus.Sfx);
    }

    private void Start()
    {
        _tension = FindAnyObjectByType<TensionDirector>();
        _ambient = FindAnyObjectByType<AmbientAudio>();
        _hud = FindAnyObjectByType<HudMessages>();

        BuildOverlay();
        BuildBloodVolume();
        BuildBloodSpray();
        BuildFloorDecalMaterial();
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (_fpc != null)
        {
            _fpc.SpeedMultiplier = 1f;
            _fpc.AdditiveCameraOffset = Vector3.zero;
        }
        if (_look != null) _look.AdditiveRotation = Vector3.zero;
        if (_hands != null) _hands.SetFearSource("blood_cough", 0f);
        SetBloodVisuals(0f, 0f);
        _active = false;
    }

    private void OnDestroy()
    {
        if (_overlaySprite != null) Destroy(_overlaySprite);
        if (_overlayTex != null) Destroy(_overlayTex);
        if (_bloodProfile != null) Destroy(_bloodProfile);
        if (_bloodDropMat != null) Destroy(_bloodDropMat);
        if (_floorDecalMat != null) Destroy(_floorDecalMat);
        if (_floorDecalTex != null) Destroy(_floorDecalTex);
    }

    /// <summary>
    /// Called by BehindYouDirector right after a monster sweeps behind the player.
    /// Guarantees the first encounter triggers, then respects cooldown so it stays horrifying without feeling spammy.
    /// </summary>
    public void TriggerAfterPass(bool intense = false, bool force = false)
    {
        if (_active || !NightEvents.IsRunning) return;
        if (HideSpot.IsPlayerHidden || Flashback1985Director.IsRunning) return;
        if (_input != null && !_input.GameplayEnabled) return;
        if (!force && Time.time < _nextAllowedAt) return;
        if (!force && _fitCount > 0 && Random.value > (intense ? 0.85f : 0.68f)) return;

        _nextAllowedAt = Time.time + _minCooldownSeconds;
        StartCoroutine(CoughFitRoutine(intense));
    }

    private IEnumerator CoughFitRoutine(bool intense)
    {
        _active = true;
        _fitCount++;

        if (_ambient != null) _ambient.DuckForScare(3.8f);
        if (_tension != null) _tension.AddFright(intense ? 0.55f : 0.42f);
        if (_hands != null)
        {
            _hands.SetFearSource("blood_cough", 0.95f);
            _hands.ShowFor(4.4f);
        }
        if (_fpc != null) _fpc.SpeedMultiplier = 0.38f;

        // Play realistic visceral cough/vomit clip
        AudioClip clip = PickCoughClip();
        if (clip != null && _audio != null)
        {
            _audio.pitch = Random.Range(0.95f, 1.04f);
            _audio.PlayOneShot(clip, 0.95f);
        }

        if (_hud != null)
        {
            string msgKey = (_fitCount == 1) ? "#sys.blood_cough_first" : "#sys.blood_cough";
            _hud.ShowSystemMessage(msgKey, 4.6f, true);
        }

        bool reduced = GameSettings.ReducedMotion;
        float pitchScale = reduced ? 0.30f : 1.0f;
        float dropScale = reduced ? 0.35f : 1.0f;

        // Three coughing/heaving spasms over ~3.4s
        float duration = 3.4f;
        float elapsed = 0f;
        bool sprayed1 = false;
        bool sprayed2 = false;
        bool spawnedPool = false;

        while (elapsed < duration && NightEvents.IsRunning)
        {
            if (_input != null && !_input.GameplayEnabled) break;
            elapsed += Time.deltaTime;
            float u = elapsed / duration;

            // Three spasm peaks at ~0.22s, ~0.72s, and main wet heave at ~1.35s
            float s1 = Mathf.Exp(-Mathf.Pow((elapsed - 0.25f) / 0.14f, 2f));
            float s2 = Mathf.Exp(-Mathf.Pow((elapsed - 0.72f) / 0.16f, 2f));
            float s3 = Mathf.Exp(-Mathf.Pow((elapsed - 1.38f) / 0.28f, 2f)) * 1.25f;
            float spasm = Mathf.Clamp01(s1 * 0.75f + s2 * 0.88f + s3);

            // Involuntary head pitch downward toward floor + subtle dizzy roll
            float baseHunch = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.05f));
            float pitchDown = (baseHunch * 24f + spasm * 16f) * pitchScale;
            float roll = Mathf.Sin(elapsed * 7.5f) * spasm * 4.5f * pitchScale;
            if (_look != null) _look.AdditiveRotation = new Vector3(pitchDown, 0f, roll);
            if (_fpc != null) _fpc.AdditiveCameraOffset = new Vector3(0f, -(baseHunch * 0.18f + spasm * 0.11f) * dropScale, 0f);

            // Spray crimson blood droplets downward at cough 2 and main heave
            if (!sprayed1 && elapsed >= 0.65f)
            {
                sprayed1 = true;
                EmitBloodBurst(14);
            }
            if (!sprayed2 && elapsed >= 1.26f)
            {
                sprayed2 = true;
                EmitBloodBurst(28);
                if (_splatClip != null && _audio != null) _audio.PlayOneShot(_splatClip, 0.78f);
            }
            if (!spawnedPool && elapsed >= 1.48f)
            {
                spawnedPool = true;
                SpawnFloorBloodDecal();
                // Minor non-lethal shock so health bar pulses visibly
                if (_cold != null && _cold.Health > 0.22f) _cold.ApplyColdShock(0.03f, 0.05f);
            }

            // Crimson screen edge pulse + volume weight
            float pulse = Mathf.Clamp01(baseHunch * 0.65f + spasm * 0.55f);
            SetBloodVisuals(pulse * 0.72f, pulse * 0.85f);

            yield return null;
        }

        // Smoothly recover posture & speed (even after early break when opening a modal)
        if (_fpc != null) _fpc.SpeedMultiplier = 1f;
        Vector3 startOff = _fpc != null ? _fpc.AdditiveCameraOffset : Vector3.zero;
        Vector3 startRot = _look != null ? _look.AdditiveRotation : Vector3.zero;
        for (float rt = 0f; rt < 0.25f; rt += Time.unscaledDeltaTime)
        {
            float rk = 1f - (rt / 0.25f);
            if (_fpc != null) _fpc.AdditiveCameraOffset = startOff * rk;
            if (_look != null) _look.AdditiveRotation = startRot * rk;
            yield return null;
        }
        if (_fpc != null) _fpc.AdditiveCameraOffset = Vector3.zero;
        if (_look != null) _look.AdditiveRotation = Vector3.zero;
        if (_hands != null) _hands.SetFearSource("blood_cough", 0f);

        // Slowly fade crimson peripheral spatter over 6.5 seconds
        float fadeTime = 6.5f;
        float startOverlay = _bloodOverlay != null ? _bloodOverlay.color.a : 0f;
        float startVol = _bloodVolume != null ? _bloodVolume.weight : 0f;
        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            float k = 1f - (t / fadeTime);
            float ease = k * k;
            SetBloodVisuals(startOverlay * ease, startVol * ease);
            yield return null;
        }
        SetBloodVisuals(0f, 0f);

        PlaytestLog.Write("blood_cough", NightEvents.CurrentAct, NightEvents.NightSeconds, "fit=" + _fitCount);
        _active = false;
    }

    private AudioClip PickCoughClip()
    {
        if (_coughClips != null && _coughClips.Length > 0)
        {
            AudioClip c = _coughClips[(_fitCount - 1) % _coughClips.Length];
            if (c != null) return c;
        }
        return null;
    }

    private void SetBloodVisuals(float overlayAlpha, float volumeWeight)
    {
        if (_bloodOverlay != null)
        {
            Color c = _bloodOverlay.color;
            c.a = Mathf.Clamp01(overlayAlpha);
            _bloodOverlay.color = c;
        }
        if (_bloodVolume != null)
            _bloodVolume.weight = Mathf.Clamp01(volumeWeight);
    }

    private void EmitBloodBurst(int count)
    {
        if (_bloodSpray == null) return;
        _bloodSpray.Emit(count);
    }

    private void SpawnFloorBloodDecal()
    {
        if (_floorDecalMat == null) return;
        Vector3 fwd = transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();

        Vector3 probe = transform.position + fwd * 0.52f + Vector3.up * 0.8f;
        if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 2.6f, ~0, QueryTriggerInteraction.Ignore))
            return;

        // Cap persistent pools so memory stays bounded
        if (_spawnedDecals.Count >= 8)
        {
            if (_spawnedDecals[0] != null) Destroy(_spawnedDecals[0]);
            _spawnedDecals.RemoveAt(0);
        }

        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "BloodVomitDecal_" + _fitCount;
        Destroy(q.GetComponent<Collider>());
        q.transform.position = hit.point + hit.normal * 0.012f;
        q.transform.rotation = Quaternion.LookRotation(-hit.normal, Vector3.forward) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        float sz = Random.Range(0.42f, 0.62f);
        q.transform.localScale = new Vector3(sz, sz * Random.Range(0.85f, 1.15f), 1f);
        MeshRenderer mr = q.GetComponent<MeshRenderer>();
        mr.sharedMaterial = _floorDecalMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        _spawnedDecals.Add(q);
    }

    private void BuildOverlay()
    {
        GameObject hud = GameObject.Find("HUD");
        if (hud == null) return;

        Transform existing = hud.transform.Find("BloodOverlay");
        if (existing != null)
        {
            _bloodOverlay = existing.GetComponent<Image>();
        }
        else
        {
            GameObject go = new GameObject("BloodOverlay", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(hud.transform, false);
            Transform frost = hud.transform.Find("Frost");
            if (frost != null) go.transform.SetSiblingIndex(frost.GetSiblingIndex() + 1);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _bloodOverlay = go.GetComponent<Image>();
        }

        if (_bloodOverlay == null) return;
        _overlayTex = MakeBloodEdgeTexture(256);
        _overlaySprite = Sprite.Create(_overlayTex, new Rect(0, 0, _overlayTex.width, _overlayTex.height), new Vector2(0.5f, 0.5f));
        _bloodOverlay.sprite = _overlaySprite;
        _bloodOverlay.color = new Color(1f, 1f, 1f, 0f);
        _bloodOverlay.raycastTarget = false;
    }

    private void BuildBloodVolume()
    {
        GameObject go = new GameObject("BloodCoughVolume");
        go.transform.SetParent(transform, false);
        _bloodVolume = go.AddComponent<Volume>();
        _bloodVolume.isGlobal = true;
        _bloodVolume.priority = 10f;
        _bloodVolume.weight = 0f;

        // Add<T>(false): only the parameters set with Override() below take part in the blend.
        // Add<T>(true) would also override every other field with its neutral default, so at full
        // weight the cough pulled the house grade's exposure (+0.26 EV plus the player's Brightness
        // setting) and contrast back to zero, making the screen go dark and flat for players who had
        // raised Brightness.
        _bloodProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        var vig = _bloodProfile.Add<Vignette>(false);
        vig.color.Override(new Color(0.24f, 0.015f, 0.015f, 1f));
        vig.intensity.Override(0.46f);
        vig.smoothness.Override(0.55f);

        var ca = _bloodProfile.Add<ChromaticAberration>(false);
        ca.intensity.Override(0.48f);

        var caAdj = _bloodProfile.Add<ColorAdjustments>(false);
        caAdj.saturation.Override(-28f);
        caAdj.colorFilter.Override(new Color(1.0f, 0.84f, 0.82f, 1f));

        _bloodVolume.profile = _bloodProfile;
    }

    private void BuildBloodSpray()
    {
        Transform anchor = _cameraRoot != null ? _cameraRoot : transform;
        GameObject go = new GameObject("BloodSprayFX");
        go.transform.SetParent(anchor, false);
        go.transform.localPosition = new Vector3(0f, -0.14f, 0.24f);
        go.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);

        _bloodSpray = go.AddComponent<ParticleSystem>();
        var main = _bloodSpray.main;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.038f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.32f, 0.02f, 0.02f, 0.92f),
            new Color(0.14f, 0.01f, 0.01f, 0.85f));
        main.gravityModifier = 1.45f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 64;

        var em = _bloodSpray.emission;
        em.rateOverTime = 0f;

        var shape = _bloodSpray.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 22f;
        shape.radius = 0.02f;

        // Round alpha-blended droplets (a bare Particles/Unlit material is opaque and drew square drops).
        _bloodDropMat = RuntimeParticleMaterial.CreateSoftAlpha(new Color(0.36f, 0.02f, 0.02f, 0.95f));
        var rend = _bloodSpray.GetComponent<ParticleSystemRenderer>();
        if (_bloodDropMat != null) rend.sharedMaterial = _bloodDropMat;
        rend.shadowCastingMode = ShadowCastingMode.Off;
    }

    private void BuildFloorDecalMaterial()
    {
        _floorDecalTex = MakeFloorBloodPoolTexture(128);
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        _floorDecalMat = new Material(sh);
        _floorDecalMat.SetTexture("_BaseMap", _floorDecalTex);
        _floorDecalMat.SetColor("_BaseColor", Color.white);
        _floorDecalMat.SetFloat("_Smoothness", 0.82f);  // glossy wet fresh blood
        _floorDecalMat.SetFloat("_Metallic", 0.02f);
        _floorDecalMat.SetFloat("_Surface", 1f);
        _floorDecalMat.SetFloat("_Blend", 0f);
        _floorDecalMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        _floorDecalMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        _floorDecalMat.SetFloat("_ZWrite", 0f);
        _floorDecalMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        _floorDecalMat.SetOverrideTag("RenderType", "Transparent");
        _floorDecalMat.renderQueue = (int)RenderQueue.Transparent;
    }

    private static Texture2D MakeBloodEdgeTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[size * size];
        System.Random rng = new System.Random(91);
        // Generate organic crimson edge spatter + lower-screen droplets
        Vector3[] drops = new Vector3[22];
        for (int i = 0; i < drops.Length; i++)
        {
            float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float rad = 0.68f + (float)rng.NextDouble() * 0.42f;
            drops[i] = new Vector3(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad - 0.12f, 0.03f + (float)rng.NextDouble() * 0.065f);
        }
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float n = Mathf.PerlinNoise(u * 3.5f + 10f, v * 3.5f + 10f);
                float edge = Mathf.SmoothStep(0.72f, 1.38f, r + (n - 0.5f) * 0.28f);
                float spatter = 0f;
                for (int i = 0; i < drops.Length; i++)
                {
                    float du = u - drops[i].x;
                    float dv = (v - drops[i].y) * 0.85f;
                    float d = Mathf.Sqrt(du * du + dv * dv);
                    spatter = Mathf.Max(spatter, Mathf.SmoothStep(drops[i].z, drops[i].z * 0.25f, d) * 0.82f);
                }
                float a = Mathf.Clamp01(edge * 0.68f + spatter);
                Color col = Color.Lerp(new Color(0.28f, 0.018f, 0.018f), new Color(0.48f, 0.035f, 0.028f), n);
                px[y * size + x] = new Color(col.r, col.g, col.b, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeFloorBloodPoolTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[size * size];
        System.Random rng = new System.Random(143);
        Vector3[] blobs = new Vector3[14];
        blobs[0] = new Vector3(0f, 0f, 0.42f);
        for (int i = 1; i < blobs.Length; i++)
        {
            float a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float d = 0.22f + (float)rng.NextDouble() * 0.58f;
            blobs[i] = new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0.05f + (float)rng.NextDouble() * 0.14f);
        }
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float n = Mathf.PerlinNoise(u * 4.5f + 3f, v * 4.5f + 7f);
                float mask = 0f;
                for (int i = 0; i < blobs.Length; i++)
                {
                    float dist = Vector2.Distance(new Vector2(u, v), new Vector2(blobs[i].x, blobs[i].y));
                    mask = Mathf.Max(mask, Mathf.SmoothStep(blobs[i].z + (n - 0.5f) * 0.10f, blobs[i].z * 0.35f, dist));
                }
                Color c = Color.Lerp(new Color(0.11f, 0.008f, 0.008f), new Color(0.26f, 0.018f, 0.016f), n);
                px[y * size + x] = new Color(c.r, c.g, c.b, mask * 0.90f);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
