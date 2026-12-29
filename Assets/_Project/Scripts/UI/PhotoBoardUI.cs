using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// Tactile 4-Piece Torn Photograph Assembly Board placed on the kitchen table.
/// Displays discovered pieces (photo_p1..photo_p4), lets the player click pieces to fit them
/// into the print, and flips the assembled photo over to reveal Hüsrev's handwritten 1985 secret!
/// Piece i sits at: 0 top left, 1 bottom right, 2 bottom left, 3 top right.
/// </summary>
public class PhotoBoardUI : MonoBehaviour, IInteractable
{
    private const string LockOwner = "photo_board";
    private const float LooseDistance = 46f;
    private const float SlideSeconds = 0.28f;
    private const float PulseSeconds = 0.5f;
    private const float PulsePeakAlpha = 0.22f;
    private const float HitMargin = 50f;   // lets a click land on the part of a loose piece outside the print

    private static readonly Color SlotEdge = new Color(0.45f, 0.36f, 0.24f, 0.7f);
    private static readonly Color SelectedEdge = new Color(0.95f, 0.84f, 0.60f, 1f);
    private static readonly Color SilhouetteTint = new Color(0f, 0f, 0f, 0.35f);
    private static readonly Color LooseTint = new Color(0.8f, 0.8f, 0.8f, 1f);
    private static readonly Color HitAreaTint = new Color(0f, 0f, 0f, 0.01f);
    private static readonly Color LightText = new Color(0.86f, 0.80f, 0.68f, 0.82f);
    private static readonly Color LooseText = new Color(0.98f, 0.93f, 0.80f, 1f);
    private static readonly Vector2 PrintSize = new Vector2(660f, 383f);
    private static readonly Vector2 PrintCentre = new Vector2(0f, -4f);
    // Piece index <-> screen cell (row * 2 + column, row 0 on top). The map is its own inverse.
    private static readonly int[] GridMap = { 0, 3, 2, 1 };
    private static readonly float[] LooseAngles = { 11f, -8f, -13f, 9f };

    private static readonly Color FlipBtnTint = new Color(0.68f, 0.54f, 0.36f, 0.98f);
    private static readonly Color CloseBtnTint = new Color(0.44f, 0.39f, 0.34f, 0.96f);
    private static readonly Vector2 LoosePenumbraOffset = new Vector2(10f, -12f);
    private static readonly Vector2 FittedPenumbraOffset = new Vector2(3f, -4f);
    private static readonly Vector2 LooseContactOffset = new Vector2(5f, -6f);
    private static readonly Vector2 FittedContactOffset = new Vector2(1.5f, -2f);
    private static readonly Vector2 LooseSoftOffset = new Vector2(8f, -10f);
    private static readonly Vector2 FittedSoftOffset = new Vector2(2f, -3f);

    [SerializeField] private Texture2D[] _pieces = new Texture2D[4];
    // Each piece's place inside the whole print, normalised 0..1, origin bottom left.
    [SerializeField] private Rect[] _pieceRects = new Rect[4];

    private PlayerInputReader _input;
    private HudMessages _hud;
    private PuzzleSkin.Scope _skin;

    private GameObject _panel;
    private readonly Image[] _slotImages = new Image[4];
    private readonly Image[] _plainShadows = new Image[4];
    private readonly TMP_Text[] _slotLabels = new TMP_Text[4];
    private readonly Outline[] _slotOutlines = new Outline[4];
    private readonly GameObject[] _selectFrames = new GameObject[4];
    private readonly GameObject[] _labelBacks = new GameObject[4];
    private readonly RectTransform[] _pieceRoots = new RectTransform[4];
    private readonly Image[] _pieceSoftShadows = new Image[4];
    private readonly RawImage[] _piecePenumbras = new RawImage[4];
    private readonly RawImage[] _pieceContacts = new RawImage[4];
    private readonly RawImage[] _pieceImages = new RawImage[4];   // null = no texture, plain slot look
    private readonly bool[] _placed = new bool[4];
    private readonly bool[] _sliding = new bool[4];
    private readonly float[] _slide = new float[4];
    private Image _pulse;
    private bool _pulsePending;
    private float _pulseTime = -1f;
    private bool _showSelection;   // only for pad and keyboard; a mouse user needs no cursor
    private GameObject _backView;
    private TMP_Text _titleLabel;
    private TMP_Text _statusLabel;
    private TMP_Text _backNoteLabel;
    private TMP_Text _flipLabel;
    private TMP_Text _closeLabel;
    private Button _flipButton;
    private bool _open;
    private bool _restore;
    private int _openedFrame;
    private int _selectedSlot;     // piece index
    private bool _inputSubscribed;

