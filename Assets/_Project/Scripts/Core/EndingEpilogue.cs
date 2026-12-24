using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>The closings that play before an ending card.</summary>
public enum EpilogueKind
{
    /// <summary>True ending: the player walks out into the snow and the child goes in.</summary>
    Kara,
    /// <summary>"Deniz": the door is pushed shut and the first line is scratched into the frame.</summary>
    Stay,
    /// <summary>"Husrev": the elder brother sits down by the stove.</summary>
    Brother
}

/// <summary>Audio helper shared by the finale scenes.</summary>
public static class FinaleAudio
{
    public static AudioSource CreateSource(Transform parent, string name, AudioRouting.Bus bus, float spatialBlend, float volume)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        AudioSource source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = spatialBlend;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1.5f;
        source.maxDistance = 30f;
        source.volume = volume;
        AudioRouting.Route(source, bus);   // the routing remembers the volume set above as the base level
        return source;
    }
}

/// <summary>
/// Short playable or camera-driven closings. <see cref="InterrogationSystem"/> runs one, then shows the
/// ending card. The scene reloads afterwards, so nothing here has to be put back. Positions are written
/// in house plan metres (see <see cref="HouseMap"/>): the front door is at x 3, z 0, outside is -z.
/// </summary>
public class EndingEpilogue : MonoBehaviour
{
    private const float DoorX = 3f;
    private const float EyeHeight = 1.58f;

    [Header("Scene (wired by Zemheri/Build/Finale)")]
    [SerializeField] private HudMessages _hud;
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private FirstPersonController _player;
    [SerializeField] private EncounterActors _actors;
    [SerializeField] private Door _frontDoor;
    [SerializeField] private Light _doorSpill;
    [SerializeField] private Transform _bowl;
    [SerializeField] private Transform _scratchLine;

    [Header("Audio (all optional)")]
    [SerializeField] private AudioClip _phoneRing;
    [SerializeField] private AudioClip _lineStatic;
    [SerializeField] private AudioClip _childHum;
    [SerializeField] private AudioClip _knifeScratch;
    [SerializeField] private AudioClip _smallKnock;
    [SerializeField] private AudioClip _dawnCalm;
    [SerializeField] private AudioClip[] _snowSteps;
    [SerializeField] private FinaleVoice _motherVoice;

    private CharacterController _cc;
    private PlayerLook _look;
    private PlayerInteractor _interactor;
    private AmbientAudio _ambient;
    private bool _pushed;
    private float _pitch;

    private void OnDisable()
    {
        if (_input != null) _input.InteractPressed -= OnPush;
    }

    private void OnPush() => _pushed = true;

    /// <param name="visitor">The creature at the door; removed as soon as the screen is black.</param>
    public IEnumerator Play(EpilogueKind kind, GameObject visitor)
    {
        if (!Prepare()) yield break;

        _input.PushLock("ending");
        _hud.ClearSubtitle();
        yield return _hud.FadeTo(1f, 0.8f);

        if (visitor != null) visitor.SetActive(false);
        HideActor(EncounterActorId.Child);
        TakeControl();

        switch (kind)
        {
            case EpilogueKind.Kara: yield return KaraRoutine(); break;
            case EpilogueKind.Stay: yield return StayRoutine(); break;
            default: yield return BrotherRoutine(); break;
        }
    }

    private bool Prepare()
    {
        if (_hud == null) _hud = FindAnyObjectByType<HudMessages>();
        if (_input == null) _input = FindAnyObjectByType<PlayerInputReader>();
        if (_player == null) _player = FindAnyObjectByType<FirstPersonController>();
        if (_actors == null) _actors = FindAnyObjectByType<EncounterActors>(FindObjectsInactive.Include);
        _ambient = FindAnyObjectByType<AmbientAudio>();
        if (_hud == null || _input == null || _player == null) return false;
        _cc = _player.GetComponent<CharacterController>();
        _look = _player.GetComponent<PlayerLook>();
        _interactor = _player.GetComponent<PlayerInteractor>();
        return true;
    }

    // The scene now moves the player by hand.
    private void TakeControl()
    {
        _player.enabled = false;
        _player.AdditiveCameraOffset = Vector3.zero;
        if (_cc != null) _cc.enabled = false;
        if (_interactor != null) _interactor.enabled = false;
        if (_look != null) _look.enabled = false;
    }

