# ZEMHERİ v2 — Redesign spec (for the agents working on it)

Story source: `Docs/Lore/Zemheri_Hikaye.md` (v2.0). Read it first. This file says how it is built.
Written in English because every agent reads it. Player-facing text never goes into code: use keys from section 7.

## 1. What was wrong (measured, not opinion)

- Scares ran on countdown timers (75-130 s, 82-125 s, 32 s). Players learn timers.
- Every scare printed a HUD line explaining itself. The hunt printed an instruction and waited 5.2 s.
- The hunt always walked the same six points. The wardrobe was a perfect hiding place.
- Reading anything paused or deleted the monster, so notes were safe rooms.
- Acts were named after folklore (Combs, Kuymak) while the player was opening boxes with four-digit codes.
- The intro told the whole plot and listed the walkthrough.

## 2. The spine

Five rules on the kitchen table; the fifth is scratched out. Each act is one rule and forces the player to break it.

| Act | Enters when | Rule broken by |
|---|---|---|
| 1 | start | opening the pantry: the stove is blown out |
| 2 | `unlocked_Door_Pantry` | going out to the well for Grandfather's key |
| 3 | `unlocked_Door_Grandfather` | pulling the sheet off the covered mirror |
| 4 | `unlocked_Door_Barn` | answering the child in the cellar |
| 5 | `first_memory_seen` | reading rule five; the front door opens |

### Item chain (changes from v1 in bold)

1. Kitchen drawer: pantry key. Kitchen table: rules (`Journal_01`) and **the hand mirror**.
2. Corridor mirror lock `1401`: note. Pantry strongbox `0740`: **note `note.well_key` (the key hangs in the well)** and Yusuf's tag. **The grandfather's key is no longer in the strongbox.**
3. **Yard well: `Item_GrandfatherKey`**, available once the strongbox note was read.
4. Grandfather's chest `1985`: **note `note.behind_mirror`**, photo piece. **The barn key moves behind the covered mirror.**
5. **Covered mirror in Grandfather's room** (`Covered_Mirror`): interact to pull the sheet. Behind it: barn key, **Tape 4**, and wall writing only the mirror can read. Sets `mirror_uncovered`.
6. Living-room clock `0300`: crowbar. **The clock can be set from act 2 on: the hour is written in the pantry.** In act 1 it only says that the hour must be written down somewhere.
7. Cellar: **the lockbox is behind loose stones until the player answers the child** (`talked_to_child`). Lockbox `4085`: **Tape 5, the red mitten (`Pickup_Mitten`), rule five (`read_rule_five`)**. The seventh comb and burning it are removed.
8. Taking the mitten starts **the first memory** (the old 1985 flashback scene, re-staged). Ends with `first_memory_seen`.

## 3. Hand mirror (signature object)

Grandfather's shaving mirror. Hold **right mouse / left trigger** to raise it in the left hand.

- It shows what is behind the player, live. It is a mirror: left and right are swapped the way a real one swaps them.
- Objects on layer **MirrorOnly** are drawn only by mirrors (hand mirror and the corridor mirror), never by the main camera.
- The player's own face is never clear in it: fogged glass at the centre edge, no breath.
- **Defence:** some things are only held off by the mirror. While the mirror is raised and the thing is inside the mirror's view for about 1.6 s, it retreats. The player must turn their back on it to do this. That is the whole idea.
- Walking speed halves while it is raised; the flashlight dims to 60 %.

API other systems use:
```csharp
HandMirror.Instance            // null when the scene has none
bool HandMirror.Owned          // the player picked it up
bool HandMirror.IsRaised       // fully up
bool Shows(Vector3 worldPoint, Transform ignore = null)   // the point is inside the raised mirror's picture and not blocked
event Action<bool> RaisedChanged
```
It raises `EncounterSignals` MirrorRaised / MirrorLowered.

## 4. Encounters

Framework (done, do not edit): `Scripts/Horror/Encounters/*.cs`. One class per file in `Encounters/Library/`.
Read `Encounter.cs` first; its header comment is the contract. `EncounterContext` answers visibility questions, `HouseMap` answers
room questions, `EncounterActors` owns the three bodies (Karakoncolos, Frozen, Child).

House facts (world units): house x 0-15, z 0-13.75, floor y 0, ceiling about 3.2. Karakoncolos is 2.7 tall, Frozen 1.75, Child 1.15.
Corridor runs along x at z 6.25-8.75. Doors are 1.23 wide. Everything goes through `HouseMap.ToWorld(planMetres)`.

