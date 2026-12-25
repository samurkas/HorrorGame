using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// One-time "Before you begin" screen shown on the very first launch of the main menu: language, a content
/// notice (flicker, sudden sounds, blood), the Reduce Flashing option and a brightness check. Everything
/// here is also available in Settings later. Players who already have a save never see it.
/// </summary>
public class FirstRunNotice : MonoBehaviour
{
    private const float BrightnessStep = 0.2f;

    private readonly List<Action> _refresh = new List<Action>();
    private GameObject _panel;
    private Action _onClosed;

    /// <summary>Builds the screen when it has not been confirmed yet (no-op for returning players).</summary>
    public static void ShowIfNeeded(Action onShown = null, Action onClosed = null)
    {
        if (GameSettings.FirstRunDone) return;
        if (SaveSystem.HasSave)
        {
            GameSettings.FirstRunDone = true;
            return;
        }
        if (FindAnyObjectByType<FirstRunNotice>() != null) return;
        FirstRunNotice notice = new GameObject("FirstRunNotice").AddComponent<FirstRunNotice>();
        notice._onClosed = onClosed;
        onShown?.Invoke();
    }

    private void Start() => Build();

    private void Build()
    {
        Canvas canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) { Destroy(gameObject); return; }
        TMP_FontAsset font = canvas.GetComponentInChildren<TMP_Text>(true)?.font;

        _panel = new GameObject("FirstRunPanel", typeof(RectTransform), typeof(Image));
        _panel.transform.SetParent(canvas.transform, false);
        _panel.transform.SetAsLastSibling();
        RectTransform prt = (RectTransform)_panel.transform;
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
        prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
        Image dim = _panel.GetComponent<Image>();
        // Translucent so the menu scene stays visible for the brightness check; it is also the raycast blocker.
        dim.color = new Color(0.012f, 0.014f, 0.02f, 0.62f);

        TMP_Text title = MakeText(_panel.transform, "Title", font, 44f, new Vector2(0f, 330f), new Vector2(1300f, 70f),
            new Color(0.95f, 0.84f, 0.60f), TextAlignmentOptions.Center);
        TMP_Text body = MakeText(_panel.transform, "Body", font, 27f, new Vector2(0f, 175f), new Vector2(1180f, 220f),
            new Color(0.92f, 0.88f, 0.80f), TextAlignmentOptions.Top);
        body.textWrappingMode = TextWrappingModes.Normal;
        body.enableAutoSizing = true;
        body.fontSizeMin = 20f;
        body.fontSizeMax = 27f;

        Button langBtn = MakeRow(font, "Language", 20f, "#settings.language", () => Loc.T("#settings.language_name"), () =>
        {
            GameSettings.Language = GameSettings.Language == "tr" ? "en" : "tr";
            RefreshAll();
        });
        MakeRow(font, "Flashing", -50f, "#firstrun.flash", () => Loc.T(GameSettings.ReducedFlashing ? "#settings.on" : "#settings.off"), () =>
        {
            GameSettings.ReducedFlashing = !GameSettings.ReducedFlashing;
            RefreshAll();
        });
        BuildBrightnessRow(font, -120f);

        TMP_Text note = MakeText(_panel.transform, "Note", font, 21f, new Vector2(0f, -215f), new Vector2(1180f, 40f),
            new Color(0.72f, 0.68f, 0.60f), TextAlignmentOptions.Center);

        TMP_Text continueLabel;
        Button go = MakeButton(_panel.transform, "Continue", font, new Vector2(0f, -300f), new Vector2(360f, 62f), Confirm, out continueLabel);

