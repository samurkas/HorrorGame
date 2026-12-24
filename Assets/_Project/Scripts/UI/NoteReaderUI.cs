using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Framed, scrollable note reader. Never overflows its card regardless of note length, and closes
/// cleanly via Interact, Cancel/Esc, or the on-screen Close button.
/// </summary>
public class NoteReaderUI : MonoBehaviour
{
    private const string LockOwner = "note_reader";
    private const float PictureMaxWidth = 720f;
    private const float PictureMaxHeight = 330f;
    private const float PictureGap = 24f;   // space between the picture and the body text

    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _body;
    [SerializeField] private TMP_Text _closeHint;

    private ScrollRect _scrollRect;
    private Image _cardImage;
    private Outline _cardOutline;
    private Image _accentBar;
    private LayoutElement _pictureSlot;
    private RawImage _pictureImage;
    private bool _open;
    private int _openedFrame;
    private bool _restorePending;

    public bool IsOpen => _open;

    private void Awake()
    {
        EnsureScrollableCardLayout();
        if (_panel != null) _panel.SetActive(false);
    }

    private void OnEnable()
    {
        if (_input == null) return;
        _input.InteractPressed += TryClose;
        _input.DeviceChanged += OnDeviceChanged;
    }

    private void OnDisable()
    {
        if (_input == null) return;
        _input.InteractPressed -= TryClose;
        _input.DeviceChanged -= OnDeviceChanged;
        if (_open || _restorePending) { _open = false; _restorePending = false; _input.PopLock(LockOwner); }
    }

    private void Update()
    {
        if (_open && (_input == null || !_input.HasLock(PauseMenu.LockOwner))) ScrollWithPad(_scrollRect);
    }

