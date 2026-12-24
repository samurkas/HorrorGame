using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The look of one plain-text menu item: the selected one brightens, slides to the right and gets a small warm mark.
/// Highlighting follows the EventSystem selection only, and hovering selects, so mouse, keyboard and gamepad can
/// never light two items at once. Set up by Phase4Builder.
/// </summary>
public class MenuButtonFx : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler,
    ISubmitHandler, IPointerClickHandler
{
    [SerializeField] private TMP_Text _label;
    [SerializeField] private Graphic _mark;
    [SerializeField] private float _slide = 14f;
    [SerializeField] private float _duration = 0.15f;
    [SerializeField, Range(0f, 1f)] private float _idleAlpha = 0.62f;

    [SerializeField] private AudioClip[] _moveClips;
    [SerializeField] private AudioClip[] _confirmClips;

    private static AudioSource _voice;

    private Selectable _selectable;
    private float _enabledAt;
    private Vector2 _home;
    private float _amount;
    private bool _selected;

    private void Awake()
    {
        _selectable = GetComponent<Selectable>();
        if (_label != null) _home = _label.rectTransform.anchoredPosition;
    }

    private void OnEnable()
    {
        EventSystem events = EventSystem.current;
        _selected = events != null && events.currentSelectedGameObject == gameObject;
        _amount = _selected ? 1f : 0f;
        _enabledAt = Time.unscaledTime;
        Apply();
    }

    private void Update()
    {
        float target = _selected ? 1f : 0f;
        if (_amount == target) return;
        _amount = Mathf.MoveTowards(_amount, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, _duration));
        Apply();
    }

    public void OnSelect(BaseEventData eventData)
    {
        // Not for the item a menu selects by itself as it opens.
        if (!_selected && Time.unscaledTime - _enabledAt > 0.2f) Sound(_moveClips, 0.7f);
        _selected = true;
    }

    public void OnSubmit(BaseEventData eventData) => Confirm();

    public void OnPointerClick(PointerEventData eventData) => Confirm();

    private void Confirm()
    {
        if (_selectable == null || _selectable.IsInteractable()) Sound(_confirmClips, 0.8f);
    }

    // One source for every menu: it goes on through a pause and through the loading of the next scene.
    private static void Sound(AudioClip[] takes, float volume)
    {
        if (takes == null || takes.Length == 0) return;
        AudioClip clip = takes[Random.Range(0, takes.Length)];
        if (clip == null) return;
        if (_voice == null)
        {
            GameObject host = new GameObject("MenuSounds");
            DontDestroyOnLoad(host);
            _voice = host.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.spatialBlend = 0f;
            _voice.ignoreListenerPause = true;
            AudioRouting.Route(_voice, AudioRouting.Bus.Sfx);
        }
        _voice.PlayOneShot(clip, volume);
    }

    public void OnDeselect(BaseEventData eventData) => _selected = false;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_selectable != null && !_selectable.IsInteractable()) return;
        EventSystem events = EventSystem.current;
        if (events != null && events.currentSelectedGameObject != gameObject) events.SetSelectedGameObject(gameObject);
    }

    // The item stays selected when the pointer leaves, so keyboard and gamepad carry on from it.
    public void OnPointerExit(PointerEventData eventData) { }

    private void Apply()
    {
        float k = Mathf.SmoothStep(0f, 1f, _amount);
        if (_label != null)
        {
            _label.alpha = Mathf.Lerp(_idleAlpha, 1f, k);
            _label.rectTransform.anchoredPosition = _home + new Vector2(_slide * k, 0f);
        }
        if (_mark != null)
        {
            Color c = _mark.color;
            c.a = k;
            _mark.color = c;
        }
    }
}
