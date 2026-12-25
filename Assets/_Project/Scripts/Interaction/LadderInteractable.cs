using System.Collections;
using UnityEngine;

/// <summary>
/// Clean, glitch-free wooden attic ladder / hatch portal between the Corridor and the dark Attic space.
/// Fades briefly, plays creaking timber audio, teleports the player cleanly onto the target landing,
/// and on first entry into the attic plays the chilling hatch-slam + overhead iron comb drag scare!
/// </summary>
public class LadderInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private Transform _destination;
    [SerializeField] private string _promptKey = "#ui.climb_attic";
    [SerializeField] private bool _isEntryToAttic = true;
    [SerializeField] private AudioClip _climbClip;
    [SerializeField] private AudioClip _hatchSlamClip;
    [SerializeField] private AudioClip _atticDragClip;

    private bool _busy;
    private PlayerInputReader _activeInput;

    private void OnDisable()
    {
        if (_activeInput != null) { _activeInput.PopLock("attic_ladder"); _activeInput = null; }
        _busy = false;
    }

    public string GetPrompt() => _busy ? string.Empty : _promptKey;

    public void Interact(PlayerInteractor interactor)
    {
        if (_busy || _destination == null) return;
        StartCoroutine(ClimbRoutine());
    }

    private IEnumerator ClimbRoutine()
    {
        _busy = true;
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        HudMessages hud = FindAnyObjectByType<HudMessages>();
        PlayerInputReader input = FindAnyObjectByType<PlayerInputReader>();
        if (fpc == null) { _busy = false; yield break; }

        _activeInput = input;
        if (input != null) input.PushLock("attic_ladder");
        FoleyBank.Play(Foley.LadderClimb, transform.position, 0.85f, _climbClip);
        if (hud != null) yield return hud.FadeTo(1f, 0.35f);

        // Whatever ended the night during the fade owns the black screen now.
        if (!NightEvents.IsRunning)
        {
            if (input != null) input.PopLock("attic_ladder");
            _activeInput = null;
            _busy = false;
            yield break;
        }

        CharacterController cc = fpc.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        fpc.transform.position = _destination.position;
        fpc.transform.rotation = _destination.rotation;
        PlayerLook look = fpc.GetComponent<PlayerLook>();
        if (look != null) look.ResetPitch();
        if (cc != null) cc.enabled = true;

        yield return new WaitForSeconds(0.18f);
        if (hud != null && NightEvents.IsRunning) yield return hud.FadeTo(0f, 0.40f);
        if (input != null) input.PopLock("attic_ladder");
        _activeInput = null;
        if (!NightEvents.IsRunning) { _busy = false; yield break; }

        // First-time Attic entry horror beat: hatch slams behind you + slow iron comb scrape across rafters!
        if (_isEntryToAttic && !GameFlags.Has("entered_attic"))
        {
            GameFlags.Set("entered_attic");
            if (_hatchSlamClip != null)
                AudioRouting.PlayOneShotAt(_hatchSlamClip, _destination.position, AudioRouting.Bus.Sfx, 0.92f);
            yield return new WaitForSeconds(0.6f);
            if (_atticDragClip != null)
                AudioRouting.PlayOneShotAt(_atticDragClip, _destination.position + _destination.forward * 4.5f, AudioRouting.Bus.Sfx, 0.90f);
            TensionDirector td = FindAnyObjectByType<TensionDirector>();
            if (td != null) td.AddFright(0.55f);
        }

        _busy = false;
    }
}
