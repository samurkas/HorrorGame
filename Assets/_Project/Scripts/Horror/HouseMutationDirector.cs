using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dynamic "Living House" horror controller + Graduated Act 3-5 Lethal Indoor Hunt!
/// 1) Mutates the house behind the player's back as Acts advance: wet snow footprints creeping inside from
///    the front door, eerie charcoal/blood wall scratch writings ("ADINI SÖYLE", "YUSUF ÜŞÜYOR"), and
///    random front-door latch rattling.
/// 2) Implements the user-approved Graduated Difficulty curve:
///    - Acts 1-2: Psychological horror, behind-you passes, blood-coughing (NO unfair early deaths).
///    - Acts 3-5 (after power cut / cellar opening): Real lethal indoor hunts where Karakoncolos stalks the
///      corridor — players must duck into a HideSpot (Wardrobe) and hold breath (Space) until it passes!
/// </summary>
public class HouseMutationDirector : MonoBehaviour
{
    [Header("Audio")]
    [SerializeField] private AudioClip _huntStepClip;
    [SerializeField] private AudioClip _huntBreathClip;
    [SerializeField] private AudioClip _huntStingClip;
    [SerializeField] private AudioClip _atticDragClip;

    private Transform _player;
    private Camera _cam;
    private PlayerInputReader _input;
    private ColdSystem _cold;
    private TensionDirector _tension;
    private AmbientAudio _ambient;
    private HudMessages _hud;
    private Flashlight _flashlight;
    private DoorVoiceSystem _doorVoice;
    private PhoneSystem _phone;
    private InterrogationSystem _interrogation;
    private EndingController _ending;
    private BehindYouDirector _behind;
    private Door _frontDoor;
    private Door _bedroomDoor;
    private Transform _figureHunter;

    private readonly List<GameObject> _act2Mutations = new List<GameObject>();
    private readonly List<GameObject> _act3Mutations = new List<GameObject>();
    private readonly List<GameObject> _act4Mutations = new List<GameObject>();
    private readonly List<Object> _runtimeAssets = new List<Object>();
    private readonly RaycastHit[] _losHits = new RaycastHit[24];
    private bool _act2Applied;
    private bool _act3Applied;
    private bool _act4Applied;

    private float _nextHuntAt;
    private float _nextRattleAt;
    private bool _hunting;

    public bool IsHunting => _hunting;

    private void Start()
    {
        _cam = Camera.main;
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) _player = fpc.transform;
        _input = FindAnyObjectByType<PlayerInputReader>();
        _cold = FindAnyObjectByType<ColdSystem>();
        _tension = FindAnyObjectByType<TensionDirector>();
        _ambient = FindAnyObjectByType<AmbientAudio>();
        _hud = FindAnyObjectByType<HudMessages>();
        _flashlight = FindAnyObjectByType<Flashlight>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _interrogation = FindAnyObjectByType<InterrogationSystem>();
        _ending = FindAnyObjectByType<EndingController>();
        _behind = FindAnyObjectByType<BehindYouDirector>();

        foreach (Door d in FindObjectsByType<Door>(FindObjectsInactive.Include))
        {
            if (d.name == "Door_Front") _frontDoor = d;
            else if (d.name == "Door_Bedroom") _bedroomDoor = d;
        }

        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            if (t != null && t.name == "Figure_Behind" && t.gameObject.scene.IsValid()) { _figureHunter = t; break; }

