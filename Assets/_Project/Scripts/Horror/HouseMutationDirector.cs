using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The "living house": changes the house behind the player's back as the acts advance (wet snow footprints
/// creeping in from the front door, scratch marks on the corridor walls) and tries the front door latch now and
/// then. It writes nothing on screen. The indoor hunt itself lives in <see cref="HuntDirector"/>.
/// </summary>
public class HouseMutationDirector : MonoBehaviour
{
    private Transform _player;
    private Camera _cam;
    private PlayerInputReader _input;
    private TensionDirector _tension;
    private DoorVoiceSystem _doorVoice;
    private PhoneSystem _phone;
    private InterrogationSystem _interrogation;
    private BehindYouDirector _behind;
    private Door _frontDoor;

    private readonly List<GameObject> _act2Mutations = new List<GameObject>();
    private readonly List<GameObject> _act3Mutations = new List<GameObject>();
    private readonly List<GameObject> _act4Mutations = new List<GameObject>();
    private readonly List<Object> _runtimeAssets = new List<Object>();
    private bool _act2Applied;
    private bool _act3Applied;
    private bool _act4Applied;

    private float _nextRattleAt;

    /// <summary>Kept for the systems that wait while the house is being hunted.</summary>
    public bool IsHunting => HuntDirector.IsHunting;

    private void Start()
    {
        _cam = Camera.main;
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) _player = fpc.transform;
        _input = FindAnyObjectByType<PlayerInputReader>();
        _tension = FindAnyObjectByType<TensionDirector>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _interrogation = FindAnyObjectByType<InterrogationSystem>();
        _behind = FindAnyObjectByType<BehindYouDirector>();

        foreach (Door d in FindObjectsByType<Door>(FindObjectsInactive.Include))
            if (d.name == "Door_Front") _frontDoor = d;

