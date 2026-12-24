using UnityEngine;

/// <summary>
/// Makes the whole house roomier without touching any builder's coordinates.
/// Builders always work in the original (unscaled) layout: <see cref="Unflatten"/> moves everything back out of
/// "HouseRoot" first, and <see cref="Flatten"/> wraps the finished house in a root scaled by <see cref="Factor"/>
/// (the player, camera and HUD stay outside). Light ranges are scaled with it. Methods only, no static state.
/// </summary>
public static class HouseScaler
{
    public const float Factor = 1.25f;
    private const string RootName = "HouseRoot";

    private static bool IsKept(string n)
    {
        switch (n)
        {
            case "Player": case "Main Camera": case "HUD": case "Global Volume":
            case "EventSystem": case "SnowFX": case RootName:
            case "EncounterActors": case "HuntDirector": case "EncounterDirector": case "FinaleSet": case "LookRoot": case "SetDressing": case "WintersSet": case "YardDressing":
                return true;
            default:
                return false;
        }
    }

    // Objects that stood beside HouseRoot when it was unwrapped (television, grave digger, roof...). They were placed in
    // final world metres, so wrapping them again would scale them a second time.
    private static readonly System.Collections.Generic.HashSet<GameObject> WorldSpace = new System.Collections.Generic.HashSet<GameObject>();

    /// <summary>Back to the original layout: children return to the scene root with their original coordinates.</summary>
    public static void Unflatten()
    {
        GameObject root = GameObject.Find(RootName);
        if (root == null) return;
        WorldSpace.Clear();
        foreach (GameObject g in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (g != root) WorldSpace.Add(g);
        root.transform.localScale = Vector3.one;
        foreach (Light l in root.GetComponentsInChildren<Light>(true)) l.range /= Factor;
        while (root.transform.childCount > 0) root.transform.GetChild(0).SetParent(null, false);
        Object.DestroyImmediate(root);
    }

    /// <summary>Wraps the built house in a scaled root. movePlayer also scales the spawn point and the stove warm radius.</summary>
    public static void Flatten(bool movePlayer)
    {
        Unflatten();
        GameObject root = new GameObject(RootName);
        root.transform.localScale = Vector3.one * Factor;
        foreach (GameObject g in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (IsKept(g.name) || WorldSpace.Contains(g)) continue;
            g.transform.SetParent(root.transform, false);
        }
        foreach (Light l in root.GetComponentsInChildren<Light>(true)) l.range *= Factor;
        WorldSpace.Clear();

        if (!movePlayer) return;
        GameObject player = GameObject.Find("Player");
        if (player == null) return;
        Vector3 p = player.transform.position;
        player.transform.position = new Vector3(p.x * Factor, p.y, p.z * Factor);
        Transform camRoot = player.transform.Find("CameraRoot");
        GameObject mainCam = GameObject.Find("Main Camera");
        if (camRoot != null && mainCam != null)
            mainCam.transform.SetPositionAndRotation(camRoot.position, camRoot.rotation);
        ColdSystem cold = player.GetComponent<ColdSystem>();
        if (cold != null) HouseBlockoutBuilder.SetProp(cold, "_warmRadius", 5.2f * Factor);
        Physics.SyncTransforms();
    }
}
