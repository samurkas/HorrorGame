#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The plan: one command per line, "#" starts a comment. Places are plan metres (see Docs/Design/Ev_Plani.md).
/// <code>
/// limit 600            real seconds before the run is stopped
/// lang tr|en           text and voice language for this run
/// save fresh|FILE      start without a save, or from a copy of FILE (the developer's own save is never touched)
/// keep NAME            copies the save as it is now to Logs/Bot/saves/NAME.json
/// menu                 waits for the main menu and presses its first button
/// use NAME             walks to an object, looks at it, presses the button
/// read NAME            the same, then reads the page and closes it
/// tryuse NAME          the same as use, but it is no failure when it does not work
/// code 0740 | clock 3 0 | board | answer 2     the panels
/// go X Z [Y] | room Kitchen | face X Y Z | look NAME
/// wait S | until CONDITION [S]                 conditions: see Holds()
/// press south [S] | light on|off | mirror on|off | run on|off | pace 0.7 | speed 2
/// hunts hide|ignore | phone on|off | stove on|off | shots on|off | sound on|off | reading 0.3
/// shot LABEL | sweep LABEL | say TEXT | end
/// hunt Karakoncolos|Frozen [Room] | seek [S]   force a hunt / run toward the hunter
/// pause | ui NAME                              open pause menu / step UI focus with D-pad
/// log cold|stove|lang|voice|doors|spot|endings|mirror|flag:NAME
/// markspot | checkspot [M]                     remember and verify room, spot and open doors
/// shove SECONDS                                leans on the door ahead and keeps pressing "interact": held shut, it must stay a wall
/// firstrun                                     with "save fresh": this run is somebody's very first start
/// </code>
/// </summary>
public partial class PlayBot
{
    private const string FolderRoot = "Logs/Bot";
    private const string PrefsFile = FolderRoot + "/prefs_backup.txt";
    // Settings a run changes; put back when it ends (and at the next start, should the game crash).
    private static readonly string[] TouchedText = { GameSettings.LocaleKey, "zemheri_voice_mode" };
    private static readonly string[] TouchedNumbers = { GameSettings.FirstRunDoneKey, "zemheri_playtest_log" };

    private readonly List<string> _plan = new List<string>();
    private int _line;
    private float _realTimeLimit = 600f;
    private float _pace = 1f;
    private bool _run;
    private bool _mute;
    private bool _mirrorUp;
    private bool _autoShots = true;
    private float _secondsPerWord;
    private bool _hideFromHunts = true;
    private bool _answerPhone = true;
    private bool _feedStove = true;
    private bool _inReflex;
    private float _reflexAgain;   // a phone or a stove that cannot be reached from here is left alone until then
    private bool _hiding;
    private bool _ended;
    private bool _hasMark;
    private Vector3 _markedPos;
    private HouseRoom _markedRoom;
    private readonly List<string> _markedDoors = new List<string>();

    private void Load(string planPath)
    {
        string name = Path.GetFileNameWithoutExtension(planPath);
        _folder = Path.Combine(FolderRoot, DateTime.Now.ToString("MMdd_HHmmss", CultureInfo.InvariantCulture) + "_" + name);
        Directory.CreateDirectory(_folder);
        Directory.CreateDirectory(FolderRoot + "/saves");
        _log = new StreamWriter(Path.Combine(_folder, "log.txt"), false, new UTF8Encoding(false));
        File.WriteAllText(LastRunFile, _folder);
        foreach (string raw in File.ReadAllLines(planPath))
        {
            int hash = raw.IndexOf('#');
            string line = (hash < 0 ? raw : raw.Substring(0, hash)).Trim();
            if (line.Length > 0) _plan.Add(line);
        }

        BackUpPrefs();
        GameSettings.FirstRunDone = true;
        PlaytestLog.Enabled = false;   // the developer's own play sessions stay readable
        // These belong before the first scene: it reads the save and the language as it wakes.
        string save = "fresh";
        foreach (string line in _plan)
        {
            string[] w = line.Split(' ');
            if (w[0] == "save" && w.Length > 1) save = w[1];
            else if (w[0] == "limit") _realTimeLimit = Number(w[1]);
            else if (w[0] == "sound") _mute = w[1] == "off";
            else if (w[0] == "firstrun") GameSettings.FirstRunDone = false;
            else if (w[0] == "lang")
            {
                PlayerPrefs.SetString(GameSettings.LocaleKey, w[1]);
                PlayerPrefs.DeleteKey("zemheri_voice_mode");
            }
        }
        string testSave = Path.GetFullPath(Path.Combine(_folder, "save.json"));
        // An empty save rather than none: without a file the game would look for the old saves in the registry.
        if (save == "fresh") File.WriteAllText(testSave, "{}");
        else
        {
            string from = File.Exists(save) ? save : FolderRoot + "/saves/" + save + ".json";
            if (File.Exists(from)) File.Copy(from, testSave, true);
            else Fail("no save " + from);
        }
        SaveSystem.UseTestFile(testSave);
        Say("plan " + planPath + ", save " + save + ", " + Screen.width + "x" + Screen.height + ", " + SystemInfo.graphicsDeviceName);

        StartCoroutine(Guard(Watch(), "watch"));
        StartCoroutine(Guard(Play(), "plan"));
    }

