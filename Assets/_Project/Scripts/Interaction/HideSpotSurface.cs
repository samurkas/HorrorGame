using UnityEngine;

/// <summary>
/// A target so large that anything small near the crosshair goes first: a note on a bed one can crawl under.
/// </summary>
public interface IBackgroundTarget { }

/// <summary>Lets the solid piece of furniture itself offer the hiding place under it, not only its lower edge.</summary>
public class HideSpotSurface : MonoBehaviour, IInteractable, IBackgroundTarget
{
    [SerializeField] private HideSpot _spot;

    public string GetPrompt() => _spot != null && _spot.isActiveAndEnabled ? _spot.GetPrompt() : string.Empty;

    public void Interact(PlayerInteractor interactor)
    {
        if (_spot != null) _spot.Interact(interactor);
    }
}
