using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// Radial pocket wheel: the Inventory button (Tab / I / LB, touch "Pockets") opens a ring of everything Deniz
/// carries, with the highlighted item's name, count and description in the middle. The world keeps running
/// (there is no safe pause in this house); only the player's movement is locked while it is open.
/// Selection follows the mouse, the arrow keys / D-pad, either gamepad stick, or a tap on a slot.
/// Built at runtime on the HUD canvas, so the scene needs no edits.
/// </summary>
public class InventoryWheelUI : MonoBehaviour
{
    public const string LockOwner = "inventory_wheel";

    private const int MinSlots = 6;
    private const int MaxSlots = 12;
    private const float Radius = 210f;
    private const float SlotSize = 104f;
    private const float StickDeadzone = 0.45f;

    private Inventory _inventory;
    private PlayerInputReader _input;
    private CanvasGroup _group;
    private RectTransform _ring;
    private TextMeshProUGUI _title;
    private TextMeshProUGUI _desc;
    private TextMeshProUGUI _footer;
    private TMP_FontAsset _font;
    private Sprite _circle;
    private readonly List<Slot> _slots = new List<Slot>();
    private readonly List<ItemData> _distinct = new List<ItemData>();
    private int _selected = -1;
    private int _activeCount;           // slots shown on the ring (the rest are hidden spares)
    private bool _open;
    private Vector2 _lastMouse;

    private sealed class Slot
    {
        public RectTransform Rect;
        public Image Disc;
        public TextMeshProUGUI Label;
        public TextMeshProUGUI Count;
        public ItemData Item;
    }

    public bool IsOpen => _open;

    public static void AttachTo(Inventory inventory)
    {
        if (inventory == null || inventory.GetComponent<InventoryWheelUI>() != null) return;
        inventory.gameObject.AddComponent<InventoryWheelUI>();
    }

    private void Awake()
    {
        _inventory = GetComponent<Inventory>();
        _input = GetComponent<PlayerInputReader>();
    }

    private void Start()
    {
        Build();
        if (_input != null)
        {
            _input.InventoryPressed += Toggle;
            _input.UiNavigate += OnNavigate;
            _input.UiSubmitPressed += Close;
        }
        if (_inventory != null)
        {
            _inventory.ItemAdded += OnItemsChanged;
            _inventory.ItemRemoved += OnItemsChanged;
        }
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }

    private void OnDestroy()
    {
        if (_input != null)
        {
            _input.InventoryPressed -= Toggle;
            _input.UiNavigate -= OnNavigate;
            _input.UiSubmitPressed -= Close;
            if (_open) _input.PopLock(LockOwner);
        }
        if (_inventory != null)
        {
            _inventory.ItemAdded -= OnItemsChanged;
            _inventory.ItemRemoved -= OnItemsChanged;
        }
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale _)
    {
        if (_open) Rebuild();
    }

    private void OnItemsChanged(ItemData _)
    {
        if (_open) Rebuild();
    }

    // ---------------------------------------------------------------- open / close

    public void Toggle()
    {
        if (_open) Close();
        else Open();
    }

    public void Open()
    {
        if (_open || _group == null || _input == null || !_input.GameplayEnabled) return;
        _open = true;
        _input.PushLock(LockOwner, Close);
        _lastMouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        Rebuild();
        _group.blocksRaycasts = true;
        _group.interactable = true;
    }

    public void Close()
    {
        if (!_open) return;
        _open = false;
        if (_group != null)
        {
            _group.blocksRaycasts = false;
            _group.interactable = false;
        }
        if (_input != null) _input.PopLock(LockOwner);
    }

    // ---------------------------------------------------------------- selection

    private void OnNavigate(Vector2Int dir)
    {
        if (!_open || _distinct.Count == 0) return;
        int step = (dir.x > 0 || dir.y < 0) ? 1 : -1;   // right / down = clockwise
        int start = _selected < 0 ? 0 : _selected;
        int next = FindFilled(start, step, _selected < 0);
        if (next >= 0) SelectWithin(next);
    }

    private int FindFilled(int from, int step, bool includeFrom)
    {
        int n = _activeCount;
        for (int k = includeFrom ? 0 : 1; k <= n; k++)
        {
            int i = ((from + step * k) % n + n) % n;
            if (_slots[i].Item != null) return i;
        }
        return -1;
    }

