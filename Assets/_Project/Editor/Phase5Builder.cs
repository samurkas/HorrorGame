using UnityEditor;
using UnityEngine;

/// <summary>
/// Phase 5 (vertical slice polish) additions to the game scene: tutorial hints now; exterior world,
/// lighting bake setup and more are added here as the phase progresses.
/// Runs automatically inside "Player, Props and HUD"; also available as its own menu item.
/// </summary>
public static class Phase5Builder
{
    private static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);

    [MenuItem("Zemheri/Build/Phase 5 Polish")]
    public static void Build()
    {
        GameObject horror = GameObject.Find("Horror");
        GameObject player = GameObject.Find("Player");
        GameObject hud = GameObject.Find("HUD");
        if (horror == null || player == null || hud == null)
        {
            Debug.LogWarning("[Zemheri] Build 'Player, Props and HUD' first.");
            return;
        }

        TutorialHints old = horror.GetComponent<TutorialHints>();
        if (old != null) Object.DestroyImmediate(old);
        TutorialHints hints = horror.AddComponent<TutorialHints>();
        P(hints, "_night", horror.GetComponent<NightManager>());
        P(hints, "_input", player.GetComponent<PlayerInputReader>());
        P(hints, "_hud", hud.GetComponent<HudMessages>());
        P(hints, "_cold", player.GetComponent<ColdSystem>());
        Debug.Log("[Zemheri] Phase 5 polish built.");
    }
}
