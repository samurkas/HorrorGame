using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Sets the kitchen table for two: two bowls of hot soup with their spoons, one stool tucked in and the other
/// pushed back as if someone had just stood up. Nothing here has a collider on the table, so the rules note and
/// the hand mirror stay easy to aim at. Re-runnable. Run after "Player, Props and HUD".
/// Menu: Zemheri/Build/Opening Table.
/// </summary>
public static class OpeningBuilder
{
    private const string RootName = "OpeningTable";
    private const string SteamMatPath = "Assets/_Project/Materials/Particle_Soft.mat";
    private const string StoolId = "wooden_stool_01";
    private const string PulledStoolName = "Shift_Stool_Kitchen";   // scare data refers to this name
    private const string TuckedStoolName = "Opening_Stool";

    // Unscaled plan positions. The rules note lies at (8.95, 2.15) on the line between the bowls; the hand
    // mirror lies at (8.68, 1.90).
    private static readonly Vector2 NorthBowl = new Vector2(8.83f, 2.43f);
    private static readonly Vector2 SouthBowl = new Vector2(9.17f, 1.83f);
    private static readonly Vector2 NorthSpoon = new Vector2(8.70f, 2.43f);
    private static readonly Vector2 SouthSpoon = new Vector2(9.285f, 1.79f);
    private static readonly Vector2 PulledStool = new Vector2(8.96f, 3.04f);
    private static readonly Vector2 TuckedStool = new Vector2(9.10f, 1.50f);

    [MenuItem("Zemheri/Build/Opening Table")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Zemheri] Stop Play mode first."); return; }
        HouseScaler.Unflatten();
        BuildUnscaled();
        HouseScaler.Flatten(false);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
    }

    public static void BuildUnscaled()
    {
        HouseBlockoutBuilder.DestroyIfExists(RootName);
        Physics.SyncTransforms();

        GameObject table = GameObject.Find("Kitchen_Table");
        Collider tableCollider = table != null ? table.GetComponent<Collider>() : null;
        if (tableCollider == null) { Debug.LogWarning("[Zemheri] Kitchen_Table not found; build 'Player, Props and HUD' first."); return; }
        float top = tableCollider.bounds.max.y;

        Material steamMat = AssetDatabase.LoadAssetAtPath<Material>(SteamMatPath);
        if (steamMat == null) Debug.LogWarning("[Zemheri] " + SteamMatPath + " is missing; the soup steam will not draw.");

        GameObject root = new GameObject(RootName);
        ParticleSystem north = BuildSoup(root.transform, "North", NorthBowl, top, steamMat);
        ParticleSystem south = BuildSoup(root.transform, "South", SouthBowl, top, steamMat);
        // The spoon on the pushed-back side was put down in a hurry.
        BuildSpoon(root.transform, "Spoon_North", new Vector3(NorthSpoon.x, top, NorthSpoon.y), 204f);
        BuildSpoon(root.transform, "Spoon_South", new Vector3(SouthSpoon.x, top, SouthSpoon.y), 0f);

        SoupSteam steam = root.AddComponent<SoupSteam>();
        HouseBlockoutBuilder.SetArray(steam, "_steam", new Object[] { north, south });

        ArrangeStools();
        Debug.Log("[Zemheri] Opening table built (two bowls, two spoons, two stools).");
    }

    // ---------- Table setting ----------

    private static ParticleSystem BuildSoup(Transform root, string side, Vector2 at, float top, Material steamMat)
    {
        TablewareBuilder.Bowl("Bowl_" + side, root).transform.position = new Vector3(at.x, top, at.y);

        float surface = top + TablewareBuilder.SoupHeight;
        GameObject soup = TablewareBuilder.Soup("Soup_" + side, root);
        soup.transform.SetPositionAndRotation(new Vector3(at.x, surface, at.y), Quaternion.Euler(0f, at.x * 900f, 0f));   // not the same swirl twice

        return BuildSteam(root, "Steam_" + side, new Vector3(at.x, surface + 0.012f, at.y), steamMat);
    }

    // The head is at local +Z.
    private static void BuildSpoon(Transform root, string name, Vector3 pos, float yaw)
    {
        TablewareBuilder.Spoon(name, root).transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
    }

    private static ParticleSystem BuildSteam(Transform root, string name, Vector3 pos, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.position = pos;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = true;
        main.loop = true;
        main.prewarm = true;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f);
        main.startColor = new Color(0.76f, 0.75f, 0.73f, 0.2f);
        main.maxParticles = 32;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;   // follow the 1.25x house scale

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 7f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 6f;
        shape.radius = 0.035f;
        shape.rotation = new Vector3(-90f, 0f, 0f);   // emit upward

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 2.4f)));

        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.025f;
        noise.frequency = 0.6f;

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        if (mat != null) renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ps;
    }

    // ---------- Stools ----------

    // Moves the two kitchen stools ModelDecorBuilder placed so they face each other across the table.
    private static void ArrangeStools()
    {
        GameObject pulled = GameObject.Find(PulledStoolName);
        if (pulled == null) { Debug.LogWarning("[Zemheri] " + PulledStoolName + " not found; stools left as they are."); return; }

        GameObject tucked = GameObject.Find(TuckedStoolName);
        if (tucked == null && pulled.transform.parent != null)
        {
            foreach (Transform t in pulled.transform.parent)
            {
                Vector3 p = t.position;
                if (t.name != StoolId || p.x < 6f || p.x > 12f || p.z < 0f || p.z > 5f) continue;
                tucked = t.gameObject;
                break;
            }
        }

        PlaceStool(pulled, PulledStoolName, PulledStool, 28f);
        if (tucked != null) PlaceStool(tucked, TuckedStoolName, TuckedStool, 0f);
        else Debug.LogWarning("[Zemheri] Second kitchen stool not found.");
    }

    private static void PlaceStool(GameObject stool, string name, Vector2 at, float yaw)
    {
        stool.name = name;
        Bounds b = WorldBounds(stool);
        Transform collider = FindStoolCollider(stool.transform.parent, name, b.center);

        GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(stool);
        if (source != null) stool.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * source.transform.rotation;   // keeps the FBX axis fix

        b = WorldBounds(stool);
        stool.transform.position += new Vector3(at.x - b.center.x, 0f, at.y - b.center.z);
        if (collider == null) return;

        b = WorldBounds(stool);
        collider.name = name + "_Collider";
        collider.SetPositionAndRotation(b.center, Quaternion.Euler(0f, yaw, 0f));
    }

    // ModelDecorBuilder keeps each model's collider on a sibling object; pick the one standing where the stool is.
    private static Transform FindStoolCollider(Transform parent, string name, Vector3 center)
    {
        if (parent == null) return null;
        Transform best = null;
        float bestDistance = 0.25f;
        foreach (Transform t in parent)
        {
            if (t.name != StoolId + "_Collider" && t.name != name + "_Collider") continue;
            Vector3 d = t.position - center;
            d.y = 0f;
            if (d.magnitude >= bestDistance) continue;
            bestDistance = d.magnitude;
            best = t;
        }
        return best;
    }

    private static Bounds WorldBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }
}