    private IEnumerator Play()
    {
        for (_line = 0; _line < _plan.Count && !_ended; _line++)
        {
            string line = _plan[_line];
            Say("> " + line);
            string[] words = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            yield return Command(words, line);
        }
        End();
    }

    /// <summary>Runs a routine and its inner ones, and reports an exception instead of dying silently.</summary>
    private IEnumerator Guard(IEnumerator body, string label)
    {
        Stack<IEnumerator> stack = new Stack<IEnumerator>();
        stack.Push(body);
        while (stack.Count > 0)
        {
            object next = null;
            bool more = false;
            Exception broken = null;
            try
            {
                more = stack.Peek().MoveNext();
                if (more) next = stack.Peek().Current;
            }
            catch (Exception e) { broken = e; }
            if (broken != null)
            {
                Fail(label + ": " + broken);
                if (label != "plan") yield break;
                LetGo();
                _inReflex = _hiding = false;
                _reflexAgain = 0f;
                // Drop only the command that broke; the plan itself goes on.
                while (stack.Count > 1) stack.Pop();
                yield return null;
                continue;
            }
            if (!more) { stack.Pop(); continue; }
            if (next is IEnumerator inner) { stack.Push(inner); continue; }
            yield return next;
        }
    }

    private void End()
    {
        if (_ended) return;
        _ended = true;
        LetGo();
        ReportFrames("rest");
        Say("done: " + _fails + " failures, " + _shots + " pictures");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.ExitPlaymode();
#else
        Application.Quit();
#endif
    }

    // ---------------------------------------------------------------- commands

