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
    private const float RollSeconds = 0.12f;
    private const float RollTravel = 34f;
    private const float ShakeSeconds = 0.24f;
    private const float ShakeAmplitude = 10f;

    private static readonly string[] DigitChars = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
    private static readonly Color SelectedDigitColor = new Color(1.0f, 0.90f, 0.58f);
    private static readonly Color NormalDigitColor = new Color(0.95f, 0.92f, 0.85f);
    private static readonly Color SelectedNeighbourColor = new Color(0.86f, 0.78f, 0.58f, 0.46f);
    private static readonly Color NormalNeighbourColor = new Color(0.82f, 0.79f, 0.72f, 0.36f);
    private static readonly Color InactiveWheelTint = new Color(0.76f, 0.74f, 0.71f, 1f);
    private static readonly Color IronBtnTint = new Color(0.42f, 0.39f, 0.36f, 0.96f);
    private static readonly Color UnlockBtnTint = new Color(0.74f, 0.54f, 0.32f, 0.98f);
    private static readonly Color CloseBtnTint = new Color(0.40f, 0.38f, 0.37f, 0.96f);
    private static readonly Color SelectorTickColor = new Color(0.84f, 0.68f, 0.36f, 0.88f);

    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _digits;

    private readonly int[] _d = new int[4];
    private readonly TMP_Text[] _dialLabels = new TMP_Text[4];
    private readonly TMP_Text[] _dialAbove = new TMP_Text[4];
    private readonly TMP_Text[] _dialBelow = new TMP_Text[4];
    private readonly RectTransform[] _wheelStrips = new RectTransform[4];
    private readonly Image[] _dialFrames = new Image[4];
    private readonly GameObject[] _dialSelectors = new GameObject[4];
    private readonly float[] _rollTimer = new float[4];
    private readonly float[] _rollStart = new float[4];
    private RectTransform _plate;
    private RectTransform _plateShadow;
    private Vector2 _plateRestPos;
    private Vector2 _plateShadowRestPos;
    private float _shakeTimer;
    private PuzzleSkin.Scope _skin;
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

    private void OnDestroy()
    {
        _skin?.Dispose();
        _skin = null;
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
        ResetShake();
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
        ResetRolls();
        ResetShake();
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
        ResetShake();
        if (_panel != null) _panel.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        _restore = true;
    }

    public void ForceClose()
    {
        if (!_open && !_restore) return;
        _open = false;
        _restore = false;
        ResetShake();
        if (_panel != null) _panel.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        if (_input != null) _input.PopLock(LockOwner);
    }

    private void Update()
    {
        if (!_open) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        for (int i = 0; i < 4; i++)
        {
            if (_rollTimer[i] <= 0f) continue;
            _rollTimer[i] = Mathf.Max(0f, _rollTimer[i] - dt);
            float t = 1f - _rollTimer[i] / RollSeconds;
            float inv = 1f - t;
            float eased = 1f - inv * inv * inv;
            if (_wheelStrips[i] != null)
                _wheelStrips[i].anchoredPosition = new Vector2(0f, Mathf.Lerp(_rollStart[i], 0f, eased));
        }

        if (_shakeTimer > 0f)
        {
            if (GameSettings.ReducedMotion)
            {
                ResetShake();
            }
            else
            {
                _shakeTimer = Mathf.Max(0f, _shakeTimer - dt);
                if (_shakeTimer <= 0f)
                {
                    ResetShake();
                }
                else
                {
                    float u = 1f - _shakeTimer / ShakeSeconds;
                    float offset = Mathf.Sin(u * Mathf.PI * 5f) * (1f - u) * ShakeAmplitude;
                    Vector2 delta = new Vector2(offset, 0f);
                    if (_plate != null) _plate.anchoredPosition = _plateRestPos + delta;
                    if (_plateShadow != null) _plateShadow.anchoredPosition = _plateShadowRestPos + delta;
                }
            }
        }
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
        int idx = _pos;
        int prev = _d[idx];
        int next = Mathf.Clamp(n, 0, 9);
        _d[idx] = next;
        TurnSound();
        if (next != prev)
        {
            int diff = (next - prev + 10) % 10;
            StartRoll(idx, diff <= 5 ? 1 : -1);
        }
        _pos = Mathf.Min(3, _pos + 1);
        Draw();
    }

    public void StepDigitAt(int index, int delta)
    {
        if (!_open || index < 0 || index >= 4) return;
        _pos = index;
        _d[index] = (_d[index] + delta + 10) % 10;
        TurnSound();
        StartRoll(index, delta);
        Draw();
    }

    public void StepCurrentDigit(int delta)
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        _d[_pos] = (_d[_pos] + delta + 10) % 10;
        TurnSound();
        StartRoll(_pos, delta);
        Draw();
    }

    private void StartRoll(int index, int delta)
    {
        if (delta == 0 || _wheelStrips[index] == null) return;
        if (GameSettings.ReducedMotion)
        {
            _rollTimer[index] = 0f;
            _wheelStrips[index].anchoredPosition = Vector2.zero;
            return;
        }
        // Incrementing brings the upper neighbour down into center; decrementing rolls the lower neighbour up.
        _rollStart[index] = delta > 0 ? RollTravel : -RollTravel;
        _rollTimer[index] = RollSeconds;
        _wheelStrips[index].anchoredPosition = new Vector2(0f, _rollStart[index]);
    }

    private void ResetRolls()
    {
        for (int i = 0; i < 4; i++)
        {
            _rollTimer[i] = 0f;
            _rollStart[i] = 0f;
            if (_wheelStrips[i] != null) _wheelStrips[i].anchoredPosition = Vector2.zero;
        }
    }

    private void StartShake()
    {
        if (_plate == null) return;
        if (GameSettings.ReducedMotion)
        {
            ResetShake();
            return;
        }
        _shakeTimer = ShakeSeconds;
    }

    private void ResetShake()
    {
        _shakeTimer = 0f;
        if (_plate != null) _plate.anchoredPosition = _plateRestPos;
        if (_plateShadow != null) _plateShadow.anchoredPosition = _plateShadowRestPos;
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
            ResetRolls();
            StartShake();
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
            int d = (_d[i] % 10 + 10) % 10;
            if (_dialLabels[i] != null)
            {
                _dialLabels[i].text = DigitChars[d];
                _dialLabels[i].color = sel ? SelectedDigitColor : NormalDigitColor;
            }
            Color neighbourColor = sel ? SelectedNeighbourColor : NormalNeighbourColor;
            if (_dialAbove[i] != null)
            {
                _dialAbove[i].text = DigitChars[(d + 1) % 10];
                _dialAbove[i].color = neighbourColor;
            }
            if (_dialBelow[i] != null)
            {
                _dialBelow[i].text = DigitChars[(d + 9) % 10];
                _dialBelow[i].color = neighbourColor;
            }
            if (_dialFrames[i] != null)
                _dialFrames[i].color = sel ? Color.white : InactiveWheelTint;
            if (_dialSelectors[i] != null)
                _dialSelectors[i].SetActive(sel);
        }
    }

    private void BuildInteractiveDialUi()
    {
        if (_panel == null || _title == null) return;
        _skin ??= new PuzzleSkin.Scope();
        TMP_FontAsset font = _title.font;
        Transform root = _panel.transform;

        // Soft torchlit vignette behind the iron lock plate
        Image backdrop = _panel.GetComponent<Image>();
        if (backdrop != null)
        {
            backdrop.sprite = _skin.Get(PuzzleSkin.Kind.Vignette);
            backdrop.type = Image.Type.Simple;
            backdrop.color = Color.white;
        }

        // Hide legacy single text digits so interactive 4-column dials replace it cleanly
        if (_digits != null) _digits.gameObject.SetActive(false);

        // Soft shadow behind the forged iron plate
        GameObject shadowGo = new GameObject("LockShadow", typeof(RectTransform), typeof(Image));
        shadowGo.transform.SetParent(root, false);
        shadowGo.transform.SetSiblingIndex(0);
        RectTransform shrt = shadowGo.GetComponent<RectTransform>();
        shrt.anchorMin = shrt.anchorMax = new Vector2(0.5f, 0.5f);
        shrt.anchoredPosition = new Vector2(8f, -12f);
        shrt.sizeDelta = new Vector2(936f, 706f);
        _plateShadow = shrt;
        _plateShadowRestPos = shrt.anchoredPosition;
        Image shImg = shadowGo.GetComponent<Image>();
        shImg.sprite = _skin.Get(PuzzleSkin.Kind.SoftShadow);
        shImg.type = Image.Type.Sliced;
        shImg.color = new Color(0f, 0f, 0f, 0.72f);
        shImg.raycastTarget = false;

        // Dark wrought iron plate with worn edges
        GameObject card = new GameObject("LockCard", typeof(RectTransform), typeof(Image));
        card.transform.SetParent(root, false);
        card.transform.SetSiblingIndex(1);
        RectTransform crt = card.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(880f, 650f);
        _plate = crt;
        _plateRestPos = crt.anchoredPosition;
        Image cardImg = card.GetComponent<Image>();
        cardImg.sprite = _skin.Get(PuzzleSkin.Kind.IronPlate);
        cardImg.type = Image.Type.Simple;
        cardImg.color = Color.white;
        cardImg.raycastTarget = false;

        // Four corner iron rivets with slightly varied hammered angles
        Sprite rivetSprite = _skin.Get(PuzzleSkin.Kind.Rivet);
        Vector2[] rivetPos =
        {
            new Vector2(-394f, 280f),
            new Vector2(394f, 280f),
            new Vector2(-394f, -280f),
            new Vector2(394f, -280f),
        };
        float[] rivetAngles = { 18f, -34f, 52f, -15f };
        for (int i = 0; i < 4; i++)
        {
            GameObject rGo = new GameObject("Rivet_" + i, typeof(RectTransform), typeof(Image));
            rGo.transform.SetParent(card.transform, false);
            RectTransform rrt = rGo.GetComponent<RectTransform>();
            rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0.5f);
            rrt.anchoredPosition = rivetPos[i];
            rrt.sizeDelta = new Vector2(34f, 34f);
            rrt.localRotation = Quaternion.Euler(0f, 0f, rivetAngles[i]);
            Image rImg = rGo.GetComponent<Image>();
            rImg.sprite = rivetSprite;
            rImg.color = Color.white;
            rImg.raycastTarget = false;
        }

        // Recessed iron housing behind the four brass number wheels
        GameObject wellGo = new GameObject("DialWell", typeof(RectTransform), typeof(Image));
        wellGo.transform.SetParent(card.transform, false);
        RectTransform wrt = wellGo.GetComponent<RectTransform>();
        wrt.anchorMin = wrt.anchorMax = new Vector2(0.5f, 0.5f);
        wrt.anchoredPosition = new Vector2(0f, 16f);
        wrt.sizeDelta = new Vector2(616f, 156f);
        Image wellImg = wellGo.GetComponent<Image>();
        wellImg.sprite = _skin.Get(PuzzleSkin.Kind.DialWell);
        wellImg.type = Image.Type.Sliced;
        wellImg.color = Color.white;
        wellImg.raycastTarget = false;

        // Title cleanly at top of card
        RectTransform trt = _title.rectTransform;
        trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
        trt.anchoredPosition = new Vector2(0f, 255f);
        trt.sizeDelta = new Vector2(740f, 62f);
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
        _hintLabel.color = new Color(0.86f, 0.80f, 0.68f, 0.94f);
        _hintLabel.textWrappingMode = TextWrappingModes.Normal;
        _hintLabel.raycastTarget = false;
        RectTransform hrt = _hintLabel.rectTransform;
        hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0.5f);
        hrt.anchoredPosition = new Vector2(0f, 190f);
        hrt.sizeDelta = new Vector2(760f, 52f);

        // 4 interactive digit columns
        GameObject dialsRow = new GameObject("DialsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        dialsRow.transform.SetParent(root, false);
        RectTransform drt = dialsRow.GetComponent<RectTransform>();
        drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0.5f);
        drt.anchoredPosition = new Vector2(0f, 16f);
        drt.sizeDelta = new Vector2(584f, 248f);
        HorizontalLayoutGroup hlg = dialsRow.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 24f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        Sprite wheelSprite = _skin.Get(PuzzleSkin.Kind.BrassWheel);
        Sprite shadeSprite = _skin.Get(PuzzleSkin.Kind.WheelShade);
        Sprite btnSprite = _skin.Get(PuzzleSkin.Kind.IronButton);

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

            MakeDialBtn(col.transform, "Up", "\u25B2", font, btnSprite, 48f, () => StepDigitAt(idx, 1));

            GameObject box = new GameObject("ValueBox", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(RectMask2D));
            box.transform.SetParent(col.transform, false);
            box.GetComponent<LayoutElement>().preferredHeight = 136f;
            Image wheelImg = box.GetComponent<Image>();
            wheelImg.sprite = wheelSprite;
            wheelImg.type = Image.Type.Simple;
            wheelImg.color = Color.white;
            _dialFrames[i] = wheelImg;
            Button boxBtn = box.GetComponent<Button>();
            boxBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            boxBtn.onClick.AddListener(() => { _pos = idx; Draw(); ClearSelection(); });

            // Rolling digit strip clipped inside the brass cylinder window
            GameObject stripGo = new GameObject("WheelStrip", typeof(RectTransform));
            stripGo.transform.SetParent(box.transform, false);
            RectTransform stripRt = stripGo.GetComponent<RectTransform>();
            stripRt.anchorMin = Vector2.zero;
            stripRt.anchorMax = Vector2.one;
            stripRt.offsetMin = Vector2.zero;
            stripRt.offsetMax = Vector2.zero;
            _wheelStrips[i] = stripRt;

            _dialAbove[i] = MakeWheelDigit(stripRt, "DigitAbove", font, 30f, 48f, new Vector3(0.90f, 0.72f, 1f), FontStyles.Normal);
            _dialLabels[i] = MakeWheelDigit(stripRt, "Digit", font, 68f, 0f, Vector3.one, FontStyles.Bold);
            _dialBelow[i] = MakeWheelDigit(stripRt, "DigitBelow", font, 30f, -48f, new Vector3(0.90f, 0.72f, 1f), FontStyles.Normal);

            // Cylindrical top/bottom curvature shadow + subtle middle sheen over the digits
            GameObject shadeGo = new GameObject("WheelShade", typeof(RectTransform), typeof(Image));
            shadeGo.transform.SetParent(box.transform, false);
            RectTransform shdRt = shadeGo.GetComponent<RectTransform>();
            shdRt.anchorMin = Vector2.zero;
            shdRt.anchorMax = Vector2.one;
            shdRt.offsetMin = Vector2.zero;
            shdRt.offsetMax = Vector2.zero;
            Image shdImg = shadeGo.GetComponent<Image>();
            shdImg.sprite = shadeSprite;
            shdImg.type = Image.Type.Simple;
            shdImg.color = Color.white;
            shdImg.raycastTarget = false;

            // Subtle tarnished brass index ticks marking the active wheel
            _dialSelectors[i] = MakeWheelSelector(box.transform);

            MakeDialBtn(col.transform, "Down", "\u25BC", font, btnSprite, 48f, () => StepDigitAt(idx, -1));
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

        _submitLabel = MakeActionBtn(actionsRow.transform, "SubmitBtn", "#ui.unlock_btn", font, btnSprite, UnlockBtnTint, Submit);
        _closeLabel = MakeActionBtn(actionsRow.transform, "CloseBtn", "#ui.close", font, btnSprite, CloseBtnTint, CloseInternal);

        // Footer cleanly at bottom of card
        Transform footerTr = root.Find("Footer");
        if (footerTr != null)
        {
            RectTransform frt = footerTr.GetComponent<RectTransform>();
            frt.anchorMin = frt.anchorMax = new Vector2(0.5f, 0.5f);
            frt.anchoredPosition = new Vector2(0f, -268f);
            frt.sizeDelta = new Vector2(740f, 44f);
            _footer = footerTr.GetComponent<LocText>();
            TMP_Text ft = footerTr.GetComponent<TMP_Text>();
            if (ft != null) { ft.fontSize = 20f; ft.enableAutoSizing = true; ft.fontSizeMin = 14f; ft.fontSizeMax = 21f; }
        }
    }

    private static TMP_Text MakeWheelDigit(RectTransform parent, string name, TMP_FontAsset font, float size, float y, Vector3 scale, FontStyles style)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        RectTransform rt = tmp.rectTransform;
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(0f, size * 1.25f);
        rt.localScale = scale;
        return tmp;
    }

    private static GameObject MakeWheelSelector(Transform parent)
    {
        GameObject sel = new GameObject("DialSelector", typeof(RectTransform));
        sel.transform.SetParent(parent, false);
        RectTransform srt = sel.GetComponent<RectTransform>();
        srt.anchorMin = Vector2.zero;
        srt.anchorMax = Vector2.one;
        srt.offsetMin = Vector2.zero;
        srt.offsetMax = Vector2.zero;

        MakeSelectorTick(srt, "TickL", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(3f, 0f));
        MakeSelectorTick(srt, "TickR", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-3f, 0f));
        return sel;
    }

    private static void MakeSelectorTick(RectTransform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 offset)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = offset;
        rt.sizeDelta = new Vector2(5f, 20f);
        Image img = go.GetComponent<Image>();
        img.color = SelectorTickColor;
        img.raycastTarget = false;
    }

    private static void ClearSelection()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    private static void MakeDialBtn(Transform parent, string name, string sym, TMP_FontAsset font, Sprite sprite, float height, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = height;
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.color = IronBtnTint;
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

    private static TMP_Text MakeActionBtn(Transform parent, string name, string key, TMP_FontAsset font, Sprite sprite, Color bg, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.color = bg;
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
