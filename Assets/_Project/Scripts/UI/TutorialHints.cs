using UnityEngine;

/// <summary>
/// Soft first-night hints shown as subtitles, once per save (tracked with GameFlags so a new game shows
/// them again). Only active on Night 1. Hints are contextual where possible (cold hint appears when the
/// player actually starts to freeze), timed otherwise.
/// </summary>
public class TutorialHints : MonoBehaviour
{
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private float _coldThreshold = 0.7f;

    private float _playTime;
    private bool _active;

    private void Awake()
    {
        if (_doorVoice == null) _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        if (_inventory == null) _inventory = FindAnyObjectByType<Inventory>();
        _flashlight = FindAnyObjectByType<Flashlight>();
    }

    private void OnEnable()
    {
        NightEvents.NightLoaded += OnNightLoaded;
        if (_inventory != null) _inventory.ItemAdded += OnItemAdded;
        if (NightEvents.CurrentNight != null) OnNightLoaded(NightEvents.CurrentNight);
    }

    private void OnDisable()
    {
        NightEvents.NightLoaded -= OnNightLoaded;
        if (_inventory != null) _inventory.ItemAdded -= OnItemAdded;
    }

    // The hint waits in Update until the usual cooldown allows it, so a pickup during a spoken line is not lost.
    private void OnItemAdded(ItemData item) => _inventoryHintPending = true;

    private void OnNightLoaded(NightData night)
    {
        _active = NightManager.SingleChapterMode || (night != null && night.NightNumber == 1);
    }

    private void Update()
    {
        if (!_active || _input == null || !_input.GameplayEnabled || _hud == null) return;
        _playTime += Time.deltaTime;

        UpdateMirrorHint();
        // Only what the player has not found out alone: the first minute belongs to the house, not to the hints.
        _moved |= _input.Move.sqrMagnitude > 0.2f;
        if (_flashlight != null) _torchUsed |= _flashlight.IsOn;
        if (_playTime > 7f && !_moved) Show("tut_move", "#tut.move");
        if (_playTime > 19f && !_torchUsed) Show("tut_flashlight", "#tut.flashlight");
        if (_playTime > 55f && !GameFlags.Has(RulesReadFlag)) Show("tut_interact", "#tut.interact");
        if (_cold != null && _cold.Warmth < _coldThreshold) Show("tut_cold", "#tut.cold");
        if (_cold != null && _cold.Warmth < 0.5f && _stove != null && _stove.Fuel < 0.3f) Show("tut_wood", "#tut.wood");
        if (NightEvents.DoorEncounterActive || (_doorVoice != null && _doorVoice.EncounterActive)) Show("tut_door", "#tut.door");
        if (_inventoryHintPending)
        {
            Show("tut_inventory", "#tut.inventory");
            if (GameFlags.Has("tut_inventory")) _inventoryHintPending = false;
        }
    }

    // Update only runs while gameplay is enabled, so the rules note is never open at this point.
    private void UpdateMirrorHint()
    {
        if (!HandMirror.Owned || GameFlags.Has(MirrorHintFlag)) return;
        // Already found out on their own: nothing left to teach.
        if (HandMirror.Instance != null && HandMirror.Instance.IsRaised) { GameFlags.Set(MirrorHintFlag); return; }

        _mirrorOwnedTime += Time.deltaTime;
        // Right after the rules have been read; a player who skips them still gets the hint a little later.
        if (GameFlags.Has(RulesReadFlag) || _mirrorOwnedTime > 20f) Show(MirrorHintFlag, "#tut.mirror");
    }

    private const string MirrorHintFlag = "tut_mirror";
    private const string RulesReadFlag = "note_Note_Journal_01";
    private float _mirrorOwnedTime;
    private DoorVoiceSystem _doorVoice;
    private Inventory _inventory;
    private bool _inventoryHintPending;
    private Flashlight _flashlight;
    private bool _torchUsed;
    private bool _moved;
    [SerializeField] private Stove _stove;

    // One hint at a time: skip if another hint was shown less than 8 seconds ago.
    private float _lastShown = -100f;

    private void Show(string flag, string key)
    {
        // Switched off, the flags stay clear: whoever switches the hints on later still gets them.
        if (_hud == null || !GameSettings.Hints || GameFlags.Has(flag)) return;
        bool isDoorWarn = flag == "tut_door";
        // Non-urgent hints wait until any spoken line finishes (instead of being silently dropped and lost).
        if (!isDoorWarn && (Time.time - _lastShown < 8f || _hud.IsUrgentShowing)) return;
        GameFlags.Set(flag);
        _lastShown = Time.time;
        _hud.ShowSubtitle(Loc.ForDevice(key), 6f, isDoorWarn);   // gamepad / touch wording when defined
    }
}
