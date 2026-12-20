using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// Play-mode self test for the hold/toggle crouch and sprint options. Drives a throw-away
/// <see cref="PlayerInputReader"/> with a virtual keyboard, one step per rendered frame, and logs a
/// PASS/FAIL line per step plus a summary. Start it while Play mode is already running:
/// Zemheri/Debug/Self Test Toggle Input.
/// </summary>
public static class InputToggleSelfTest
{
    private const string AssetPath = "Assets/_Project/Input/Zemheri_Input.inputactions";

    private static readonly List<string> Lines = new List<string>();
    private static int _step;
    private static int _lastFrame = -1;
    private static GameObject _go;
    private static PlayerInputReader _reader;
    private static Keyboard _kb;
    private static bool _running;
    private static bool _oldCrouch, _oldSprint;

    public static string LastResult { get; private set; } = "not run";

    [MenuItem("Zemheri/Debug/Self Test Toggle Input")]
    public static void Run()
    {
        if (!EditorApplication.isPlaying) { Debug.LogWarning("[ToggleSelfTest] Enter Play mode first."); return; }
        if (_running) return;

        InputActionAsset asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
        if (asset == null) { LastResult = "FAIL: input asset missing"; return; }

        Lines.Clear();
        _step = 0;
        _lastFrame = -1;
        _oldCrouch = GameSettings.ToggleCrouch;
        _oldSprint = GameSettings.ToggleSprint;

        // Clone so the test never touches the project's own action instances.
        InputActionAsset clone = Object.Instantiate(asset);
        _kb = InputSystem.AddDevice<Keyboard>("ToggleSelfTestKeyboard");

        _go = new GameObject("ToggleSelfTestReader");
        _go.SetActive(false);
        _reader = _go.AddComponent<PlayerInputReader>();
        typeof(PlayerInputReader).GetField("_actions", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_reader, clone);
        _go.SetActive(true);

        _running = true;
        LastResult = "running";
        EditorApplication.update += Tick;
    }

    private static void Press(params Key[] keys)
    {
        InputSystem.QueueStateEvent(_kb, new KeyboardState(keys));
        InputSystem.Update();
    }

    private static void Expect(string name, bool actual, bool expected)
    {
        Lines.Add((actual == expected ? "PASS " : "FAIL ") + name + " (got " + actual + ", expected " + expected + ")");
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || _reader == null) { Finish(true); return; }
        if (Time.frameCount == _lastFrame) return;   // exactly one step per rendered frame
        _lastFrame = Time.frameCount;

        // Each step queues its keyboard state, pumps the Input System once and then reads the reader in the
        // same call, so "pressed this frame" is still true when it is evaluated.
        switch (_step++)
        {
            case 0:
                GameSettings.ToggleCrouch = true;     // also proves the SettingsChanged -> ReloadSettings wiring
                GameSettings.ToggleSprint = false;
                Press();
                break;
            case 1: Press(Key.LeftCtrl); Expect("toggle crouch: press -> crouched", _reader.CrouchHeld, true); break;
            case 2: Press(); Expect("toggle crouch: release keeps crouch", _reader.CrouchHeld, true); break;
            case 3: Press(Key.LeftCtrl); Expect("toggle crouch: second press stands", _reader.CrouchHeld, false); break;
            case 4: Press(); Expect("toggle crouch: release stays standing", _reader.CrouchHeld, false); break;
            case 5: GameSettings.ToggleCrouch = false; Press(Key.LeftCtrl); Expect("hold crouch: held -> crouched", _reader.CrouchHeld, true); break;
            case 6: Press(); Expect("hold crouch: released -> standing", _reader.CrouchHeld, false); break;
            case 7: GameSettings.ToggleSprint = true; Press(Key.W, Key.LeftShift); Expect("toggle sprint: press while moving -> sprint", _reader.SprintHeld, true); break;
            case 8: Press(Key.W); Expect("toggle sprint: release shift keeps sprint", _reader.SprintHeld, true); break;
            case 9: Press(); Expect("toggle sprint: stop moving cancels sprint", _reader.SprintHeld, false); break;
            case 10: Press(Key.W); Expect("toggle sprint: moving again stays off", _reader.SprintHeld, false); break;
            case 11: GameSettings.ToggleSprint = false; Press(Key.W, Key.LeftShift); Expect("hold sprint: held -> sprint", _reader.SprintHeld, true); break;
            case 12: Press(Key.W); Expect("hold sprint: released -> walk", _reader.SprintHeld, false); break;
            default: Finish(false); break;
        }
    }

    private static void Finish(bool aborted)
    {
        EditorApplication.update -= Tick;
        _running = false;

        GameSettings.ToggleCrouch = _oldCrouch;
        GameSettings.ToggleSprint = _oldSprint;
        if (_kb != null) { InputSystem.RemoveDevice(_kb); _kb = null; }
        if (_go != null) Object.Destroy(_go);
        _reader = null;

        int failed = 0;
        StringBuilder sb = new StringBuilder();
        foreach (string l in Lines) { sb.AppendLine(l); if (l.StartsWith("FAIL")) failed++; }
        LastResult = (aborted ? "ABORTED " : "") + (failed == 0 && !aborted ? "ALL PASS" : failed + " FAILED") + " (" + Lines.Count + " checks)\n" + sb;
        Debug.Log("[ToggleSelfTest] " + LastResult);
    }
}