        _refresh.Add(() =>
        {
            title.text = Loc.T("#firstrun.title");
            body.text = Loc.T("#firstrun.body");
            note.text = Loc.T("#firstrun.note");
            continueLabel.text = Loc.T("#firstrun.continue");
        });
        RefreshAll();

        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(langBtn != null ? langBtn.gameObject : go.gameObject);
    }

    private void BuildBrightnessRow(TMP_FontAsset font, float y)
    {
        TMP_Text label = MakeText(_panel.transform, "BrightnessLabel", font, 26f, new Vector2(-330f, y), new Vector2(460f, 52f),
            new Color(0.92f, 0.88f, 0.80f), TextAlignmentOptions.MidlineLeft);
        TMP_Text value = null;
        TMP_Text unused;
        MakeButton(_panel.transform, "BrightnessDown", font, new Vector2(120f, y), new Vector2(70f, 52f), () => AdjustBrightness(-BrightnessStep), out unused).GetComponentInChildren<TMP_Text>().text = "\u2212";
        value = MakeText(_panel.transform, "BrightnessValue", font, 24f, new Vector2(260f, y), new Vector2(170f, 52f),
            new Color(0.92f, 0.80f, 0.55f), TextAlignmentOptions.Center);
        MakeButton(_panel.transform, "BrightnessUp", font, new Vector2(400f, y), new Vector2(70f, 52f), () => AdjustBrightness(BrightnessStep), out unused).GetComponentInChildren<TMP_Text>().text = "+";

        _refresh.Add(() =>
        {
            label.text = Loc.T("#settings.brightness");
            float v = GameSettings.Brightness;
            value.text = (v >= 0f ? "+" : "") + v.ToString("0.0") + " EV";
        });
    }

    private void AdjustBrightness(float delta)
    {
        GameSettings.Brightness = Mathf.Round((GameSettings.Brightness + delta) * 10f) / 10f;
        RefreshAll();
        // The Settings slider and this screen share one value; the menu exposure updates live behind the dim layer.
    }

    private Button MakeRow(TMP_FontAsset font, string id, float y, string labelKey, Func<string> valueGetter, Action onClick)
    {
        TMP_Text label = MakeText(_panel.transform, id + "Label", font, 26f, new Vector2(-330f, y), new Vector2(460f, 52f),
            new Color(0.92f, 0.88f, 0.80f), TextAlignmentOptions.MidlineLeft);
        TMP_Text valueText;
        Button btn = MakeButton(_panel.transform, id + "Button", font, new Vector2(260f, y), new Vector2(350f, 52f), () => onClick(), out valueText);
        _refresh.Add(() =>
        {
            label.text = Loc.T(labelKey);
            valueText.text = valueGetter();
        });
        return btn;
    }

    private void RefreshAll()
    {
        for (int i = 0; i < _refresh.Count; i++) _refresh[i]();
    }

    private void Confirm()
    {
        GameSettings.FirstRunDone = true;
        PlayerPrefs.Save();
        Destroy(_panel);
        _onClosed?.Invoke();
        Destroy(gameObject);
    }

    private static TMP_Text MakeText(Transform parent, string name, TMP_FontAsset font, float size, Vector2 pos, Vector2 sz, Color col, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = sz;
        TMP_Text t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size; t.alignment = align; t.color = col; t.raycastTarget = false;
        return t;
    }

    private static Button MakeButton(Transform parent, string id, TMP_FontAsset font, Vector2 pos, Vector2 sz, UnityEngine.Events.UnityAction onClick, out TMP_Text textOut)
    {
        GameObject go = new GameObject("Btn_" + id, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = sz;
        Image img = go.GetComponent<Image>();
        img.color = new Color(0.22f, 0.17f, 0.12f, 0.96f);
        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock cb = btn.colors;
        cb.highlightedColor = new Color(1.25f, 1.1f, 0.9f, 1f);
        cb.selectedColor = new Color(1.35f, 1.15f, 0.85f, 1f);
        cb.pressedColor = new Color(0.8f, 0.7f, 0.6f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(onClick);
        textOut = MakeText(go.transform, "Text", font, 24f, Vector2.zero, sz, new Color(0.96f, 0.90f, 0.78f), TextAlignmentOptions.Center);
        return btn;
    }
}
