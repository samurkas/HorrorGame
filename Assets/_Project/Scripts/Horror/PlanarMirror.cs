using UnityEngine;

/// <summary>
/// Lightweight real-time planar mirror reflection for the cracked hallway mirror (Mirror_Cache).
/// Renders a low-overhead 256x384 reflection camera only when the player is nearby and looking
/// roughly toward the mirror, so the player sees the corridor, their flashlight, and anything
/// standing behind them inside the tarnished antique glass.
/// </summary>
public class PlanarMirror : MonoBehaviour
{
    [SerializeField] private Renderer _glassRenderer;
    [SerializeField] private int _textureWidth = 256;
    [SerializeField] private int _textureHeight = 384;
    [SerializeField] private float _activeDistance = 8.5f;
    [SerializeField] private Color _mirrorTint = new Color(0.76f, 0.80f, 0.84f, 1f);

    private Camera _mirrorCam;
    private RenderTexture _rt;
    private Material _mirrorMat;
    private Camera _mainCam;
    private PlayerInputReader _input;
    private float _glitchUntil;

    /// <summary>Briefly freezes/lags the live reflection for eerie sanity hallucinations.</summary>
    public void TriggerGlitch(float seconds) => _glitchUntil = Mathf.Max(_glitchUntil, Time.time + seconds);

    private void Start()
    {
        if (_glassRenderer == null)
        {
            Transform g = transform.Find("MirrorGlass");
            if (g != null) _glassRenderer = g.GetComponent<Renderer>();
        }
        if (_glassRenderer == null) return;
        _input = FindAnyObjectByType<PlayerInputReader>();

        _rt = new RenderTexture(_textureWidth, _textureHeight, 16, RenderTextureFormat.DefaultHDR);
        _rt.name = "CorridorMirrorRT";
        _rt.filterMode = FilterMode.Bilinear;
        _rt.Create();

        // Unlit live reflection surface (tarnished cracks & antique frame sit on a transparent overlay right in front)
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        _mirrorMat = new Material(sh);
        _mirrorMat.SetTexture("_BaseMap", _rt);
        _mirrorMat.SetColor("_BaseColor", _mirrorTint);
        // Mirror horizontally so reflection behaves like real glass
        _mirrorMat.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
        _mirrorMat.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
        _glassRenderer.sharedMaterial = _mirrorMat;

        GameObject camGo = new GameObject("MirrorReflectionCam");
        camGo.transform.SetParent(transform, false);
        _mirrorCam = camGo.AddComponent<Camera>();
        _mirrorCam.targetTexture = _rt;
        _mirrorCam.enabled = false;   // manual on-demand render for high FPS
        _mirrorCam.nearClipPlane = 0.15f;
        _mirrorCam.farClipPlane = 22f;
        _mirrorCam.fieldOfView = 52f;
        _mirrorCam.allowHDR = true;
        _mirrorCam.clearFlags = CameraClearFlags.SolidColor;
        _mirrorCam.backgroundColor = new Color(0.01f, 0.012f, 0.018f, 1f);
        // Things the main camera never draws still show in a mirror.
        int mirrorOnly = LayerMask.NameToLayer(HandMirror.LayerName);
        if (mirrorOnly >= 0) _mirrorCam.cullingMask |= 1 << mirrorOnly;
        _mirrorCam.cullingMask &= ~(1 << HandsRig.ViewModelLayer);
        // Hide the mirror's own glass from its reflection camera by pushing near plane past the surface
    }

    private void OnDestroy()
    {
        if (_mirrorCam != null) _mirrorCam.targetTexture = null;
        if (_rt != null) { _rt.Release(); Destroy(_rt); }
        if (_mirrorMat != null) Destroy(_mirrorMat);
    }

    private void LateUpdate()
    {
        if (_mirrorCam == null || _glassRenderer == null || Time.timeScale <= 0f) return;
        if (_input != null && !_input.GameplayEnabled && !HideSpot.IsPlayerHidden) return;
        if (_mainCam == null) _mainCam = Camera.main;
        if (_mainCam == null) return;

        // Mirror front normal points along -transform.forward (south into corridor from north wall)
        Vector3 mirrorPos = _glassRenderer.transform.position;
        Vector3 normal = -transform.forward;
        Vector3 toCam = _mainCam.transform.position - mirrorPos;
        float dist = toCam.magnitude;

        // Only render when player is in front of the mirror and within corridor range
        if (dist > _activeDistance || Vector3.Dot(normal, toCam) < 0.05f) return;
        if (Vector3.Dot(_mainCam.transform.forward, -toCam / Mathf.Max(dist, 0.01f)) < -0.15f) return;
        // During a sanity hallucination glitch, freeze the reflection briefly so the mirror lags behind!
        if (Time.time < _glitchUntil) return;

        // Compute planar reflected camera position & orientation
        Vector3 reflectedPos = _mainCam.transform.position - 2f * Vector3.Dot(toCam, normal) * normal;
        Vector3 lookDir = Vector3.Reflect(_mainCam.transform.forward, normal);
        Vector3 upDir = Vector3.Reflect(_mainCam.transform.up, normal);
        if (lookDir.sqrMagnitude < 0.001f) return;

        _mirrorCam.transform.position = reflectedPos;
        _mirrorCam.transform.rotation = Quaternion.LookRotation(lookDir, upDir);
        _mirrorCam.nearClipPlane = 0.05f;
        _mirrorCam.ResetProjectionMatrix();

        // Oblique near-clip plane along the mirror surface clips the solid north wall behind the glass at all viewing angles.
        Vector3 offsetPos = mirrorPos + normal * 0.04f;
        Matrix4x4 w2c = _mirrorCam.worldToCameraMatrix;
        Vector3 cpos = w2c.MultiplyPoint(offsetPos);
        Vector3 cnormal = w2c.MultiplyVector(normal).normalized;
        Vector4 clipPlane = new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
        _mirrorCam.projectionMatrix = _mirrorCam.CalculateObliqueMatrix(clipPlane);

        // Temporarily hide mirror glass so camera looks cleanly out into the corridor
        _glassRenderer.enabled = false;
        _mirrorCam.Render();
        _glassRenderer.enabled = true;
    }
}
