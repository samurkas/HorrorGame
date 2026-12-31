using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Checks the rules that are easy to break without noticing: when a catch is forgiven, what a retry undoes, the way
/// back to the last act, and the player's own keys. Works on a save file of its own and puts the keys back.
/// Zemheri/Debug/Self Test Rules (not in Play mode).
/// </summary>
public static class RulesSelfTest
{
    private static readonly StringBuilder Report = new StringBuilder();
    private static int _failed;

    [MenuItem("Zemheri/Debug/Self Test Rules")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[RulesSelfTest] Leave Play mode first."); return; }
        Report.Clear();
        _failed = 0;
        string file = Path.Combine(Path.GetTempPath(), "zemheri_rules_test.json");
        if (File.Exists(file)) File.Delete(file);
        SaveSystem.UseTestFile(file);
        try { Saves(); }
        catch (Exception e) { Check("saves: " + e.Message, false); }
        finally
        {
            SaveSystem.FinishWriting();
            SaveSystem.UseTestFile(null);
            if (File.Exists(file)) File.Delete(file);
        }
        Keys();
        Music();
        string summary = "[RulesSelfTest] " + (_failed == 0 ? "PASS" : "FAIL " + _failed) + "\n" + Report;
        if (_failed == 0) Debug.Log(summary);
        else Debug.LogError(summary);
    }

    private static void Check(string what, bool ok)
    {
        if (!ok) _failed++;
        Report.AppendLine((ok ? "ok    " : "FAIL  ") + what);
    }

    private static void Saves()
    {
        Check("a fresh start has nothing to go back to", !SaveSystem.HasSave && !SaveSystem.CanReturnToLastAct);
        SaveSystem.SetFlag(IntroCinematicPlayer.SeenFlag);
        SaveSystem.SetFlag("test_before");
        SaveSystem.SetNightIndex(1);
        SaveSystem.SetStoveFuel(0.1f);
        SaveSystem.SnapshotNightStartFlags();
        SaveSystem.SetFlag(HuntDirector.CaughtFlag);
        SaveSystem.SetFlag("test_during");
        SaveSystem.RestoreNightStartFlags();
        Check("a retry undoes the act and forgives the catch",
            !SaveSystem.HasFlag(HuntDirector.CaughtFlag) && !SaveSystem.HasFlag("test_during") && SaveSystem.HasFlag("test_before"));
        Check("a retry without wood has a warm stove", Mathf.Abs(SaveSystem.StoveFuel(1f) - 0.6f) < 0.001f);

        SaveSystem.SetFlag(HuntDirector.CaughtFlag);
        SaveSystem.SetNightIndex(2);
        SaveSystem.SnapshotNightStartFlags();
        Check("a new act forgives one catch again", !SaveSystem.HasFlag(HuntDirector.CaughtFlag));

        SaveSystem.SetNightIndex(4);
        SaveSystem.SnapshotNightStartFlags();
        SaveSystem.NewGame();
        Check("after an ending the last act can be played again", !SaveSystem.HasSave && SaveSystem.CanReturnToLastAct);
        SaveSystem.ReturnToLastAct();
        Check("and it starts where the fifth act starts", SaveSystem.NightIndex == 4 && SaveSystem.HasFlag("test_before"));
    }

    private static void Keys()
    {
        List<string> before = new List<string>();
        for (int i = 0; i < KeyBindings.Count; i++) before.Add(KeyBindings.Path((GameKey)i));
        try
        {
            KeyBindings.ResetAll();
            Check("default keys", !KeyBindings.AnyChanged && KeyBindings.Path(GameKey.Use) == "<Keyboard>/e");
            KeyBindings.Set(GameKey.Use, "<Keyboard>/f");
            Check("a key that is taken is swapped",
                KeyBindings.Path(GameKey.Use) == "<Keyboard>/f" && KeyBindings.Path(GameKey.Torch) == "<Keyboard>/e");
            Check("texts name the new key", KeyBindings.FillIn("[{use}] [{torch}] {0}") == "[F] [E] {0}");
            HashSet<string> used = new HashSet<string>();
            bool unique = true;
            for (int i = 0; i < KeyBindings.Count; i++) unique &= used.Add(KeyBindings.Path((GameKey)i));
            Check("no key does two things", unique);
        }
        finally
        {
            KeyBindings.ResetAll();
            for (int i = 0; i < before.Count; i++) KeyBindings.Set((GameKey)i, before[i]);
        }
    }

    private static void Music()
    {
        foreach (MusicScore.Piece piece in Enum.GetValues(typeof(MusicScore.Piece)))
        {
            float[] samples = MusicScore.Render(piece);
            float peak = 0f;
            bool broken = false;
            foreach (float s in samples) { broken |= float.IsNaN(s); peak = Mathf.Max(peak, Mathf.Abs(s)); }
            Check("music " + piece, !broken && peak > 0.3f && peak < 0.7f);
        }
    }
}