Existing sounds (`Assets/_Project/Audio/SFX/`): attic_comb_drag, baby_cry, breath_hold_gasp, candle_puff, clock_gong, clock_tick,
door_close, door_handle_rattle, door_knock_angry, door_knock_wood, door_locked, door_open, floor_creak, house_creak, mirror_crack,
monster_breath_close, monster_pass_whoosh, monster_sting_dark, step_snow_1..3, step_stone_1..3, step_wood_1..5, stove_loop,
tape_hiss_loop, tape_motor_click, tv_static_loop, well_echo_eerie, wind_loop. New ones being made: child_run_wood,
child_hum, nail_tap_glass, cloth_drag, wood_knock_inside, breath_shiver_old, bone_crack, heavy_thud_above, whisper_many.

The child has no recorded voice on purpose: the voice service refuses to make a small child's voice, and silence suits it. Its lines are
text only (`#voice.CHILD_*`), shown while the figure looks at the player. Do not add a voice for it.

Clips are `[SerializeField] private AudioClip _name;` fields. `EncounterBuilder` fills every AudioClip field whose name, without the
leading underscore and in snake_case, matches a file in the SFX folder (`_nailTapGlass` -> `nail_tap_glass`). So name fields after files.

## 5. Hunt

One class, `HuntDirector`. No HUD text, no fixed warning time.
- Two hunters. **Karakoncolos** (acts 2-4): loud, fast bursts, checks hiding places, repelled by the mirror. **Frozen** (acts 3-4): slow, never runs,
  silent except a shiver, always knows roughly where you are, opens doors, stands and listens. He leaves when he has reached a room and stood in it.
- It moves through rooms by doorways (graph from `HouseMap`), chooses the next room by last heard/seen player position plus noise, and may double back.
- Hiding works only while holding breath when it is within 3.5 m. Not holding breath gets the door pulled open.
- Being caught: the first time in each act it throws the player down (cold shock, darkness, wakes on the living-room floor, stove low);
  the second time in the same act it is the `end.hunted` ending. In story mode (`GameSettings.StoryMode`) it only ever throws the player down. The player must learn that it can touch them without losing progress at once.
- A hunt starts from: noise (running, dropping the mirror, forcing a lock wrong three times), staying too long in the dark, or the story.

## 6. Files and owners

One owner per file. If you need a change in a file you do not own, write it in your report instead.

| Owner | Files |
|---|---|
| Main session | `Encounters/*.cs`, `Strings.txt`, lighting and look, voices, `EncounterBuilder`, `VoiceBinder`, scene building, git |
| A: mirror | `HandMirror*.cs`, `PlanarMirror.cs`, `HandsRig.cs`, `PlayerInputReader.cs` and its input actions, `BreathVapor.cs` |
| B: hunt | `HuntDirector.cs`, `HouseMutationDirector.cs`, `HideSpot.cs`, `FrozenPresence.cs`, `ActorBuilder.cs` |
| C: story acts | `NightManager.cs`, `MysteryBuilder*.cs`, `WellInteractable.cs`, `ClockDialUI.cs`, `CoveredMirror.cs`, `CellarChild.cs`, `Phase3Builder.cs`, `Phase3Builder.Nights.cs` |
| D: finale | `InterrogationSystem.cs`, `InterrogationData.cs`, `Phase3Builder.Interrogation.cs`, `EndingController.cs`, `Flashback1985Director.cs`, its builder part, `EndingEpilogue.cs` |
| E, F: encounters | their own files in `Encounters/Library/` |

## 7. New text keys (already in Strings.txt)

`note.well_key.title/.body`, `note.behind_mirror.title/.body`, `note.rule_five.title/.body`, `note.tape4.body`, `note.tape5.body`,
`tape.4`, `tape.5`, `item.hand_mirror`, `item.hand_mirror.desc`, `item.mitten`, `item.mitten.desc`, `prompt.uncover_mirror`, `prompt.take_well_key`,
`prompt.answer_child`, `tut.mirror`, `tut.mirror.pad`, `tut.mirror.touch`, `voice.CHILD_01`..`voice.CHILD_05`, `voice.END_MOTHER_01`, `voice.FB_GRANDFATHER_01`,
`phone.N11_MOTHER_01`, `phone.N11_MOTHER_02`, `speaker.child`, `answer.q1.noname`, `answer.q2.fromsnow`, `answer.q3.kara`,
`voice.N12_REACT_DENIZ/_HUSREV/_YUSUF/_NONAME/_KARA`, `end.kara.title/.body`, `end.stay.title/.body`, `end.brother.title/.body`,
`mirror.text.kitchen/.corridor/.bedroom/.pantry/.grandfather/.front/.cellar`, `lead.*` (rewritten), `act.N.name/.line` (rewritten).
