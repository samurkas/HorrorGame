using UnityEngine;

/// <summary>
/// Real-time reflection for the wall mirrors (the cracked one in the hall and Grandfather's covered one).
/// A second camera stands where the player's eye would be behind the wall and looks out through the glass: its
/// picture is cut exactly to the four corners of the glass, so every point of the mirror shows what a real one would,
/// from any angle. Renders only while the player is near and roughly facing the mirror.
/// </summary>
public class PlanarMirror : MonoBehaviour
{
    [SerializeField] private Renderer _glassRenderer;
    [SerializeField] private int _textureWidth = 512;
    [SerializeField] private int _textureHeight = 768;
    [SerializeField] private float _activeDistance = 8.5f;
    [SerializeField] private Color _mirrorTint = new Color(0.76f, 0.80f, 0.84f, 1f);

    private Camera _mirrorCam;
    private RenderTexture _rt;
    private Material _mirrorMat;
    private Camera _mainCam;
    private PlayerInputReader _input;
    private float _glitchUntil;
    private Vector2 _halfSize;   // of the glass, in metres
    private Rect _window;        // the glass as the reflected eye sees it, one metre away
    private float _glassDistance;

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

        // The glass is measured in its own space, so a mirror hung at any angle works.
        MeshFilter mesh = _glassRenderer.GetComponent<MeshFilter>();
        Bounds local = mesh != null ? mesh.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);
        Vector3 scale = _glassRenderer.transform.lossyScale;
        _halfSize = new Vector2(Mathf.Abs(local.extents.x * scale.x), Mathf.Abs(local.extents.y * scale.y));

        int shrink = QualitySettings.GetQualityLevel() <= 0 ? 2 : 1;
        _rt = new RenderTexture(_textureWidth / shrink, _textureHeight / shrink, 16, RenderTextureFormat.DefaultHDR);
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
        _mirrorCam.allowHDR = true;
        _mirrorCam.clearFlags = CameraClearFlags.SolidColor;
        _mirrorCam.backgroundColor = new Color(0.01f, 0.012f, 0.018f, 1f);
        // Things the main camera never draws still show in a mirror.
        int mirrorOnly = LayerMask.NameToLayer(HandMirror.LayerName);
        if (mirrorOnly >= 0) _mirrorCam.cullingMask |= 1 << mirrorOnly;
        _mirrorCam.cullingMask &= ~(1 << HandsRig.ViewModelLayer);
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

        Aim(_mainCam.transform.position);
        // The near plane lies just in front of the glass, so the wall behind it is never in the way.
        float near = _glassDistance + 0.04f;
        _mirrorCam.nearClipPlane = near;
        _mirrorCam.projectionMatrix = Matrix4x4.Frustum(_window.xMin * near, _window.xMax * near, _window.yMin * near, _window.yMax * near,
            near, _mirrorCam.farClipPlane);

        // Temporarily hide mirror glass so camera looks cleanly out into the corridor
        _glassRenderer.enabled = false;
        _mirrorCam.Render();
        _glassRenderer.enabled = true;
    }

    // Puts the camera at the reflection of the eye, looking straight out of the glass.
    private void Aim(Vector3 eye)
    {
        Vector3 normal = -transform.forward;
        Vector3 glass = _glassRenderer.transform.position;
        Vector3 up = _glassRenderer.transform.up;
        _glassDistance = Mathf.Max(0.05f, Vector3.Dot(eye - glass, normal));
        Transform cam = _mirrorCam.transform;
        cam.SetPositionAndRotation(eye - 2f * Vector3.Dot(eye - glass, normal) * normal, Quaternion.LookRotation(normal, up));
        Vector3 centre = Quaternion.Inverse(cam.rotation) * (glass - cam.position);
        _window = Rect.MinMaxRect((centre.x - _halfSize.x) / _glassDistance, (centre.y - _halfSize.y) / _glassDistance,
            (centre.x + _halfSize.x) / _glassDistance, (centre.y + _halfSize.y) / _glassDistance);
    }

    /// <summary>
    /// Whether the eye sees this world point in the glass (nothing solid is looked for). The margin keeps the point
    /// away from the frame: 0 is the edge itself, 0.5 the middle.
    /// </summary>
    public bool Shows(Vector3 eye, Vector3 point, float margin = 0.08f)
    {
        if (_mirrorCam == null) return false;
        Aim(eye);
        Vector3 p = Quaternion.Inverse(_mirrorCam.transform.rotation) * (point - _mirrorCam.transform.position);
        if (p.z <= _glassDistance + 0.05f) return false;
        float x = Mathf.InverseLerp(_window.xMin, _window.xMax, p.x / p.z), y = Mathf.InverseLerp(_window.yMin, _window.yMax, p.y / p.z);
        return x > margin && x < 1f - margin && y > margin && y < 1f - margin;
    }
}
