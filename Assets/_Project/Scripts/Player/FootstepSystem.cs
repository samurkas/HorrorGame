using UnityEngine;

/// <summary>
/// Plays footsteps based on distance walked. Surface comes from where the player is (cellar = stone,
/// barn = dirt/straw, house = wood). Real recordings can be assigned per surface; otherwise the
/// procedural placeholders from <see cref="ProceduralAudio"/> are used.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class FootstepSystem : MonoBehaviour
{
    [SerializeField] private FirstPersonController _controller;
    [SerializeField] private AudioSource _source;
    [SerializeField] private float _strideMeters = 1.35f;
    [SerializeField] private float _crouchVolume = 0.35f;
    [SerializeField] private float _walkVolume = 0.7f;
    [SerializeField] private float _sprintVolume = 1.0f;
    [SerializeField, Tooltip("Optional real clips; empty = procedural placeholder.")] private AudioClip[] _wood;
    [SerializeField] private AudioClip[] _stone;
    [SerializeField] private AudioClip[] _dirt;
    [SerializeField, Tooltip("Rare extra creak on wooden floors.")] private AudioClip _floorCreak;
    [SerializeField, Range(0f, 0.3f)] private float _creakChance = 0.07f;

    private CharacterController _cc;
    private AudioClip[][] _clips;
    private float _walked;
    private int _last = -1;

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        AudioRouting.Route(_source, AudioRouting.Bus.Sfx);
        _clips = new[]
        {
            Build(_wood, FootstepSurface.Wood),
            Build(_stone, FootstepSurface.Stone),
            Build(_dirt, FootstepSurface.Dirt),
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
        Vector3 p = transform.position;
        if (p.y < -1f) return FootstepSurface.Stone;
        if (p.z < 0f) return FootstepSurface.Dirt;
        return FootstepSurface.Wood;
    }

    private void Update()
    {
        if (!_cc.isGrounded) return;
        float speed = _controller.CurrentSpeed;
        if (speed < 0.3f) return;
        _walked += speed * Time.deltaTime;
        float stride = _controller.IsCrouching ? _strideMeters * 0.8f : _strideMeters;
        if (_walked < stride) return;
        _walked = 0f;

        AudioClip[] set = _clips[(int)CurrentSurface()];
        int i = Random.Range(0, set.Length);
        if (i == _last) i = (i + 1) % set.Length;
        _last = i;
        float vol = _controller.IsCrouching ? _crouchVolume : (speed > 3f ? _sprintVolume : _walkVolume);
        _source.pitch = Random.Range(0.92f, 1.08f);
        _source.PlayOneShot(set[i], vol);
        if (_floorCreak != null && CurrentSurface() == FootstepSurface.Wood && Random.value < _creakChance) _source.PlayOneShot(_floorCreak, vol * 0.6f);
    }
}
