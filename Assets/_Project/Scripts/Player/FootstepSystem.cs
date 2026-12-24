using UnityEngine;

/// <summary>
/// Plays footsteps based on distance walked. Surface comes from ColdSystem (outdoors = snow),
/// elevation (cellar = stone), downward surface inspection (barn/dirt vs stone vs snow), and wood
/// inside the house, felted where a rug lies on it. Without clips of its own the cellar reuses the barn's packed-earth
/// steps (or the wood ones), pitched down and played through a low-pass filter: a dull, close step instead of a
/// synthetic click.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class FootstepSystem : MonoBehaviour
{
    [SerializeField] private FirstPersonController _controller;
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private AudioSource _source;
    [SerializeField] private float _strideMeters = 1.35f;
    [SerializeField] private float _crouchVolume = 0.2f;
    [SerializeField] private float _walkVolume = 0.42f;
    [SerializeField] private float _sprintVolume = 0.6f;
    [SerializeField, Tooltip("Optional real clips; empty = procedural placeholder.")] private AudioClip[] _wood;
    [SerializeField, Tooltip("Optional; empty = muffled, pitched-down earth or wood steps.")] private AudioClip[] _stone;
    [SerializeField, Tooltip("Optional; empty = muffled, pitched-down wood steps.")] private AudioClip[] _dirt;
    [SerializeField] private AudioClip[] _snow;
    [SerializeField, Tooltip("Optional; empty = rugs sound like the boards under them.")] private AudioClip[] _rug;
    [SerializeField, Tooltip("Where rugs lie, in world space. Filled by the builder.")] private Rect[] _rugAreas;
    [SerializeField, Tooltip("Rare extra creak on wooden floors.")] private AudioClip _floorCreak;
    [SerializeField, Range(0f, 0.3f)] private float _creakChance = 0.07f;

    private CharacterController _cc;
    private AudioClip[][] _clips;
    private AudioSource _muffled;
    private AudioLowPassFilter _muffledFilter;
    private float _walked;
    private int _last = -1;

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        if (_cold == null) _cold = GetComponent<ColdSystem>();
        AudioRouting.Route(_source, AudioRouting.Bus.Sfx);
        AudioClip[] wood = Build(_wood, FootstepSurface.Wood);
        bool realWood = _wood != null && _wood.Length > 0;
        _clips = new[]
        {
            wood,
            _stone != null && _stone.Length > 0 ? _stone : (_dirt != null && _dirt.Length > 0 ? _dirt : (realWood ? wood : Build(null, FootstepSurface.Stone))),
            _dirt != null && _dirt.Length > 0 ? _dirt : (realWood ? wood : Build(null, FootstepSurface.Dirt)),
            Build(_snow, FootstepSurface.Snow),
        };

        // Second source with a low-pass filter for the earth/stone floors (the filter would dull every step
        // if it sat on the main source).
        GameObject go = new GameObject("FootstepsMuffled");
        go.transform.SetParent(transform, false);
        _muffled = go.AddComponent<AudioSource>();
        _muffled.playOnAwake = false;
        _muffled.spatialBlend = 0f;
        _muffled.volume = _source != null ? _source.volume : 1f;
        _muffledFilter = go.AddComponent<AudioLowPassFilter>();
        AudioRouting.Route(_muffled, AudioRouting.Bus.Sfx);
    }

    private static AudioClip[] Build(AudioClip[] real, FootstepSurface surface)
    {
        if (real != null && real.Length > 0) return real;
        AudioClip[] c = new AudioClip[4];
        for (int i = 0; i < c.Length; i++) c[i] = ProceduralAudio.Footstep(surface, i + 1);
        return c;
    }

    private FootstepSurface CurrentSurface()
    {
        if (_cold != null && _cold.IsOutdoors) return FootstepSurface.Snow;
        Vector3 p = transform.position;
        if (p.y < -1f) return FootstepSurface.Stone;

        if (Physics.Raycast(p + Vector3.up * 0.25f, Vector3.down, out RaycastHit hit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            string hitName = hit.collider.name;
            if (hitName.IndexOf("Snow", System.StringComparison.OrdinalIgnoreCase) >= 0
                || hitName.IndexOf("Yard", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return FootstepSurface.Snow;
            if (hitName.IndexOf("Barn", System.StringComparison.OrdinalIgnoreCase) >= 0
                || hitName.IndexOf("Dirt", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return FootstepSurface.Dirt;
            if (hitName.IndexOf("Stone", System.StringComparison.OrdinalIgnoreCase) >= 0
                || hitName.IndexOf("Cellar", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return FootstepSurface.Stone;
        }

        // Barn lies south of the house (z < 0, x >= 0); house interior is wood.
        if (p.z < 0f && p.x >= 0f) return FootstepSurface.Dirt;
        return FootstepSurface.Wood;
    }

    private void Update()
    {
        // A disabled CharacterController keeps reporting its last isGrounded value, so check that the
        // player can actually move (not hidden in a wardrobe, not teleporting) before playing a step.
        if (!_controller.enabled || !_cc.enabled || !_cc.isGrounded) return;
        float speed = _controller.CurrentSpeed;
        if (speed < 0.3f) return;
        _walked += speed * Time.deltaTime;
        float stride = _controller.IsCrouching ? _strideMeters * 0.8f : _strideMeters;
        if (_walked < stride) return;
        _walked = 0f;

        FootstepSurface surface = CurrentSurface();
        bool onRug = surface == FootstepSurface.Wood && _rug != null && _rug.Length > 0 && OnRug();
        AudioClip[] set = onRug ? _rug : _clips[(int)surface];
        int i = Random.Range(0, set.Length);
        if (i == _last) i = (i + 1) % set.Length;
        _last = i;
        float vol = _controller.IsCrouching ? _crouchVolume : (speed > 3f ? _sprintVolume : _walkVolume);
        bool usesOwnClips = (surface == FootstepSurface.Stone && _stone != null && _stone.Length > 0)
            || (surface == FootstepSurface.Dirt && _dirt != null && _dirt.Length > 0);
        if ((surface == FootstepSurface.Stone || surface == FootstepSurface.Dirt) && !usesOwnClips)
        {
            // Packed earth in the cellar is duller and lower than the barn floor.
            bool cellar = surface == FootstepSurface.Stone;
            bool earth = _dirt != null && _dirt.Length > 0;
            _muffledFilter.cutoffFrequency = cellar ? (earth ? 2200f : 900f) : 1500f;
            _muffled.pitch = cellar ? Random.Range(0.78f, 0.86f) : Random.Range(0.85f, 0.93f);
            _muffled.PlayOneShot(set[i], vol * (cellar && !earth ? 0.6f : 0.75f));
            return;
        }
        _source.pitch = Random.Range(0.92f, 1.08f);
        _source.PlayOneShot(set[i], vol);
        if (_floorCreak != null && surface == FootstepSurface.Wood && Random.value < _creakChance)
            _source.PlayOneShot(_floorCreak, vol * 0.6f);
    }

    private bool OnRug()
    {
        if (_rugAreas == null) return false;
        Vector2 p = new Vector2(transform.position.x, transform.position.z);
        foreach (Rect area in _rugAreas)
            if (area.Contains(p)) return transform.position.y < 1.5f;   // the attic lies over the same spots
        return false;
    }
}
