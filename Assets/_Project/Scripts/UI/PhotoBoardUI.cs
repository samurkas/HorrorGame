using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// Tactile 4-Piece Torn Photograph Assembly Board placed on the kitchen table.
/// Displays discovered pieces (photo_p1..photo_p4), lets the player click pieces to fit them
/// into the 2x2 frame, and flips the assembled photo over to reveal Hüsrev's handwritten 1985 secret!
/// </summary>
public class PhotoBoardUI : MonoBehaviour, IInteractable
{
    private const string LockOwner = "photo_board";
    private static readonly Color SlotEdge = new Color(0.45f, 0.36f, 0.24f, 0.7f);
    private static readonly Color SelectedEdge = new Color(0.95f, 0.84f, 0.60f, 1f);

    private PlayerInputReader _input;
    private HudMessages _hud;

    private GameObject _panel;
    private readonly Image[] _slotImages = new Image[4];
    private readonly TMP_Text[] _slotLabels = new TMP_Text[4];
    private readonly Outline[] _slotOutlines = new Outline[4];
    private readonly bool[] _placed = new bool[4];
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
    private int _selectedSlot;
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
        int col = _selectedSlot % 2;
        int row = _selectedSlot / 2;
        if (dir.x != 0) col = (col + (dir.x > 0 ? 1 : 1)) % 2;
        if (dir.y != 0) row = (row + 1) % 2;
        _selectedSlot = row * 2 + col;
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
        AudioRouting.PlayOneShotAt(ProceduralAudio.PaperTurn(), transform.position, AudioRouting.Bus.Sfx, 0.8f);
        RefreshSlots();
        if (_hud != null && _placed[0] && _placed[1] && _placed[2] && _placed[3])
            _hud.ShowSystemMessage("#sys.photo_assembled", 4.5f, true);
    }

    private void FlipPhoto()
    {
        if (_backView == null) return;
        bool show = !_backView.activeSelf;
        _backView.SetActive(show);
        AudioRouting.PlayOneShotAt(ProceduralAudio.PaperTurn(), transform.position, AudioRouting.Bus.Sfx, 0.9f);
        if (show)
        {
            GameFlags.Set("photo_complete");
            GameFlags.Set("clue_from");
        }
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

            if (_slotImages[i] != null)
            {
                _slotImages[i].color = _placed[i]
                    ? new Color(0.68f, 0.62f, 0.50f, 1f)
                    : (has ? new Color(0.28f, 0.24f, 0.18f, 0.96f) : new Color(0.08f, 0.08f, 0.09f, 0.88f));
            }
            if (_slotLabels[i] != null)
            {
                _slotLabels[i].text = _placed[i]
                    ? captions[i]
                    : (has ? Loc.T("#ui.photo_click_place") + "\n(" + (i + 1) + ")" : "??? (" + (i + 1) + "/4)");
                _slotLabels[i].color = _placed[i] ? new Color(0.10f, 0.08f, 0.06f) : new Color(0.86f, 0.80f, 0.68f, 0.82f);
            }
        }

        for (int i = 0; i < 4; i++)
        {
            if (_slotOutlines[i] == null) continue;
            bool selected = _showSelection && placedCount < 4 && i == _selectedSlot;
            _slotOutlines[i].effectColor = selected ? SelectedEdge : SlotEdge;
            _slotOutlines[i].effectDistance = selected ? new Vector2(5f, -5f) : new Vector2(1f, -1f);
        }

        if (_statusLabel != null)
            _statusLabel.text = string.Format(Loc.T("#ui.photo_progress"), foundCount, placedCount);
        if (_flipButton != null)
            _flipButton.gameObject.SetActive(placedCount == 4);
    }

    private void EnsureUi()
    {
        if (_panel != null) return;
        GameObject hud = GameObject.Find("HUD");
        if (hud == null) return;
        TMP_FontAsset font = hud.GetComponentInChildren<TMP_Text>(true)?.font;

        _panel = new GameObject("PhotoBoardPanel", typeof(RectTransform), typeof(Image));
        _panel.transform.SetParent(hud.transform, false);
        Transform subBg = hud.transform.Find("SubtitleBg");
        Transform fade = hud.transform.Find("Fade");
        if (subBg != null) _panel.transform.SetSiblingIndex(subBg.GetSiblingIndex());
        else if (fade != null) _panel.transform.SetSiblingIndex(fade.GetSiblingIndex());
        RectTransform prt = _panel.GetComponent<RectTransform>();
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
        _panel.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.025f, 0.90f);

        GameObject card = new GameObject("Board", typeof(RectTransform), typeof(Image), typeof(Outline));
        card.transform.SetParent(_panel.transform, false);
        RectTransform crt = card.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(780f, 680f);
        card.GetComponent<Image>().color = new Color(0.11f, 0.09f, 0.07f, 0.98f);
        card.GetComponent<Outline>().effectColor = new Color(0.56f, 0.44f, 0.28f, 0.72f);

        _titleLabel = MakeTxt(card.transform, "Title", font, 32f, new Vector2(0f, 290f), new Vector2(700f, 48f), new Color(0.95f, 0.84f, 0.60f));
        _titleLabel.text = Loc.T("#ui.photo_board_title");
        _statusLabel = MakeTxt(card.transform, "Status", font, 20f, new Vector2(0f, 242f), new Vector2(700f, 38f), new Color(0.84f, 0.80f, 0.72f));

        // 2x2 Torn Photograph Quadrants
        Vector2[] pos = { new Vector2(-150f, 88f), new Vector2(150f, 88f), new Vector2(-150f, -88f), new Vector2(150f, -88f) };
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            GameObject slot = new GameObject("Slot_" + i, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            slot.transform.SetParent(card.transform, false);
            RectTransform srt = slot.GetComponent<RectTransform>();
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.anchoredPosition = pos[i];
            srt.sizeDelta = new Vector2(284f, 162f);
            _slotImages[i] = slot.GetComponent<Image>();
            _slotOutlines[i] = slot.GetComponent<Outline>();
            _slotOutlines[i].effectColor = SlotEdge;
            Button sb = slot.GetComponent<Button>();
            sb.navigation = new Navigation { mode = Navigation.Mode.None };
            sb.onClick.AddListener(() => { _selectedSlot = idx; _showSelection = false; RefreshSlots(); ClickSlot(idx); if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); });
            _slotLabels[i] = MakeTxt(slot.transform, "Lbl", font, 20f, Vector2.zero, new Vector2(256f, 140f), Color.white);
        }

        // Flipped back-of-photo overlay revealing the handwritten 1985 pencil secret
        _backView = new GameObject("PhotoBack", typeof(RectTransform), typeof(Image), typeof(Outline));
        _backView.transform.SetParent(card.transform, false);
        RectTransform brt = _backView.GetComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
        brt.anchoredPosition = Vector2.zero;
        brt.sizeDelta = new Vector2(596f, 348f);
        _backView.GetComponent<Image>().color = new Color(0.82f, 0.78f, 0.68f, 0.99f);
        _backView.GetComponent<Outline>().effectColor = new Color(0.32f, 0.24f, 0.16f, 1f);
        _backNoteLabel = MakeTxt(_backView.transform, "BackNote", font, 26f, Vector2.zero, new Vector2(520f, 290f), new Color(0.12f, 0.10f, 0.08f));
        _backNoteLabel.text = Loc.T("#ui.photo_back_text");
        _backView.SetActive(false);

        // Flip & Close buttons
        GameObject flipGo = MakeBtn(card.transform, "Flip", Loc.T("#ui.photo_flip"), font, new Vector2(-115f, -268f), new Vector2(240f, 50f), FlipPhoto, out _flipLabel);
        _flipButton = flipGo.GetComponent<Button>();
        MakeBtn(card.transform, "Close", Loc.T("#ui.close"), font, new Vector2(145f, -268f), new Vector2(160f, 50f), Close, out _closeLabel);

        _panel.SetActive(false);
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

    private static GameObject MakeBtn(Transform parent, string id, string label, TMP_FontAsset font, Vector2 pos, Vector2 sz, UnityEngine.Events.UnityAction onClick, out TMP_Text textOut)
    {
        GameObject go = new GameObject("Btn_" + id, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = sz;
        go.GetComponent<Image>().color = new Color(0.24f, 0.18f, 0.12f, 0.96f);
        Button btn = go.GetComponent<Button>();
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.AddListener(() => { onClick?.Invoke(); if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); });
        textOut = MakeTxt(go.transform, "Text", font, 21f, Vector2.zero, sz, new Color(0.96f, 0.90f, 0.78f));
        textOut.text = label;
        return go;
    }
}