    private static float Number(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    private static string Arg(string[] w, int i, string fallback = "") => i < w.Length ? w[i] : fallback;
    private static string Rest(string line) { int i = line.IndexOf(' '); return i < 0 ? string.Empty : line.Substring(i + 1); }

    private IEnumerator Command(string[] w, string line)
    {
        switch (w[0])
        {
            case "limit": case "lang": case "save": case "sound": case "firstrun": break;   // read before the scene loaded
            case "say": break;
            case "end": End(); break;

            case "keep":
                SaveSystem.Flush();
                File.Copy(SaveSystem.SavePath, FolderRoot + "/saves/" + w[1] + ".json", true);
                break;

            case "menu": yield return StartFromMenu(); break;
            case "reload": SceneManager.LoadScene(Arg(w, 1, SaveSystem.GameScene)); yield return new WaitForSecondsRealtime(1f); break;

            case "use": yield return Use(w[1]); if (_ok) yield return AfterUse(false); break;
            case "tryuse":
            {
                int fails = _fails;
                yield return Use(w[1]);
                if (_ok) yield return AfterUse(false);
                _fails = fails;
                break;
            }
            case "read": yield return Use(w[1]); if (_ok) yield return AfterUse(true); break;

            case "code": yield return EnterCode(w[1]); break;
            case "clock": yield return SetClock((int)Number(w[1]), (int)Number(w[2])); break;
            case "board": yield return SolveBoard(); break;
            case "answer": yield return Answer((int)Number(w[1])); break;

            case "go":
                yield return WalkTo(HouseMap.ToWorld(new Vector3(Number(w[1]), w.Length > 3 ? Number(w[3]) : 0f, Number(w[2]))), 0.7f);
                if (!_ok) Fail("go " + Rest(line));
                break;
            case "room":
                yield return WalkTo(HouseMap.Centre((HouseRoom)Enum.Parse(typeof(HouseRoom), w[1])), 1.6f);
                if (!_ok) Fail("room " + w[1]);
                break;
            case "face":
            {
                Vector3 at = HouseMap.ToWorld(new Vector3(Number(w[1]), Number(w[2]), Number(w[3])));
                yield return Face(() => at, 1.5f, 2.5f);
                break;
            }
            case "look":
            {
                GameObject go = Find(w[1]);
                if (go == null) { Fail("there is no " + w[1]); break; }
                Renderer r = go.GetComponentInChildren<Renderer>();
                yield return Face(() => r != null ? r.bounds.center : go.transform.position, 1.5f, 2.5f);
                break;
            }

            case "wait": yield return Idle(() => false, Number(w[1])); break;
            case "until":
            {
                float limit = w.Length > 2 ? Number(w[2]) : 60f;
                float from = Time.realtimeSinceStartup;
                yield return Idle(() => Holds(w[1]), limit);
                if (Holds(w[1])) Say("after " + F(Time.realtimeSinceStartup - from, 1) + " s");
                else Fail("waited " + F(limit, 0) + " s for " + w[1]);
                break;
            }

            case "press": yield return Press((GamepadButton)Enum.Parse(typeof(GamepadButton), w[1], true), w.Length > 2 ? Number(w[2]) : 0.09f); break;
            case "stick":   // stick X Y SECONDS [COND]: walks by hand, for places the walker does not know
            {
                float end = Time.realtimeSinceStartup + Number(w[3]);
                while (Time.realtimeSinceStartup < end && !(w.Length > 4 && Holds(w[4])))
                {
                    _leftStick = new Vector2(Number(w[1]), Number(w[2]));
                    yield return null;
                }
                _leftStick = Vector2.zero;
                break;
            }
            case "shove":
            {
                HouseRoom before = HouseMap.RoomAt(_fpc.transform.position);
                float end = Time.realtimeSinceStartup + Number(w[1]);
                while (Time.realtimeSinceStartup < end)
                {
                    _leftStick = Vector2.up;
                    yield return Press(GamepadButton.South);
                }
                _leftStick = Vector2.zero;
                HouseRoom after = HouseMap.RoomAt(_fpc.transform.position);
                if (after != before) Fail("went from " + before + " to " + after + " through a door that is held shut");
                break;
            }
            case "light":
            {
                Flashlight torch = Ready ? _fpc.GetComponentInChildren<Flashlight>(true) : null;
                if (torch != null && torch.IsOn != (w[1] == "on")) yield return Press(GamepadButton.West);
                if (torch == null || torch.IsOn != (w[1] == "on")) Fail("the flashlight is " + (torch == null ? "missing" : torch.IsOn ? "on" : "off"));
                break;
            }
            case "mirror": _mirrorUp = w[1] == "on"; yield return new WaitForSeconds(0.6f); break;
            case "run": _run = w[1] == "on"; break;
            case "pace": _pace = Number(w[1]); break;
            case "speed": Time.timeScale = Number(w[1]); break;
            case "hunts": _hideFromHunts = w[1] == "hide"; break;
            case "phone": _answerPhone = w[1] == "on"; break;
            case "stove": _feedStove = w[1] == "on"; break;
            case "shots": _autoShots = w[1] == "on"; break;
            case "reading": _secondsPerWord = Number(w[1]); break;

            case "shot": yield return Shot(w.Length > 1 ? Rest(line) : "shot"); break;
            case "sweep": yield return Sweep(Rest(line)); break;
            case "pages": yield return ShowPages(w); break;
            case "force": ForceEncounter(w[1]); break;
            case "hunt": yield return ForceHunt(w); break;
            case "seek": yield return SeekHunter(w.Length > 1 ? Number(w[1]) : 45f); break;
            case "pause": yield return OpenPause(); break;
            case "ui": yield return SelectUi(w[1]); break;
            case "log": LogValue(Arg(w, 1)); break;
            case "markspot": MarkSpot(); break;
            case "checkspot": CheckSpot(w.Length > 1 ? Number(w[1]) : 1f); break;
            case "flag": GameFlags.Set(w[1]); break;   // only for a prepared start; a full run never needs it

            default: Fail("unknown command " + line); break;
        }
    }

    // One word for what the plan waits for. "!" in front turns it round.
    private bool Holds(string what)
    {
        if (what.StartsWith("!", StringComparison.Ordinal)) return !Holds(what.Substring(1));
        int colon = what.IndexOf(':');
        string kind = colon < 0 ? what : what.Substring(0, colon), value = colon < 0 ? string.Empty : what.Substring(colon + 1);
        switch (kind)
        {
            case "flag": return GameFlags.Has(value);
            case "act": return NightEvents.CurrentAct >= int.Parse(value);
            case "scene": return SceneManager.GetActiveScene().name == value;
            case "there": { GameObject go = Find(value); return go != null && go.activeInHierarchy; }
            case "text": return Text("Subtitle").IndexOf(value.Replace('_', ' '), StringComparison.OrdinalIgnoreCase) >= 0;
            case "card":
                return string.IsNullOrEmpty(value)
                    ? !string.IsNullOrEmpty(Text("CardTitle"))
                    : Text("CardTitle").IndexOf(value.Replace('_', ' '), StringComparison.OrdinalIgnoreCase) >= 0;
            case "body":
                return string.IsNullOrEmpty(value)
                    ? !string.IsNullOrEmpty(Text("CardBody"))
                    : Text("CardBody").IndexOf(value.Replace('_', ' '), StringComparison.OrdinalIgnoreCase) >= 0;
            case "ending":
                return SaveSystem.HasUnlockedEnding(value.StartsWith("#", StringComparison.Ordinal) ? value : "#" + value);
            case "free": return Ready && InControl;
            case "hunt": return HuntDirector.IsHunting;
            case "hunter": return Hunter != null;
            case "hidden": return HideSpot.IsPlayerHidden;
            case "encounter": return _encounters != null && _encounters.Running != null;
            case "call": return _phone != null && _phone.Busy;
            case "ringing": return _phone != null && _phone.State == PhoneState.Ringing;
            case "memory": return Flashback1985Director.IsRunning;
            case "winters": { WintersCorridor wc = FindAnyObjectByType<WintersCorridor>(); return wc != null && wc.IsPlaying; }
            case "bay": { WintersCorridor wc = FindAnyObjectByType<WintersCorridor>(); return wc != null && wc.IsPlaying && wc.Bay >= int.Parse(value, CultureInfo.InvariantCulture); }
            case "finaleready": { NightManager nm = FindAnyObjectByType<NightManager>(); return nm != null && Peek<bool>(nm, "_finaleDoorOpened"); }
            case "dooropen": { GameObject go = Find(value); Door d = go != null ? go.GetComponent<Door>() : null; return d != null && d.IsOpen; }
            case "stoveout": return _stove != null && !_stove.IsLit;
            case "cold": return _cold != null && _cold.Coldness >= Number(value);
            case "reflection":
            {
                CellarSetPiece sp = FindAnyObjectByType<CellarSetPiece>();
                return sp != null && Peek<bool>(sp, "_monsterShown") && ChildInGlass();
            }
            case "paused": { PauseMenu pm = FindAnyObjectByType<PauseMenu>(FindObjectsInactive.Include); return pm != null && Peek<bool>(pm, "_paused"); }
            case "menuopen": return MenuReady();
            case "settings": return FindAnyObjectByType<SettingsPanel>() != null;
            case "credits": { GameObject go = Find("CreditsPanel"); return go != null && go.activeInHierarchy; }
            case "archive": { ArchiveGalleryUI a = FindAnyObjectByType<ArchiveGalleryUI>(); return a != null && a.IsOpen; }
            case "inventory": { InventoryWheelUI iw = FindAnyObjectByType<InventoryWheelUI>(FindObjectsInactive.Include); return iw != null && iw.IsOpen; }
            case "journal": { CaseJournalUI cj = FindAnyObjectByType<CaseJournalUI>(FindObjectsInactive.Include); return cj != null && cj.IsOpen; }
            case "lock": { CodeLockUI cl = FindAnyObjectByType<CodeLockUI>(FindObjectsInactive.Include); return cl != null && cl.IsOpen; }
            case "board": { PhotoBoardUI pb = FindAnyObjectByType<PhotoBoardUI>(FindObjectsInactive.Include); return pb != null && Peek<bool>(pb, "_open"); }
            case "lang": return string.Equals(GameSettings.Language, value, StringComparison.OrdinalIgnoreCase);
            case "questions": { InterrogationSystem q = FindAnyObjectByType<InterrogationSystem>(); return q != null && Peek<bool>(q, "_awaitingAnswer"); }
            case "voice": { DoorVoiceSystem d = FindAnyObjectByType<DoorVoiceSystem>(); return d != null && d.EncounterActive; }
            case "tape": { CassettePlayer t = FindAnyObjectByType<CassettePlayer>(); return t != null && Peek<bool>(t, "_playing"); }
            case "calm":
                return Ready && InControl && !HuntDirector.IsHunting && (_phone == null || !_phone.Busy)
                    && (_encounters == null || _encounters.Running == null) && !Holds("voice");
            default: Fail("unknown condition " + what); return true;
        }
    }

    private void ForceEncounter(string typeName)
    {
        if (_encounters == null || !_encounters.Force(typeName)) Fail("encounter " + typeName + " did not start");
    }

    private IEnumerator ForceHunt(string[] w)
    {
        HuntDirector hunt = HuntDirector.Instance;
        if (hunt == null) { Fail("there is no HuntDirector"); yield break; }
        EncounterActorId who = (EncounterActorId)Enum.Parse(typeof(EncounterActorId), w[1], true);
        HouseRoom from = w.Length > 2 ? (HouseRoom)Enum.Parse(typeof(HouseRoom), w[2], true) : HouseRoom.None;
        // An ambient encounter blocks CanHunt(); let it finish first.
        yield return Idle(() => !EncounterDirector.Busy, 15f);
        Poke(hunt, "_nextAllowedAt", 0f);   // same as HuntDirector's context-menu test helpers
        hunt.StartHunt(who, from);
        yield return Idle(() => HuntDirector.IsHunting, 5f);
        if (!HuntDirector.IsHunting) Fail("hunt " + who + " did not start");
    }

    private IEnumerator OpenPause()
    {
        if (Holds("paused")) yield break;
        // PlayerInputReader notes buttonNorth is Cancel on gamepad; try Start if an input asset differs.
        yield return Press(GamepadButton.North);
        yield return null;
        if (!Holds("paused"))
        {
            yield return Press(GamepadButton.Start);
            yield return null;
        }
        if (!Holds("paused")) Fail("pause menu did not open");
    }

    private static bool MenuReady()
    {
        if (SceneManager.GetActiveScene().name != SaveSystem.MenuScene) return false;
        MainMenuController mc = FindAnyObjectByType<MainMenuController>();
        if (mc == null || Peek<bool>(mc, "_introRunning") || Peek<bool>(mc, "_leaving")) return false;
        return EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null;
    }

    private static bool MatchesSelection(GameObject selected, string target)
    {
        if (selected == null) return false;
        string clean = target.Replace("#", string.Empty);
        if (string.Equals(selected.name.Replace("#", string.Empty), clean, StringComparison.OrdinalIgnoreCase)) return true;
        Transform parent = selected.transform.parent;
        return parent != null && string.Equals(parent.name.Replace("#", string.Empty), clean, StringComparison.OrdinalIgnoreCase);
    }

    private static string DescribeSelection(GameObject selected)
    {
        if (selected == null) return "nothing";
        Transform parent = selected.transform.parent;
        return parent != null && parent.name.StartsWith("Row_", StringComparison.Ordinal) ? parent.name : selected.name;
    }

    private IEnumerator SelectUi(string target)
    {
        EventSystem es = EventSystem.current;
        if (es == null) { Fail("no EventSystem for ui " + target); yield break; }
        if (MatchesSelection(es.currentSelectedGameObject, target))
        {
            Say("ui selected " + DescribeSelection(es.currentSelectedGameObject));
            yield break;
        }

        GamepadButton[] dirs = { GamepadButton.DpadDown, GamepadButton.DpadUp, GamepadButton.DpadRight, GamepadButton.DpadLeft };
        int[] steps = { 28, 28, 8, 8 };
        for (int d = 0; d < dirs.Length; d++)
        {
            // Never step left/right on a slider while searching for another control.
            if (d >= 2 && es.currentSelectedGameObject != null && es.currentSelectedGameObject.GetComponent<Slider>() != null) break;
            int stuck = 0;
            for (int i = 0; i < steps[d]; i++)
            {
                GameObject before = es.currentSelectedGameObject;
                yield return Press(dirs[d], 0.05f);
                GameObject after = es.currentSelectedGameObject;
                if (MatchesSelection(after, target))
                {
                    Say("ui selected " + DescribeSelection(after));
                    yield break;
                }
                if (after == before) { if (++stuck >= 2) break; }
                else stuck = 0;
            }
        }
        Fail("ui could not reach " + target + ", on " + DescribeSelection(es.currentSelectedGameObject));
    }

    private static List<string> OpenDoorNames()
    {
        List<string> open = new List<string>();
        foreach (Door d in FindObjectsByType<Door>(FindObjectsInactive.Include))
            if (d.name != "Door_Front" && d.IsOpen) open.Add(d.name);
        open.Sort(StringComparer.Ordinal);
        return open;
    }

    private void MarkSpot()
    {
        if (!Ready) { Fail("markspot: player not ready"); return; }
        _hasMark = true;
        _markedPos = _fpc.transform.position;
        _markedRoom = HouseMap.RoomAt(_markedPos);
        _markedDoors.Clear();
        _markedDoors.AddRange(OpenDoorNames());
        Say("markspot " + _markedRoom + " plan=" + HouseMap.ToPlan(_markedPos).ToString("F2")
            + " doors=[" + string.Join(", ", _markedDoors) + "]");
    }

    private void CheckSpot(float tolerance)
    {
        if (!_hasMark || !Ready) { Fail("checkspot: no mark or player not ready"); return; }
        Vector3 now = _fpc.transform.position;
        HouseRoom room = HouseMap.RoomAt(now);
        float drift = Vector3.Distance(now, _markedPos);
        List<string> doors = OpenDoorNames();
        bool doorsMatch = doors.Count == _markedDoors.Count;
        for (int i = 0; doorsMatch && i < doors.Count; i++)
            if (doors[i] != _markedDoors[i]) doorsMatch = false;

        string summary = "room=" + room + " drift=" + F(drift, 2) + " m doors=[" + string.Join(", ", doors) + "]";
        if (room != _markedRoom || drift > tolerance || !doorsMatch)
            Fail("checkspot mismatch: " + summary + " (expected room=" + _markedRoom + " doors=[" + string.Join(", ", _markedDoors) + "])");
        else
            Say("checkspot ok: " + summary);
    }

    private void LogValue(string what)
    {
        if (what.StartsWith("flag:", StringComparison.Ordinal))
        {
            string f = what.Substring(5);
            Say("value flag " + f + "=" + GameFlags.Has(f));
            return;
        }
        switch (what)
        {
            case "cold":
                Say("value cold=" + (_cold != null ? F(_cold.Coldness, 3) : "?")
                    + " warmth=" + (_cold != null ? F(_cold.Warmth, 3) : "?")
                    + " deadSeconds=" + F(Peek<float>(_cold, "_deadSeconds"), 1)
                    + " frozen=" + Peek<bool>(_cold, "_frozen")
                    + " outdoors=" + (_cold != null && _cold.IsOutdoors));
                break;
            case "stove":
                Say("value stove fuel=" + (_stove != null ? F(_stove.Fuel, 3) : "?")
                    + " lit=" + (_stove != null && _stove.IsLit));
                break;
            case "lang":
                Say("value lang=" + GameSettings.Language + " voiceMode=" + GameSettings.VoiceMode
                    + " voiceLocale=" + GameSettings.VoiceLocale + " subtitles=" + GameSettings.SubtitlesEnabled);
                break;
            case "voice":
            {
                string extra = string.Empty;
                if (_phone != null && _phone.CurrentCall != null && _phone.CurrentCall.Lines.Count > 0)
                {
                    AudioClip clip = _phone.CurrentCall.Lines[0].ResolveClip(out string loc);
                    extra = " call=" + _phone.CurrentCall.Id + " resolved=" + loc + " clip=" + (clip != null ? clip.name : "none");
                }
                Say("value voice activeLocale=" + LocalizedAudio.ActiveVoiceLocale
                    + " requiresSubtitles=" + LocalizedAudio.RequiresSubtitlesForTranslation + extra);
                break;
            }
            case "doors":
                Say("value doors open=[" + string.Join(", ", OpenDoorNames()) + "]");
                break;
            case "spot":
                Say("value spot room=" + (Ready ? HouseMap.RoomAt(_fpc.transform.position).ToString() : "?")
                    + " plan=" + (Ready ? HouseMap.ToPlan(_fpc.transform.position).ToString("F2") : "?"));
                break;
            case "endings":
                Say("value endings=" + SaveSystem.UnlockedEndings.Count + " [" + string.Join(", ", SaveSystem.UnlockedEndings) + "]");
                break;
            case "mirror":
            {
                CellarSetPiece sp = FindAnyObjectByType<CellarSetPiece>();
                Transform child = Peek<Transform>(sp, "_child");
                bool monster = Peek<bool>(sp, "_monsterShown");
                bool raised = HandMirror.Instance != null && HandMirror.Instance.IsRaised;
                Say("value mirror raised=" + raised + " child=" + (child != null) + " showsChild=" + ChildInGlass() + " monster=" + monster);
                break;
            }
            default:
                Fail("unknown log value " + what);
                break;
        }
    }

    // The cellar's reflection is only worth something when the child's face is in the raised mirror.
    private static bool ChildInGlass()
    {
        Transform child = Peek<Transform>(FindAnyObjectByType<CellarSetPiece>(), "_child");
        return child != null && HandMirror.Instance != null && HandMirror.Instance.IsRaised
            && HandMirror.Instance.Shows(child.position + Vector3.up * 0.95f, child);
    }

    private IEnumerator Idle(Func<bool> until, float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end && !until())
        {
            if (Ready && InControl && NeedsReflex) yield return Reflex();
            yield return null;
        }
    }