    private void Update()
    {
        if (_group == null) return;
        _group.alpha = Mathf.MoveTowards(_group.alpha, _open ? 1f : 0f, (_open ? 9f : 6f) * Time.unscaledDeltaTime);
        if (!_open) return;
        // Another modal (pause menu, a note, a scare cutscene) took over: give way.
        if (_input != null && !_input.HasLock(LockOwner)) { _open = false; _group.blocksRaycasts = false; return; }
        if (_input != null && _input.HasLock(PauseMenu.LockOwner)) return;   // paused over the open wheel

        Vector2 aim = Vector2.zero;
        Gamepad pad = Gamepad.current;
        if (pad != null)
        {
            Vector2 l = pad.leftStick.ReadValue(), r = pad.rightStick.ReadValue();
            aim = l.sqrMagnitude >= r.sqrMagnitude ? l : r;
            if (aim.magnitude < StickDeadzone) aim = Vector2.zero;
        }
        Mouse mouse = Mouse.current;
        if (aim == Vector2.zero && mouse != null)
        {
            Vector2 pos = mouse.position.ReadValue();
            if ((pos - _lastMouse).sqrMagnitude > 4f)
            {
                _lastMouse = pos;
                Vector2 fromCenter = pos - new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                float scale = _ring.lossyScale.x > 0f ? _ring.lossyScale.x : 1f;
                if (fromCenter.magnitude > Radius * 0.35f * scale) aim = fromCenter;
            }
        }
        if (aim != Vector2.zero) SelectByDirection(aim);
    }

    private void SelectByDirection(Vector2 dir)
    {
        int n = _activeCount;
        if (n == 0) return;
        // Slot 0 sits at 12 o'clock and slots run clockwise.
        float angle = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
        if (angle < 0f) angle += 360f;
        int i = Mathf.RoundToInt(angle / (360f / n)) % n;
        if (_slots[i].Item != null && i != _selected) SelectWithin(i);
    }

    private static void Paint(Slot s, bool selected)
    {
        bool filled = s.Item != null;
        s.Disc.color = selected ? new Color(0.62f, 0.38f, 0.16f, 0.92f)
                     : filled ? new Color(0.09f, 0.08f, 0.08f, 0.86f)
                     : new Color(0.1f, 0.1f, 0.11f, 0.32f);
        s.Label.color = selected ? new Color(1f, 0.95f, 0.85f, 1f) : new Color(0.9f, 0.86f, 0.76f, filled ? 0.95f : 0f);
        s.Rect.localScale = selected ? Vector3.one * 1.12f : Vector3.one;
    }

    // ---------------------------------------------------------------- contents

    private void Rebuild()
    {
        _distinct.Clear();
        if (_inventory != null)
        {
            IReadOnlyList<ItemData> items = _inventory.Items;
            for (int i = 0; i < items.Count; i++)
                if (items[i] != null && !_distinct.Contains(items[i])) _distinct.Add(items[i]);
        }
        int n = Mathf.Clamp(_distinct.Count, MinSlots, MaxSlots);
        while (_slots.Count < n) _slots.Add(MakeSlot(_slots.Count));
        for (int i = 0; i < _slots.Count; i++)
        {
            Slot s = _slots[i];
            bool used = i < n;
            s.Rect.gameObject.SetActive(used);
            if (!used) continue;
            float a = i * Mathf.PI * 2f / n;
            s.Rect.anchoredPosition = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * Radius;
            s.Item = i < _distinct.Count ? _distinct[i] : null;
            s.Label.text = s.Item != null ? Loc.T(s.Item.DisplayName) : string.Empty;
            int count = s.Item != null ? _inventory.Count(s.Item) : 0;
            s.Count.text = count > 1 ? "\u00D7" + count : string.Empty;
        }
        for (int i = n; i < _slots.Count; i++) _slots[i].Item = null;
        _activeCount = n;
        int keep = _selected >= 0 && _selected < n && _slots[_selected].Item != null ? _selected : (_distinct.Count > 0 ? 0 : -1);
        SelectWithin(keep);
        InputDeviceKind device = _input != null ? _input.ActiveDevice : InputDeviceKind.KeyboardMouse;
        _footer.text = Loc.T(device == InputDeviceKind.Gamepad ? "#ui.inv_wheel_hint.pad"
                           : device == InputDeviceKind.Touch ? "#ui.inv_wheel_hint.touch" : "#ui.inv_wheel_hint");
    }

    private void SelectWithin(int index)
    {
        _selected = index;
        for (int i = 0; i < _activeCount; i++) Paint(_slots[i], i == _selected);
        ItemData item = index >= 0 && index < _activeCount ? _slots[index].Item : null;
        if (item == null)
        {
            _title.text = _distinct.Count == 0 ? Loc.T("#ui.inv_empty") : string.Empty;
            _desc.text = _distinct.Count == 0 ? Loc.T("#ui.inv_empty_desc") : string.Empty;
            return;
        }
        int count = _inventory.Count(item);
        _title.text = Loc.T(item.DisplayName) + (count > 1 ? "  \u00D7" + count : string.Empty);
        _desc.text = Loc.T(item.Description);
    }

    // ---------------------------------------------------------------- building

