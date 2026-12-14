using UnityEngine;

/// <summary>
/// Builds a moody live 3D winter-night atmosphere behind the Main Menu camera at runtime
/// (drifting snow particles, dark snowfield horizon, warm flickering village window silhouette,
/// and subtle winter wind ambience) so the main menu is never a flat solid colour.
/// </summary>
public class MainMenuAtmosphere : MonoBehaviour
{
    private Light _hearthLight;
    private Transform _camTransform;
    private Vector3 _camBasePos;
    private float _seed;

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
    }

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
        Material darkWall = new Material(lit) { color = new Color(0.04f, 0.045f, 0.055f) };
        Material warmPane = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? lit);
        warmPane.color = new Color(0.95f, 0.56f, 0.20f, 1f);

        // Simple cabin wall + warm glowing window pane + wooden cross muntins
        CreateBox("Wall", house.transform, new Vector3(0f, 0f, 0.25f), new Vector3(4.2f, 3.2f, 0.2f), darkWall);
        CreateBox("WindowGlow", house.transform, new Vector3(0f, 0.15f, 0.12f), new Vector3(1.1f, 1.35f, 0.04f), warmPane);
        CreateBox("MullionV", house.transform, new Vector3(0f, 0.15f, 0.08f), new Vector3(0.07f, 1.38f, 0.06f), darkWall);
        CreateBox("MullionH", house.transform, new Vector3(0f, 0.15f, 0.08f), new Vector3(1.14f, 0.07f, 0.06f), darkWall);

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
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
        if (sh != null)
        {
            Material mat = new Material(sh) { color = new Color(0.88f, 0.92f, 1f, 0.65f) };
            rend.sharedMaterial = mat;
        }
    }

    private void BuildWindAudio()
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.clip = ProceduralAudio.Wind();
        src.loop = true;
        src.spatialBlend = 0f;
        src.volume = 0.28f * AudioRouting.GetBusVolume(AudioRouting.Bus.Ambience);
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
        if (_camTransform != null && !GameSettings.ReducedMotion)
        {
            _camTransform.position = _camBasePos + new Vector3(Mathf.Sin(t * 0.22f) * 0.08f, Mathf.Sin(t * 0.31f) * 0.04f, 0f);
        }
    }
}
