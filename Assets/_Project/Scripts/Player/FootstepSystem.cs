using UnityEngine;

/// <summary>
/// Plays footsteps based on distance walked. Surface comes from ColdSystem (outdoors = snow),
/// elevation (cellar = stone), downward surface inspection (barn/dirt vs stone vs snow), and wood
/// inside the house. Real recordings can be assigned per surface; otherwise cached procedural clips play.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class FootstepSystem : MonoBehaviour
{
    [SerializeField] private FirstPersonController _controller;
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private AudioSource _source;
    [SerializeField] private float _strideMeters = 1.35f;
    [SerializeField] private float _crouchVolume = 0.35f;
    [SerializeField] private float _walkVolume = 0.7f;
    [SerializeField] private float _sprintVolume = 1.0f;
    [SerializeField, Tooltip("Optional real clips; empty = procedural placeholder.")] private AudioClip[] _wood;
    [SerializeField] private AudioClip[] _stone;
    [SerializeField] private AudioClip[] _dirt;
    [SerializeField] private AudioClip[] _snow;
    [SerializeField, Tooltip("Rare extra creak on wooden floors.")] private AudioClip _floorCreak;
    [SerializeField, Range(0f, 0.3f)] private float _creakChance = 0.07f;

    private CharacterController _cc;
    private AudioClip[][] _clips;
    private float _walked;
    private int _last = -1;

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        if (_cold == null) _cold = GetComponent<ColdSystem>();
        AudioRouting.Route(_source, AudioRouting.Bus.Sfx);
        _clips = new[]
        {
            Build(_wood, FootstepSurface.Wood),
            Build(_stone, FootstepSurface.Stone),
            Build(_dirt, FootstepSurface.Dirt),
            Build(_snow, FootstepSurface.Snow),
        };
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
        AudioClip[] set = _clips[(int)surface];
        int i = Random.Range(0, set.Length);
        if (i == _last) i = (i + 1) % set.Length;
        _last = i;
        float vol = _controller.IsCrouching ? _crouchVolume : (speed > 3f ? _sprintVolume : _walkVolume);
        _source.pitch = Random.Range(0.92f, 1.08f);
        _source.PlayOneShot(set[i], vol);
        if (_floorCreak != null && surface == FootstepSurface.Wood && Random.value < _creakChance)
            _source.PlayOneShot(_floorCreak, vol * 0.6f);
    }
}