    // ------------------------------------------------------------------ Kara

    private IEnumerator KaraRoutine()
    {
        const float endZ = -3.6f;
        const float childLaneX = 3.32f;
        const float childStopZ = 1.8f;
        const float childDoorZ = 1.2f;

        float scale = PlanScale;
        float z = 1.2f;
        float childZ = -7f;
        SetDoor(true);
        _player.transform.position = Floor(DoorX, z);
        Face(Floor(DoorX, -6f) + Vector3.up * 1.2f);
        SetSpill(true);
        yield return new WaitForSeconds(0.6f);
        yield return _hud.FadeTo(0f, 1.2f);

        // The player walks out, but the "ending" lock stays on so no menu, note or torch can open:
        // walking and looking are read raw.
        WalkPad pad = CreateWalkPad();
        bool hasChild = _actors != null && _actors.Has(EncounterActorId.Child);
        Transform child = null;
        bool turning = false;
        float idle = 0f;
        float walked = 0f;
        while (true)
        {
            float dt = Time.deltaTime;
            if (!turning)
            {
                LookAround();
                bool pushing = _input.MoveRaw.y > 0.3f || (pad != null && pad.Held);
                idle = pushing ? 0f : idle + dt;
                float speed = pushing ? 0.95f : (idle > 4f ? 0.6f : 0f);   // never stuck: the walk goes on by itself
                if (speed > 0f && z > endZ)
                {
                    float step = speed * dt;
                    z = Mathf.MoveTowards(z, endZ, step / scale);
                    _player.transform.position = Floor(DoorX, z);
                    walked += step;
                    if (walked > 0.75f && z < -0.2f)
                    {
                        walked = 0f;
                        SnowStep(_player.transform.position, 0.45f);
                    }
                }
            }

            if (!hasChild)
            {
                if (z <= endZ) break;
            }
            else
            {
                if (child == null && z < 0.2f) child = _actors.Show(EncounterActorId.Child, Floor(childLaneX, childZ), Vector3.forward);
                if (child != null)
                {
                    childZ = Mathf.MoveTowards(childZ, childStopZ, 0.8f * dt / scale);
                    child.position = Floor(childLaneX, childZ);
                    // The child has passed, going in: the eyes follow.
                    if (!turning && childZ > z + 0.6f) turning = true;
                    if (turning) TurnTowards(child.position + Vector3.up * 0.9f, 75f);
                    if (childZ >= childDoorZ) break;
                }
            }
            yield return null;
        }

        if (pad != null) Destroy(pad.gameObject);
        Vector3 doorway = Floor(DoorX, 0f) + Vector3.up;
        bool closed = false;
        for (float t = 0f; t < 2.6f; t += Time.deltaTime)
        {
            TurnTowards(doorway, 90f);
            if (child != null)
            {
                childZ = Mathf.MoveTowards(childZ, childStopZ, 0.8f * Time.deltaTime / scale);
                child.position = Floor(childLaneX, childZ);
            }
            if (!closed && t > 1f)
            {
                closed = true;
                SetDoor(false);
            }
            yield return null;
        }
        yield return _hud.FadeTo(1f, 1.5f);
        HideActor(EncounterActorId.Child);
        SetSpill(false);

        yield return PhoneInTheDark();
    }