    private IEnumerator StartFromMenu()
    {
        yield return Idle(() => SceneManager.GetActiveScene().name == SaveSystem.MenuScene, 30f);
        float until = Time.realtimeSinceStartup + 20f;
        while (Time.realtimeSinceStartup < until && (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null)) yield return null;
        yield return new WaitForSecondsRealtime(4f);
        while (Time.realtimeSinceStartup < until && !MenuReady()) yield return null;   // a press now would only end the fade
        yield return Shot("menu");
        for (int i = 0; i < 4 && SceneManager.GetActiveScene().name == SaveSystem.MenuScene; i++)
        {
            GameObject chosen = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            Say("menu: presses " + (chosen != null ? chosen.name : "nothing"));
            yield return Press(GamepadButton.South);
            float wait = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < wait && SceneManager.GetActiveScene().name == SaveSystem.MenuScene) yield return null;
        }
        if (SceneManager.GetActiveScene().name != SaveSystem.GameScene) Fail("the menu did not start the game");
        while (!Ready) yield return null;
        Say("the house is loaded, " + SaveSystem.CollectedCards.Count + " cards, act " + (SaveSystem.NightIndex + 1));
    }

    // ---------------------------------------------------------------- panels

    // A page opens in front of the player: take it in for as long as it takes to read, then close it.
    private IEnumerator AfterUse(bool mustOpen)
    {
        NoteReaderUI reader = FindAnyObjectByType<NoteReaderUI>(FindObjectsInactive.Include);
        float wait = Time.unscaledTime + (mustOpen ? 1.5f : 0.2f);
        while (Time.unscaledTime < wait && !(reader != null && reader.IsOpen)) yield return null;
        if (reader == null || !reader.IsOpen)
        {
            if (mustOpen) Fail("no page opened");
            yield break;
        }
        string title = Peek<TMPro.TMP_Text>(reader, "_title")?.text ?? string.Empty;
        int words = reader.ShownText.Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;
        yield return new WaitForSecondsRealtime(0.5f);
        Say("page \"" + title + "\", " + words + " words" + (reader.CutOff ? ", TEXT CUT OFF" : string.Empty));
        if (_autoShots) yield return Shot("page_" + title);
        yield return new WaitForSecondsRealtime(words * _secondsPerWord);
        for (int i = 0; i < 4 && reader.IsOpen; i++) yield return Press(GamepadButton.East);
        if (reader.IsOpen) Fail("the page does not close");
        yield return Idle(() => InControl, 3f);
    }

    // pages tr|en [name] [hand|print]: every page there is (or those whose name contains the word), photographed.
    private IEnumerator ShowPages(string[] w)
    {
        NoteReaderUI reader = FindAnyObjectByType<NoteReaderUI>(FindObjectsInactive.Include);
        if (reader == null) { Fail("there is no page reader"); yield break; }
        string before = GameSettings.Language;
        bool plain = GameSettings.PlainPages;
        GameSettings.Language = w.Length > 1 ? w[1] : "tr";
        GameSettings.PlainPages = w.Length > 3 && w[3] == "print";
        yield return new WaitForSecondsRealtime(0.8f);
        List<NoteData> pages = new List<NoteData>(Resources.FindObjectsOfTypeAll<NoteData>());
        pages.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        foreach (NoteData page in pages)
        {
            if (w.Length > 2 && w[2] != "all" && page.name.IndexOf(w[2], StringComparison.OrdinalIgnoreCase) < 0) continue;
            reader.Show(page);
            yield return new WaitForSecondsRealtime(0.4f);
            Say(page.name + " " + page.Sheet + "/" + page.Hand + " size " + F(reader.FittedSize, 0) + (reader.CutOff ? ", TEXT CUT OFF" : string.Empty));
            yield return Shot(GameSettings.Language + "_" + page.name);
            reader.ForceClose();
            yield return null;
        }
        GameSettings.Language = before;
        GameSettings.PlainPages = plain;
        yield return new WaitForSecondsRealtime(0.5f);
    }

    private IEnumerator EnterCode(string code)
    {
        CodeLockUI ui = FindAnyObjectByType<CodeLockUI>(FindObjectsInactive.Include);
        yield return Idle(() => ui != null && ui.IsOpen, 2f);
        if (ui == null || !ui.IsOpen) { Fail("no lock is open for " + code); yield break; }
        if (_autoShots) yield return Shot("lock_" + code);
        for (int i = 0; i < code.Length; i++)
        {
            int digit = code[i] - '0';
            GamepadButton way = digit <= 5 ? GamepadButton.DpadUp : GamepadButton.DpadDown;
            for (int k = 0; k < (digit <= 5 ? digit : 10 - digit); k++) yield return Press(way, 0.05f);
            if (Peek<int[]>(ui, "_d")[i] != digit) Fail("digit " + i + " is " + Peek<int[]>(ui, "_d")[i] + ", not " + digit);
            if (i < code.Length - 1) yield return Press(GamepadButton.DpadRight, 0.05f);
        }
        yield return Press(GamepadButton.South);
        yield return new WaitForSecondsRealtime(0.3f);
        if (ui.IsOpen)
        {
            Fail("the lock did not open with " + code);
            yield return Press(GamepadButton.East);
        }
        yield return new WaitForSeconds(0.8f);
        if (_autoShots) yield return Shot("opened_" + code);
    }

    private IEnumerator SetClock(int hour, int minute)
    {
        ClockDialUI clock = FindAnyObjectByType<ClockDialUI>();
        yield return Idle(() => Peek<bool>(clock, "_open"), 2f);
        if (!Peek<bool>(clock, "_open")) { Fail("the clock is not open"); yield break; }
        if (_autoShots) yield return Shot("clock");
        for (int i = 0; i < 12 && Peek<int>(clock, "_hour") != hour; i++) yield return Press(GamepadButton.DpadRight, 0.05f);
        for (int i = 0; i < 4 && Peek<int>(clock, "_minute") != minute; i++) yield return Press(GamepadButton.DpadUp, 0.05f);
        if (_autoShots) yield return Shot("clock_set");
        yield return Press(GamepadButton.South);
        yield return new WaitForSecondsRealtime(0.3f);
        if (Peek<bool>(clock, "_open")) { Fail("the clock did not accept " + hour + ":" + minute); yield return Press(GamepadButton.East); }
    }

    private IEnumerator SolveBoard()
    {
        PhotoBoardUI board = FindAnyObjectByType<PhotoBoardUI>();
        yield return Idle(() => Peek<bool>(board, "_open"), 2f);
        if (!Peek<bool>(board, "_open")) { Fail("the photo board is not open"); yield break; }
        if (_autoShots) yield return Shot("board");
        GamepadButton[] round = { GamepadButton.South, GamepadButton.DpadRight, GamepadButton.South, GamepadButton.DpadDown, GamepadButton.South, GamepadButton.DpadLeft, GamepadButton.South };
        foreach (GamepadButton b in round) { yield return Press(b); yield return new WaitForSecondsRealtime(0.35f); }
        yield return new WaitForSecondsRealtime(0.8f);
        if (_autoShots) yield return Shot("board_done");
        yield return Press(GamepadButton.South);
        yield return new WaitForSecondsRealtime(0.5f);
        if (_autoShots) yield return Shot("board_back");
        if (!GameFlags.Has("photo_complete")) Fail("the photo is not complete");
        yield return Press(GamepadButton.East);
        yield return Idle(() => InControl, 3f);
        if (!InControl) Fail("the photo board does not close");
    }

    // Counts from 1, only the answers that can be seen.
    private IEnumerator Answer(int option)
    {
        InterrogationSystem q = FindAnyObjectByType<InterrogationSystem>();
        yield return Idle(() => Peek<bool>(q, "_awaitingAnswer"), 60f);
        if (!Peek<bool>(q, "_awaitingAnswer")) { Fail("no question is asked"); yield break; }
        yield return new WaitForSecondsRealtime(1.2f);
        TMPro.TMP_Text[] labels = Peek<TMPro.TMP_Text[]>(q, "_optionLabels");
        StringBuilder seen = new StringBuilder();
        for (int i = 0; i < q.VisibleOptionCount; i++) seen.Append(i + 1).Append(") ").Append(labels[i].text).Append("  ");
        Say("question " + (q.QuestionIndex + 1) + ": " + seen);
        for (int i = 0; i < 9 && Peek<int>(q, "_selection") != option - 1; i++) yield return Press(GamepadButton.DpadDown, 0.05f);
        yield return Shot("question_" + (q.QuestionIndex + 1));
        if (Peek<int>(q, "_selection") != option - 1) { Fail("answer " + option + " cannot be chosen"); yield break; }
        yield return Press(GamepadButton.South);
        yield return new WaitForSecondsRealtime(0.4f);
        if (Peek<bool>(q, "_awaitingAnswer")) Fail("the answer was not taken");
    }

    private IEnumerator Sweep(string label)
    {
        if (!Ready) yield break;
        float yaw = _fpc.transform.eulerAngles.y;
        for (int i = 0; i < 4; i++)
        {
            Vector3 way = Quaternion.Euler(0f, yaw + i * 90f, 0f) * Vector3.forward;
            yield return Face(() => _eye.position + way * 3f + Vector3.down * 0.35f, 2f, 2f);
            yield return new WaitForSeconds(0.35f);
            yield return Shot(label + "_" + (char)('a' + i));
        }
    }

    // ---------------------------------------------------------------- what cannot wait

    private bool HuntCalls => _hideFromHunts && HuntDirector.IsHunting;
    private bool PhoneCalls => _answerPhone && _phone != null && _phone.State == PhoneState.Ringing;
    private bool StoveCalls => _feedStove && _stove != null && _stove.Fuel < 0.25f && NightEvents.CurrentAct < 5
        && _inventory != null && Peek<ItemData>(_stove, "_woodItem") is ItemData wood && _inventory.Has(wood);

    private bool NeedsReflex => !_hiding && (HuntCalls || (!_inReflex && Time.time >= _reflexAgain && (PhoneCalls || StoveCalls)));

    private IEnumerator Reflex()
    {
        if (HuntCalls) { yield return HideFromHunt(); yield break; }
        _inReflex = true;
        if (PhoneCalls)
        {
            Say("goes to the phone");
            yield return Use(_phone, "the phone");
            yield return new WaitForSeconds(2.5f);
            if (_phone != null && _phone.State == PhoneState.Talking && _autoShots) yield return Shot("on_the_phone");
            while (Ready && _phone != null && _phone.State == PhoneState.Talking) yield return null;
        }
        else
        {
            Say("feeds the stove at " + F(_stove.Fuel, 2));
            yield return Use(_stove, "the stove");
        }
        if (!_ok) _reflexAgain = Time.time + 20f;
        _inReflex = false;
    }

    private IEnumerator HideFromHunt()
    {
        _hiding = true;
        HideSpot best = null;
        float bestCost = float.MaxValue;
        Flood(0.31f);
        foreach (HideSpot spot in FindObjectsByType<HideSpot>())
        {
            int node = Nearest(spot.FrontPoint, out float off);
            if (node < 0 || off > 1f) continue;
            float cost = _nodes[node].Cost;
            Transform hunter = Hunter;
            if (hunter != null && Flat(hunter.position, spot.FrontPoint) < cost * 0.7f) cost += 8f;   // it would be there first
            if (cost >= bestCost) continue;
            bestCost = cost;
            best = spot;
        }
        if (best == null)
        {
            Say("a hunt, and nowhere to hide");
            while (Ready && HuntDirector.IsHunting) yield return null;
            _hiding = false;
            yield break;
        }

        Say("hides in " + best.name + ", " + F(bestCost, 1) + " m away");
        bool wasRunning = _run;
        _run = true;
        yield return Use(best, best.name);
        _run = wasRunning;
        float entered = Time.time;
        bool pictured = false;
        bool heldBreath = false;
        while (Ready && HideSpot.IsPlayerHidden)
        {
            Transform hunter = Hunter;
            float distance = hunter != null ? Vector3.Distance(hunter.position, _fpc.transform.position) : 99f;
            bool hold = distance < 4.4f && Peek<float>(HideSpot.ActiveSpot, "_breath") > 0.06f;
            if (hold) heldBreath = true;
            _buttons = hold ? _buttons | (1u << (int)GamepadButton.South) : _buttons & ~(1u << (int)GamepadButton.South);
            if (!pictured && Time.time - entered > 1f) { pictured = true; yield return Shot("hidden_" + best.name); }
            if (!HuntDirector.IsHunting && Time.time - entered > 1.5f)
            {
                _buttons = 0;
                yield return new WaitForSeconds(0.8f);
                yield return Press(GamepadButton.East);
                yield return new WaitForSeconds(0.4f);
            }
            yield return null;
        }
        LetGo();
        Say("out of the hiding place after " + F(Time.time - entered, 0) + " s"
            + (heldBreath ? " (held breath)" : string.Empty)
            + ", " + (HuntDirector.IsHunting ? "the hunt goes on" : "the hunt is over"));
        while (Ready && !InControl) yield return null;
        _hiding = false;
    }

    // ---------------------------------------------------------------- the developer's settings

    private static void BackUpPrefs()
    {
        if (File.Exists(PrefsFile)) RestorePrefs();   // the last run never got to its end
        StringBuilder text = new StringBuilder();
        foreach (string key in TouchedText) if (PlayerPrefs.HasKey(key)) text.Append("t ").Append(key).Append(' ').AppendLine(PlayerPrefs.GetString(key));
        foreach (string key in TouchedNumbers) if (PlayerPrefs.HasKey(key)) text.Append("n ").Append(key).Append(' ').AppendLine(PlayerPrefs.GetInt(key).ToString(CultureInfo.InvariantCulture));
        File.WriteAllText(PrefsFile, text.ToString());
    }

    private static void RestorePrefs()
    {
        if (!File.Exists(PrefsFile)) return;
        foreach (string key in TouchedText) PlayerPrefs.DeleteKey(key);
        foreach (string key in TouchedNumbers) PlayerPrefs.DeleteKey(key);
        foreach (string line in File.ReadAllLines(PrefsFile))
        {
            string[] w = line.Split(new[] { ' ' }, 3);
            if (w.Length < 3) continue;
            if (w[0] == "t") PlayerPrefs.SetString(w[1], w[2]);
            else PlayerPrefs.SetInt(w[1], int.Parse(w[2], CultureInfo.InvariantCulture));
        }
        PlayerPrefs.Save();
        File.Delete(PrefsFile);
    }
}
#endif
