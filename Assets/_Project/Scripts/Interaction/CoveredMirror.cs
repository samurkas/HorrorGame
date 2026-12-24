using System.Collections;
using UnityEngine;

/// <summary>
/// The tall mirror under a sheet in Grandfather's room (Covered_Mirror). Pulling the sheet off breaks the third
/// rule: the cloth slides to the floor, the glass starts reflecting and what was behind it becomes available.
/// The sheet stays nailed down until the chest in the same room has been opened.
/// The object's -Z axis faces into the room. The sheet is generated here and animated vertex by vertex.
/// </summary>
public class CoveredMirror : MonoBehaviour, IInteractable
{
    public const string UncoveredFlag = "mirror_uncovered";
    private const string ChestFlag = "chest_open";

    /// <summary>Raised when the sheet starts to fall (never for a mirror restored from a save).</summary>
    public static event System.Action<CoveredMirror> Uncovered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain() => Uncovered = null;

    private const int Columns = 16;
    private const int Rows = 24;

    [SerializeField] private GameObject _glass;       // holds the "MirrorGlass" quad; inactive while covered
    [SerializeField] private GameObject[] _reveal;    // barn key, Tape 4, the writing only a mirror can read
    [SerializeField] private Material _sheetMaterial;
    [SerializeField] private float _sheetWidth = 0.98f;
    [SerializeField] private float _sheetTopY = 0.66f;    // local height of the top edge
    [SerializeField] private float _sheetHeight = 1.6f;
    [SerializeField] private float _fallSeconds = 0.95f;
    [SerializeField] private float _renderDistance = 5.5f;
    [SerializeField] private AudioClip[] _clothDrag;
    [SerializeField] private AudioClip[] _clothFall;

    private Mesh _sheet;
    private Vector3[] _vertices;
    private PlanarMirror _mirror;
    private Transform _player;
    private float _checkTimer;
    private bool _uncovered;
    private HudMessages _hud;

    public string GetPrompt() => _uncovered ? string.Empty : "#prompt.uncover_mirror";

    private IEnumerator Start()
    {
        // Belt and braces: the writing behind the player must never be visible to the eye itself.
        Camera main = Camera.main;
        int layer = LayerMask.NameToLayer(HandMirror.LayerName);
        if (main != null && layer >= 0) main.cullingMask &= ~(1 << layer);

        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) _player = fpc.transform;
        _hud = FindAnyObjectByType<HudMessages>();

        _uncovered = GameFlags.Has(UncoveredFlag);
        BuildSheet();
        SetRevealed(false);
        if (!_uncovered) yield break;

