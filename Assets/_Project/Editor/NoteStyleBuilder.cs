using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Gives every readable thing its sheet and its hand: imports the drawn sheets (Tools/gen_note_sheets.py), makes the
/// handwriting fonts, fills NoteStyles and writes the look into the NoteData assets. New pages only need a line in Looks.
/// </summary>
public static class NoteStyleBuilder
{
    private const string StylesPath = "Assets/_Project/ScriptableObjects/NoteStyles.asset";
    private const string SheetDir = "Assets/_Project/Textures/Sheets/";
    private const string PaperDir = "Assets/_Project/Textures/Papers/";
    private const string FontDir = "Assets/_Project/Fonts/";
    private const string SourceDir = "Assets/ThirdParty/GoogleFonts/";

    private struct Look
    {
        public NoteSheet Sheet;
        public NoteHand Hand;
        public string Picture;
        public string Mark;
    }

    private static Look On(NoteSheet sheet, NoteHand hand = NoteHand.Husrev, string mark = null) => new Look { Sheet = sheet, Hand = hand, Mark = mark };
    private static Look Photo(string picture) => new Look { Sheet = NoteSheet.Picture, Picture = picture };

    private static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>
    {
        { "Note_Journal_01", On(NoteSheet.Notebook) },
        { "Note_Journal_02", On(NoteSheet.Notebook) },
        { "Note_Journal_03", On(NoteSheet.Notebook) },
        { "Note_Confession", On(NoteSheet.Notebook) },
        { "Note_Ledger", On(NoteSheet.Notebook) },
        { "Note_TornPage_01", On(NoteSheet.Torn) },
        { "Note_TornPage_02", On(NoteSheet.Torn) },
        { "Note_TornPage_03", On(NoteSheet.Torn) },
        { "Note_TornPage_04", On(NoteSheet.Torn) },
        { "Note_Photo", Photo("Photograph") },
        { "Note_ChildDrawing", Photo("Drawing") },
        { "Note_PF1", Photo("Photo_Piece1") },
        { "Note_PF2", Photo("Photo_Piece2") },
        { "Note_PF3", Photo("Photo_Piece3") },
        { "Note_PF4", Photo("Photo_Piece4") },
        { "Note_Record", On(NoteSheet.Form, NoteHand.Typed) },
        { "Note_Doctor", On(NoteSheet.Form, NoteHand.Typed) },
        { "Note_MotherLetter", On(NoteSheet.Letter, NoteHand.Mother) },
        { "Note_Envelope", On(NoteSheet.Letter, NoteHand.Gulsum) },
        { "Note_MirrorSecret", On(NoteSheet.Letter) },
        { "Note_BehindMirror", On(NoteSheet.Letter) },
        { "Note_LastWill", On(NoteSheet.Letter) },
        { "Note_Scratches", On(NoteSheet.Letter, NoteHand.Husrev, "Mark_Tally") },
        { "Note_GraveMap", On(NoteSheet.Letter, NoteHand.Husrev, "Mark_Map") },
        { "Note_CombReceipt", On(NoteSheet.Slip, NoteHand.CombMaker) },
        { "Note_Hour", On(NoteSheet.Slip) },
        { "Note_Well", On(NoteSheet.Slip) },
        { "Note_WellKey", On(NoteSheet.Slip) },
        { "Note_RuleFive", On(NoteSheet.Slip) },
        { "Note_Calendar1985", On(NoteSheet.Calendar) },
        { "Note_WallMarks", On(NoteSheet.Bark) },
        { "Note_Tape1", On(NoteSheet.Cassette) },
        { "Note_Tape2", On(NoteSheet.Cassette) },
        { "Note_Tape3", On(NoteSheet.Cassette) },
        { "Note_Tape4", On(NoteSheet.Cassette) },
        { "Note_Tape5", On(NoteSheet.Cassette) },
        // Not paper: the player only looks at them.
        { "Note_PantryJars", On(NoteSheet.None) },
        { "Note_YusufNameTag", On(NoteSheet.None) },
        { "Note_YusufCoat", On(NoteSheet.None) },
        { "Note_EmptyGrave", On(NoteSheet.None) },
        { "Note_AtticCombs", On(NoteSheet.None) },
    };

    [MenuItem("Zemheri/Build/Page Styles")]
    public static void Rebuild()
    {
        NoteStyles styles = Build();
        DressNotes();
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Page styles built: " + (styles != null) + ".");
    }

