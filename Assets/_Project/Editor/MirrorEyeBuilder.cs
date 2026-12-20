using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Sets the mother's eye into the cracked corridor mirror: a quad just in front of the reflection (behind the
/// crack overlay) drawn by Zemheri/MirrorEye, and the MirrorEye stare watcher on the mirror. Safe to run again.
/// </summary>
public static class MirrorEyeBuilder
{
    private const string Sfx = "Assets/_Project/Audio/SFX/";

    [MenuItem("Zemheri/Build/Mirror Eye")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }
        PlanarMirror mirror = Object.FindAnyObjectByType<PlanarMirror>(FindObjectsInactive.Include);
        if (mirror == null) { Debug.LogWarning("[Zemheri] No PlanarMirror in the open scene."); return; }
        Transform glass = mirror.transform.Find("MirrorGlass");
        if (glass == null) { Debug.LogWarning("[Zemheri] Mirror has no MirrorGlass."); return; }

        Transform old = mirror.transform.Find("MotherEye");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        MirrorEye oldEye = mirror.GetComponent<MirrorEye>();
        if (oldEye != null) Object.DestroyImmediate(oldEye);

        Material mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mirror_MotherEye.mat");
        if (mat == null)
        {
            mat = new Material(Shader.Find("Zemheri/MirrorEye")) { name = "Mirror_MotherEye" };
            AssetDatabase.CreateAsset(mat, "Assets/_Project/Materials/Mirror_MotherEye.mat");
        }
        mat.shader = Shader.Find("Zemheri/MirrorEye");
        mat.SetFloat("_Blood", 0.85f);
        mat.SetFloat("_Brightness", 0.8f);
        EditorUtility.SetDirty(mat);

        Vector3 normal = -mirror.transform.forward;
        Bounds b = glass.GetComponent<Renderer>().bounds;
        Vector3 right = Vector3.Cross(Vector3.up, normal).normalized;
        float glassWidth = Mathf.Abs(Vector3.Dot(b.size, right));
        float width = Mathf.Min(glassWidth * 0.95f, 0.78f);

        GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Quad);
        eye.name = "MotherEye";
        Object.DestroyImmediate(eye.GetComponent<Collider>());
        eye.transform.SetParent(mirror.transform, true);
        eye.transform.position = b.center + normal * 0.006f + Vector3.up * b.size.y * 0.06f;
        eye.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up);
        Vector3 ls = mirror.transform.lossyScale;
        eye.transform.localScale = new Vector3(width / ls.x, width * 0.5f / ls.y, 1f / ls.z);
        Renderer r = eye.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.enabled = false;

        MirrorEye watcher = mirror.gameObject.AddComponent<MirrorEye>();
        SerializedObject so = new SerializedObject(watcher);
        so.FindProperty("_eye").objectReferenceValue = r;
        so.FindProperty("_mirror").objectReferenceValue = mirror;
        so.FindProperty("_glass").objectReferenceValue = glass;
        so.FindProperty("_whisper").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Voice/tr/N01_DOOR_MOTHER_03.mp3");
        so.FindProperty("_breath").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "monster_breath_close.wav");
        so.FindProperty("_crack").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "mirror_crack.wav");
        so.FindProperty("_hud").objectReferenceValue = Object.FindAnyObjectByType<HudMessages>(FindObjectsInactive.Include);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(mirror.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Mother's eye set into " + mirror.name + " (glass width " + glassWidth.ToString("F2") + " m).");
    }
}
