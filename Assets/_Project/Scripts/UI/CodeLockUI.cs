using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Four-digit code entry modal with full mouse/touch clickable digit dials (+ / -), Unlock & Close buttons,
/// lock clue inscription, AND keyboard/gamepad navigation. Zero overlapping text.
/// </summary>
public class CodeLockUI : MonoBehaviour
{
    private const string LockOwner = "code_lock";

    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _digits;

    private readonly int[] _d = new int[4];
    private readonly TMP_Text[] _dialLabels = new TMP_Text[4];
    private readonly Image[] _dialFrames = new Image[4];
    private TMP_Text _hintLabel;
    private TMP_Text _submitLabel;
    private TMP_Text _closeLabel;
    private LocText _footer;
    private CodeLock _lock;
    private int _pos;
    private bool _open, _restore;
    private int _openedFrame;

    public bool IsOpen => _open;

    private void Awake()
    {
        BuildInteractiveDialUi();
        if (_panel != null) _panel.SetActive(false);
    }

    private void OnEnable()
    {
        if (_input == null) return;
        _input.UiDigitPressed += OnDigit;
        _input.UiNavigate += OnNavigate;
        _input.UiBackspacePressed += OnBackspace;
        _input.UiSubmitPressed += OnSubmit;
    }

    private void OnDisable()
    {
        if (_input == null) return;
        _input.UiDigitPressed -= OnDigit;
        _input.UiNavigate -= OnNavigate;
        _input.UiBackspacePressed -= OnBackspace;
        _input.UiSubmitPressed -= OnSubmit;
        if (_open || _restore) { _open = false; _restore = false; _input.PopLock(LockOwner); }
    }

    public void Open(CodeLock l)
    {
        if (l == null || _panel == null || _input == null) return;
        _lock = l;
        for (int i = 0; i < 4; i++) _d[i] = 0;
        _pos = 0;
        if (_title != null) _title.text = Loc.T(l.TitleKey);
        ShowHint();
        if (_submitLabel != null) _submitLabel.text = Loc.T("#ui.unlock_btn");
        if (_closeLabel != null) _closeLabel.text = Loc.T("#ui.close");
        if (_footer != null) _footer.SetKey(Loc.ForDevice("#lock.footer", _input.ActiveDevice));   // keys, pad buttons or taps

        _open = true;
        _restore = false;
        _openedFrame = Time.frameCount;
        _panel.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        _input.PushLock(LockOwner, Close);
        Draw();
    }