    /// <summary>The styles asset, made or brought up to date.</summary>
    public static NoteStyles Build()
    {
        NoteStyles styles = AssetDatabase.LoadAssetAtPath<NoteStyles>(StylesPath);
        if (styles == null)
        {
            styles = ScriptableObject.CreateInstance<NoteStyles>();
            AssetDatabase.CreateAsset(styles, StylesPath);
        }

        SerializedObject so = new SerializedObject(styles);
        SerializedProperty sheets = so.FindProperty("_sheets");
        sheets.arraySize = 0;
        AddSheet(sheets, NoteSheet.Notebook, Sheet("Sheet_Notebook"), 912f, new Vector4(0.150f, 0.062f, 0.050f, 0.045f), true, -0.8f, 38f);
        AddSheet(sheets, NoteSheet.Letter, Sheet("Sheet_Letter"), 912f, new Vector4(0.095f, 0.072f, 0.080f, 0.055f), false, 0.9f, 44f);
        AddSheet(sheets, NoteSheet.Slip, Sheet("Sheet_Slip"), 440f, new Vector4(0.070f, 0.110f, 0.065f, 0.090f), false, -1.3f, 44f);
        AddSheet(sheets, NoteSheet.Torn, Sheet("Sheet_Torn"), 660f, new Vector4(0.090f, 0.110f, 0.080f, 0.190f), false, 1.2f, 48f);
        AddSheet(sheets, NoteSheet.Form, Sheet("Sheet_Form"), 912f, new Vector4(0.125f, 0.160f, 0.115f, 0.170f), false, 0.5f, 38f);
        AddSheet(sheets, NoteSheet.Calendar, Sheet("Sheet_Calendar"), 912f, new Vector4(0.110f, 0.700f, 0.100f, 0.035f), false, -1.1f, 42f);
        AddSheet(sheets, NoteSheet.Bark, Sheet("Sheet_Bark"), 470f, new Vector4(0.085f, 0.140f, 0.085f, 0.120f), false, 1.0f, 44f);
        AddSheet(sheets, NoteSheet.Cassette, Sheet("Cassette", PaperDir), 440f, new Vector4(0.115f, 0.150f, 0.110f, 0.630f), false, -1.5f, 42f);

        SerializedProperty hands = so.FindProperty("_hands");
        hands.arraySize = 0;
        AddHand(hands, NoteHand.Husrev, Hand("Zemheri_Hand_Husrev_SDF", "MarckScript/MarckScript-Regular.ttf"), new Color(0.09f, 0.09f, 0.17f, 0.94f), 1.02f);
        AddHand(hands, NoteHand.Mother, Hand("Zemheri_Hand_Mother_SDF", "Caveat/Caveat-Variable.ttf"), new Color(0.09f, 0.15f, 0.42f, 0.94f), 1.10f);
        AddHand(hands, NoteHand.Gulsum, Hand("Zemheri_Hand_Gulsum_SDF", "BadScript/BadScript-Regular.ttf"), new Color(0.20f, 0.17f, 0.17f, 0.90f), 0.96f);
        AddHand(hands, NoteHand.CombMaker, Hand("Zemheri_Hand_CombMaker_SDF", "Kalam/Kalam-Regular.ttf"), new Color(0.16f, 0.10f, 0.07f, 0.93f), 0.90f);
        AddHand(hands, NoteHand.Typed, Hand("Zemheri_Hand_Typed_SDF", "CourierPrime/CourierPrime-Regular.ttf"), new Color(0.11f, 0.11f, 0.13f, 0.90f), 0.86f);
        so.FindProperty("_scratch").objectReferenceValue = Sheet("Mark_Scratch");
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(styles);
        return styles;
    }

    /// <summary>Writes sheet, hand, mark and picture into every NoteData there is.</summary>
    public static void DressNotes()
    {
        List<string> unknown = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:NoteData"))
        {
            NoteData note = AssetDatabase.LoadAssetAtPath<NoteData>(AssetDatabase.GUIDToAssetPath(guid));
            Look look;
            if (note.name.StartsWith("Card_")) look = new Look { Sheet = NoteSheet.Card, Picture = CardArt(note.name.Substring(5)) };
            else if (!Looks.TryGetValue(note.name, out look)) { unknown.Add(note.name); continue; }

            SerializedObject so = new SerializedObject(note);
            so.FindProperty("_sheet").enumValueIndex = (int)look.Sheet;
            so.FindProperty("_hand").enumValueIndex = (int)look.Hand;
            so.FindProperty("_mark").objectReferenceValue = look.Mark != null ? Sheet(look.Mark) : null;
            so.FindProperty("_picture").objectReferenceValue = look.Picture != null ? Sheet(look.Picture, PaperDir) : null;
            so.FindProperty("_pictureUv").rectValue = new Rect(0f, 0f, 1f, 1f);
            if (so.ApplyModifiedPropertiesWithoutUndo()) EditorUtility.SetDirty(note);
        }
        if (unknown.Count > 0) Debug.LogWarning("[Zemheri] Pages without a look (add them to NoteStyleBuilder.Looks): " + string.Join(", ", unknown));
    }

