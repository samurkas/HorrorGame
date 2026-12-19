using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// Minimal, auto-fading inventory strip in the lower-left HUD corner. Appears briefly whenever an item
/// is added or used, or on demand via the Inventory action (Tab / I / D-pad Down). Auto-builds its
/// subtle Canvas overlay at runtime so no scene edits are required.
/// </summary>
public class InventoryHudUI : MonoBehaviour
{
    private Inventory _inventory;
    private PlayerInputReader _input;
    private CanvasGroup _group;
    private TextMeshProUGUI _label;
    private readonly StringBuilder _sb = new StringBuilder();
    private float _showUntil;

    public static void AttachTo(Inventory inventory)
    {
        if (inventory == null) return;
        if (inventory.GetComponent<InventoryHudUI>() != null) return;
        inventory.gameObject.AddComponent<InventoryHudUI>();
    }

    private void Awake()
    {
        _inventory = GetComponent<Inventory>();
        _input = GetComponent<PlayerInputReader>();
    }

    private void Start()
    {
        BuildWidget();
        if (_inventory != null)
        {
            _inventory.ItemAdded += OnInventoryChanged;
            _inventory.ItemRemoved += OnInventoryChanged;
        }
        if (_input != null) _input.InventoryPressed += OnInventoryToggle;
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }

    private void OnDestroy()
    {
        if (_inventory != null)
        {
            _inventory.ItemAdded -= OnInventoryChanged;
            _inventory.ItemRemoved -= OnInventoryChanged;
        }
        if (_input != null) _input.InventoryPressed -= OnInventoryToggle;
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale _) => RefreshText();

    private void OnInventoryChanged(ItemData _) => Reveal(4.5f);

    private void OnInventoryToggle()
    {
        if (Time.unscaledTime < _showUntil - 0.5f)
            _showUntil = 0f;
        else
            Reveal(5.5f);
    }

    private void Reveal(float seconds)
    {
        RefreshText();
        _showUntil = Time.unscaledTime + seconds;
    }

    private void RefreshText()
    {
        if (_label == null || _inventory == null) return;
        _sb.Clear();
        var items = _inventory.Items;
        if (items.Count == 0)
        {
            _sb.Append(Loc.T("#ui.inv_empty"));
        }
        else
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) _sb.Append("  \u00B7  ");
                ItemData item = items[i];
                _sb.Append(Loc.T(item.DisplayName));
                int count = _inventory.Count(item);
                if (count > 1) _sb.Append(" \u00D7").Append(count);
            }
        }
        _label.text = _sb.ToString();
    }

    private void Update()
    {
        if (_group == null) return;
        bool visible = Time.unscaledTime < _showUntil && (_input == null || _input.GameplayEnabled);
        float target = visible ? 1f : 0f;
        _group.alpha = Mathf.MoveTowards(_group.alpha, target, (visible ? 6f : 1.8f) * Time.unscaledDeltaTime);
    }

    private void BuildWidget()
    {
        Canvas canvas = null;
        GameObject hud = GameObject.Find("HUD");
        if (hud != null) canvas = hud.GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        GameObject root = new GameObject("InventoryHudStrip", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        root.transform.SetParent(canvas.transform, false);
        Transform fade = canvas.transform.Find("Fade");
        if (fade != null) root.transform.SetSiblingIndex(Mathf.Max(0, fade.GetSiblingIndex()));
        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0f, 0f);
        rt.anchoredPosition = new Vector2(36f, 22f);
        rt.sizeDelta = new Vector2(760f, 40f);

        Image bg = root.GetComponent<Image>();
        bg.color = new Color(0.04f, 0.04f, 0.05f, 0.64f);
        bg.raycastTarget = false;

        _group = root.GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;
        _group.interactable = false;

        TMP_FontAsset font = canvas.GetComponentInChildren<TMP_Text>(true)?.font;
        GameObject textGo = new GameObject("Items", typeof(RectTransform));
        textGo.transform.SetParent(root.transform, false);
        _label = textGo.AddComponent<TextMeshProUGUI>();
        if (font != null) _label.font = font;
        _label.fontSize = 20f;
        _label.enableAutoSizing = true;
        _label.fontSizeMin = 14f;
        _label.fontSizeMax = 20f;
        _label.alignment = TextAlignmentOptions.MidlineLeft;
        _label.color = new Color(0.92f, 0.88f, 0.78f, 0.95f);
        _label.raycastTarget = false;
        RectTransform trt = _label.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(14f, 4f);
        trt.offsetMax = new Vector2(-14f, -4f);
    }
}