    public void Close()
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        CloseInternal();
    }

    private void CloseInternal()
    {
        if (!_open) return;
        _open = false;
        if (_panel != null) _panel.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        _restore = true;
    }

    public void ForceClose()
    {
        if (!_open && !_restore) return;
        _open = false;
        _restore = false;
        if (_panel != null) _panel.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        if (_input != null) _input.PopLock(LockOwner);
    }

    private void LateUpdate()
    {
        if (!_restore) return;
        _restore = false;
        if (_input != null) _input.PopLock(LockOwner);
    }

    public void EnterDigit(int n)
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        _d[_pos] = Mathf.Clamp(n, 0, 9);
        TurnSound();
        _pos = Mathf.Min(3, _pos + 1);
        Draw();
    }

    public void StepDigitAt(int index, int delta)
    {
        if (!_open || index < 0 || index >= 4) return;
        _pos = index;
        _d[index] = (_d[index] + delta + 10) % 10;
        TurnSound();
        Draw();
    }

    public void StepCurrentDigit(int delta)
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        _d[_pos] = (_d[_pos] + delta + 10) % 10;
        TurnSound();
        Draw();
    }

    private void TurnSound() => FoleyBank.Play(Foley.LockWheel, _lock.transform.position, 0.8f);

    public void MoveCursor(int delta)
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        _pos = Mathf.Clamp(_pos + delta, 0, 3);
        Draw();
    }

    private void OnDigit(int n) => EnterDigit(n);

    private void OnNavigate(Vector2Int dir)
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        if (dir.y != 0) StepCurrentDigit(dir.y > 0 ? 1 : -1);
        else if (dir.x != 0) MoveCursor(dir.x > 0 ? 1 : -1);
    }

    private void OnBackspace() => MoveCursor(-1);

    private void OnSubmit()
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        Submit();
    }

    public void Submit()
    {
        if (!_open || _lock == null) return;
        string entered = string.Concat(_d[0], _d[1], _d[2], _d[3]);
        if (entered == _lock.Code)
        {
            _wrong = 0;
            _lock.Solved();
            CloseInternal();
            if (_hud != null) _hud.ShowSubtitle("#ui.code_ok", 3.5f, true);
        }
        else
        {
            FoleyBank.Play(Foley.LockRattle, _lock.transform.position, 0.9f, ProceduralAudio.Knock(1, 0.15f));
            if (HuntDirector.Instance != null) HuntDirector.Instance.ReportNoise(_lock.transform.position, 0.06f);
            if (_hud != null) _hud.ShowSubtitle("#ui.code_wrong", 2.4f, true);
            GameFlags.Set(_lock.TriedFlag);
            ShowHint();
            // Rattling a lock again and again carries through the whole house.
            if (++_wrong >= 3)
            {
                _wrong = 0;
                if (HuntDirector.Instance != null) HuntDirector.Instance.ReportNoise(_lock.transform.position, 1f);
            }
            for (int i = 0; i < 4; i++) _d[i] = 0;
            _pos = 0;
            Draw();
        }
    }

    private int _wrong;

    // The riddle comes up only after a wrong try: until then the panel shows the lock and nothing else.
    private void ShowHint()
    {
        if (_hintLabel == null || _lock == null) return;
        bool show = !string.IsNullOrEmpty(_lock.HintKey) && GameFlags.Has(_lock.TriedFlag);
        _hintLabel.text = show ? Loc.T(_lock.HintKey) : string.Empty;
    }

    private void Draw()
    {
        for (int i = 0; i < 4; i++)
        {
            bool sel = i == _pos;
            if (_dialLabels[i] != null)
            {
                _dialLabels[i].text = _d[i].ToString();
                _dialLabels[i].color = sel ? new Color(0.95f, 0.78f, 0.42f) : new Color(0.92f, 0.90f, 0.84f);
            }
            if (_dialFrames[i] != null)
                _dialFrames[i].color = sel ? new Color(0.24f, 0.19f, 0.12f, 0.96f) : new Color(0.11f, 0.10f, 0.10f, 0.92f);
        }
    }

    private void BuildInteractiveDialUi()
    {
        if (_panel == null || _title == null) return;
        TMP_FontAsset font = _title.font;
        Transform root = _panel.transform;

        // Hide legacy single text digits so interactive 4-column dials replace it cleanly
        if (_digits != null) _digits.gameObject.SetActive(false);

        // Card frame behind dials
        GameObject card = new GameObject("LockCard", typeof(RectTransform), typeof(Image), typeof(Outline));
        card.transform.SetParent(root, false);
        card.transform.SetAsFirstSibling();
        RectTransform crt = card.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(880f, 650f);
        card.GetComponent<Image>().color = new Color(0.07f, 0.064f, 0.060f, 0.96f);
        Outline co = card.GetComponent<Outline>();
        co.effectColor = new Color(0.50f, 0.38f, 0.24f, 0.65f);
        co.effectDistance = new Vector2(1.5f, -1.5f);

        // Title cleanly at top of card
        RectTransform trt = _title.rectTransform;
        trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
        trt.anchoredPosition = new Vector2(0f, 255f);
        trt.sizeDelta = new Vector2(800f, 64f);
        _title.fontSize = 38f;
        _title.enableAutoSizing = true;
        _title.fontSizeMin = 24f;
        _title.fontSizeMax = 40f;

        // Lock inscription / clue reminder right beneath title
        GameObject hintGo = new GameObject("LockHint", typeof(RectTransform));
        hintGo.transform.SetParent(root, false);
        _hintLabel = hintGo.AddComponent<TextMeshProUGUI>();
        if (font != null) _hintLabel.font = font;
        _hintLabel.fontSize = 22f;
        _hintLabel.enableAutoSizing = true;
        _hintLabel.fontSizeMin = 16f;
        _hintLabel.fontSizeMax = 22f;
        _hintLabel.alignment = TextAlignmentOptions.Center;
        _hintLabel.color = new Color(0.82f, 0.76f, 0.64f, 0.9f);
        _hintLabel.textWrappingMode = TextWrappingModes.Normal;
        _hintLabel.raycastTarget = false;
        RectTransform hrt = _hintLabel.rectTransform;
        hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0.5f);
        hrt.anchoredPosition = new Vector2(0f, 188f);
        hrt.sizeDelta = new Vector2(780f, 56f);

        // 4 interactive digit columns
        GameObject dialsRow = new GameObject("DialsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        dialsRow.transform.SetParent(root, false);
        RectTransform drt = dialsRow.GetComponent<RectTransform>();
        drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0.5f);
        drt.anchoredPosition = new Vector2(0f, 24f);
        drt.sizeDelta = new Vector2(560f, 224f);
        HorizontalLayoutGroup hlg = dialsRow.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 24f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            GameObject col = new GameObject("Dial_" + i, typeof(RectTransform), typeof(VerticalLayoutGroup));
            col.transform.SetParent(dialsRow.transform, false);
            VerticalLayoutGroup vlg = col.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            MakeDialBtn(col.transform, "Up", "\u25B2", font, 48f, () => StepDigitAt(idx, 1));

            GameObject box = new GameObject("ValueBox", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            box.transform.SetParent(col.transform, false);
            box.GetComponent<LayoutElement>().preferredHeight = 108f;
            _dialFrames[i] = box.GetComponent<Image>();
            Button boxBtn = box.GetComponent<Button>();
            boxBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            boxBtn.onClick.AddListener(() => { _pos = idx; Draw(); ClearSelection(); });

            GameObject txtGo = new GameObject("Digit", typeof(RectTransform));
            txtGo.transform.SetParent(box.transform, false);
            TextMeshProUGUI dt = txtGo.AddComponent<TextMeshProUGUI>();
            if (font != null) dt.font = font;
            dt.fontSize = 72f;
            dt.alignment = TextAlignmentOptions.Center;
            dt.raycastTarget = false;
            RectTransform dtrt = dt.rectTransform;
            dtrt.anchorMin = Vector2.zero; dtrt.anchorMax = Vector2.one;
            dtrt.offsetMin = Vector2.zero; dtrt.offsetMax = Vector2.zero;
            _dialLabels[i] = dt;

            MakeDialBtn(col.transform, "Down", "\u25BC", font, 48f, () => StepDigitAt(idx, -1));
        }

        // Action buttons row (Unlock + Close)
        GameObject actionsRow = new GameObject("ActionsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        actionsRow.transform.SetParent(root, false);
        RectTransform art = actionsRow.GetComponent<RectTransform>();
        art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
        art.anchoredPosition = new Vector2(0f, -184f);
        art.sizeDelta = new Vector2(520f, 60f);
        HorizontalLayoutGroup ahlg = actionsRow.GetComponent<HorizontalLayoutGroup>();
        ahlg.spacing = 24f;
        ahlg.childControlWidth = true; ahlg.childControlHeight = true;
        ahlg.childForceExpandWidth = true; ahlg.childForceExpandHeight = true;

        _submitLabel = MakeActionBtn(actionsRow.transform, "SubmitBtn", "#ui.unlock_btn", font, new Color(0.32f, 0.22f, 0.12f, 0.96f), Submit);
        _closeLabel = MakeActionBtn(actionsRow.transform, "CloseBtn", "#ui.close", font, new Color(0.14f, 0.13f, 0.13f, 0.95f), CloseInternal);

        // Footer cleanly at bottom of card
        Transform footerTr = root.Find("Footer");
        if (footerTr != null)
        {
            RectTransform frt = footerTr.GetComponent<RectTransform>();
            frt.anchorMin = frt.anchorMax = new Vector2(0.5f, 0.5f);
            frt.anchoredPosition = new Vector2(0f, -268f);
            frt.sizeDelta = new Vector2(820f, 44f);
            _footer = footerTr.GetComponent<LocText>();
            TMP_Text ft = footerTr.GetComponent<TMP_Text>();
            if (ft != null) { ft.fontSize = 20f; ft.enableAutoSizing = true; ft.fontSizeMin = 14f; ft.fontSizeMax = 21f; }
        }
    }

    private static void ClearSelection()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    private static void MakeDialBtn(Transform parent, string name, string sym, TMP_FontAsset font, float height, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = height;
        go.GetComponent<Image>().color = new Color(0.16f, 0.14f, 0.12f, 0.95f);
        Button btn = go.GetComponent<Button>();
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.AddListener(() => { onClick?.Invoke(); ClearSelection(); });
        GameObject tgo = new GameObject("Text", typeof(RectTransform));
        tgo.transform.SetParent(go.transform, false);
        TextMeshProUGUI tmp = tgo.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = sym;
        tmp.fontSize = 24f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.92f, 0.85f, 0.70f);
        tmp.raycastTarget = false;
        RectTransform rt = tmp.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    private static TMP_Text MakeActionBtn(Transform parent, string name, string key, TMP_FontAsset font, Color bg, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = bg;
        Button btn = go.GetComponent<Button>();
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.AddListener(() => { onClick?.Invoke(); ClearSelection(); });
        GameObject tgo = new GameObject("Text", typeof(RectTransform));
        tgo.transform.SetParent(go.transform, false);
        TextMeshProUGUI tmp = tgo.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = Loc.T(key);
        tmp.fontSize = 24f;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 16f;
        tmp.fontSizeMax = 24f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.95f, 0.91f, 0.82f);
        tmp.raycastTarget = false;
        RectTransform rt = tmp.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        return tmp;
    }
}
