using UnityEngine;

/// <summary>
/// Soft first-night hints shown as subtitles, once per save (tracked with GameFlags so a new game shows
/// them again). Only active on Night 1. Hints are contextual where possible (cold hint appears when the
/// player actually starts to freeze), timed otherwise.
/// </summary>
public class TutorialHints : MonoBehaviour
{
    [SerializeField] private NightManager _night;
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private float _coldThreshold = 0.7f;

    private float _playTime;
    private bool _active;

    private bool _resolved;

    private void Update()
    {
        // NightManager picks the night in its own Start, so resolve lazily here
        if (!_resolved && _night.CurrentNight != null)
        {
            _resolved = true;
            _active = _night.CurrentNight.NightNumber == 1;
        }
        if (!_active || !_input.GameplayEnabled) return;
        _playTime += Time.deltaTime;

        if (_playTime > 4f) Show("tut_move", "#tut.move");
        if (_playTime > 16f) Show("tut_flashlight", "#tut.flashlight");
        if (_playTime > 40f) Show("tut_interact", "#tut.interact");
        if (_cold.Warmth < _coldThreshold) Show("tut_cold", "#tut.cold");
    }

    // One hint at a time: skip if another hint was shown less than 8 seconds ago.
    private float _lastShown = -100f;

    private void Show(string flag, string key)
    {
        if (GameFlags.Has(flag) || Time.time - _lastShown < 8f) return;
        GameFlags.Set(flag);
        _lastShown = Time.time;
        _hud.ShowSubtitle(key, 6f);
    }
}
