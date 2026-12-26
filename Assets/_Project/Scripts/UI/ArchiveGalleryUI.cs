using System;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// Main Menu "Kardere Arşivi" collection panel showing all permanently unlocked endings
/// (SaveSystem.UnlockedEndings) and all 24 collected Village Lore Cards (SaveSystem.CollectedCards).
/// Self-builds a clean scrollable modal overlay when opened so zero broken scene wiring is possible.
/// </summary>
public class ArchiveGalleryUI : MonoBehaviour
{
    private static readonly string[] AllEndings =
    {
        "#end.kara.title",
        "#end.brother.title",
        "#end.stay.title",
        "#end.comb.title",
        "#end.yusuf.title",
        "#end.door.title",
        "#end.hunted.title",
        "#end.frozen.title",
    };

    private static readonly string[] AllCards =
    {
        "zemheri", "stove", "fire", "name", "key", "clock",
        "anne", "gulsum", "lamp", "imam", "husrev", "muhtar",
        "mimic", "karakoncolos", "chest", "comb", "kuymak", "storm",
        "doctor", "tarakci", "threshold", "yusuf", "photo", "tape"
    };

    private GameObject _panel;
    private TMP_Text _headerLabel;
    private TMP_Text _endingsBtnLabel;
    private TMP_Text _cardsBtnLabel;
    private TMP_Text _backBtnLabel;
    private Button _backBtn;
    private ScrollRect _scrollRect;
    private TMP_Text _bodyText;
    private TMP_Text _tabTitle;
    private int _tab; // 0 = Endings, 1 = Village Cards

    public bool IsOpen => _panel != null && _panel.activeSelf;
    public event Action Closed;

    private void OnEnable() => LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    private void OnDisable() => LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;

    private void Update()
    {
        if (IsOpen) NoteReaderUI.ScrollWithPad(_scrollRect, true);
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale _)
    {
        RefreshLocalizedChrome();
        if (IsOpen) ShowTab(_tab);
    }

    private void RefreshLocalizedChrome()
    {
        if (_headerLabel != null) _headerLabel.text = Loc.T("#menu.archive");
        if (_endingsBtnLabel != null) _endingsBtnLabel.text = Loc.T("#archive.endings");
        if (_cardsBtnLabel != null) _cardsBtnLabel.text = Loc.T("#archive.cards");
        if (_backBtnLabel != null) _backBtnLabel.text = Loc.T("#ui.back");
    }

    public void Open()
    {
        EnsureUi();
        if (_panel == null) return;
        RefreshLocalizedChrome();
        _panel.SetActive(true);
        ShowTab(0);
        if (EventSystem.current != null && _backBtn != null)
            EventSystem.current.SetSelectedGameObject(_backBtn.gameObject);
    }

    public void Close()
    {
        bool wasOpen = IsOpen;
        HideSilent();
        if (wasOpen) Closed?.Invoke();
    }

    public void HideSilent()
    {
        if (_panel != null) _panel.SetActive(false);
    }

    private void ShowTab(int idx)
    {
        _tab = idx;
        if (_bodyText == null) return;
        StringBuilder sb = new StringBuilder();

        if (_tab == 0)
        {
            int unlocked = 0;
            for (int i = 0; i < AllEndings.Length; i++)
                if (SaveSystem.HasUnlockedEnding(AllEndings[i])) unlocked++;
            if (_tabTitle != null) _tabTitle.text = Loc.T("#archive.endings") + $"  ({unlocked} / {AllEndings.Length})";

            for (int i = 0; i < AllEndings.Length; i++)
            {
                bool has = SaveSystem.HasUnlockedEnding(AllEndings[i]);
                if (has) sb.AppendLine("<color=#E8C77B>■ " + Loc.T(AllEndings[i]) + "</color>");
                else sb.AppendLine("<color=#6E6A64>□ ??? — " + Loc.T("#archive.locked") + "</color>");
                sb.AppendLine();
            }
        }
        else
        {
            int collected = 0;
            for (int i = 0; i < AllCards.Length; i++)
            {
                string id = AllCards[i];
                if (SaveSystem.CollectedCards.Contains("card_" + id) || SaveSystem.CollectedCards.Contains(id))
                    collected++;
            }
            if (_tabTitle != null) _tabTitle.text = Loc.T("#archive.cards") + $"  ({collected} / {AllCards.Length})";

            for (int i = 0; i < AllCards.Length; i++)
            {
                string id = AllCards[i];
                bool has = SaveSystem.CollectedCards.Contains("card_" + id) || SaveSystem.CollectedCards.Contains(id);
                if (has)
                {
                    sb.AppendLine("<color=#E8C77B>■ " + Loc.T("#card." + id + ".title") + "</color>");
                    sb.AppendLine("<color=#CCC4B6>" + Loc.T("#card." + id + ".body") + "</color>");
                }
                else
                {
                    sb.AppendLine("<color=#6E6A64>□ ??? (" + (i + 1) + "/24)</color>");
                }
                sb.AppendLine();
            }
        }

        _bodyText.text = sb.ToString();
        if (_scrollRect != null)
        {
            if (_scrollRect.content != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_scrollRect.content);
            _scrollRect.verticalNormalizedPosition = 1f;
        }
    }