        // One frame later, so scene-wide searches for the corridor mirror have already run.
        yield return null;
        PoseSheet(1f);
        ShowGlass();
        SetRevealed(true);
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (_uncovered) return;
        if (!GameFlags.Has(ChestFlag))
        {
            AudioRouting.PlayOneShotAt(ProceduralAudio.Creak(), transform.position, AudioRouting.Bus.Sfx, 0.25f);
            if (_hud != null) _hud.ShowSystemMessage("#sys.sheet_nailed", 3.5f, true);
            return;
        }
        _uncovered = true;
        GameFlags.Set(UncoveredFlag);
        StartCoroutine(UncoverRoutine());
        Uncovered?.Invoke(this);
    }

    private IEnumerator UncoverRoutine()
    {
        ShowGlass();   // behind the cloth; it comes into sight as the sheet slides down
        PlayRandom(_clothDrag, 0.9f);

        float t = 0f;
        float seconds = Mathf.Max(0.1f, _fallSeconds);
        while (t < 1f)
        {
            t += Time.deltaTime / seconds;
            PoseSheet(Mathf.Clamp01(t));
            yield return null;
        }

        PlayRandom(_clothFall, 0.8f);
        SetRevealed(true);
    }

    private void Update()
    {
        // The reflection costs a camera render: only pay for it when the player is close to this room.
        if (_mirror == null || _player == null) return;
        _checkTimer -= Time.deltaTime;
        if (_checkTimer > 0f) return;
        _checkTimer = 0.25f;
        _mirror.enabled = (_player.position - transform.position).sqrMagnitude < _renderDistance * _renderDistance;
    }

    private void OnDestroy()
    {
        if (_sheet != null) Destroy(_sheet);
    }

    private void ShowGlass()
    {
        // Nothing left to use here, and the box must not sit between the player and what is on the ledge.
        Collider box = GetComponent<Collider>();
        if (box != null) box.enabled = false;

        if (_glass == null) return;
        // Added at runtime so that the corridor mirror stays the only PlanarMirror other systems can find at load.
        _mirror = _glass.GetComponent<PlanarMirror>();
        if (_mirror == null) _mirror = _glass.AddComponent<PlanarMirror>();
        _glass.SetActive(true);
    }

    private void SetRevealed(bool revealed)
    {
        if (_reveal == null) return;
        for (int i = 0; i < _reveal.Length; i++)
        {
            if (_reveal[i] == null) continue;
            PickupItem pick = _reveal[i].GetComponent<PickupItem>();
            if (revealed && pick != null && pick.AlreadyTakenInSave()) continue;
            _reveal[i].SetActive(revealed);
        }
    }

    private void PlayRandom(AudioClip[] clips, float volume)
    {
        if (clips == null || clips.Length == 0) return;
        AudioRouting.PlayOneShotAt(clips[Random.Range(0, clips.Length)], transform.position, AudioRouting.Bus.Sfx, volume);
    }

    // ---------- Sheet ----------

    private void BuildSheet()
    {
        GameObject go = new GameObject("Sheet");
        go.transform.SetParent(transform, false);

        _vertices = new Vector3[(Columns + 1) * (Rows + 1)];
        Vector2[] uv = new Vector2[_vertices.Length];
        int[] triangles = new int[Columns * Rows * 6];
        int t = 0;
        for (int y = 0; y <= Rows; y++)
        {
            for (int x = 0; x <= Columns; x++)
            {
                int i = y * (Columns + 1) + x;
                uv[i] = new Vector2(x / (float)Columns, 1f - y / (float)Rows);
                if (x == Columns || y == Rows) continue;
                int below = i + Columns + 1;
                triangles[t++] = i; triangles[t++] = i + 1; triangles[t++] = below;
                triangles[t++] = i + 1; triangles[t++] = below + 1; triangles[t++] = below;
            }
        }

        _sheet = new Mesh { name = "MirrorSheet" };
        _sheet.MarkDynamic();
        _sheet.vertices = _vertices;
        _sheet.uv = uv;
        _sheet.triangles = triangles;
        PoseSheet(0f);

        go.AddComponent<MeshFilter>().sharedMesh = _sheet;
        go.AddComponent<MeshRenderer>().sharedMaterial = _sheetMaterial;
    }

    /// <summary>0 = hanging over the frame, 1 = heaped on the floor in front of it.</summary>
    private void PoseSheet(float fall)
    {
        if (_sheet == null) return;
        Vector3 p = transform.position;
        float floor = transform.InverseTransformPoint(new Vector3(p.x, 0f, p.z)).y + 0.012f;
        float drop = (_sheetTopY - floor) * fall * fall;   // accelerates like falling cloth

        for (int y = 0; y <= Rows; y++)
        {
            float v = y / (float)Rows;
            for (int x = 0; x <= Columns; x++)
            {
                float u = x / (float)Columns;
                float noise = Mathf.PerlinNoise(u * 5.3f, v * 7.1f);
                float folds = Mathf.Sin(u * Mathf.PI * 7f + noise * 2f) * 0.028f * Mathf.Lerp(0.25f, 1f, v);

                float px = (u - 0.5f) * _sheetWidth * Mathf.Lerp(0.94f, 1.08f, v);
                float py = _sheetTopY - v * _sheetHeight + Mathf.Sin(u * Mathf.PI) * 0.03f * (1f - v);
                float pz = -0.075f - folds - 0.02f * Mathf.Sin(u * Mathf.PI);

                float y1 = py - drop;
                float excess = floor - y1;   // what would be under the floor slides out into the room instead
                if (excess > 0f)
                {
                    y1 = floor + noise * 0.09f * Mathf.Clamp01(excess * 4f);
                    pz -= excess * 0.34f + Mathf.Sin(excess * 19f + u * 9f) * 0.035f;
                    px += (noise - 0.5f) * excess * 0.3f;
                }
                _vertices[y * (Columns + 1) + x] = new Vector3(px, y1, pz);
            }
        }

        _sheet.vertices = _vertices;
        _sheet.RecalculateNormals();
        _sheet.RecalculateBounds();
    }
}