    // Black screen: the phone rings, the open line, one line of text, a long silence, the mother.
    private IEnumerator PhoneInTheDark()
    {
        if (_ambient != null) _ambient.DuckForScare(30f);
        yield return new WaitForSeconds(1.8f);

        AudioSource phone = FinaleAudio.CreateSource(transform, "EpiloguePhone", AudioRouting.Bus.Sfx, 0f, 0.8f);
        phone.clip = _phoneRing != null ? _phoneRing : ProceduralAudio.PhoneRing();
        phone.loop = true;
        phone.Play();
        yield return new WaitForSeconds(4.2f);
        phone.Stop();
        AudioClip lift = FoleyBank.Get(Foley.PhoneLift);
        phone.PlayOneShot(lift != null ? lift : ProceduralAudio.SwitchClick());
        yield return new WaitForSeconds(0.6f);

        AudioSource line = FinaleAudio.CreateSource(transform, "EpilogueLine", AudioRouting.Bus.Sfx, 0f, 0.08f);
        line.clip = _lineStatic != null ? _lineStatic : ProceduralAudio.StaticNoise();
        line.loop = true;
        line.Play();
        AudioSource hum = null;
        if (_childHum != null)
        {
            hum = FinaleAudio.CreateSource(transform, "EpilogueHum", AudioRouting.Bus.Sfx, 0f, 0.35f);
            hum.clip = _childHum;
            hum.loop = true;
            hum.Play();
        }
        yield return new WaitForSeconds(2.2f);

        // The child has no voice: CHILD_05 is read, not heard.
        _hud.SetCard(string.Empty, "#voice.CHILD_05");
        yield return new WaitForSeconds(4.5f);
        _hud.SetCard(string.Empty, string.Empty);
        if (hum != null) hum.Stop();
        yield return new WaitForSeconds(5.5f);

        AudioSource voice = FinaleAudio.CreateSource(transform, "EpilogueMother", AudioRouting.Bus.Voice, 0f, 1f);
        voice.gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = 300f;    // heard through the handset
        voice.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3400f;
        string locale = string.Empty;
        AudioClip clip = _motherVoice != null ? _motherVoice.Resolve(out locale) : null;
        if (clip != null) voice.PlayOneShot(clip);
        if (LocalizedAudio.ShouldShowVoiceSubtitle(locale, clip != null)) _hud.SetCard(string.Empty, "#voice.END_MOTHER_01");
        yield return new WaitForSeconds(clip != null ? clip.length + 1.5f : 3.5f);
        _hud.SetCard(string.Empty, string.Empty);
        line.Stop();
    }

    // ------------------------------------------------------------------ Kirk Kis Daha