        BuildRuntimeMutationProps();
        _nextHuntAt = Time.time + 95f;
        _nextRattleAt = Time.time + 58f;
    }

    private void OnDisable()
    {
        if (_hunting) EndHuntClean();
    }

    private void OnDestroy()
    {
        if (_hunting) EndHuntClean();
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
        if (!_hunting && Time.time >= _nextRattleAt && CanInterrupt())
        {
            _nextRattleAt = Time.time + Random.Range(68f, 125f);
            if (_frontDoor != null && !_frontDoor.IsOpen && act >= 2)
            {
                _frontDoor.Rattle(1.35f);
                if (_tension != null) _tension.AddFright(0.28f);
                if (_hud != null && act == 2) _hud.ShowSystemMessage("#sys.door_rattle", 3.8f, true);
            }
        }

        // Graduated Difficulty: Real lethal indoor hunts begin in Acts 3-5 (never in Acts 1-2!)
        if (act >= 3 && act <= 4 && !_hunting && Time.time >= _nextHuntAt && CanStartHunt())
        {
            float combSlow = GameFlags.Has("house_warded_combs") ? 1.30f : 1.0f;
            _nextHuntAt = Time.time + Random.Range(82f, 125f) * combSlow;
            StartCoroutine(IndoorHuntRoutine());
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
        return true;
    }

    private bool CanStartHunt()
    {
        if (!CanInterrupt()) return false;
        if (_figureHunter == null) return false;
        if (_cold != null && _cold.IsOutdoors) return false;
        if (_player.position.y < -0.8f || _player.position.y > 2.2f) return false;  // Don't trap player in cellar or unreachable attic
        if (Flashback1985Director.IsRunning) return false;
        return true;
    }

    private bool HasLineOfSight(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float dist = delta.magnitude;
        if (dist <= 0.1f) return true;
        int count = Physics.RaycastNonAlloc(from, delta / dist, _losHits, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider col = _losHits[i].collider;
            if (col == null) continue;
            // Ignore player's own CharacterController and hunter's own colliders!
            if (_player != null && (col.transform == _player || col.transform.IsChildOf(_player))) continue;
            if (_figureHunter != null && (col.transform == _figureHunter || col.transform.IsChildOf(_figureHunter))) continue;
            // If the player just gasped inside a wardrobe, allow hearing/locating through wardrobe slats
            if (HideSpot.JustGaspedLoudly && HideSpot.ActiveSpot != null && col.transform.IsChildOf(HideSpot.ActiveSpot.transform)) continue;
            return false;
        }
        return true;
    }

    private IEnumerator IndoorHuntRoutine()
    {
        _hunting = true;
        if (_ambient != null) _ambient.DuckForScare(6f);
        if (_tension != null) _tension.AddFright(0.65f);
        if (_flashlight != null) _flashlight.SetFlickerSource("house_hunt", 0.65f);

        // 5.5s fair atmospheric warning so player has time to run to the Bedroom Wardrobe & hold breath!
        if (_atticDragClip != null)
            AudioRouting.PlayOneShotAt(_atticDragClip, _player.position + Vector3.up * 2.2f, AudioRouting.Bus.Sfx, 0.85f);
        if (_frontDoor != null) _frontDoor.Rattle(1.6f);
        if (_hud != null) _hud.ShowSystemMessage("#sys.hunt_warning", 5.2f, true);

        yield return new WaitForSeconds(5.2f);
        if (!NightEvents.IsRunning || (_input != null && !_input.GameplayEnabled && !HideSpot.IsPlayerHidden))
        {
            EndHuntClean();
            yield break;
        }

        // Karakoncolos prowls along the main corridor (scaled world space: X 10.5 -> 2.0 at Z=7.5)
        Vector3[] patrol =
        {
            new Vector3(11.5f, 0f, 7.5f),
            new Vector3(7.5f, 0f, 7.5f),
            new Vector3(3.2f, 0f, 7.5f),
            new Vector3(3.8f, 0f, 10.4f),  // peeks into Bedroom right past the Wardrobe!
            new Vector3(3.2f, 0f, 7.5f),
            new Vector3(8.5f, 0f, 7.5f),
        };

        _figureHunter.position = patrol[0];
        _figureHunter.gameObject.SetActive(true);
        float stepTimer = 0f;
        float nextBreathAt = 0f;
        float speed = 2.05f;
        bool caught = false;

        for (int wp = 1; wp < patrol.Length && NightEvents.IsRunning && !caught; wp++)
        {
            // Creak the Bedroom door open if closed as Karakoncolos enters to inspect the Wardrobe!
            if (wp == 3 && _bedroomDoor != null && !_bedroomDoor.IsOpen && !_bedroomDoor.IsLocked)
                _bedroomDoor.SetOpen(true);

            Vector3 target = patrol[wp];
            float wpTimer = 0f;
            while (Vector3.Distance(_figureHunter.position, target) > 0.22f && NightEvents.IsRunning && wpTimer < 16f)
            {
                if (_input != null && !_input.GameplayEnabled && !HideSpot.IsPlayerHidden) { yield return null; continue; }
                wpTimer += Time.deltaTime;

                bool playerReachableFloor = _player.position.y > -0.8f && _player.position.y < 2.2f;
                bool gasped = HideSpot.IsPlayerHidden && HideSpot.JustGaspedLoudly;
                bool exposed = (!HideSpot.IsPlayerHidden || gasped) && playerReachableFloor;
                float distToPlayer = Vector3.Distance(_figureHunter.position, _player.position);
                bool hasLos = exposed && distToPlayer < 9.5f
                    && (gasped || HasLineOfSight(_figureHunter.position + Vector3.up * 1.4f, _player.position + Vector3.up * 1.3f));

                Vector3 moveTarget = hasLos ? new Vector3(_player.position.x, 0f, _player.position.z) : target;
                Vector3 dir = moveTarget - _figureHunter.position; dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    _figureHunter.position += dir.normalized * (hasLos ? speed * 1.45f : speed) * Time.deltaTime;
                    _figureHunter.rotation = Quaternion.Slerp(_figureHunter.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), 6f * Time.deltaTime);
                }

                // Heavy prowling wood footsteps + eerie breath near hiding spot
                stepTimer -= Time.deltaTime;
                if (stepTimer <= 0f)
                {
                    stepTimer = hasLos ? 0.42f : 0.68f;
                    AudioClip sc = _huntStepClip != null ? _huntStepClip : ProceduralAudio.Thump();
                    AudioRouting.PlayOneShotAt(sc, _figureHunter.position + Vector3.up * 0.2f, AudioRouting.Bus.Sfx, 0.85f);
                }

                // Breath-hold tension moment right outside Wardrobe!
                if (HideSpot.IsPlayerHidden && distToPlayer < 3.0f && !HideSpot.IsHoldingBreath && Time.time >= nextBreathAt)
                {
                    nextBreathAt = Time.time + 2.3f;
                    if (_huntBreathClip != null)
                        AudioRouting.PlayOneShotAt(_huntBreathClip, _figureHunter.position + Vector3.up * 1.5f, AudioRouting.Bus.Sfx, 0.90f);
                }

                // Caught check (Act 3-5 lethal!)
                float catchDist = gasped ? 1.65f : 1.35f;
                if (exposed && distToPlayer < catchDist)
                {
                    caught = true;
                    break;
                }
                yield return null;
            }
        }

        if (caught)
        {
            if (HideSpot.IsPlayerHidden) HideSpot.ForceExit();
            AudioClip st = _huntStingClip != null ? _huntStingClip : ProceduralAudio.HorrorSting();
            AudioRouting.PlayOneShotAt(st, _player.position + Vector3.up * 1.4f, AudioRouting.Bus.Sfx, 1.0f);
            if (_flashlight != null) _flashlight.Suppress(2.5f);
            yield return new WaitForSeconds(0.55f);
            EndHuntClean();
            if (_ending != null) _ending.Trigger("#end.hunted.title", "#end.hunted.body", false);
            yield break;
        }

        EndHuntClean();
        if (_hud != null) _hud.ShowSystemMessage("#sys.hunt_survived", 4.2f, true);
        PlaytestLog.Write("indoor_hunt_survived", NightEvents.CurrentAct, NightEvents.NightSeconds, "hidden=" + HideSpot.IsPlayerHidden);
    }

    private void EndHuntClean()
    {
        if (_figureHunter != null) _figureHunter.gameObject.SetActive(false);
        if (_flashlight != null) _flashlight.SetFlickerSource("house_hunt", 0f);
        _hunting = false;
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