    /// <summary>Scrolls with either gamepad stick or the d-pad; the journal and the archive use it too.</summary>
    public static void ScrollWithPad(ScrollRect scroll)
    {
        Gamepad pad = Gamepad.current;
        if (pad == null || scroll == null || scroll.content == null || scroll.viewport == null) return;
        float y = pad.leftStick.y.ReadValue();
        float right = pad.rightStick.y.ReadValue();
        if (Mathf.Abs(right) > Mathf.Abs(y)) y = right;
        float dpad = pad.dpad.y.ReadValue();
        if (Mathf.Abs(dpad) > Mathf.Abs(y)) y = dpad;
        if (Mathf.Abs(y) < 0.2f) return;

        float hidden = scroll.content.rect.height - scroll.viewport.rect.height;
        if (hidden <= 0f) return;
        float step = y * 700f * Mathf.Min(Time.unscaledDeltaTime, 0.05f) / hidden;
        scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + step);
    }

    public void Show(NoteData note)
    {
        if (note == null || _panel == null) return;
        ApplyNoteTheme(note);
        if (_title != null) _title.text = Loc.T(note.Title);
        if (_body != null) _body.text = Loc.T(note.Body);
        ApplyPicture(note);
        RefreshCloseHint();
        _panel.SetActive(true);
        if (_scrollRect != null && _scrollRect.content != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_scrollRect.content);
        else if (_body != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_body.rectTransform);
        if (_scrollRect != null)
        {
            _scrollRect.StopMovement();
            _scrollRect.verticalNormalizedPosition = 1f;
        }
        _open = true;
        _restorePending = false;
        _openedFrame = Time.frameCount;
        if (_input != null) _input.PushLock(LockOwner, TryClose);
    }

    /// <summary>Puts the note's picture above the body text, or hides it for a text-only note.</summary>
    private void ApplyPicture(NoteData note)
    {
        Texture2D picture = note.Picture;
        if (picture == null)
        {
            // An inactive child is skipped by the layout group, so the text sits where it always did.
            if (_pictureSlot != null) _pictureSlot.gameObject.SetActive(false);
            return;
        }

        EnsurePicture();
        if (_pictureSlot == null) return;

        Rect uv = note.PictureUv;
        if (Mathf.Approximately(uv.width, 0f) || Mathf.Approximately(uv.height, 0f)) uv = new Rect(0f, 0f, 1f, 1f);
        float aspect = Mathf.Abs(picture.width * uv.width) / Mathf.Abs(picture.height * uv.height);
        float width = PictureMaxWidth;
        float height = width / aspect;
        if (height > PictureMaxHeight)
        {
            height = PictureMaxHeight;
            width = height * aspect;
        }

        _pictureImage.texture = picture;
        _pictureImage.uvRect = uv;
        _pictureImage.rectTransform.sizeDelta = new Vector2(width, height);
        float slotHeight = height + PictureGap;
        _pictureSlot.minHeight = slotHeight;
        _pictureSlot.preferredHeight = slotHeight;
        _pictureSlot.gameObject.SetActive(true);
    }

    /// <summary>Creates the picture once, as the first row of the scrolling content. It has no frame: torn edges must stay visible.</summary>
    private void EnsurePicture()
    {
        if (_pictureSlot != null || _body == null || _scrollRect == null) return;
        Transform content = _body.transform.parent;
        if (content == null || content != _scrollRect.content) return;

        // The layout group stretches this row; the picture inside it keeps its own size and stays centred.
        GameObject slot = new GameObject("NotePicture", typeof(RectTransform), typeof(LayoutElement));
        slot.transform.SetParent(content, false);
        slot.transform.SetAsFirstSibling();
        _pictureSlot = slot.GetComponent<LayoutElement>();

        GameObject picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage));
        picture.transform.SetParent(slot.transform, false);
        RectTransform prt = picture.GetComponent<RectTransform>();
        prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 1f);
        prt.pivot = new Vector2(0.5f, 1f);
        prt.anchoredPosition = Vector2.zero;
        _pictureImage = picture.GetComponent<RawImage>();
        _pictureImage.raycastTarget = false;
    }

    private void ApplyNoteTheme(NoteData note)
    {
        if (_cardImage == null || note == null) return;
        string id = note.name != null ? note.name.ToLowerInvariant() : string.Empty;

        // 4 Distinct tactile paper styles matching the document's origin
        if (id.Contains("doctor") || id.Contains("record") || id.Contains("receipt") || id.Contains("calendar") || id.Contains("ledger"))
        {
            // Official faded archival record + muted crimson stamp accent
            _cardImage.color = new Color(0.12f, 0.13f, 0.135f, 0.97f);
            if (_cardOutline != null) _cardOutline.effectColor = new Color(0.55f, 0.24f, 0.20f, 0.78f);
            if (_accentBar != null) _accentBar.color = new Color(0.58f, 0.18f, 0.16f, 0.85f);
            _title.color = new Color(0.92f, 0.86f, 0.78f);
        }
        else if (id.Contains("torn") || id.Contains("scratch") || id.Contains("wall") || id.Contains("mirror") || id.Contains("lastwill") || id.Contains("confession"))
        {
            // Dark tattered smoky parchment with blood-rust border
            _cardImage.color = new Color(0.085f, 0.068f, 0.062f, 0.98f);
            if (_cardOutline != null) _cardOutline.effectColor = new Color(0.62f, 0.20f, 0.14f, 0.82f);
            if (_accentBar != null) _accentBar.color = new Color(0.52f, 0.12f, 0.10f, 0.90f);
            _title.color = new Color(0.96f, 0.74f, 0.56f);
        }
        else if (id.Contains("photo") || id.Contains("pf") || id.Contains("drawing") || id.Contains("yusuf") || id.Contains("grave"))
        {
            // Vintage matte sepia photograph / relic card
            _cardImage.color = new Color(0.11f, 0.095f, 0.082f, 0.97f);
            if (_cardOutline != null) _cardOutline.effectColor = new Color(0.72f, 0.62f, 0.44f, 0.78f);
            if (_accentBar != null) _accentBar.color = new Color(0.68f, 0.55f, 0.34f, 0.85f);
            _title.color = new Color(0.96f, 0.88f, 0.68f);
        }
        else
        {
            // Warm aged Grandfather notebook parchment
            _cardImage.color = new Color(0.105f, 0.090f, 0.072f, 0.96f);
            if (_cardOutline != null) _cardOutline.effectColor = new Color(0.54f, 0.42f, 0.26f, 0.68f);
            if (_accentBar != null) _accentBar.color = new Color(0.54f, 0.42f, 0.24f, 0.78f);
            _title.color = new Color(0.95f, 0.84f, 0.60f);
        }
    }

    public void TryClose()
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        _open = false;
        FoleyBank.PlayInHands(Foley.PaperClose, 0.7f);
        if (_panel != null) _panel.SetActive(false);
        _restorePending = true;
    }

    public void ForceClose()
    {
        if (!_open && !_restorePending) return;
        _open = false;
        _restorePending = false;
        if (_panel != null) _panel.SetActive(false);
        if (_input != null) _input.PopLock(LockOwner);
    }

    private void OnDeviceChanged(InputDeviceKind _)
    {
        if (_open) RefreshCloseHint();
    }

    private void RefreshCloseHint()
    {
        if (_closeHint == null) return;
        string closeText = Loc.T("#ui.close");
        if (_input == null || _input.ActiveDevice == InputDeviceKind.KeyboardMouse)
            _closeHint.text = "[E / ESC] " + closeText;
        else if (_input.ActiveDevice == InputDeviceKind.Gamepad)
            _closeHint.text = "[A / B] " + closeText;
        else
            _closeHint.text = closeText;
    }

    private void LateUpdate()
    {
        if (!_restorePending) return;
        _restorePending = false;
        if (_input != null) _input.PopLock(LockOwner);
    }

    private void EnsureScrollableCardLayout()
    {
        if (_panel == null || _body == null || _title == null) return;
        Transform panelTr = _panel.transform;
        TMP_FontAsset font = _body.font;

        // Ensure framed dark parchment card sits behind Title & Body
        Transform cardTr = panelTr.Find("NoteCard");
        if (cardTr == null)
        {
            GameObject cardGo = new GameObject("NoteCard", typeof(RectTransform), typeof(Image), typeof(Outline));
            cardGo.transform.SetParent(panelTr, false);
            cardGo.transform.SetAsFirstSibling();
            RectTransform crt = cardGo.GetComponent<RectTransform>();
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(1020f, 840f);
            _cardImage = cardGo.GetComponent<Image>();
            _cardImage.color = new Color(0.10f, 0.088f, 0.072f, 0.96f);
            _cardOutline = cardGo.GetComponent<Outline>();
            _cardOutline.effectColor = new Color(0.52f, 0.40f, 0.25f, 0.65f);
            _cardOutline.effectDistance = new Vector2(2f, -2f);
            cardTr = cardGo.transform;

            GameObject bar = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(cardTr, false);
            RectTransform brt = bar.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.06f, 1f);
            brt.anchorMax = new Vector2(0.94f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -126f);
            brt.sizeDelta = new Vector2(0f, 3f);
            _accentBar = bar.GetComponent<Image>();
            _accentBar.color = new Color(0.54f, 0.42f, 0.24f, 0.78f);
        }
        else
        {
            RectTransform crt = cardTr.GetComponent<RectTransform>();
            crt.sizeDelta = new Vector2(1020f, 840f);
            _cardImage = cardTr.GetComponent<Image>();
            _cardOutline = cardTr.GetComponent<Outline>();
        }

        // Title neatly at top of card
        RectTransform trt = _title.rectTransform;
        trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
        trt.anchoredPosition = new Vector2(0f, 340f);
        trt.sizeDelta = new Vector2(920f, 76f);
        _title.fontSize = 42f;
        _title.enableAutoSizing = true;
        _title.fontSizeMin = 24f;
        _title.fontSizeMax = 44f;
        _title.color = new Color(0.95f, 0.84f, 0.60f);

        // ScrollRect viewport neatly inside the card between Title (+290) and CloseHint (-350)
        if (_body.GetComponentInParent<ScrollRect>() == null)
        {
            GameObject scrollGo = new GameObject("NoteScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(panelTr, false);
            RectTransform srt = scrollGo.GetComponent<RectTransform>();
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.anchoredPosition = new Vector2(0f, -20f);
            srt.sizeDelta = new Vector2(920f, 590f);
            scrollGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);

            GameObject contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            RectTransform crt = contentGo.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f); crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.offsetMin = Vector2.zero; crt.offsetMax = Vector2.zero;

            VerticalLayoutGroup vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 12, 20);
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _body.transform.SetParent(contentGo.transform, false);
            _body.enableAutoSizing = false;
            _body.fontSize = 27f;
            _body.lineSpacing = 12f;
            _body.paragraphSpacing = 10f;
            _body.textWrappingMode = TextWrappingModes.Normal;
            _body.overflowMode = TextOverflowModes.Overflow;
            _body.color = new Color(0.93f, 0.89f, 0.80f);
            ContentSizeFitter bsf = _body.gameObject.GetComponent<ContentSizeFitter>() ?? _body.gameObject.AddComponent<ContentSizeFitter>();
            bsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scrollRect = scrollGo.GetComponent<ScrollRect>();
            _scrollRect.viewport = srt;
            _scrollRect.content = crt;
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.scrollSensitivity = 36f;
        }
        else
        {
            _scrollRect = _body.GetComponentInParent<ScrollRect>();
        }

        // Clickable Close button at bottom of card
        if (_closeHint != null)
        {
            RectTransform hrt = _closeHint.rectTransform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0.5f);
            hrt.anchoredPosition = new Vector2(0f, -372f);
            hrt.sizeDelta = new Vector2(520f, 48f);
            _closeHint.color = new Color(0.86f, 0.78f, 0.62f, 0.9f);
            Button btn = _closeHint.gameObject.GetComponent<Button>() ?? _closeHint.gameObject.AddComponent<Button>();
            _closeHint.raycastTarget = true;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(TryClose);
        }
    }
}
