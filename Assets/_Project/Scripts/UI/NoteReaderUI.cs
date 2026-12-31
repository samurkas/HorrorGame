using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Whatever the player reads, held up to the eyes: on the left the paper itself in its owner's handwriting, on the right
/// what Deniz sees (title and narration). Things that are not paper stay where they are and only get the words.
/// One press sets every hand in plain print. Page texts mark their own lines: "> " is narration, "~ " a second hand,
/// "[scratch]" a place where the writing has been scraped off.
/// </summary>
public class NoteReaderUI : MonoBehaviour
{
    private const string LockOwner = "note_reader";
    private const string ScratchToken = "[scratch]";
    private const float PaperX = -290f, PaperY = 52f;          // the paper's middle, from the middle of the screen
    private const float ColumnX = 215f, ColumnWidth = 560f;    // the words beside it
    private const float SmallestSize = 24f;
    private const float Pitch = 1.24f;                         // line height, in letter sizes
    private const float SlideSeconds = 0.24f;

    private static readonly Color PaperTone = new Color(0.90f, 0.87f, 0.81f);
    private static readonly Color RuleTone = new Color(0.30f, 0.38f, 0.56f, 0.24f);

    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _body;
    [SerializeField] private TMP_Text _closeHint;
    [SerializeField] private NoteStyles _styles;

    private Image _dim;
    private RectTransform _page;
    private CanvasGroup _pageGroup;
    private CanvasGroup _columnGroup;
    private RawImage _paper;
    private RawImage _back;        // the other side of a photograph, when something is written on it
    private RawImage _mark;
    private RawImage _scratch;
    private RuledLines _rules;
    private TMP_Text _second;
    private TMP_Text _told;
    private TMP_Text _plainHint;
    private TMP_FontAsset _print;
    private NoteData _note;
    private HandsRig _hands;
    private Coroutine _slide;
    private bool _open;
    private int _openedFrame;
    private bool _restorePending;

    public bool IsOpen => _open;

    /// <summary>All the words now on screen, in reading order.</summary>
    public string ShownText => _open ? _title.text + "\n" + _body.text + "\n" + _second.text + "\n" + _told.text : string.Empty;

    /// <summary>The letter size the writing was fitted to (the page tests look at it).</summary>
    public float FittedSize { get; private set; }

    /// <summary>The words do not fit, even at the smallest size.</summary>
    public bool CutOff { get; private set; }

    private void Awake()
    {
        _hands = FindAnyObjectByType<HandsRig>();
        BuildPage();
        if (_panel != null) _panel.SetActive(false);
    }

    private void OnEnable()
    {
        if (_input == null) return;
        _input.InteractPressed += TryClose;
        _input.UiReplayPressed += TogglePrint;
        _input.DeviceChanged += OnDeviceChanged;
    }

    private void OnDisable()
    {
        if (_input == null) return;
        _input.InteractPressed -= TryClose;
        _input.UiReplayPressed -= TogglePrint;
        _input.DeviceChanged -= OnDeviceChanged;
        if (_open || _restorePending) { _open = false; _restorePending = false; _input.PopLock(LockOwner); }
        if (_hands != null) _hands.Lowered = false;
    }

    private void LateUpdate()
    {
        if (!_restorePending) return;
        _restorePending = false;
        if (_input != null) _input.PopLock(LockOwner);
    }

