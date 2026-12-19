using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds a moody live 3D winter-night atmosphere behind the Main Menu camera at runtime
/// (drifting snow particles, dark snowfield horizon, warm flickering village window silhouette,
/// and subtle winter wind ambience) so the main menu is never a flat solid colour.
/// </summary>
public class MainMenuAtmosphere : MonoBehaviour
{
    [SerializeField] private AudioClip _windClipOverride;

    private Light _hearthLight;
    private Transform _camTransform;
    private Transform _windowSilhouette;
    private Vector3 _camBasePos;
    private float _seed;
    private float _nextPassAt = 6f;
    private float _passProgress = -1f;
    private Volume _brightnessVolume;
    private ColorAdjustments _brightnessAdjustments;

    public static void EnsureInScene()
    {
        if (FindAnyObjectByType<MainMenuAtmosphere>() != null) return;
        GameObject root = new GameObject("MainMenuAtmosphere");
        root.AddComponent<MainMenuAtmosphere>();
    }

    private void Start()
    {
        _seed = Random.value * 50f;
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.015f, 0.022f, 0.042f, 1f);
            _camTransform = cam.transform;
            _camBasePos = _camTransform.position;
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.055f, 1f);
        RenderSettings.fogDensity = 0.06f;

        BuildWindowVignette();
        BuildSnowParticles();
        BuildWindAudio();
        BuildBrightnessVolume();
    }

    // GameSettings.ApplyBrightness only touches volumes that have an authored profile, and the menu has none,
    // so the Brightness slider did nothing here. This volume carries only the exposure override, the same way
    // the game scene's grading volume does.
    private void BuildBrightnessVolume()
    {
        GameObject go = new GameObject("MenuBrightnessVolume");
        go.transform.SetParent(transform, false);
        _brightnessVolume = go.AddComponent<Volume>();
        _brightnessVolume.isGlobal = true;
        _brightnessAdjustments = _brightnessVolume.profile.Add<ColorAdjustments>(false);
        ApplyMenuBrightness();
        GameSettings.SettingsChanged += ApplyMenuBrightness;
    }

    private void ApplyMenuBrightness()
    {
        if (_brightnessAdjustments == null) return;
        _brightnessAdjustments.postExposure.overrideState = true;
        _brightnessAdjustments.postExposure.value = GameSettings.Brightness;
    }

    private void OnDestroy() => GameSettings.SettingsChanged -= ApplyMenuBrightness;

    private void BuildWindowVignette()
    {
        Vector3 anchor = _camTransform != null
            ? _camTransform.position + _camTransform.forward * 7.5f + _camTransform.right * 2.2f
            : new Vector3(2.2f, 0.2f, 7.5f);

        GameObject house = new GameObject("MenuHouseSilhouette");
        house.transform.SetParent(transform, false);
        house.transform.position = anchor;
        if (_camTransform != null) house.transform.LookAt(_camTransform.position);

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? lit;
        if (lit == null || unlit == null) return;
        Material darkWall = new Material(lit) { color = new Color(0.04f, 0.045f, 0.055f) };
        Material warmPane = new Material(unlit);
        warmPane.color = new Color(0.95f, 0.56f, 0.20f, 1f);

        // Simple cabin wall + warm glowing window pane + wooden cross muntins + lurking dark silhouette behind the glass
        CreateBox("Wall", house.transform, new Vector3(0f, 0f, 0.25f), new Vector3(4.8f, 3.6f, 0.2f), darkWall);
        CreateBox("RoofEave", house.transform, new Vector3(0f, 1.85f, -0.05f), new Vector3(5.2f, 0.25f, 0.9f), darkWall);
        CreateBox("WindowGlow", house.transform, new Vector3(0f, 0.15f, 0.12f), new Vector3(1.1f, 1.35f, 0.04f), warmPane);
        CreateBox("MullionV", house.transform, new Vector3(0f, 0.15f, 0.06f), new Vector3(0.07f, 1.38f, 0.06f), darkWall);
        CreateBox("MullionH", house.transform, new Vector3(0f, 0.15f, 0.06f), new Vector3(1.14f, 0.07f, 0.06f), darkWall);

        // Tall eerie Karakoncolos shadow with two pale eyes occasionally gliding past the glowing cabin window
        GameObject sil = new GameObject("WindowSilhouette");
        sil.transform.SetParent(house.transform, false);
        sil.transform.localPosition = new Vector3(-1.4f, 0.05f, 0.09f);
        Material shadowMat = new Material(unlit) { color = new Color(0.015f, 0.015f, 0.02f, 1f) };
        Material eyeMat = new Material(unlit) { color = new Color(0.82f, 0.90f, 1.0f, 1f) };
        CreateBox("Body", sil.transform, new Vector3(0f, -0.15f, 0f), new Vector3(0.46f, 0.95f, 0.02f), shadowMat);
        CreateBox("Head", sil.transform, new Vector3(0f, 0.45f, 0f), new Vector3(0.24f, 0.28f, 0.02f), shadowMat);
        CreateBox("EyeL", sil.transform, new Vector3(-0.045f, 0.47f, -0.015f), new Vector3(0.022f, 0.014f, 0.01f), eyeMat);
        CreateBox("EyeR", sil.transform, new Vector3(0.045f, 0.47f, -0.015f), new Vector3(0.022f, 0.014f, 0.01f), eyeMat);
        sil.SetActive(false);
        _windowSilhouette = sil.transform;

        GameObject lightGo = new GameObject("HearthWindowLight");
        lightGo.transform.SetParent(house.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.15f, -0.55f);
        _hearthLight = lightGo.AddComponent<Light>();
        _hearthLight.type = LightType.Point;
        _hearthLight.color = new Color(1f, 0.55f, 0.2f);
        _hearthLight.range = 8f;
        _hearthLight.intensity = 2.4f;
        _hearthLight.shadows = LightShadows.None;
    }

    private void BuildSnowParticles()
    {
        GameObject snowGo = new GameObject("MenuSnow");
        snowGo.transform.SetParent(transform, false);
        snowGo.transform.position = _camTransform != null
            ? _camTransform.position + _camTransform.forward * 5f + Vector3.up * 3.5f
            : new Vector3(0f, 3.5f, 5f);

        ParticleSystem ps = snowGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
        main.startColor = new Color(0.82f, 0.88f, 0.96f, 0.55f);
        main.maxParticles = 240;

        var emission = ps.emission;
        emission.rateOverTime = 40f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(14f, 1f, 10f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(-0.9f, -0.35f);
        vel.y = new ParticleSystem.MinMaxCurve(-1.2f, -0.6f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

        var rend = ps.GetComponent<ParticleSystemRenderer>();
        // Round, alpha-blended flakes like the in-game snow (a bare Particles/Unlit material is opaque: square flakes).
        Material mat = RuntimeParticleMaterial.CreateSoftAlpha(new Color(0.88f, 0.92f, 1f, 1f));
        if (mat != null) rend.sharedMaterial = mat;
    }

    private void BuildWindAudio()
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.clip = _windClipOverride != null ? _windClipOverride : ProceduralAudio.Wind();
        src.loop = true;
        src.spatialBlend = 0f;
        src.volume = 0.34f;
        AudioRouting.Route(src, AudioRouting.Bus.Ambience);
        src.Play();
    }

    private static void CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        g.transform.localScale = scale;
        Collider c = g.GetComponent<Collider>();
        if (c != null) Destroy(c);
        g.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        if (_hearthLight != null)
        {
            float n = Mathf.PerlinNoise(_seed, t * 5.2f);
            _hearthLight.intensity = Mathf.Lerp(1.8f, 3.0f, n);
        }
        if (_camTransform != null)
        {
            _camTransform.position = GameSettings.ReducedMotion
                ? _camBasePos
                : _camBasePos + new Vector3(Mathf.Sin(t * 0.22f) * 0.08f, Mathf.Sin(t * 0.31f) * 0.04f, 0f);
        }
        if (_windowSilhouette != null)
        {
            if (_passProgress < 0f && t >= _nextPassAt)
            {
                _passProgress = 0f;
                _windowSilhouette.gameObject.SetActive(true);
            }
            if (_passProgress >= 0f)
            {
                _passProgress += Time.unscaledDeltaTime / 4.2f;
                if (_passProgress >= 1f)
                {
                    _passProgress = -1f;
                    _windowSilhouette.gameObject.SetActive(false);
                    _nextPassAt = t + Random.Range(11f, 18f);
                }
                else
                {
                    float x = Mathf.Lerp(-0.78f, 0.78f, _passProgress);
                    float bob = Mathf.Sin(_passProgress * Mathf.PI * 3f) * 0.025f;
                    _windowSilhouette.localPosition = new Vector3(x, 0.04f + bob, 0.09f);
                }
            }
        }
    }
}
