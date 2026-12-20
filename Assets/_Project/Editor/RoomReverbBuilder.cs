using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Per-room reverb: one AudioReverbZone per room (unscaled house coordinates, inside HouseRoot).</summary>
public static class RoomReverbBuilder
{
    [MenuItem("Zemheri/Build/Room Reverb Zones")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }
        GameObject houseRoot = GameObject.Find("HouseRoot");
        if (houseRoot == null) return;
        Transform old = houseRoot.transform.Find("ReverbZones");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject root = new GameObject("ReverbZones");
        root.transform.SetParent(houseRoot.transform, false);

        Zone(root, "Living", new Vector3(3f, 1.4f, 2.5f), 3.2f, 5.2f, AudioReverbPreset.Livingroom);
        Zone(root, "Kitchen", new Vector3(9f, 1.4f, 2.5f), 3.2f, 5.2f, AudioReverbPreset.Room);
        Zone(root, "Corridor", new Vector3(6f, 1.4f, 6f), 2.8f, 5.6f, AudioReverbPreset.Hallway);
        Zone(root, "Bedroom", new Vector3(2.5f, 1.4f, 9f), 3.1f, 5.0f, AudioReverbPreset.Room);
        Zone(root, "Pantry", new Vector3(6.75f, 1.4f, 9f), 2.0f, 3.8f, AudioReverbPreset.StoneCorridor);
        Zone(root, "Grandfather", new Vector3(10.25f, 1.4f, 9f), 3.0f, 5.0f, AudioReverbPreset.Livingroom);
        Zone(root, "Barn", new Vector3(9f, 1.4f, -2.5f), 2.8f, 5.2f, AudioReverbPreset.Hallway);
        // A small earth cellar: short and dull. The Cave preset rang for ~3 s and made every step boom.
        AudioReverbZone cellar = Zone(root, "Cellar", new Vector3(9f, -1.5f, -2.5f), 2.5f, 4.8f, AudioReverbPreset.User);
        ApplyCellarReverb(cellar);
        Zone(root, "Attic", new Vector3(5.6f, 3.6f, 5.8f), 2.6f, 5.0f, AudioReverbPreset.Room);

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Room reverb zones built.");
    }

    /// <summary>Short, damped reverb for the cellar (shared with the scene fix-up menu).</summary>
    public static void ApplyCellarReverb(AudioReverbZone z)
    {
        z.reverbPreset = AudioReverbPreset.User;
        z.room = -1300;
        z.roomHF = -900;
        z.decayTime = 0.85f;
        z.decayHFRatio = 0.5f;
        z.reflections = -1400;
        z.reflectionsDelay = 0.01f;
        z.reverb = -800;
        z.reverbDelay = 0.02f;
        z.diffusion = 80f;
        z.density = 90f;
    }

    private static AudioReverbZone Zone(GameObject root, string name, Vector3 pos, float min, float max, AudioReverbPreset preset)
    {
        GameObject g = new GameObject("Reverb_" + name);
        g.transform.SetParent(root.transform, false);
        g.transform.localPosition = pos;
        AudioReverbZone z = g.AddComponent<AudioReverbZone>();
        z.minDistance = min; z.maxDistance = max; z.reverbPreset = preset;
        return z;
    }
}
