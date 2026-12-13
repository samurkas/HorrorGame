/// <summary>Anything the player can look at and press Interact on.</summary>
public interface IInteractable
{
    /// <summary>Hint shown under the crosshair, e.g. "Open". Empty string hides the hint.</summary>
    string GetPrompt();

    void Interact(PlayerInteractor interactor);
}
