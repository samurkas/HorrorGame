using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>What the player can put on another key.</summary>
public enum GameKey { Forward, Back, Left, Right, Run, Crouch, Use, Torch, Mirror, Answer, Journal, Pockets }

/// <summary>
/// The player's own keyboard and mouse keys, stored in PlayerPrefs. The gamepad layout is fixed (Steam Input can
/// remap it). A key serves one action only: giving it to a second one swaps the two. Texts name keys as {use},
/// {torch} and so on (see <see cref="FillIn"/>), so every hint follows the choice.
/// </summary>
[NoAutoStaticsCleanup]
public static class KeyBindings
{
    private const string PrefPrefix = "zemheri_key_";
    private const string PocketsSecondKey = "<Keyboard>/i";

    private struct Entry
    {
        public string Action;    // input action that carries the binding
        public string Default;   // binding path in Zemheri_Input.inputactions or PlayerInputReader's UI map
        public string Token;     // name used in Strings.txt
        public string Label;     // how the default key is written; '#' keys are localized
    }

    // Same order as GameKey.
    private static readonly Entry[] Entries =
    {
        new Entry { Action = "Move", Default = "<Keyboard>/w", Token = "{forward}", Label = "W" },
        new Entry { Action = "Move", Default = "<Keyboard>/s", Token = "{back}", Label = "S" },
        new Entry { Action = "Move", Default = "<Keyboard>/a", Token = "{left}", Label = "A" },
        new Entry { Action = "Move", Default = "<Keyboard>/d", Token = "{right}", Label = "D" },
        new Entry { Action = "Sprint", Default = "<Keyboard>/leftShift", Token = "{run}", Label = "Shift" },
        new Entry { Action = "Crouch", Default = "<Keyboard>/leftCtrl", Token = "{crouch}", Label = "Ctrl" },
        new Entry { Action = "Interact", Default = "<Keyboard>/e", Token = "{use}", Label = "E" },
        new Entry { Action = "Flashlight", Default = "<Keyboard>/f", Token = "{torch}", Label = "F" },
        new Entry { Action = "Mirror", Default = "<Mouse>/rightButton", Token = "{mirror}", Label = "#key.mouse_right" },
        new Entry { Action = "Answer", Default = "<Keyboard>/r", Token = "{answer}", Label = "R" },
        new Entry { Action = "Journal", Default = "<Keyboard>/j", Token = "{journal}", Label = "J" },
        new Entry { Action = "Inventory", Default = "<Keyboard>/tab", Token = "{pockets}", Label = "Tab" },
    };

    // Keys that must keep their meaning (closing, confirming, holding the breath), or that Windows takes for itself.
    private static readonly string[] Reserved =
    {
        "escape", "enter", "numpadEnter", "backspace", "space",
        "leftMeta", "rightMeta", "printScreen", "contextMenu", "numLock", "scrollLock", "capsLock", "pause"
    };

    private static readonly string[] Arrows =
    {
        "<Keyboard>/upArrow", "<Keyboard>/downArrow", "<Keyboard>/leftArrow", "<Keyboard>/rightArrow"
    };

    private static readonly string[] Paths = new string[Entries.Length];
    private static bool _loaded;

    /// <summary>A key was changed; whoever reads the actions has to look again.</summary>
    public static event Action Changed;

    /// <summary>Goes up with every change, so that texts kept for reuse know when they name an old key.</summary>
    public static int Version { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        _loaded = false;
        Changed = null;
    }

    public static int Count => Entries.Length;