    private void EnsureUi()
    {
        if (_panel != null) return;
        Canvas canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;
        TMP_FontAsset font = canvas.GetComponentInChildren<TMP_Text>(true)?.font;

        _panel = new GameObject("ArchivePanel", typeof(RectTransform), typeof(Image));
        _panel.transform.SetParent(canvas.transform, false);
        RectTransform prt = _panel.GetComponent<RectTransform>();
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
        _panel.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.025f, 0.94f);

        GameObject card = new GameObject("ArchiveCard", typeof(RectTransform), typeof(Image), typeof(Outline));
        card.transform.SetParent(_panel.transform, false);
        RectTransform crt = card.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(960f, 760f);
        card.GetComponent<Image>().color = new Color(0.09f, 0.082f, 0.072f, 0.98f);
        card.GetComponent<Outline>().effectColor = new Color(0.58f, 0.45f, 0.28f, 0.72f);

        _headerLabel = MakeText(card.transform, "Header", font, 34f, new Vector2(0f, 330f), new Vector2(860f, 52f), new Color(0.95f, 0.84f, 0.60f), TextAlignmentOptions.Center);
        _headerLabel.text = Loc.T("#menu.archive");

        MakeBtn(card.transform, "Endings", Loc.T("#archive.endings"), font, new Vector2(-175f, 268f), new Vector2(280f, 44f), () => ShowTab(0), out _endingsBtnLabel);
        MakeBtn(card.transform, "Cards", Loc.T("#archive.cards"), font, new Vector2(175f, 268f), new Vector2(280f, 44f), () => ShowTab(1), out _cardsBtnLabel);

        _tabTitle = MakeText(card.transform, "TabTitle", font, 24f, new Vector2(0f, 212f), new Vector2(860f, 36f), new Color(0.88f, 0.80f, 0.65f), TextAlignmentOptions.Center);

        // Scrollable content viewport
        GameObject scroll = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        scroll.transform.SetParent(card.transform, false);
        RectTransform srt = scroll.GetComponent<RectTransform>();
        srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
        srt.anchoredPosition = new Vector2(0f, -35f);
        srt.sizeDelta = new Vector2(860f, 430f);
        scroll.GetComponent<Image>().color = new Color(0.05f, 0.045f, 0.04f, 0.75f);

        GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(scroll.transform, false);
        RectTransform conRt = content.GetComponent<RectTransform>();
        conRt.anchorMin = new Vector2(0f, 1f); conRt.anchorMax = new Vector2(1f, 1f);
        conRt.pivot = new Vector2(0.5f, 1f);
        conRt.offsetMin = Vector2.zero; conRt.offsetMax = Vector2.zero;
        VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(22, 22, 16, 22);
        vlg.childControlWidth = true; vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject bodyGo = new GameObject("Body", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(ContentSizeFitter));
        bodyGo.transform.SetParent(content.transform, false);
        _bodyText = bodyGo.GetComponent<TextMeshProUGUI>();
        if (font != null) _bodyText.font = font;
        _bodyText.fontSize = 22f;
        _bodyText.richText = true;
        _bodyText.textWrappingMode = TextWrappingModes.Normal;
        _bodyText.color = new Color(0.92f, 0.88f, 0.80f);
        bodyGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        _scrollRect = scroll.GetComponent<ScrollRect>();
        _scrollRect.content = conRt;
        _scrollRect.viewport = srt;
        _scrollRect.horizontal = false;
        _scrollRect.vertical = true;
        _scrollRect.scrollSensitivity = 36f;

        _backBtn = MakeBtn(card.transform, "Back", Loc.T("#ui.back"), font, new Vector2(0f, -314f), new Vector2(220f, 48f), Close, out _backBtnLabel);
        _panel.SetActive(false);
    }

    private static TMP_Text MakeText(Transform parent, string name, TMP_FontAsset font, float size, Vector2 pos, Vector2 sz, Color col, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = sz;
        TMP_Text t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size; t.alignment = align; t.color = col; t.raycastTarget = false;
        return t;
    }

    private static Button MakeBtn(Transform parent, string id, string label, TMP_FontAsset font, Vector2 pos, Vector2 sz, UnityEngine.Events.UnityAction onClick, out TMP_Text textOut)
    {
        GameObject go = new GameObject("Btn_" + id, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = sz;
        go.GetComponent<Image>().color = new Color(0.22f, 0.17f, 0.12f, 0.96f);
        Button btn = go.GetComponent<Button>();
        btn.onClick.AddListener(onClick);
        textOut = MakeText(go.transform, "Text", font, 21f, Vector2.zero, sz, new Color(0.96f, 0.90f, 0.78f), TextAlignmentOptions.Center);
        textOut.text = label;
        return btn;
    }
}