    private IEnumerator StayRoutine()
    {
        float z = 0.95f;
        SetDoor(true);
        _player.transform.position = Floor(DoorX, z);
        Face(Floor(DoorX, -2f) + Vector3.up * 0.9f);
        if (_actors != null) _actors.Show(EncounterActorId.Child, Floor(DoorX, -1.9f), Vector3.forward);
        SetSpill(true);
        yield return new WaitForSeconds(0.5f);
        yield return _hud.FadeTo(0f, 1.2f);
        yield return new WaitForSeconds(1.2f);

        // The player shuts the door: forward or interact. It happens anyway after a while.
        _pushed = false;
        _input.InteractPressed += OnPush;
        for (float t = 0f; t < 7f && !_pushed && _input.MoveRaw.y < 0.5f; t += Time.deltaTime) yield return null;
        _input.InteractPressed -= OnPush;

        SetDoor(false);
        Vector3 doorTarget = Floor(DoorX, 0f) + Vector3.up * 1.1f;
        for (float t = 0f; t < 1.1f; t += Time.deltaTime)
        {
            z = Mathf.Lerp(0.95f, 0.6f, Mathf.SmoothStep(0f, 1f, t / 0.9f));
            _player.transform.position = Floor(DoorX, z);
            Face(doorTarget);
            yield return null;
        }
        HideActor(EncounterActorId.Child);
        SetSpill(false);

        if (_ambient != null) _ambient.DuckForScare(14f);
        yield return new WaitForSeconds(2.5f);
        // Three knocks, low on the door.
        AudioRouting.PlayOneShotAt(ProceduralAudio.Knock(3, 1f), Floor(DoorX, -0.15f) + Vector3.up * 0.7f, AudioRouting.Bus.Sfx, 0.8f);
        yield return new WaitForSeconds(3.2f);
        yield return new WaitForSeconds(5f);

        yield return _hud.FadeTo(1f, 2.2f);
        ApplyDawn();
        if (_dawnCalm != null) AudioRouting.PlayOneShotAt(_dawnCalm, _player.transform.position, AudioRouting.Bus.Ambience, 0.9f);
        Vector3 mark = HouseMap.ToWorld(new Vector3(3.495f, 1.15f, 0.1215f));   // inner face of the front door's jamb
        _player.transform.position = Floor(3.22f, 0.72f);
        Face(mark);
        if (_scratchLine != null)
        {
            _scratchLine.gameObject.SetActive(false);
            _scratchLine.SetParent(null, false);
        }
        yield return new WaitForSeconds(1.5f);
        yield return _hud.FadeTo(0f, 3f);
        yield return new WaitForSeconds(1f);

        AudioClip scratch = _knifeScratch != null ? _knifeScratch : FoleyBank.Get(Foley.KnifeScratch);
        AudioRouting.PlayOneShotAt(scratch != null ? scratch : ProceduralAudio.Scratch(), mark, AudioRouting.Bus.Sfx, 0.9f);
        if (_scratchLine != null)
        {
            _scratchLine.gameObject.SetActive(true);
            const float length = 0.12f;
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                float h = Mathf.Max(0.002f, length * Mathf.Clamp01(t / 1.4f));
                _scratchLine.localScale = new Vector3(0.012f, h, 0.004f);
                _scratchLine.position = mark + Vector3.up * ((length - h) * 0.5f);   // drawn from the top down
                yield return null;
            }
        }
        yield return new WaitForSeconds(3.5f);
    }

    // ------------------------------------------------------------------ Agabey

    private IEnumerator BrotherRoutine()
    {
        Vector3 seat = Floor(1.35f, 2.9f);
        Vector3 view = Floor(DoorX, 0.4f);
        Vector3 away = seat - view;
        away.y = 0f;
        away.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, away);

        SetDoor(true);
        // No sitting animation: standing him below the floor reads as a man on a low stool, and he shows his back.
        Transform frozen = _actors != null ? _actors.Show(EncounterActorId.Frozen, seat + Vector3.down * 0.55f, away) : null;
        if (frozen != null) _actors.SetAnimationSpeed(EncounterActorId.Frozen, 0f);

        Vector3 bowlLow = seat + side * 0.32f + away * 0.24f + Vector3.up * 0.6f;
        Vector3 bowlHigh = seat + side * 0.24f + away * 0.14f + Vector3.up * 1.08f;
        bool bowl = _bowl != null && frozen != null;
        if (bowl)
        {
            _bowl.SetParent(null, false);
            _bowl.SetPositionAndRotation(bowlLow, Quaternion.LookRotation(away, Vector3.up));
            _bowl.gameObject.SetActive(true);
        }

        Vector3 lookAt = seat + Vector3.up * 0.85f;
        _player.transform.position = view;
        Face(lookAt);
        yield return new WaitForSeconds(0.5f);
        yield return _hud.FadeTo(0f, 2.2f);
        yield return new WaitForSeconds(2f);

        for (float t = 0f; t < 7f; t += Time.deltaTime)
        {
            _player.transform.position = Vector3.Lerp(view, view + away * 0.5f, Mathf.SmoothStep(0f, 1f, t / 7f));
            Face(lookAt);
            if (bowl) _bowl.position = Vector3.Lerp(bowlLow, bowlHigh, Mathf.SmoothStep(0f, 1f, (t - 2f) / 3f));
            yield return null;
        }
        yield return new WaitForSeconds(2.5f);

        SetDoor(false);   // the child is still outside
        yield return new WaitForSeconds(1.2f);
        yield return _hud.FadeTo(1f, 2f);
        HideActor(EncounterActorId.Frozen);
        if (bowl) _bowl.gameObject.SetActive(false);
        yield return new WaitForSeconds(1.2f);
        AudioRouting.PlayOneShotAt(_smallKnock != null ? _smallKnock : ProceduralAudio.Knock(1, 0.2f),
            Floor(DoorX, -0.15f) + Vector3.up * 0.7f, AudioRouting.Bus.Sfx, 0.5f);
        yield return new WaitForSeconds(2.5f);
    }

    // ------------------------------------------------------------------ helpers

    private static Vector3 Floor(float planX, float planZ) => HouseMap.ToWorld(new Vector3(planX, 0f, planZ)) + Vector3.up * 0.05f;

    private static float PlanScale => Mathf.Max(0.1f, HouseMap.ToWorld(Vector3.forward).z - HouseMap.ToWorld(Vector3.zero).z);

    private void Face(Vector3 target)
    {
        Transform player = _player.transform;
        Vector3 to = target - (player.position + Vector3.up * EyeHeight);
        Vector3 flat = new Vector3(to.x, 0f, to.z);
        if (flat.sqrMagnitude > 0.0001f) player.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
        _pitch = -Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg;
        if (_look != null) _look.SetPitch(_pitch);
    }

    // PlayerLook is off and gameplay is locked, so the scene turns the view itself.
    private void LookAround()
    {
        Vector2 look = _input.LookDeltaRaw;
        _player.transform.Rotate(Vector3.up, look.x, Space.Self);
        _pitch = Mathf.Clamp(_pitch - look.y, -80f, 80f);
        if (_look != null) _look.SetPitch(_pitch);
    }

    // The touch overlay is hidden while gameplay is locked: on touch screens the whole screen becomes the control.
    private WalkPad CreateWalkPad()
    {
        if (!Application.isMobilePlatform && PlayerInputReader.CurrentDevice != InputDeviceKind.Touch) return null;
        Canvas canvas = _hud.GetComponentInParent<Canvas>();
        if (canvas == null) return null;

        GameObject go = new GameObject("EpilogueWalkPad", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(canvas.transform, false);
        Transform fade = canvas.transform.Find("Fade");
        if (fade != null) go.transform.SetSiblingIndex(fade.GetSiblingIndex());
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        go.GetComponent<Image>().color = Color.clear;
        WalkPad pad = go.AddComponent<WalkPad>();
        pad.Init(_input);
        return pad;
    }

    /// <summary>Hold to walk on, drag to look around.</summary>
    private class WalkPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const float DegreesPerPixel = 0.22f;   // same as the touch overlay's look pad

        private PlayerInputReader _input;

        public bool Held { get; private set; }

        public void Init(PlayerInputReader input) => _input = input;

        public void OnPointerDown(PointerEventData eventData) => Held = true;

        public void OnDrag(PointerEventData eventData)
        {
            if (_input != null) _input.AddTouchLook(eventData.delta * DegreesPerPixel);
        }

        public void OnPointerUp(PointerEventData eventData) => Held = false;
    }

    private void TurnTowards(Vector3 target, float degreesPerSecond)
    {
        Vector3 flat = target - _player.transform.position;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.01f) return;
        _player.transform.rotation = Quaternion.RotateTowards(_player.transform.rotation,
            Quaternion.LookRotation(flat.normalized, Vector3.up), degreesPerSecond * Time.deltaTime);
        if (_look != null) _look.SetPitch(10f);
    }

    private void SetDoor(bool open)
    {
        if (_frontDoor != null) _frontDoor.SetOpen(open);
    }

    // Warm light from inside the doorway, so a figure in the snow can be read.
    private void SetSpill(bool on)
    {
        if (_doorSpill == null) return;
        if (on)
        {
            _doorSpill.transform.SetParent(null, false);
            _doorSpill.transform.position = HouseMap.ToWorld(new Vector3(DoorX, 1.7f, 0.7f));
            _doorSpill.enabled = true;
        }
        _doorSpill.gameObject.SetActive(on);
    }

    private void HideActor(EncounterActorId id)
    {
        if (_actors != null) _actors.Hide(id);
    }

    private void SnowStep(Vector3 at, float volume)
    {
        AudioClip clip = _snowSteps != null && _snowSteps.Length > 0 ? _snowSteps[Random.Range(0, _snowSteps.Length)] : null;
        if (clip == null) clip = ProceduralAudio.Footstep(FootstepSurface.Snow, Random.Range(1, 5));
        AudioRouting.PlayOneShotAt(clip, at, AudioRouting.Bus.Sfx, volume);
    }

    private static void ApplyDawn()
    {
        Light sun = RenderSettings.sun;
        if (sun != null)
        {
            sun.color = new Color(1f, 0.78f, 0.54f);
            sun.intensity = 1.1f;
        }
        RenderSettings.ambientSkyColor = new Color(0.42f, 0.48f, 0.62f);
        RenderSettings.ambientEquatorColor = new Color(0.54f, 0.44f, 0.36f);
        RenderSettings.ambientGroundColor = new Color(0.2f, 0.17f, 0.15f);
        RenderSettings.fogColor = new Color(0.46f, 0.42f, 0.44f);
        RenderSettings.fogDensity = 0.008f;
    }
}