    private static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        for (int i = 0; i < Entries.Length; i++)
        {
            string saved = PlayerPrefs.GetString(PrefPrefix + (GameKey)i, string.Empty);
            Paths[i] = string.IsNullOrEmpty(saved) ? Entries[i].Default : saved;
        }
        // A hand-edited or damaged store could give one key to two actions, and one of them would be unreachable.
        for (int i = 0; i < Paths.Length; i++)
            for (int k = 0; k < i; k++)
                if (Paths[k] == Paths[i]) { ResetPaths(); return; }
    }

    private static void ResetPaths()
    {
        for (int i = 0; i < Entries.Length; i++) Paths[i] = Entries[i].Default;
    }

    /// <summary>Binding path of the key that does <paramref name="key"/> now.</summary>
    public static string Path(GameKey key)
    {
        Load();
        return Paths[(int)key];
    }

    public static bool AnyChanged
    {
        get
        {
            Load();
            for (int i = 0; i < Entries.Length; i++) if (Paths[i] != Entries[i].Default) return true;
            return false;
        }
    }

    /// <summary>Gives <paramref name="path"/> to <paramref name="key"/>. Whoever had it takes the old key in exchange.</summary>
    public static bool Set(GameKey key, string path)
    {
        Load();
        if (string.IsNullOrEmpty(path)) return false;
        int index = (int)key;
        string old = Paths[index];
        if (old == path) return true;
        for (int i = 0; i < Paths.Length; i++)
            if (i != index && Paths[i] == path) Paths[i] = old;
        Paths[index] = path;
        Store();
        return true;
    }

    public static void ResetAll()
    {
        Load();
        ResetPaths();
        Store();
    }

    private static void Store()
    {
        for (int i = 0; i < Entries.Length; i++)
        {
            string pref = PrefPrefix + (GameKey)i;
            if (Paths[i] == Entries[i].Default) PlayerPrefs.DeleteKey(pref);
            else PlayerPrefs.SetString(pref, Paths[i]);
        }
        Version++;
        Changed?.Invoke();
    }

    // ---------- Reading ----------

    /// <summary>The key or mouse button that went down this frame and may be bound, or null.</summary>
    public static string PressedPath()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            foreach (KeyControl control in keyboard.allKeys)
            {
                if (control == null || !control.wasPressedThisFrame) continue;
                if (!CanUse(control.name)) continue;
                return "<Keyboard>/" + control.name;
            }
        }
        Mouse mouse = Mouse.current;
        if (mouse == null) return null;
        // Not the left button: it works the menus and puts the keys back under the pointer.
        if (mouse.rightButton != null && mouse.rightButton.wasPressedThisFrame) return "<Mouse>/rightButton";
        if (mouse.middleButton != null && mouse.middleButton.wasPressedThisFrame) return "<Mouse>/middleButton";
        if (mouse.forwardButton != null && mouse.forwardButton.wasPressedThisFrame) return "<Mouse>/forwardButton";
        if (mouse.backButton != null && mouse.backButton.wasPressedThisFrame) return "<Mouse>/backButton";
        return null;
    }

    // The number keys turn the wheels of the locks.
    private static bool CanUse(string name)
    {
        if (string.IsNullOrEmpty(name) || Array.IndexOf(Reserved, name) >= 0) return false;
        return !char.IsDigit(name[name.Length - 1]) || name[0] == 'f';   // F1..F12 are free
    }

    /// <summary>For the few places that ask the keyboard directly instead of an input action.</summary>
    public static bool WasPressed(GameKey key)
    {
        return InputSystem.FindControl(Path(key)) is ButtonControl button && button.wasPressedThisFrame;
    }

    // ---------- Applying ----------

    /// <summary>Puts the chosen keys on the actions. Both maps keep their own default paths underneath.</summary>
    public static void ApplyTo(InputActionMap player, InputActionMap ui)
    {
        Load();
        for (int i = 0; i < Entries.Length; i++)
        {
            InputAction action = (player != null ? player.FindAction(Entries[i].Action) : null)
                ?? (ui != null ? ui.FindAction(Entries[i].Action) : null);
            Override(action, Entries[i].Default, Paths[i]);
        }
        if (ui == null) return;
        // The walking keys also step through lists; the arrows do so already.
        OverrideStep(ui, "NavUp", GameKey.Forward);
        OverrideStep(ui, "NavDown", GameKey.Back);
        OverrideStep(ui, "NavLeft", GameKey.Left);
        OverrideStep(ui, "NavRight", GameKey.Right);
        // The questions replay on the key that answers at the door.
        Override(ui.FindAction("Replay"), Entries[(int)GameKey.Answer].Default, Paths[(int)GameKey.Answer]);
        // I opens the pockets as well, until the player gives it something else to do.
        Override(ui.FindAction("Inventory"), PocketsSecondKey,
            Array.IndexOf(Paths, PocketsSecondKey) >= 0 ? string.Empty : PocketsSecondKey);
    }

    private static void OverrideStep(InputActionMap ui, string action, GameKey key)
    {
        string path = Paths[(int)key];
        Override(ui.FindAction(action), Entries[(int)key].Default, Array.IndexOf(Arrows, path) >= 0 ? string.Empty : path);
    }

    private static void Override(InputAction action, string original, string wanted)
    {
        if (action == null) return;
        for (int i = 0; i < action.bindings.Count; i++)
        {
            InputBinding binding = action.bindings[i];
            if (binding.path != original) continue;
            if (binding.effectivePath == wanted) return;
            if (wanted == original) action.RemoveBindingOverride(i);
            else action.ApplyBindingOverride(i, wanted);   // an empty path switches the binding off
            return;
        }
    }

    // ---------- Texts ----------

    /// <summary>How the key is written on screen ("E", "Shift", "right mouse button").</summary>
    public static string Label(GameKey key)
    {
        Load();
        int index = (int)key;
        string path = Paths[index];
        if (path == Entries[index].Default) return Loc.T(Entries[index].Label);
        for (int i = 0; i < Entries.Length; i++)
            if (Entries[i].Default == path) return Loc.T(Entries[i].Label);
        switch (path)
        {
            case "<Mouse>/middleButton": return Loc.T("#key.mouse_middle");
            case "<Mouse>/forwardButton": return Loc.T("#key.mouse_forward");
            case "<Mouse>/backButton": return Loc.T("#key.mouse_back");
        }
        // The keyboard knows what is printed on the key in the player's own layout.
        InputControl control = InputSystem.FindControl(path);
        string name = control != null ? control.displayName : null;
        if (string.IsNullOrEmpty(name)) name = path.Substring(path.IndexOf('/') + 1);
        return name.Length == 1 ? name.ToUpperInvariant() : name;
    }

    /// <summary>Replaces {use}, {torch}... in a text with the keys that do them now.</summary>
    public static string FillIn(string text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
        for (int i = 0; i < Entries.Length; i++)
            if (text.Contains(Entries[i].Token)) text = text.Replace(Entries[i].Token, Label((GameKey)i));
        return text;
    }
}