    /// <summary>
    /// Scrolls with either gamepad stick or the d-pad. Where those already move between buttons, pass
    /// <paramref name="rightStickOnly"/>.
    /// </summary>
    public static void ScrollWithPad(ScrollRect scroll, bool rightStickOnly = false)
    {
        Gamepad pad = Gamepad.current;
        if (pad == null || scroll == null || scroll.content == null || scroll.viewport == null) return;
        float y = pad.rightStick.y.ReadValue();
        if (!rightStickOnly)
        {
            float left = pad.leftStick.y.ReadValue();
            if (Mathf.Abs(left) > Mathf.Abs(y)) y = left;
            float dpad = pad.dpad.y.ReadValue();
            if (Mathf.Abs(dpad) > Mathf.Abs(y)) y = dpad;
        }
        if (Mathf.Abs(y) < 0.2f) return;

        float hidden = scroll.content.rect.height - scroll.viewport.rect.height;
        if (hidden <= 0f) return;
        float step = y * 700f * Mathf.Min(Time.unscaledDeltaTime, 0.05f) / hidden;
        scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + step);
    }

    // ---------------------------------------------------------------- opening and closing

    public void Show(NoteData note)
    {
        if (note == null || _panel == null || _page == null) return;
        _note = note;
        _panel.SetActive(true);
        Lay(note);
        RefreshHints();
        _open = true;
        if (_hands != null) _hands.Lowered = true;
        _restorePending = false;
        _openedFrame = Time.frameCount;
        if (_input != null) _input.PushLock(LockOwner, TryClose);
        if (_slide != null) StopCoroutine(_slide);
        _slide = StartCoroutine(Slide());
    }

    public void TryClose()
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        _open = false;
        if (_hands != null) _hands.Lowered = false;
        FoleyBank.PlayInHands(Foley.PaperClose, 0.7f);
        if (_panel != null) _panel.SetActive(false);
        _restorePending = true;
    }

    public void ForceClose()
    {
        if (!_open && !_restorePending) return;
        _open = false;
        if (_hands != null) _hands.Lowered = false;
        _restorePending = false;
        if (_panel != null) _panel.SetActive(false);
        if (_input != null) _input.PopLock(LockOwner);
    }

    // The paper comes up into the light, a little crooked, and settles.
    private IEnumerator Slide()
    {
        Vector2 place = _page.anchoredPosition;
        float tilt = _page.localEulerAngles.z;
        bool still = GameSettings.ReducedMotion;
        for (float t = 0f; t < SlideSeconds; t += Time.unscaledDeltaTime)
        {
            float u = 1f - Mathf.Pow(1f - t / SlideSeconds, 3f);
            _pageGroup.alpha = u;
            _columnGroup.alpha = u * u;
            if (!still)
            {
                _page.anchoredPosition = place + Vector2.down * (54f * (1f - u));
                _page.localRotation = Quaternion.Euler(0f, 0f, tilt - 2.6f * (1f - u));
            }
            yield return null;
        }
        _page.anchoredPosition = place;
        _page.localRotation = Quaternion.Euler(0f, 0f, tilt);
        _pageGroup.alpha = _columnGroup.alpha = 1f;
        _slide = null;
    }

    private void TogglePrint()
    {
        if (!_open || !HasHand) return;
        GameSettings.PlainPages = !GameSettings.PlainPages;
        if (_slide != null) StopCoroutine(_slide);
        _slide = null;
        _pageGroup.alpha = _columnGroup.alpha = 1f;
        Lay(_note);
        RefreshHints();
    }

    private bool HasHand => !string.IsNullOrEmpty(_body.text) || !string.IsNullOrEmpty(_second.text);

    private void OnDeviceChanged(InputDeviceKind _)
    {
        if (_open) RefreshHints();
    }

    private void RefreshHints()
    {
        InputDeviceKind device = _input != null ? _input.ActiveDevice : InputDeviceKind.KeyboardMouse;
        bool keys = device == InputDeviceKind.KeyboardMouse, pad = device == InputDeviceKind.Gamepad;
        if (_closeHint != null) _closeHint.text = (keys ? "[E / ESC]  " : pad ? "[A / B]  " : string.Empty) + Loc.T("#ui.close");
        _plainHint.gameObject.SetActive(HasHand);
        _plainHint.text = (keys ? "[" + KeyBindings.Label(GameKey.Answer) + "]  " : pad ? "[X]  " : string.Empty) + Loc.T(GameSettings.PlainPages ? "#ui.page_hand" : "#ui.page_print");
    }

    // ---------------------------------------------------------------- laying a page out

    /// <summary>Takes a page text apart into what is on the paper, what a second hand added, and what is told about it.</summary>
    public static void Split(string text, out string written, out string second, out string told)
    {
        StringBuilder w = new StringBuilder(), s = new StringBuilder(), t = new StringBuilder();
        foreach (string line in (text ?? string.Empty).Replace("\r", string.Empty).Split('\n'))
        {
            if (line.StartsWith("> ")) t.Append(t.Length > 0 ? "\n\n" : string.Empty).Append(line, 2, line.Length - 2);
            else if (line.StartsWith("~ ")) s.Append(s.Length > 0 ? "\n" : string.Empty).Append(line, 2, line.Length - 2);
            else w.Append(line).Append('\n');
        }
        written = w.ToString().Trim('\n');
        while (written.Contains("\n\n\n")) written = written.Replace("\n\n\n", "\n\n");
        second = s.ToString();
        told = t.ToString();
    }

    private void Lay(NoteData note)
    {
        Split(Loc.T(note.Body), out string written, out string second, out string told);
        NoteStyles.Sheet sheet = _styles != null ? _styles.Of(note.Sheet) : null;
        bool pictured = note.Sheet == NoteSheet.Picture || note.Sheet == NoteSheet.Card;
        if (sheet == null && !(pictured && note.Picture != null) || note.Sheet == NoteSheet.Card)
        {
            // Nothing to write on: all of it is told.
            told = written.Length == 0 ? told : told.Length == 0 ? written : written + "\n\n" + told;
            written = second = string.Empty;
        }

        CutOff = false;
        FittedSize = 0f;
        _title.text = Loc.T(note.Title);
        _told.text = told;
        _back.gameObject.SetActive(false);
        _mark.gameObject.SetActive(false);
        _scratch.gameObject.SetActive(false);
        _rules.gameObject.SetActive(false);
        _body.text = _second.text = string.Empty;

        bool held = true;
        if (pictured && note.Picture != null) LayPicture(note, written);
        else if (sheet != null && sheet.Art != null) LayPaper(note, sheet, written, second);
        else held = false;
        _page.gameObject.SetActive(held);
        _dim.color = new Color(0f, 0f, 0f, held ? 0.82f : 0.66f);

        float top = 262f;
        Place(_title.rectTransform, top, 118f);
        Place(_told.rectTransform, top - 118f - 34f, 420f);
        if (_told.GetPreferredValues(told, ColumnWidth, 20000f).y > 420f) CutOff = true;
    }

    private static void Place(RectTransform rt, float top, float height)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(0f, top);
        rt.sizeDelta = new Vector2(ColumnWidth, height);
    }

    private void SetPage(float width, float height, float tilt)
    {
        _page.sizeDelta = new Vector2(width, height);
        _page.anchoredPosition = new Vector2(PaperX, PaperY);
        _page.localRotation = Quaternion.Euler(0f, 0f, tilt);
    }

    private void LayPaper(NoteData note, NoteStyles.Sheet sheet, string written, string second)
    {
        float height = sheet.Height, width = height * sheet.Art.width / sheet.Art.height;
        SetPage(width, height, sheet.Tilt);
        Show(_paper, sheet.Art, new Rect(0f, 0f, 1f, 1f), PaperTone);
        _paper.rectTransform.sizeDelta = new Vector2(width, height);

        Rect space = new Rect(sheet.Margins.x * width, sheet.Margins.y * height,
            (1f - sheet.Margins.x - sheet.Margins.z) * width, (1f - sheet.Margins.y - sheet.Margins.w) * height);
        if (note.Mark != null)
        {
            float w = space.width * 0.94f, h = w * note.Mark.height / note.Mark.width;
            Show(_mark, note.Mark, new Rect(0f, 0f, 1f, 1f), Color.white);
            TopLeft(_mark.rectTransform, space.x + space.width * 0.03f, space.y, w, h);
            space.yMin += h + 26f;
        }
        Write(_styles.Of(note.Hand), written, second, space, sheet.LargestSize, sheet.Ruled, height);
    }

    // A photograph, a drawing or a card. What is written on its back lies under it on a sheet of its own.
    private void LayPicture(NoteData note, string written)
    {
        Rect uv = note.PictureUv;
        if (Mathf.Approximately(uv.width, 0f) || Mathf.Approximately(uv.height, 0f)) uv = new Rect(0f, 0f, 1f, 1f);
        float aspect = Mathf.Abs(note.Picture.width * uv.width) / Mathf.Abs(note.Picture.height * uv.height);
        bool backed = written.Length > 0;
        float height = Mathf.Min(note.Sheet == NoteSheet.Card ? 700f : backed ? 540f : 640f, 820f / aspect), width = height * aspect;
        SetPage(width, height, note.Sheet == NoteSheet.Card ? -1.6f : 1.3f);
        if (backed) _page.anchoredPosition += Vector2.up * 118f;
        Show(_paper, note.Picture, uv, PaperTone);
        _paper.rectTransform.sizeDelta = new Vector2(width, height);
        if (!backed) return;

        NoteStyles.Sheet slip = _styles != null ? _styles.Of(NoteSheet.Slip) : null;
        if (slip == null || slip.Art == null) { _told.text += "\n\n" + written; return; }
        float w = Mathf.Min(width * 0.96f, 700f), h = 214f;
        Show(_back, slip.Art, new Rect(0.02f, 0.05f, 0.94f, 0.94f * h / w * slip.Art.width / slip.Art.height), PaperTone);
        TopLeft(_back.rectTransform, (width - w) * 0.5f + 26f, height - 34f, w, h);
        _back.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -3.1f);
        Write(_styles.Of(note.Hand), written, string.Empty, new Rect((width - w) * 0.5f + 78f, height + 6f, w - 104f, h - 62f), 38f, false, height + h);
        _body.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.8f);
    }

    private static void Show(RawImage image, Texture texture, Rect uv, Color tone)
    {
        image.texture = texture;
        image.uvRect = uv;
        image.color = tone;
        image.gameObject.SetActive(true);
    }

    private static void TopLeft(RectTransform rt, float x, float y, float width, float height)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.localRotation = Quaternion.identity;
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(width, height);
    }

    // Both hands keep to one line height, so that a ruled sheet can be ruled right through them.
    private void Write(NoteStyles.Hand hand, string written, string second, Rect space, float largest, bool ruled, float sheetHeight)
    {
        bool print = GameSettings.PlainPages;
        NoteStyles.Hand other = _styles.Of(NoteHand.Husrev);
        written = Prepare(written);
        Dress(_body, hand, print);
        Dress(_second, other, print);
        float scale = print || hand == null ? 0.80f : hand.Scale, otherScale = (print || other == null ? 0.80f : other.Scale) * 0.94f;

        float size = largest;
        int lines = 0;
        for (; size >= SmallestSize; size -= 1f)
        {
            float pitch = Mathf.Round(size * Pitch);
            lines = Lines(_body, written, size * scale, pitch, space.width);
            int more = Lines(_second, second, size * otherScale, pitch, space.width);
            if ((lines + (more > 0 ? more + 1 : 0)) * pitch <= space.height) break;
        }
        CutOff |= size < SmallestSize;
        size = Mathf.Max(size, SmallestSize);
        FittedSize = size;

        float step = Mathf.Round(size * Pitch);
        TopLeft(_body.rectTransform, space.x, space.y, space.width, space.height);
        Set(_body, written, size * scale, step);
        float baseline = -space.y + (_body.textInfo.lineCount > 0 ? _body.textInfo.lineInfo[0].baseline : -size);

        if (second.Length > 0)
        {
            TopLeft(_second.rectTransform, space.x, 0f, space.width, space.height);
            Set(_second, second, size * otherScale, step);
            float own = _second.textInfo.lineCount > 0 ? _second.textInfo.lineInfo[0].baseline : -size;
            _second.rectTransform.anchoredPosition = new Vector2(space.x, baseline - (lines + 1) * step - own);
            if (!ruled) _second.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 1.4f);
        }

        if (ruled)
        {
            _rules.gameObject.SetActive(true);
            TopLeft(_rules.rectTransform, _page.sizeDelta.x * 0.035f, sheetHeight * 0.045f, _page.sizeDelta.x * 0.945f, sheetHeight * 0.925f);
            _rules.color = RuleTone;
            _rules.Rule(baseline + sheetHeight * 0.045f - step * 0.10f, step);
        }
        CoverScratch(space);
    }

    // The scraped-off words keep their place on the line; the knife's marks are laid over it.
    private static string Prepare(string written) =>
        written.Replace(ScratchToken, "<link=\"scratch\"><alpha=#00>xxxxxxxxxxxxxxxxxxxxxxxx<alpha=#FF></link>");

    private void CoverScratch(Rect space)
    {
        TMP_TextInfo info = _body.textInfo;
        if (info.linkCount == 0 || _styles.Scratch == null) return;
        TMP_LinkInfo link = info.linkInfo[0];
        TMP_CharacterInfo a = info.characterInfo[link.linkTextfirstCharacterIndex];
        TMP_CharacterInfo b = info.characterInfo[link.linkTextfirstCharacterIndex + link.linkTextLength - 1];
        float width = b.topRight.x - a.bottomLeft.x, height = _body.fontSize * 1.1f;
        Show(_scratch, _styles.Scratch, new Rect(0f, 0f, 1f, 1f), PaperTone);
        TopLeft(_scratch.rectTransform, space.x + a.bottomLeft.x - 14f, space.y - a.baseLine - height * 0.80f, width + 40f, height);
    }

    private void Dress(TMP_Text text, NoteStyles.Hand hand, bool print)
    {
        text.font = print || hand == null || hand.Font == null ? _print : hand.Font;
        text.color = hand != null ? hand.Ink : Color.black;
        text.rectTransform.localRotation = Quaternion.identity;
    }

    private static int Lines(TMP_Text text, string content, float size, float pitch, float width)
    {
        if (content.Length == 0) return 0;
        text.fontSize = size;
        return Mathf.RoundToInt(text.GetPreferredValues(Spaced(content, pitch), width, 20000f).y / pitch);
    }

    private static void Set(TMP_Text text, string content, float size, float pitch)
    {
        text.fontSize = size;
        text.text = content.Length > 0 ? Spaced(content, pitch) : string.Empty;
        text.ForceMeshUpdate(true);
    }

    private static string Spaced(string content, float pitch) =>
        "<line-height=" + pitch.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + ">" + content;

    // ---------------------------------------------------------------- building the panel once

    private void BuildPage()
    {
        if (_panel == null || _title == null || _body == null) return;
        _print = _body.font;
        _dim = _panel.GetComponent<Image>();

        RectTransform root = (RectTransform)_panel.transform;
        _page = Child("Page", root);
        _page.anchorMin = _page.anchorMax = _page.pivot = new Vector2(0.5f, 0.5f);
        _pageGroup = _page.gameObject.AddComponent<CanvasGroup>();
        _pageGroup.blocksRaycasts = false;
        _back = Picture("Back", _page);
        _paper = Picture("Paper", _page);
        _rules = Child("Rules", _page).gameObject.AddComponent<RuledLines>();
        _rules.raycastTarget = false;
        _mark = Picture("Mark", _page);
        _body.transform.SetParent(_page, false);
        Writing(_body);
        _second = Copy(_body, "Second", _page);
        _scratch = Picture("Scratch", _page);

        RectTransform column = Child("Column", root);
        column.anchorMin = column.anchorMax = new Vector2(0.5f, 0.5f);
        column.pivot = new Vector2(0f, 0.5f);
        column.anchoredPosition = new Vector2(ColumnX, PaperY);
        column.sizeDelta = new Vector2(ColumnWidth, 900f);
        _columnGroup = column.gameObject.AddComponent<CanvasGroup>();

        _title.transform.SetParent(column, false);
        _title.alignment = TextAlignmentOptions.BottomLeft;
        _title.textWrappingMode = TextWrappingModes.Normal;
        _title.enableAutoSizing = true;
        _title.fontSizeMin = 36f;
        _title.fontSizeMax = 62f;
        _title.lineSpacing = -22f;
        _title.color = new Color(0.95f, 0.86f, 0.66f);

        RectTransform line = Child("Line", column);
        line.anchorMin = line.anchorMax = new Vector2(0f, 0.5f);
        line.pivot = new Vector2(0f, 0.5f);
        line.anchoredPosition = new Vector2(0f, 262f - 118f - 14f);
        line.sizeDelta = new Vector2(ColumnWidth * 0.72f, 2f);
        Image rule = line.gameObject.AddComponent<Image>();
        rule.color = new Color(0.72f, 0.55f, 0.32f, 0.75f);
        rule.raycastTarget = false;

        _told = Copy(_body, "Told", column);
        _told.font = _print;
        _told.fontSize = 27f;
        _told.lineSpacing = 14f;
        _told.color = new Color(0.90f, 0.88f, 0.83f);

        _plainHint = Copy(_body, "PrintHint", column);
        Hint(_closeHint, column, -322f, TryClose);
        Hint(_plainHint, column, -366f, TogglePrint);
    }

    private void Hint(TMP_Text label, RectTransform column, float y, UnityEngine.Events.UnityAction pressed)
    {
        if (label == null) return;
        label.transform.SetParent(column, false);
        RectTransform rt = label.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(ColumnWidth, 40f);
        label.font = _print;
        label.fontSize = 24f;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.color = new Color(0.86f, 0.78f, 0.62f, 0.9f);
        label.raycastTarget = true;
        Button button = label.GetComponent<Button>();
        if (button == null) button = label.gameObject.AddComponent<Button>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(pressed);
    }

    private static void Writing(TMP_Text text)
    {
        text.alignment = TextAlignmentOptions.TopLeft;
        text.enableAutoSizing = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        text.lineSpacing = 0f;
        text.paragraphSpacing = 0f;
        text.richText = true;
        text.raycastTarget = false;
        text.margin = Vector4.zero;
    }

    private static RectTransform Child(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static RawImage Picture(string name, Transform parent)
    {
        RawImage image = Child(name, parent).gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        RectTransform rt = image.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        return image;
    }

    private static TMP_Text Copy(TMP_Text like, string name, Transform parent)
    {
        TextMeshProUGUI text = Child(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = like.font;
        Writing(text);
        return text;
    }
}