    private void Start()
    {
        EnsureInputSubscribed();
        _hud = FindAnyObjectByType<HudMessages>();
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        EnsureInputSubscribed();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        if (_input != null && _inputSubscribed)
        {
            _input.UiNavigate -= OnNavigate;
            _input.UiSubmitPressed -= OnSubmit;
            _inputSubscribed = false;
        }
        if (_input != null && (_open || _restore))
        {
            _open = false;
            _restore = false;
            _input.PopLock(LockOwner);
        }
    }

    private void OnDestroy()
    {
        _skin?.Dispose();
        _skin = null;
    }

    private void EnsureInputSubscribed()
    {
        if (_input == null) _input = FindAnyObjectByType<PlayerInputReader>();
        if (_input == null || _inputSubscribed) return;
        _input.UiNavigate += OnNavigate;
        _input.UiSubmitPressed += OnSubmit;
        _inputSubscribed = true;
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale _)
    {
        RefreshLocalizedLabels();
        if (_open) RefreshSlots();
    }

    private void RefreshLocalizedLabels()
    {
        if (_titleLabel != null) _titleLabel.text = Loc.T("#ui.photo_board_title");
        if (_backNoteLabel != null) _backNoteLabel.text = Loc.T("#ui.photo_back_text");
        if (_flipLabel != null) _flipLabel.text = Loc.T("#ui.photo_flip");
        if (_closeLabel != null) _closeLabel.text = Loc.T("#ui.close");
    }

    public string GetPrompt() => "#ui.photo_board_prompt";

    public void Interact(PlayerInteractor interactor)
    {
        if (_open) return;
        EnsureInputSubscribed();
        EnsureUi();
        if (_panel == null) return;

        _open = true;
        _restore = false;
        _openedFrame = Time.frameCount;
        _selectedSlot = 0;
        _showSelection = _input != null && _input.ActiveDevice == InputDeviceKind.Gamepad;
        _panel.SetActive(true);
        if (_backView != null) _backView.SetActive(false);
        ResetAnimation();
        RefreshLocalizedLabels();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        if (_input != null) _input.PushLock(LockOwner, Close);
        RefreshSlots();
    }

    public void Close()
    {
        if (!_open || Time.frameCount == _openedFrame) return;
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

    private void OnNavigate(Vector2Int dir)
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        int cell = GridMap[_selectedSlot];
        int col = cell % 2;
        int row = cell / 2;
        if (dir.x != 0) col = (col + 1) % 2;
        if (dir.y != 0) row = (row + 1) % 2;
        _selectedSlot = GridMap[row * 2 + col];
        _showSelection = true;
        RefreshSlots();
    }

