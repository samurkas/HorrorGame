using System;
using TMPro;
using UnityEngine;

/// <summary>What a readable thing is made of. None: not paper, the player only looks at it.</summary>
public enum NoteSheet { None, Notebook, Letter, Slip, Torn, Form, Calendar, Bark, Card, Cassette, Picture }

/// <summary>Whose hand a page is written in.</summary>
public enum NoteHand { Husrev, Mother, Gulsum, CombMaker, Typed }

/// <summary>
/// The looks NoteReaderUI chooses from: the art and the writing space of every kind of sheet, and a font and an ink for
/// every hand. Filled in by NoteStyleBuilder.
/// </summary>
public class NoteStyles : ScriptableObject
{
    [Serializable]
    public class Sheet
    {
        public NoteSheet Kind;
        public Texture2D Art;
        [Tooltip("Height on screen, in units of the 1920 x 1080 canvas; the width follows the art.")]
        public float Height = 900f;
        [Tooltip("Left, top, right and bottom margin as parts of the sheet.")]
        public Vector4 Margins = new Vector4(0.09f, 0.07f, 0.08f, 0.06f);
        public bool Ruled;
        public float Tilt;
        public float LargestSize = 42f;
    }

    [Serializable]
    public class Hand
    {
        public NoteHand Who;
        public TMP_FontAsset Font;
        public Color Ink = Color.black;
        [Tooltip("Letters of some hands are smaller than their size says.")]
        public float Scale = 1f;
    }

    [SerializeField] private Sheet[] _sheets = Array.Empty<Sheet>();
    [SerializeField] private Hand[] _hands = Array.Empty<Hand>();
    [SerializeField] private Texture2D _scratch;

    public Texture2D Scratch => _scratch;

    public Sheet Of(NoteSheet kind)
    {
        foreach (Sheet s in _sheets) if (s.Kind == kind) return s;
        return null;
    }

    public Hand Of(NoteHand who)
    {
        foreach (Hand h in _hands) if (h.Who == who) return h;
        return _hands.Length > 0 ? _hands[0] : null;
    }
}