        BuildRuntimeMutationProps();
        _nextRattleAt = Time.time + Random.Range(45f, 100f);
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _runtimeAssets.Count; i++)
            if (_runtimeAssets[i] != null) Destroy(_runtimeAssets[i]);
        _runtimeAssets.Clear();
    }

    private void Update()
    {
        if (!NightEvents.IsRunning || _player == null) return;
        if (_cam == null) _cam = Camera.main;
        int act = NightEvents.CurrentAct;

        // Apply Living House mutations silently while the player is looking away
        if (act >= 2 && !_act2Applied && PlayerFarFrom(new Vector3(3.75f, 0f, 1.5f), 4.2f))
        {
            _act2Applied = true;
            SetGroup(_act2Mutations, true);
        }
        if (act >= 3 && !_act3Applied && PlayerFarFrom(new Vector3(5.8f, 1.4f, 6.4f), 4.0f))
        {
            _act3Applied = true;
            SetGroup(_act3Mutations, true);
        }
        if (act >= 4 && !_act4Applied && PlayerFarFrom(new Vector3(11.3f, 1.55f, 8.61f), 3.8f))
        {
            _act4Applied = true;
            SetGroup(_act4Mutations, true);
        }

        // Occasional eerie rattle of the locked front door handle
        if (!IsHunting && Time.time >= _nextRattleAt && CanInterrupt())
        {
            _nextRattleAt = Time.time + Random.Range(55f, 160f);
            if (_frontDoor != null && !_frontDoor.IsOpen && act >= 2)
            {
                _frontDoor.Rattle(Random.Range(0.6f, 1.5f));
                if (_tension != null) _tension.AddFright(0.28f);
            }
        }
    }

    private bool PlayerFarFrom(Vector3 worldPos, float minDist)
    {
        if (_player == null) return false;
        if (Vector3.Distance(_player.position, worldPos) > minDist) return true;
        if (_cam == null) return false;
        Vector3 to = (worldPos - _cam.transform.position).normalized;
        return Vector3.Dot(_cam.transform.forward, to) < 0.05f;
    }

    private bool CanInterrupt()
    {
        if (_input != null && !_input.GameplayEnabled && !HideSpot.IsPlayerHidden) return false;
        if (_doorVoice != null && _doorVoice.EncounterActive) return false;
        if (_phone != null && _phone.Busy) return false;
        if (_interrogation != null && _interrogation.IsActive) return false;
        if (_behind != null && _behind.EncounterActive) return false;
        if (NightManager.StagedScene || CellarChild.IsPresent) return false;
        if (Flashback1985Director.IsRunning || InterrogationSystem.IsDawnPlaying) return false;
        return !EncounterDirector.Busy;
    }

    // ---------- Runtime Living-House Decals (Footprints + Charcoal Wall Scratches) ----------

    private void BuildRuntimeMutationProps()
    {
        // Keep at scene root (world space 1:1, NOT scaled by HouseRoot)
        GameObject root = new GameObject("LivingHouseMutations");

        // Act 2: Wet melted snow footprints creeping inside from Door_Front into Living Room (scaled world coords)
        Texture2D trackTex = MakeSnowTrackTex(64, 128);
        Material trackMat = MakeSimpleDecalMat(trackTex, true);
        _runtimeAssets.Add(trackTex); _runtimeAssets.Add(trackMat);
        for (int i = 0; i < 6; i++)
        {
            float sx = (i % 2 == 0) ? -0.20f : 0.20f;
            GameObject q = SpawnDecal(root.transform, "IndoorSnowTrack_" + i, trackMat,
                new Vector3(3.75f + sx, 0.015f, 0.65f + i * 0.72f), Vector3.up, 0.26f, 0.50f, i % 2 == 0 ? -6f : 7f);
            q.SetActive(false);
            _act2Mutations.Add(q);
        }

        // Act 3: Dark charcoal/blood wall scratch claw + tall tally marks along the corridor south wall
        Texture2D scratchTex = MakeWallScrawlTex(256, 128, 1);
        Material scratchMat = MakeSimpleDecalMat(scratchTex, false);
        _runtimeAssets.Add(scratchTex); _runtimeAssets.Add(scratchMat);
        GameObject sc1 = SpawnDecal(root.transform, "CorridorScrawl_Act3", scratchMat,
            new Vector3(5.8f, 1.65f, 6.39f), Vector3.forward, 1.45f, 0.68f, 2f);
        sc1.SetActive(false);
        _act3Mutations.Add(sc1);

        // Act 4: Deep ominous blood hand-drag streaks near Grandfather's room doorway (clear of Attic ladder)
        Texture2D bloodTex = MakeWallScrawlTex(256, 128, 2);
        Material bloodMat = MakeSimpleDecalMat(bloodTex, false);
        _runtimeAssets.Add(bloodTex); _runtimeAssets.Add(bloodMat);
        GameObject sc2 = SpawnDecal(root.transform, "CorridorScrawl_Act4", bloodMat,
            new Vector3(11.3f, 1.55f, 8.61f), -Vector3.forward, 1.35f, 0.72f, -3f);
        sc2.SetActive(false);
        _act4Mutations.Add(sc2);
    }

    private static void SetGroup(List<GameObject> list, bool active)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i] != null) list[i].SetActive(active);
    }

    private static GameObject SpawnDecal(Transform parent, string name, Material mat, Vector3 pos, Vector3 normal, float w, float h, float roll)
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.position = pos;
        Vector3 refUp = Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up;
        q.transform.rotation = Quaternion.LookRotation(-normal, refUp) * Quaternion.Euler(0f, 0f, roll);
        q.transform.localScale = new Vector3(w, h, 1f);
        MeshRenderer mr = q.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return q;
    }

    private static Material MakeSimpleDecalMat(Texture2D tex, bool glossy)
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", glossy ? 0.78f : 0.12f);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return m;
    }

    private static Texture2D MakeSnowTrackTex(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x / (float)w) * 2f - 1f;
                float v = (y / (float)h) * 2f - 1f;
                float sole = Mathf.Sqrt(Mathf.Pow(u / 0.56f, 2f) + Mathf.Pow((v - 0.25f) / 0.45f, 2f));
                float heel = Mathf.Sqrt(Mathf.Pow(u / 0.44f, 2f) + Mathf.Pow((v + 0.55f) / 0.30f, 2f));
                float m = Mathf.Max(Mathf.SmoothStep(1f, 0.55f, sole), Mathf.SmoothStep(1f, 0.55f, heel));
                float n = Mathf.PerlinNoise(u * 5f + 4f, v * 7f + 2f);
                px[y * w + x] = new Color(0.06f, 0.08f, 0.11f, m * (0.48f + 0.28f * n));
            }
        tex.SetPixels(px); tex.Apply();
        return tex;
    }

    private static Texture2D MakeWallScrawlTex(int w, int h, int variant)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color[] px = new Color[w * h];
        Color ink = variant == 1 ? new Color(0.06f, 0.05f, 0.05f) : new Color(0.24f, 0.025f, 0.02f);
        // Tall jagged tally marks + diagonal slash + claw drag streaks (deeply unsettling in flashlight beam)
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                float a = 0f;
                // 5 jagged vertical claw/tally gouges
                for (int k = 0; k < 5; k++)
                {
                    float cx = 0.16f + k * 0.16f + Mathf.Sin(v * 9f + k) * 0.015f;
                    float d = Mathf.Abs(u - cx);
                    float yMask = Mathf.SmoothStep(0.08f, 0.20f, v) * Mathf.SmoothStep(0.94f, 0.78f, v);
                    if (d < 0.016f) a = Mathf.Max(a, (1f - d / 0.016f) * yMask * 0.88f);
                }
                // Diagonal cross-out slash across the 5 marks
                float diag = Mathf.Abs((v - 0.18f) - (u - 0.10f) * 0.75f);
                if (u > 0.10f && u < 0.88f && diag < 0.022f)
                    a = Mathf.Max(a, (1f - diag / 0.022f) * 0.82f);
                float grain = Mathf.PerlinNoise(u * 26f, v * 26f);
                px[y * w + x] = new Color(ink.r, ink.g, ink.b, Mathf.Clamp01(a * (0.55f + 0.65f * grain)));
            }
        tex.SetPixels(px); tex.Apply();
        return tex;
    }
}