    private void Build()
    {
        Canvas canvas = null;
        GameObject hud = GameObject.Find("HUD");
        if (hud != null) canvas = hud.GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;
        _font = canvas.GetComponentInChildren<TMP_Text>(true)?.font;
        _circle = MakeCircleSprite(128);

        GameObject root = new GameObject("InventoryWheel", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        root.transform.SetParent(canvas.transform, false);
        Transform fade = canvas.transform.Find("Fade");
        if (fade != null) root.transform.SetSiblingIndex(Mathf.Max(0, fade.GetSiblingIndex()));
        RectTransform rt = (RectTransform)root.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        Image dim = root.GetComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.62f);
        AddClick(root, Close);   // a click outside the ring closes it

        _group = root.GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;
        _group.interactable = false;

        GameObject ringGo = new GameObject("Ring", typeof(RectTransform));
        ringGo.transform.SetParent(root.transform, false);
        _ring = (RectTransform)ringGo.transform;
        _ring.anchorMin = _ring.anchorMax = new Vector2(0.5f, 0.5f);
        _ring.sizeDelta = new Vector2(Radius * 2f + SlotSize, Radius * 2f + SlotSize);

        GameObject center = new GameObject("Center", typeof(RectTransform), typeof(Image));
        center.transform.SetParent(_ring, false);
        RectTransform crt = (RectTransform)center.transform;
        crt.sizeDelta = new Vector2(Radius * 1.36f, Radius * 1.36f);
        Image cimg = center.GetComponent<Image>();
        cimg.sprite = _circle;
        cimg.color = new Color(0.025f, 0.025f, 0.03f, 0.97f);
        AddClick(center, Close);

        _title = MakeText(crt, "Title", 26f, new Color(0.95f, 0.78f, 0.48f, 1f), new Vector2(0f, 34f), new Vector2(250f, 70f));
        _title.fontStyle = FontStyles.Bold;
        _title.enableAutoSizing = true;
        _title.fontSizeMin = 16f;
        _title.fontSizeMax = 26f;
        _desc = MakeText(crt, "Description", 17f, new Color(0.9f, 0.88f, 0.83f, 0.95f), new Vector2(0f, -34f), new Vector2(240f, 90f));
        _desc.enableAutoSizing = true;
        _desc.fontSizeMin = 12f;
        _desc.fontSizeMax = 17f;

        _footer = MakeText((RectTransform)root.transform, "Hint", 16f, new Color(0.85f, 0.82f, 0.76f, 0.7f), Vector2.zero, new Vector2(900f, 30f));
        _footer.rectTransform.anchorMin = _footer.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        _footer.rectTransform.anchoredPosition = new Vector2(0f, 56f);
    }

    private Slot MakeSlot(int index)
    {
        GameObject go = new GameObject("Slot" + index, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(_ring, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(SlotSize, SlotSize);
        Image disc = go.GetComponent<Image>();
        disc.sprite = _circle;

        Slot slot = new Slot { Rect = rt, Disc = disc };
        slot.Label = MakeText(rt, "Name", 14f, Color.white, Vector2.zero, new Vector2(SlotSize - 16f, SlotSize - 22f));
        slot.Label.enableAutoSizing = true;
        slot.Label.fontSizeMin = 10f;
        slot.Label.fontSizeMax = 15f;
        slot.Count = MakeText(rt, "Count", 14f, new Color(0.95f, 0.78f, 0.48f, 1f), new Vector2(0f, -SlotSize * 0.36f), new Vector2(60f, 20f));

        int captured = index;
        EventTrigger trigger = go.AddComponent<EventTrigger>();
        EventTrigger.Entry enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => { if (_open && captured < _activeCount && _slots[captured].Item != null) SelectWithin(captured); });
        trigger.triggers.Add(enter);
        EventTrigger.Entry click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        click.callback.AddListener(_ => { if (_open && captured < _activeCount && _slots[captured].Item != null) SelectWithin(captured); });
        trigger.triggers.Add(click);
        Paint(slot, false);
        return slot;
    }

    private TextMeshProUGUI MakeText(RectTransform parent, string name, float size, Color color, Vector2 pos, Vector2 box)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (_font != null) t.font = _font;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        return t;
    }

    private static void AddClick(GameObject go, System.Action onClick)
    {
        EventTrigger trigger = go.AddComponent<EventTrigger>();
        EventTrigger.Entry e = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        e.callback.AddListener(_ => onClick());
        trigger.triggers.Add(e);
    }

    private static Sprite MakeCircleSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "WheelCircle" };
        Color32[] px = new Color32[size * size];
        float r = size * 0.5f - 1f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
            byte a = (byte)(Mathf.Clamp01(r - d + 0.5f) * 255f);   // 1 px anti-aliased edge
            px[y * size + x] = new Color32(255, 255, 255, a);
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
