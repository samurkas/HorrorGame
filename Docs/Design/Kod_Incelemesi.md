# ZEMHERİ — Kod incelemesi (Gemini Neon, 26 Aralık 2026)

Düzeltilenler: 1, 2, 3, 5, 7, 8, 9, 15, 19, 21. Düzeltmeler derlendi, oyunda denenmedi.
Bekleyenler: 4, 6, 10, 11, 12, 13, 14, 16, 17, 18, 20. Bunlar koda bakılarak doğrulanmadı.

Sorted by harm to a player. Every `CERTAIN` finding was verified against all involved callers and state machines in the current source (`Assets/_Project`).

---

## 1. `Assets/_Project/Scripts/Horror/CellarChild.cs:145,171-200` (with `Assets/_Project/Scripts/Core/NightManager.cs:243`, `Assets/_Project/Scripts/Horror/SetPieces/CellarSetPiece.cs:355-360`)
- **What is wrong:** Answering the cellar child sets `CellarChild.IsTalking = true` until `AnswerRoutine()` completes, while `AnswerRoutine()` parks indefinitely on `while (!_inCellar)` and `Update()` skips `Leave()` while `_answering` is true, leaving story progression frozen and `CellarSetPiece.Aftermath()` desynchronized if the player climbs upstairs mid-dialogue.
- **How a player reaches it:** In Act 4, go down into the cellar, hear `CHILD_01`, press `[R]` / `RB` / `Tap Answer`, then climb back up into the barn or house before `CHILD_02` or `CHILD_03` finishes. `CellarChild.IsTalking` (and `IsPresent` if mid-`CHILD_02`) stays `true` upstairs, locking `NightManager.StoryBusy == true` so queued calls, door voices, and Frozen entry stall indefinitely; meanwhile `CellarSetPiece.Aftermath()` times out after 30 s and plays the two hatch blows, moonlight, and leaving footsteps before the stones fall, and `StandRoutine`'s `VanishUnseen()` dims the player's flashlight and lamps upstairs.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// CellarChild.cs:145 — hide the figure as soon as the player leaves the cellar even while answering
if (!inCellar && IsPresent) Leave();
```
```csharp
// CellarChild.cs:181-190 — release IsTalking while waiting upstairs
yield return new WaitForSeconds(AnswerSilence);
yield return WaitForCellar();

Vector3 corner = NextCorner();
float seconds = Say("#voice.CHILD_02", corner);
Stand(corner, seconds, 1.6f);
yield return new WaitForSeconds(seconds + 0.6f);
yield return WaitForCellar();
```
```csharp
// CellarChild.cs — helper
private IEnumerator WaitForCellar()
{
    if (_inCellar) yield break;
    Leave();
    IsTalking = false;
    while (!_inCellar) yield return null;
    IsTalking = true;
}
```
```csharp
// CellarSetPiece.cs:355-358 — only count the 30 s timeout while the player is in the cellar
float waited = 0f;
while (!_fell && waited < 30f)
{
    if (_player != null && HouseMap.RoomAt(_player.position) == HouseRoom.Cellar && Time.timeScale > 0f)
        waited += Time.deltaTime;
    yield return null;
}
```

---

## 2. `Assets/_Project/Scripts/Horror/SetPieces/MirrorSetPiece.cs:124-129,146-151` (and `Assets/_Project/Scripts/Horror/SetPieces/WellSetPiece.cs:147-151`, caused by `Assets/_Project/Scripts/Interaction/Door.cs:48-58`)
- **What is wrong:** Because `Door.Awake()` now restores saved open doors before any `Start()` runs, `MirrorSetPiece.Start()` caches an already-open `Door_Grandfather`'s `-100°` local rotation as `_doorClosedRotation` and its displaced open-leaf bounds centre as `_doorPoint` (and `WellSetPiece.Start()` likewise caches the open-leaf `_doorPoint` for `Door_Yard`).
- **How a player reaches it:** Unlock and open `Door_Grandfather`, quit to the menu, click **Continue** (restoring the door wide open in `Door.Awake()`), then pull the sheet off `Covered_Mirror`. `ShutDoorBehind()` measures its 1.1 m clearance from the wrong point and closes the door; when `CrackDoor()` sets `_doorAjar = true` while `_door.IsOpen == false`, `MirrorSetPiece.LateUpdate()` forces the door to `-108°` (wide open and buried into the wall) every frame while the door reports itself closed (`[E] Open`), and if Frozen then opens it during the hunt, `HuntDirector.OpenDoor()` (`HuntDirector.cs:1335`) captures `-108°` as `_swingClosed` and swings it to `-208°`.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// Door.cs — store the closed pose and doorway centre before restoring saved open state in Awake()
private Vector3 _closedCenter;

public Quaternion ClosedLocalRotation => _closedRot;
public Vector3 ClosedWorldCenter => _closedCenter;

private void Awake()
{
    _closedRot = transform.localRotation;
    Collider leaf = GetComponentInChildren<Collider>();
    _closedCenter = leaf != null ? leaf.bounds.center : transform.position;
    // existing restore code unchanged...
}
```
```csharp
// MirrorSetPiece.cs:124-129
if (_door != null)
{
    _doorClosedRotation = _door.ClosedLocalRotation;
    _doorPoint = _door.ClosedWorldCenter;
}
```
```csharp
// WellSetPiece.cs:147-151
if (_yardDoor != null)
    _doorPoint = _yardDoor.ClosedWorldCenter;
```