    private static string CardArt(string id)
    {
        foreach (object[] card in MysteryBuilder.CardTable())
            if ((string)card[0] == id) return new[] { "Card_Person", "Card_Belief", "Card_Item" }[(int)card[5]];
        return "Card_Belief";
    }

    private static void AddSheet(SerializedProperty list, NoteSheet kind, Texture2D art, float height, Vector4 margins, bool ruled, float tilt, float largest)
    {
        SerializedProperty s = list.GetArrayElementAtIndex(list.arraySize++);
        s.FindPropertyRelative("Kind").enumValueIndex = (int)kind;
        s.FindPropertyRelative("Art").objectReferenceValue = art;
        s.FindPropertyRelative("Height").floatValue = height;
        s.FindPropertyRelative("Margins").vector4Value = margins;
        s.FindPropertyRelative("Ruled").boolValue = ruled;
        s.FindPropertyRelative("Tilt").floatValue = tilt;
        s.FindPropertyRelative("LargestSize").floatValue = largest;
    }

    private static void AddHand(SerializedProperty list, NoteHand who, TMP_FontAsset font, Color ink, float scale)
    {
        SerializedProperty h = list.GetArrayElementAtIndex(list.arraySize++);
        h.FindPropertyRelative("Who").enumValueIndex = (int)who;
        h.FindPropertyRelative("Font").objectReferenceValue = font;
        h.FindPropertyRelative("Ink").colorValue = ink;
        h.FindPropertyRelative("Scale").floatValue = scale;
    }

    private static Texture2D Sheet(string name, string dir = SheetDir)
    {
        string path = dir + name + ".png";
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("[Zemheri] Missing page art: " + path);
            return null;
        }
        // The props in the rooms share the art in Papers and have their own settings: only the sheets are ours to set.
        if (dir == SheetDir && (!importer.alphaIsTransparency || importer.npotScale != TextureImporterNPOTScale.None || importer.wrapMode != TextureWrapMode.Clamp))
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------------------------------------------------------------- fonts

    /// <summary>Everything the pages can contain in either language.</summary>
    private static string Letters()
    {
        StringBuilder all = new StringBuilder();
        for (char c = ' '; c <= '~'; c++) all.Append(c);
        all.Append("çğıöşüÇĞİÖŞÜâîûÂÎÛé‘’“”–—…•·×°");
        return all.ToString();
    }

    // A fixed atlas with just these letters: small, and nothing is written back into the asset while playing.
    private static TMP_FontAsset Hand(string name, string source)
    {
        string path = FontDir + name + ".asset", letters = Letters();
        TMP_FontAsset made = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (made != null && made.atlasTexture != null && letters.Count(c => made.HasCharacter(c)) > letters.Length - 12) return made;

        Font font = AssetDatabase.LoadAssetAtPath<Font>(SourceDir + source);
        if (font == null) { Debug.LogWarning("[Zemheri] Missing font: " + SourceDir + source); return null; }
        foreach (int points in new[] { 96, 86, 76, 66, 56 })
        {
            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, points, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            asset.TryAddCharacters(letters, out string missing);
            // Letters the font does not have are no reason to shrink the rest.
            string absent = new string((missing ?? string.Empty).Where(c => font.HasCharacter(c)).ToArray());
            if (absent.Length > 0 && points > 56) { Object.DestroyImmediate(asset); continue; }
            if (!string.IsNullOrEmpty(missing)) Debug.Log("[Zemheri] " + name + " has no " + missing);

            asset.name = name;
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            if (made != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(asset, path);
            asset.material.name = name + " Material";
            asset.atlasTexture.name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log("[Zemheri] " + name + ": " + asset.characterTable.Count + " letters at " + points + " points.");
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        }
        return null;
    }
}