    private void OnSubmit()
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        if (_flipButton != null && _flipButton.gameObject.activeSelf)
        {
            FlipPhoto();
            return;
        }
        _showSelection = true;
        RefreshSlots();
        ClickSlot(_selectedSlot);
    }

    private void Update()
    {
        if (!_open) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        bool moving = false;
        for (int i = 0; i < 4; i++)
        {
            if (!_sliding[i]) continue;
            _slide[i] = Mathf.Min(1f, _slide[i] + dt / SlideSeconds);
            SetPiecePose(i, Mathf.SmoothStep(0f, 1f, _slide[i]));
            if (_slide[i] >= 1f) _sliding[i] = false;
            else moving = true;
        }

        if (_pulsePending && !moving && _pulse != null)
        {
            _pulsePending = false;
            _pulseTime = 0f;
            _pulse.color = new Color(1f, 0.95f, 0.82f, 0f);
            _pulse.gameObject.SetActive(true);
        }

        if (_pulseTime < 0f || _pulse == null) return;
        _pulseTime += dt;
        float k = _pulseTime / PulseSeconds;
        if (k >= 1f)
        {
            _pulseTime = -1f;
            _pulse.gameObject.SetActive(false);
            return;
        }
        _pulse.color = new Color(1f, 0.95f, 0.82f, PulsePeakAlpha * Mathf.Sin(k * Mathf.PI));
    }

    private void LateUpdate()
    {
        if (!_restore) return;
        _restore = false;
        if (_input != null) _input.PopLock(LockOwner);
    }

    private void ClickSlot(int idx)
    {
        string flag = "photo_p" + (idx + 1);
        if (!GameFlags.Has(flag))
        {
            if (_hud != null) _hud.ShowSubtitle("#ui.photo_piece_missing", 2.2f, true);
            return;
        }
        if (_placed[idx]) return;
        _placed[idx] = true;
        GameFlags.Set("photo_placed_" + (idx + 1));
        FoleyBank.PlayInHands(Foley.PaperClose, 0.9f, ProceduralAudio.PaperTurn());
        if (_pieceImages[idx] != null)
        {
            _slide[idx] = 0f;
            _sliding[idx] = true;
        }
        if (_placed[0] && _placed[1] && _placed[2] && _placed[3]) _pulsePending = true;
        RefreshSlots();
        if (_hud != null && _placed[0] && _placed[1] && _placed[2] && _placed[3])
            _hud.ShowSystemMessage("#sys.photo_assembled", 4.5f, true);
    }

    private void FlipPhoto()
    {
        if (_backView == null) return;
        bool show = !_backView.activeSelf;
        _backView.SetActive(show);
        FoleyBank.PlayInHands(Foley.PaperOpen, 0.9f, ProceduralAudio.PaperTurn());
        if (show)
        {
            GameFlags.Set("photo_complete");
            GameFlags.Set("clue_from");
        }
    }

    private void ResetAnimation()
    {
        for (int i = 0; i < 4; i++) _sliding[i] = false;
        _pulsePending = false;
        _pulseTime = -1f;
        if (_pulse != null) _pulse.gameObject.SetActive(false);
    }

    private void RefreshSlots()
    {
        int foundCount = 0;
        int placedCount = 0;
        string[] captions =
        {
            Loc.T("#ui.photo_q1"),
            Loc.T("#ui.photo_q2"),
            Loc.T("#ui.photo_q3"),
            Loc.T("#ui.photo_q4"),
        };

        for (int i = 0; i < 4; i++)
        {
            bool has = GameFlags.Has("photo_p" + (i + 1));
            if (has) foundCount++;
            if (has && (GameFlags.Has("photo_complete") || GameFlags.Has("photo_placed_" + (i + 1)))) _placed[i] = true;
            if (_placed[i]) placedCount++;

            if (_pieceImages[i] != null) RefreshPiece(i, has);
            else RefreshPlainSlot(i, has, captions[i]);
        }

        for (int i = 0; i < 4; i++)
        {
            bool selected = _showSelection && placedCount < 4 && i == _selectedSlot;
            if (_selectFrames[i] != null) _selectFrames[i].SetActive(selected && _pieceImages[i] != null);
            if (_slotOutlines[i] == null || _pieceImages[i] != null) continue;
            _slotOutlines[i].effectColor = selected ? SelectedEdge : SlotEdge;
            _slotOutlines[i].effectDistance = selected ? new Vector2(5f, -5f) : new Vector2(1f, -1f);
        }

        if (_statusLabel != null)
            _statusLabel.text = string.Format(Loc.T("#ui.photo_progress"), foundCount, placedCount);
        if (_flipButton != null)
            _flipButton.gameObject.SetActive(placedCount == 4);
    }

    private void RefreshPiece(int i, bool has)
    {
        RawImage piece = _pieceImages[i];
        RectTransform root = _pieceRoots[i] != null ? _pieceRoots[i] : piece.rectTransform;
        bool loose = has && !_placed[i];

        if (_placed[i])
        {
            SetPieceShadowsActive(i, true);
            SetPiecePose(i, _sliding[i] ? Mathf.SmoothStep(0f, 1f, _slide[i]) : 1f);
        }
        else if (loose)
        {
            SetPieceShadowsActive(i, true);
            SetPiecePose(i, 0f);
            root.SetAsLastSibling();   // loose pieces lie on top of the rest
        }
        else
        {
            SetPieceShadowsActive(i, false);
            root.anchoredPosition = PieceHome(i);
            piece.rectTransform.localRotation = Quaternion.identity;
            piece.color = SilhouetteTint;
            root.SetAsFirstSibling();
        }

        if (_labelBacks[i] != null) _labelBacks[i].SetActive(loose);
        if (_slotLabels[i] != null)
        {
            _slotLabels[i].text = _placed[i]
                ? string.Empty
                : (has ? Loc.T(Loc.ForDevice("#ui.photo_click_place")) : "??? (" + (i + 1) + "/4)");
            _slotLabels[i].fontSize = loose ? 18f : 20f;
            _slotLabels[i].color = loose ? LooseText : LightText;
        }
    }

    private void SetPieceShadowsActive(int i, bool active)
    {
        if (_pieceSoftShadows[i] != null) _pieceSoftShadows[i].gameObject.SetActive(active);
        if (_piecePenumbras[i] != null) _piecePenumbras[i].gameObject.SetActive(active);
        if (_pieceContacts[i] != null) _pieceContacts[i].gameObject.SetActive(active);
    }

    private void RefreshPlainSlot(int i, bool has, string caption)
    {
        if (_plainShadows[i] != null) _plainShadows[i].gameObject.SetActive(has);
        if (_slotImages[i] != null)
        {
            _slotImages[i].color = _placed[i]
                ? new Color(0.84f, 0.78f, 0.65f, 1f)
                : (has ? new Color(0.38f, 0.33f, 0.25f, 0.96f) : new Color(0.10f, 0.09f, 0.08f, 0.74f));
        }
        if (_slotLabels[i] != null)
        {
            _slotLabels[i].text = _placed[i]
                ? caption
                : (has ? Loc.T(Loc.ForDevice("#ui.photo_click_place")) + "\n(" + (i + 1) + ")" : "??? (" + (i + 1) + "/4)");
            _slotLabels[i].color = _placed[i] ? new Color(0.12f, 0.09f, 0.07f) : LightText;
        }
    }

    private bool HasPieceArt(int i)
    {
        return _pieces != null && i < _pieces.Length && _pieces[i] != null
            && _pieceRects != null && i < _pieceRects.Length && _pieceRects[i].width > 0f && _pieceRects[i].height > 0f;
    }

    /// <summary>Card position of a piece's centre when it is fitted into the print.</summary>
    private Vector2 PieceHome(int i)
    {
        return PrintCentre + Vector2.Scale(_pieceRects[i].center - new Vector2(0.5f, 0.5f), PrintSize);
    }

    /// <summary>t = 0 lies loose beside its place, t = 1 is fitted into the print.</summary>
    private void SetPiecePose(int i, float t)
    {
        RawImage piece = _pieceImages[i];
        if (piece == null) return;
        Vector2 home = PieceHome(i);
        Vector2 loose = home + (home - PrintCentre).normalized * LooseDistance;
        Quaternion rot = Quaternion.Euler(0f, 0f, Mathf.Lerp(LooseAngles[i], 0f, t));

        RectTransform root = _pieceRoots[i] != null ? _pieceRoots[i] : piece.rectTransform;
        root.anchoredPosition = Vector2.Lerp(loose, home, t);
        piece.rectTransform.localRotation = rot;
        piece.color = Color.Lerp(LooseTint, Color.white, t);

        if (_pieceSoftShadows[i] != null)
        {
            _pieceSoftShadows[i].rectTransform.anchoredPosition = Vector2.Lerp(LooseSoftOffset, FittedSoftOffset, t);
            _pieceSoftShadows[i].rectTransform.localRotation = rot;
            _pieceSoftShadows[i].color = new Color(0.02f, 0.015f, 0.01f, Mathf.Lerp(0.32f, 0.14f, t));
        }
        if (_piecePenumbras[i] != null)
        {
            _piecePenumbras[i].rectTransform.anchoredPosition = Vector2.Lerp(LoosePenumbraOffset, FittedPenumbraOffset, t);
            _piecePenumbras[i].rectTransform.localRotation = rot;
            _piecePenumbras[i].color = new Color(0.015f, 0.010f, 0.008f, Mathf.Lerp(0.25f, 0.14f, t));
        }
        if (_pieceContacts[i] != null)
        {
            _pieceContacts[i].rectTransform.anchoredPosition = Vector2.Lerp(LooseContactOffset, FittedContactOffset, t);
            _pieceContacts[i].rectTransform.localRotation = rot;
            _pieceContacts[i].color = new Color(0.010f, 0.008f, 0.006f, Mathf.Lerp(0.38f, 0.24f, t));
        }
    }

    private void EnsureUi()
    {
        if (_panel != null) return;
        GameObject hud = GameObject.Find("HUD");
        if (hud == null) return;
        _skin ??= new PuzzleSkin.Scope();
        TMP_FontAsset font = hud.GetComponentInChildren<TMP_Text>(true)?.font;

        _panel = new GameObject("PhotoBoardPanel", typeof(RectTransform), typeof(Image));
        _panel.transform.SetParent(hud.transform, false);
        Transform subBg = hud.transform.Find("SubtitleBg");
        Transform fade = hud.transform.Find("Fade");
        if (subBg != null) _panel.transform.SetSiblingIndex(subBg.GetSiblingIndex());
        else if (fade != null) _panel.transform.SetSiblingIndex(fade.GetSiblingIndex());
        RectTransform prt = _panel.GetComponent<RectTransform>();
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
        Image panelBg = _panel.GetComponent<Image>();
        panelBg.sprite = _skin.Get(PuzzleSkin.Kind.Vignette);
        panelBg.type = Image.Type.Simple;
        panelBg.color = Color.white;

        // Soft shadow grounding the wooden table slab against the vignette
        Image boardShadow = MakeSlicedImage(_panel.transform, "BoardShadow", new Vector2(8f, 44f), new Vector2(936f, 796f),
            _skin.Get(PuzzleSkin.Kind.SoftShadow), new Color(0f, 0f, 0f, 0.72f));
        boardShadow.raycastTarget = false;

        // Dark weathered wooden kitchen table surface
        GameObject card = new GameObject("Board", typeof(RectTransform), typeof(Image));
        card.transform.SetParent(_panel.transform, false);
        RectTransform crt = card.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(880f, 740f);
        crt.anchoredPosition = new Vector2(0f, 56f);   // clear of the subtitle bar
        Image boardImg = card.GetComponent<Image>();
        boardImg.sprite = _skin.Get(PuzzleSkin.Kind.WoodTable);
        boardImg.type = Image.Type.Simple;
        boardImg.color = Color.white;

        _titleLabel = MakeTxt(card.transform, "Title", font, 32f, new Vector2(0f, 330f), new Vector2(700f, 48f), new Color(0.95f, 0.84f, 0.60f));
        _titleLabel.text = Loc.T("#ui.photo_board_title");
        _statusLabel = MakeTxt(card.transform, "Status", font, 20f, new Vector2(0f, 288f), new Vector2(700f, 38f), new Color(0.86f, 0.81f, 0.72f));

        BuildPrint(card.transform);

        Sprite btnSprite = _skin.Get(PuzzleSkin.Kind.IronButton);
        Sprite shadowSprite = _skin.Get(PuzzleSkin.Kind.SoftShadow);
        Sprite paperPieceSprite = _skin.Get(PuzzleSkin.Kind.AgedPaperPiece);

        // Clickable quadrants over the print
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            int col = GridMap[i] % 2;
            int row = GridMap[i] / 2;
            bool art = _pieceImages[i] != null;
            Vector2 quadrant = PrintSize * 0.5f;
            Vector2 slotPos = PrintCentre + new Vector2((col == 0 ? -0.5f : 0.5f) * quadrant.x, (row == 0 ? 0.5f : -0.5f) * quadrant.y);
            Vector2 slotSize = art ? quadrant : quadrant - new Vector2(16f, 14f);

            if (!art)
            {
                Image ps = MakeSlicedImage(card.transform, "SlotShadow_" + i, slotPos + new Vector2(5f, -7f),
                    slotSize + new Vector2(36f, 36f), shadowSprite, new Color(0f, 0f, 0f, 0.52f));
                ps.gameObject.SetActive(false);
                _plainShadows[i] = ps;
            }

            GameObject slot = new GameObject("Slot_" + i, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            slot.transform.SetParent(card.transform, false);
            RectTransform srt = slot.GetComponent<RectTransform>();
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.anchoredPosition = slotPos;
            srt.sizeDelta = slotSize;
            _slotImages[i] = slot.GetComponent<Image>();
            _slotOutlines[i] = slot.GetComponent<Outline>();
            _slotOutlines[i].effectColor = SlotEdge;
            Button sb = slot.GetComponent<Button>();
            sb.navigation = new Navigation { mode = Navigation.Mode.None };
            sb.onClick.AddListener(() => { _selectedSlot = idx; _showSelection = false; RefreshSlots(); ClickSlot(idx); if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); });

            if (art)
            {
                _slotOutlines[i].enabled = false;
                _slotImages[i].color = HitAreaTint;
                _slotImages[i].raycastPadding = new Vector4(
                    col == 0 ? -HitMargin : 0f, row == 1 ? -HitMargin : 0f,
                    col == 1 ? -HitMargin : 0f, row == 0 ? -HitMargin : 0f);
                _selectFrames[i] = MakeFrame(slot.transform);
                Image back = MakeSlicedImage(slot.transform, "LabelBack", Vector2.zero, new Vector2(250f, 34f),
                    btnSprite, new Color(0.16f, 0.13f, 0.10f, 0.88f));
                _labelBacks[i] = back.gameObject;
                _labelBacks[i].SetActive(false);
            }
            else
            {
                _slotImages[i].sprite = paperPieceSprite;
                _slotImages[i].type = Image.Type.Sliced;
            }

            _slotLabels[i] = MakeTxt(slot.transform, "Lbl", font, 20f, Vector2.zero, new Vector2(256f, 140f), Color.white);
        }

        // Flipped back-of-photo overlay revealing the handwritten 1985 pencil secret on aged paper
        _backView = new GameObject("PhotoBack", typeof(RectTransform));
        _backView.transform.SetParent(card.transform, false);
        RectTransform brt = _backView.GetComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
        brt.anchoredPosition = PrintCentre;
        brt.sizeDelta = PrintSize;
        MakeSlicedImage(_backView.transform, "BackShadow", new Vector2(7f, -10f), PrintSize + new Vector2(60f, 60f),
            shadowSprite, new Color(0f, 0f, 0f, 0.64f));
        Image backPaper = MakeImage(_backView.transform, "BackPaper", Vector2.zero, PrintSize, Color.white);
        backPaper.sprite = _skin.Get(PuzzleSkin.Kind.PhotoBackPaper);
        backPaper.type = Image.Type.Simple;
        backPaper.raycastTarget = true;
        _backNoteLabel = MakeTxt(_backView.transform, "BackNote", font, 26f, Vector2.zero, new Vector2(580f, 320f), new Color(0.14f, 0.11f, 0.08f));
        _backNoteLabel.text = Loc.T("#ui.photo_back_text");
        _backView.SetActive(false);

        // Flip & Close buttons
        GameObject flipGo = MakeBtn(card.transform, "Flip", Loc.T("#ui.photo_flip"), font, btnSprite, FlipBtnTint, new Vector2(-115f, -304f), new Vector2(240f, 50f), FlipPhoto, out _flipLabel);
        _flipButton = flipGo.GetComponent<Button>();
        MakeBtn(card.transform, "Close", Loc.T("#ui.close"), font, btnSprite, CloseBtnTint, new Vector2(145f, -304f), new Vector2(160f, 50f), Close, out _closeLabel);

        _panel.SetActive(false);
    }

    /// <summary>The torn pieces (below the clickable quadrants) and the glow that plays once all are fitted.</summary>
    private void BuildPrint(Transform card)
    {
        Sprite shadowSprite = _skin.Get(PuzzleSkin.Kind.SoftShadow);
        Sprite matSprite = _skin.Get(PuzzleSkin.Kind.AgedPaperMat);

        // Soft drop shadow and slightly aged photographic paper border/mount on the wooden table
        MakeSlicedImage(card, "PrintMatShadow", PrintCentre + new Vector2(5f, -7f), PrintSize + new Vector2(74f, 74f),
            shadowSprite, new Color(0f, 0f, 0f, 0.56f));
        MakeSlicedImage(card, "PrintMat", PrintCentre, PrintSize + new Vector2(38f, 38f), matSprite, Color.white);

        bool anyArt = HasPieceArt(0) || HasPieceArt(1) || HasPieceArt(2) || HasPieceArt(3);
        if (anyArt)
        {
            GameObject layer = new GameObject("Pieces", typeof(RectTransform));
            layer.transform.SetParent(card, false);
            RectTransform lrt = layer.GetComponent<RectTransform>();
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.anchoredPosition = Vector2.zero;
            lrt.sizeDelta = Vector2.zero;

            for (int i = 0; i < 4; i++)
            {
                if (!HasPieceArt(i)) continue;
                Vector2 pieceSize = Vector2.Scale(_pieceRects[i].size, PrintSize);

                GameObject group = new GameObject("PieceGroup_" + i, typeof(RectTransform));
                group.transform.SetParent(layer.transform, false);
                RectTransform grt = group.GetComponent<RectTransform>();
                grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0.5f);
                grt.anchoredPosition = PieceHome(i);
                grt.sizeDelta = pieceSize;
                _pieceRoots[i] = grt;

                // Three-layer soft shadow: broad ambient drop + scaled torn penumbra + tight contact silhouette
                _pieceSoftShadows[i] = MakeSlicedImage(group.transform, "SoftDrop", Vector2.zero, pieceSize * 0.88f,
                    shadowSprite, new Color(0.02f, 0.015f, 0.01f, 0.24f));
                _piecePenumbras[i] = MakeRawLayer(group.transform, "Penumbra", _pieces[i], pieceSize * 1.035f,
                    new Color(0.015f, 0.010f, 0.008f, 0.20f));
                _pieceContacts[i] = MakeRawLayer(group.transform, "Contact", _pieces[i], pieceSize * 1.008f,
                    new Color(0.010f, 0.008f, 0.006f, 0.30f));

                _pieceImages[i] = MakeRawLayer(group.transform, "Piece_" + i, _pieces[i], pieceSize, Color.white);
            }
        }

        _pulse = MakeImage(card, "Pulse", PrintCentre, PrintSize, new Color(1f, 0.95f, 0.82f, 0f));
        _pulse.gameObject.SetActive(false);
    }

    private static RawImage MakeRawLayer(Transform parent, string name, Texture2D tex, Vector2 sz, Color col)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = sz;
        RawImage raw = go.GetComponent<RawImage>();
        raw.texture = tex;
        raw.color = col;
        raw.raycastTarget = false;
        return raw;
    }

    private static Image MakeSlicedImage(Transform parent, string name, Vector2 pos, Vector2 sz, Sprite sprite, Color col)
    {
        Image image = MakeImage(parent, name, pos, sz, col);
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        return image;
    }

    private static Image MakeImage(Transform parent, string name, Vector2 pos, Vector2 sz, Color col)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = sz;
        Image image = go.GetComponent<Image>();
        image.color = col;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>Four thin bars around a slot: the pad and keyboard cursor over a textured piece.</summary>
    private static GameObject MakeFrame(Transform slot)
    {
        GameObject frame = new GameObject("Select", typeof(RectTransform));
        frame.transform.SetParent(slot, false);
        RectTransform rt = frame.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        MakeBar(rt, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, 4f));
        MakeBar(rt, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f));
        MakeBar(rt, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(4f, 0f));
        MakeBar(rt, new Vector2(1f, 0f), Vector2.one, new Vector2(1f, 0.5f), new Vector2(4f, 0f));
        frame.SetActive(false);
        return frame;
    }

    private static void MakeBar(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sz)
    {
        Image bar = MakeImage(parent, "Bar", Vector2.zero, sz, SelectedEdge);
        RectTransform rt = bar.rectTransform;
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = pivot;
        rt.anchoredPosition = Vector2.zero; rt.sizeDelta = sz;
    }

    private static TMP_Text MakeTxt(Transform parent, string name, TMP_FontAsset font, float size, Vector2 pos, Vector2 sz, Color col)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = sz;
        TMP_Text t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size; t.alignment = TextAlignmentOptions.Center; t.color = col;
        t.textWrappingMode = TextWrappingModes.Normal; t.raycastTarget = false;
        return t;
    }

    private static GameObject MakeBtn(Transform parent, string id, string label, TMP_FontAsset font, Sprite sprite, Color bg, Vector2 pos, Vector2 sz, UnityEngine.Events.UnityAction onClick, out TMP_Text textOut)
    {
        GameObject go = new GameObject("Btn_" + id, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = sz;
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.color = bg;
        Button btn = go.GetComponent<Button>();
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.AddListener(() => { onClick?.Invoke(); if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); });
        textOut = MakeTxt(go.transform, "Text", font, 21f, Vector2.zero, sz, new Color(0.96f, 0.90f, 0.78f));
        textOut.text = label;
        return go;
    }
}