---

## 3. `Assets/_Project/Scripts/Core/GameSettings.cs:243-253,268-275`
- **What is wrong:** `QualitySettings.SetQualityLevel(index, true)` overwrites `QualitySettings.vSyncCount` with the quality tier's asset setting, but `QualityLevel.set` never re-applies `ApplyFramePacing()` and `Apply()` calls `ApplyFramePacing()` *before* `QualitySettings.SetQualityLevel()`.
- **How a player reaches it:** Turn VSync off (Unlimited / 60 / 120 / 144 FPS) in Settings, then cycle Quality Level — or launch the game / load `House_Blockout` with a non-default Quality Level saved. VSync is silently forced back to the tier's baked value while Settings still displays `"Unlimited"` or the chosen FPS cap.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// GameSettings.cs:246-253
set
{
    int clamped = Mathf.Clamp(value, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
    PlayerPrefs.SetInt(QualityKey, clamped);
    QualitySettings.SetQualityLevel(clamped, true);
    ApplyFramePacing();
    ApplyCameraAntialiasing(clamped);
    Notify();
}
```
```csharp
// GameSettings.cs:268-276 — apply frame pacing after switching quality level
ApplyLanguage();
ApplyBrightness();

if (PlayerPrefs.HasKey(QualityKey))
{
    int q = Mathf.Clamp(QualityLevel, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
    if (QualitySettings.GetQualityLevel() != q) QualitySettings.SetQualityLevel(q, true);
}
ApplyFramePacing();
ApplyCameraAntialiasing(QualitySettings.GetQualityLevel());
```

---

## 4. `Assets/_Project/Scripts/Interaction/Stove.cs:148-159`
- **What is wrong:** Unlike `ColdSystem.Update()` (`ColdSystem.cs:124-125`), `Stove.Update()` only checks `NightRunning()` and keeps burning fuel down while the player is locked in notes, puzzles, journal, or the unskippable First Memory + Fifteen Winters sequence.
- **How a player reaches it:** Spend time reading notes/journal or solving code locks/clock/photo board (especially in Act 4 where `BurnMultiplier` is `2.5`), or pick up the red mitten with moderate/low stove fuel and walk through the ~3–4 minute First Memory + Fifteen Winters (`NightEvents.IsRunning` stays `true` throughout). The stove burns down and can extinguish itself (even firing `Foley.StoveDies`) while the player cannot return to feed it.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// Stove.cs — cache _input in Awake()
private PlayerInputReader _input;
// inside Awake():
_input = FindAnyObjectByType<PlayerInputReader>();
```
```csharp
// Stove.cs:150 — pause burn whenever ColdSystem pauses simulation
bool burnPaused = Flashback1985Director.IsRunning
    || (_input != null && !_input.GameplayEnabled && !HideSpot.IsPlayerHidden);
if (_fuel > 0f && NightRunning() && !burnPaused)
```

---

## 5. `Assets/_Project/Scripts/Interaction/LadderInteractable.cs:45-67`
- **What is wrong:** `ClimbRoutine()` checks `if (!NightEvents.IsRunning)` after fading to black, but after teleporting and waiting `0.18f` seconds it unconditionally fades the screen back to transparent (`hud.FadeTo(0f, 0.40f)`) and plays the attic hatch scare without re-checking `NightEvents.IsRunning`.
- **How a player reaches it:** Climb the attic ladder right as the dead-stove timer triggers `ColdSystem.OnFrozen` (starting `EndingController` during the 0.18 s dark hold). `LadderInteractable` fades the ending's black screen back to alpha 0 behind the ending card (revealing the attic) and fires the hatch-slam and comb-drag audio over the ending.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// LadderInteractable.cs:63-68
yield return new WaitForSeconds(0.18f);
if (!NightEvents.IsRunning)
{
    if (input != null) input.PopLock("attic_ladder");
    _activeInput = null;
    _busy = false;
    yield break;
}
if (hud != null) yield return hud.FadeTo(0f, 0.40f);
if (input != null) input.PopLock("attic_ladder");
_activeInput = null;
```

---

## 6. `Assets/_Project/Scripts/Horror/SetPieces/CellarSetPiece.cs:397-413` (with `Assets/_Project/Scripts/Horror/Flashback1985Director.cs:166-191`)
- **What is wrong:** `Flashback1985Director.Sequence()` runs `_leadIn.LeadIn()` (~12–16 s) *before* setting `Flashback1985Director.IsRunning = true`, while `LeadIn()` immediately persists one-shot `GameFlags.Set(BreathFlag)` without exposing a running flag to `NightManager`, `PhoneSystem`, `TensionDirector`, or `SanityHallucinationDirector`.
- **How a player reaches it:** Take the red mitten and read the fifth rule in the cellar while a queued call (such as `Call_Unknown` or a redial), door voice, or ambient scare is due. Because `Flashback1985Director.IsRunning` is still `false`, a phone call can ring/talk, ambient pool scares can flicker lights/torch over the beat, or a door voice can start — tripping `LeadInBroken()`, aborting `LeadIn()`, and permanently consuming `BreathFlag` so the cellar breath/mirror lead-in can never replay.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// CellarSetPiece.cs — expose a domain-reload-safe flag during LeadIn
public static bool IsLeadingIn { get; private set; }

[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
private static void ResetDomain() => IsLeadingIn = false;

// In LeadIn() alongside `_leading = true;`:
IsLeadingIn = true;

// In EndLeadIn() alongside `_leading = false;`:
IsLeadingIn = false;
```
```csharp
// Include `CellarSetPiece.IsLeadingIn` in NightManager.StoryBusy, PhoneSystem.IsBlockedByMajorBeat(),
// TensionDirector.Quiet(), and SanityHallucinationDirector.Update().
```

---

## 7. `Assets/_Project/Scripts/Phone/PhoneSystem.cs:119-126`
- **What is wrong:** `IsBlockedByMajorBeat()` checks hunts, door voices, interrogation, and flashbacks, but omits `NightManager.MirrorPieceOwnsAct3`, `NightManager.WellPieceOwnsReturn`, `CellarChild.IsPresent`, and `CellarChild.IsTalking`.
- **How a player reaches it:** Miss an earlier call (starting `RingWhenFree`'s 35 s redial) or have a queued call pending, then pull the well key (`WellSetPiece`), uncover `Covered_Mirror` (`MirrorSetPiece`), or answer the child in the cellar (`CellarChild`). The corridor landline rings over the set piece or cellar dialogue; if answered during `MirrorSetPiece`, `_phone.Busy` holds `NightManager.StoryBusy` true and stalls `RequestGrandfatherVoice()`.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// PhoneSystem.cs:119-126
private bool IsBlockedByMajorBeat() =>
    !NightEvents.IsRunning
    || (_doorVoice != null && _doorVoice.EncounterActive)
    || (_interrogation != null && _interrogation.IsActive)
    || Flashback1985Director.IsRunning
    || HuntDirector.IsHunting
    || NightManager.MirrorPieceOwnsAct3
    || NightManager.WellPieceOwnsReturn
    || CellarChild.IsPresent || CellarChild.IsTalking
    || CellarSetPiece.IsLeadingIn
    || NightEvents.CurrentAct >= 5;
```

---

## 8. `Assets/_Project/Scripts/Horror/HauntedTelevision.cs:147-154`
- **What is wrong:** `HauntedTelevision.Interrupted()` does not check `NightManager.WellPieceOwnsReturn` or `NightManager.MirrorPieceOwnsAct3`, and `WellSetPiece.HoldDirectors()` does not disable `HauntedTelevision`.
- **How a player reaches it:** In Act 2 (after 35 s without having watched Act 2's TV episode), pull Grandfather's key from the well and walk back inside into the living room where the child crouches silently at the dead stove. As soon as the player steps into the living room, the television powers on with static hiss and plays the 1985 episode directly over the silent stove-child reveal.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// HauntedTelevision.cs:147-154
private bool Interrupted() =>
    !NightEvents.IsRunning
    || (_interrogation != null && _interrogation.IsActive)
    || (_doorVoice != null && _doorVoice.EncounterActive)
    || (_phone != null && _phone.Busy)
    || HuntDirector.IsHunting
    || Flashback1985Director.IsRunning
    || NightManager.WellPieceOwnsReturn
    || NightManager.MirrorPieceOwnsAct3
    || (_input != null && (_input.HasLock("door_death") || _input.HasLock("ending")));
```

---

## 9. `Assets/_Project/Scripts/Horror/TensionDirector.cs:184-195`
- **What is wrong:** `TensionDirector.Quiet()` yields to `CellarChild.IsPresent`, but omits `NightManager.MirrorPieceOwnsAct3`, `NightManager.WellPieceOwnsReturn`, and `CellarChild.IsTalking`.
- **How a player reaches it:** Trigger `WellSetPiece` (Act 2 return), `MirrorSetPiece` (Act 3 covered mirror), or answer `CellarChild` (during the silence/gaps when `IsPresent` is false while `IsTalking` is true) once `_calm >= _nextAt`. Ambient pool events (`AMB_FLASH_STUTTER`, `AMB_LIGHT_FLICKER`, `AMB_BABY_CRY`, etc.) flicker lights/flashlight or play audio scares on top of the choreographed set pieces.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// TensionDirector.cs:184-195
private bool Quiet()
{
    if (Time.time < _holdUntil) return false;
    if (_doorVoice != null && _doorVoice.EncounterActive) return false;
    if (_phone != null && _phone.Busy) return false;
    if (_behindDirector != null && _behindDirector.EncounterActive) return false;
    if (_houseMutation != null && _houseMutation.IsHunting) return false;
    if (EncounterDirector.Busy || HuntDirector.IsHunting || CellarChild.IsPresent || CellarChild.IsTalking) return false;
    if (NightManager.MirrorPieceOwnsAct3 || NightManager.WellPieceOwnsReturn || CellarSetPiece.IsLeadingIn) return false;
    if (Flashback1985Director.IsRunning || HideSpot.IsPlayerHidden) return false;
    return true;
}
```

---

## 10. `Assets/_Project/Scripts/Horror/HouseMutationDirector.cs:104-112`
- **What is wrong:** `HouseMutationDirector.CanInterrupt()` omits `Flashback1985Director.IsRunning`, `InterrogationSystem.IsDawnPlaying`, `NightManager.MirrorPieceOwnsAct3`, `NightManager.WellPieceOwnsReturn`, `CellarChild.IsPresent`, and `CellarChild.IsTalking`.
- **How a player reaches it:** From Act 2 onward, enter First Memory / Fifteen Winters (where `NightEvents.IsRunning` and `_input.GameplayEnabled` remain `true`), `MirrorSetPiece`, `WellSetPiece`, or `CellarChild` when `_nextRattleAt` elapses. `Door_Front.Rattle()` plays and `TensionDirector.AddFright(0.28f)` fires over the flashback, set piece, or cellar dialogue.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// HouseMutationDirector.cs:104-112
private bool CanInterrupt()
{
    if (_input != null && !_input.GameplayEnabled && !HideSpot.IsPlayerHidden) return false;
    if (_doorVoice != null && _doorVoice.EncounterActive) return false;
    if (_phone != null && _phone.Busy) return false;
    if (_interrogation != null && _interrogation.IsActive) return false;
    if (InterrogationSystem.IsDawnPlaying || Flashback1985Director.IsRunning) return false;
    if (NightManager.MirrorPieceOwnsAct3 || NightManager.WellPieceOwnsReturn) return false;
    if (CellarChild.IsPresent || CellarChild.IsTalking || CellarSetPiece.IsLeadingIn) return false;
    if (_behind != null && _behind.EncounterActive) return false;
    return !EncounterDirector.Busy;
}
```

---

## 11. `Assets/_Project/Scripts/Horror/SanityHallucinationDirector.cs:54-68`
- **What is wrong:** `SanityHallucinationDirector.Update()` does not yield to `NightManager.MirrorPieceOwnsAct3`, `NightManager.WellPieceOwnsReturn`, `CellarChild.IsPresent`, or `CellarChild.IsTalking`.
- **How a player reaches it:** Stop walking or let `_nextHallucinationAt` elapse during `MirrorSetPiece`, `WellSetPiece`, or `CellarChild`. It can rattle `Door_Grandfather` / `Door_Yard` (fighting the set piece's door animation), freeze the mirror reflection with `PlanarMirror.TriggerGlitch(0.65f)` while Frozen is appearing in the glass, or play phantom footsteps/whispers over quiet beats.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// SanityHallucinationDirector.cs:58-68
if (!NightEvents.IsRunning || _fpc == null
    || (_input != null && !_input.GameplayEnabled)
    || Time.time < _quietUntil || HuntDirector.IsHunting
    || HideSpot.IsPlayerHidden || Flashback1985Director.IsRunning
    || NightManager.MirrorPieceOwnsAct3 || NightManager.WellPieceOwnsReturn
    || CellarChild.IsPresent || CellarChild.IsTalking || CellarSetPiece.IsLeadingIn
    || (_doorVoice != null && _doorVoice.EncounterActive)
    || (_phone != null && _phone.Busy)
    || InterrogationSystem.IsDawnPlaying
    || (_interrogation != null && _interrogation.IsActive))
```

---

## 12. `Assets/_Project/Scripts/Horror/ScareDirector.cs:439-447`
- **What is wrong:** `ScareDirector.IsFigureBusy()` omits `EncounterDirector.Busy`, `NightManager.MirrorPieceOwnsAct3`, and `NightManager.WellPieceOwnsReturn`.
- **How a player reaches it:** Open `Cellar_Lockbox` (`cellar_box_open`) in Act 4 while `EncounterDirector` is actively running an encounter; `NightManager.cs:348` checks `_director.FigureBusy` and fires one-shot `N07_BEHIND` (`AppearBehind`), starting a second figure scare concurrently with the active encounter.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// ScareDirector.cs:439-447
private bool IsFigureBusy()
{
    if (_houseMutation == null) _houseMutation = FindAnyObjectByType<HouseMutationDirector>();
    if (_behindYou == null) _behindYou = FindAnyObjectByType<BehindYouDirector>();
    return (_houseMutation != null && _houseMutation.IsHunting)
        || (_behindYou != null && _behindYou.EncounterActive)
        || EncounterDirector.Busy
        || NightManager.MirrorPieceOwnsAct3
        || NightManager.WellPieceOwnsReturn
        || Flashback1985Director.IsRunning
        || HideSpot.IsPlayerHidden;
}
```

---

## 13. `Assets/_Project/Scripts/Horror/HauntedTelevision.cs:88,191,235`
- **What is wrong:** `HauntedTelevision.Start()` caches `_hissBase = _hiss.volume` before `AudioRouting.Route(_hiss, AudioRouting.Bus.Sfx)`, and `Show()` (`line 191`) and `TickPicture()` (`line 235`) overwrite `_hiss.volume` without multiplying by `AudioRouting.GetBusVolume(AudioRouting.Bus.Sfx)`.
- **How a player reaches it:** Lower or mute SFX Volume in Settings, then let the living-room television turn on. The static hiss plays at full volume regardless of the SFX Volume slider.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// HauntedTelevision.cs:191
if (_hiss != null) { _hiss.volume = _hissBase * AudioRouting.GetBusVolume(AudioRouting.Bus.Sfx); _hiss.Play(); }
```
```csharp
// HauntedTelevision.cs:235
if (_hiss != null) _hiss.volume = _hissBase * Mathf.Lerp(1f, 0.28f, s) * AudioRouting.GetBusVolume(AudioRouting.Bus.Sfx);
```

---

## 14. `Assets/_Project/Scripts/UI/InventoryWheelUI.cs:166-188`
- **What is wrong:** `InventoryWheelUI.Update()` assumes `!_input.HasLock(LockOwner)` tells it when another modal has taken over, but `PauseMenu.PauseOnFocusLoss()` pushes `"pause_menu"` *above* `"inventory_wheel"` without removing `"inventory_wheel"`, so the wheel stays open and keeps polling `Gamepad.current` sticks and `Mouse.current` behind the Pause Menu.
- **How a player reaches it:** Open the Inventory Wheel (`Tab` / `I` / `LB`), Alt-Tab or lose window focus (triggering `PauseMenu.PauseOnFocusLoss()`), then move the stick or mouse to navigate the Pause Menu. The inventory wheel continues changing its selected item behind the pause screen.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// InventoryWheelUI.cs:166-168
if (!_open) return;
if (_input != null && !_input.HasLock(LockOwner)) { _open = false; _group.blocksRaycasts = false; return; }
if (Time.timeScale <= 0f || (_input != null && _input.HasLock(PauseMenu.LockOwner))) return;
```

---

## 15. `Assets/_Project/Scripts/UI/FirstRunNotice.cs:101-118`
- **What is wrong:** `BuildBrightnessRow()` binds the `-` and `+` buttons to `static void AdjustBrightness(float delta)`, which modifies `GameSettings.Brightness` but never calls `RefreshAll()`.
- **How a player reaches it:** Start the game for the first time (before `FirstRunDone` is set) and press `-` or `+` on the Brightness row. The `"+0.0 EV"` label stays frozen until Language or Reduce Flashing is toggled, making brightness adjustment look broken.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// FirstRunNotice.cs:114-118
private void AdjustBrightness(float delta)
{
    GameSettings.Brightness = Mathf.Round((GameSettings.Brightness + delta) * 10f) / 10f;
    RefreshAll();
}
```

---

## 16. `Assets/_Project/Scripts/UI/TouchControlsOverlay.cs:195-225`
- **What is wrong:** `CreateTouchButton()` never assigns the HUD's Turkish-capable `TMP_FontAsset` (leaving TMP's default LiberationSans, which lacks `ğ`, `ş`, `ı`, `İ`), and `TouchControlsOverlay` never subscribes to `LocalizationSettings.SelectedLocaleChanged` (nor destroys `_replayButtonGo` in `OnDestroy`).
- **How a player reaches it:** Play on a mobile/touch device in Turkish (or change Language in Pause -> Settings). Labels like `"Eğil"`, `"Eşyalar"`, and `"Menü"` show missing-glyph boxes (`□`), and switching language leaves every touch button in the old language.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// TouchControlsOverlay.cs — add `using System.Collections.Generic;` and `using UnityEngine.Localization.Settings;`
private TMP_FontAsset _font;
private readonly List<(TMP_Text label, string key)> _localizedLabels = new List<(TMP_Text, string)>();

// In BuildTouchCanvas(), right after finding `canvas`:
_font = canvas.GetComponentInChildren<TMP_Text>(true)?.font;
LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;

// In CreateTouchButton() (make instance method):
if (_font != null) tmp.font = _font;
_localizedLabels.Add((tmp, labelKey));

private void OnLocaleChanged(UnityEngine.Localization.Locale _)
{
    for (int i = 0; i < _localizedLabels.Count; i++)
        if (_localizedLabels[i].label != null)
            _localizedLabels[i].label.text = Loc.T(_localizedLabels[i].key);
}

// In OnDestroy():
LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
if (_replayButtonGo != null) Destroy(_replayButtonGo);
```

---

## 17. `Assets/_Project/Scripts/UI/MainMenuController.cs:54,72-85` (with `Assets/_Project/Editor/Phase4Builder.cs:294-325`)
- **What is wrong:** `CreditsPanel` uses a `ScrollRect` (`CreditsScroll`) for multi-paragraph credits and third-party notices, but `MainMenuController` never scrolls it with `NoteReaderUI.ScrollWithPad(...)` while `_creditsPanel.activeSelf` is true.
- **How a player reaches it:** Open **Credits** from the Main Menu using a gamepad; focus lands on `Back`, and neither stick nor D-pad scrolls the credits text, leaving the lower credits and license notices unreachable without a mouse.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// MainMenuController.cs — cache ScrollRect in Awake()
private ScrollRect _creditsScroll;
// inside Awake():
_creditsScroll = _creditsPanel != null ? _creditsPanel.GetComponentInChildren<ScrollRect>(true) : null;
// in _creditsButton listener, after _creditsPanel.SetActive(true):
if (_creditsScroll != null) _creditsScroll.verticalNormalizedPosition = 1f;
```
```csharp
// MainMenuController.cs:Update(), right after `if (_introRunning && SkipPressed()) _skipIntro = true;`
if (_creditsPanel != null && _creditsPanel.activeSelf) NoteReaderUI.ScrollWithPad(_creditsScroll);
```

---

## 18. `Assets/_Project/Scripts/UI/ArchiveGalleryUI.cs:53,78,224-249`
- **What is wrong:** `ArchiveGalleryUI.Update()` calls `NoteReaderUI.ScrollWithPad(_scrollRect)` (which reads left stick, right stick, and D-pad Y) while `Endings`, `Cards`, and `Back` keep Unity's default `Navigation.Mode.Automatic`, so vertical stick/D-pad input simultaneously scrolls the list and bounces button focus between the top tabs and bottom Back button.
- **How a player reaches it:** Open **Kardere Archive** from the Main Menu on a gamepad, switch to `Village Cards`, and push left stick or D-pad up/down to read the list. Focus jumps erratically between `Endings`/`Cards` and `Back` on every scroll push.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// ArchiveGalleryUI.cs:51-54 — scroll with right stick so left stick / D-pad navigate Endings, Cards, and Back cleanly
private void Update()
{
    if (!IsOpen || _scrollRect == null || _scrollRect.content == null || _scrollRect.viewport == null) return;
    Gamepad pad = Gamepad.current;
    if (pad == null) return;
    float y = pad.rightStick.y.ReadValue();
    if (Mathf.Abs(y) < 0.2f) return;
    float hidden = _scrollRect.content.rect.height - _scrollRect.viewport.rect.height;
    if (hidden <= 0f) return;
    float step = y * 700f * Mathf.Min(Time.unscaledDeltaTime, 0.05f) / hidden;
    _scrollRect.verticalNormalizedPosition = Mathf.Clamp01(_scrollRect.verticalNormalizedPosition + step);
}
```

---

## 19. `Assets/_Project/Scripts/Interaction/WellInteractable.cs:141-170`
- **What is wrong:** `PullRoutine()` stops `_rope` when cancelled (`LetGo()`) or aborted (`line 147`), but never calls `StopRope()` when the 3-second pull succeeds and calls `TakeKey(interactor)`.
- **How a player reaches it:** Pull the string at the yard well for the full 3 seconds to take Grandfather's key (`WellSetPiece` starts right after). If `Foley.RopePull` is longer than 3 seconds, the rope-pulling clip continues playing from the well after the player has taken the key and walked away.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// WellInteractable.cs:155-157
_pull = null;
StopRope();
TakeKey(interactor);
```

---

## 20. `Assets/_Project/Scripts/Horror/HuntDirector.cs:1303-1305` (same pattern in `DoorDeathSequence.cs:111`, `MonsterPresence.cs:88`, `HatchFace.cs:94`, `TVFeedDirector.cs:169`, `TensionDirector.cs:139`)
- **What is wrong:** Multiple systems pass linear `rate * Time.deltaTime` as the `t` parameter to `Quaternion.Slerp` / `Mathf.Lerp` instead of frame-rate-independent exponential damping `1f - Mathf.Exp(-rate * Time.deltaTime)`.
- **How a player reaches it:** Play on a lower-FPS device or during frame drops (e.g., 15–30 FPS mobile vs 120+ FPS PC) during a hunt (`HuntDirector.WalkTo()`), doorway death (`DoorDeathSequence.cs:111`), monster twitch (`MonsterPresence.cs:88`), attic hatch encounter (`HatchFace.cs:94`), TV roll (`TVFeedDirector.cs:169`), or dawn chromatic decay (`TensionDirector.cs:139`). At low FPS, `8f * dt` and `12f * dt` saturate toward `1.0` and snap rotations/roll instantaneously instead of smoothing.
- **Confidence:** `CERTAIN`
- **Smallest fix:**
```csharp
// HuntDirector.cs:1303-1305 (and equivalently `1f - Mathf.Exp(-rate * Time.deltaTime)` at the other five sites)
if (dist > 0.05f)
{
    float turnRate = IsFrozenHunting ? 2.5f : 8f;
    _body.rotation = Quaternion.Slerp(_body.rotation, Quaternion.LookRotation(to / dist, Vector3.up),
        1f - Mathf.Exp(-turnRate * Time.deltaTime));
}
```

---

## 21. `Assets/_Project/Scripts/UI/NoteReaderUI.cs:375`
- **What is wrong:** `NoteReaderUI.Write()` guards `_body.textInfo.lineCount > 0` before indexing `lineInfo[0]` (`line 368`), but reads `_second.textInfo.lineInfo[0].baseline` (`line 375`) without checking `_second.textInfo.lineCount > 0`.
- **How a player reaches it:** Open any note containing a `~ ` second-hand line (`Note_Record`, `Note_Ledger`, `Note_Envelope`) if `_second` ever lays out zero lines (e.g., missing/unloaded handwriting atlas or whitespace-only `~ ` text). `IndexOutOfRangeException` aborts `NoteReaderUI.Show()` after `_panel.SetActive(true)` (`line 119`) and before `_open = true` (`line 122`) and `PushLock` (`line 126`), leaving the note panel visibly stuck on screen and unclosable by `TryClose()`.
- **Confidence:** `LIKELY`
- **Smallest fix:**
```csharp
// NoteReaderUI.cs:375
float own = _second.textInfo.lineCount > 0 ? _second.textInfo.lineInfo[0].baseline : -size;
```
