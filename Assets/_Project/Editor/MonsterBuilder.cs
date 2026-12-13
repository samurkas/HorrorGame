using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Sets up the CC0 flesh-creature (OpenGameArt "3D Horror Game Monster", HorrorGameMaker.com): texture import
/// settings, a URP material, looping animator controllers (idle / run) and the instance helper used by the
/// figure builders. ThirdParty files are never edited; everything is configured through importers and wrappers.
/// </summary>
public static class MonsterBuilder
{
    private const string Dir = "Assets/ThirdParty/OpenGameArt/HorrorMonster/";
    private const string OutDir = "Assets/_Project/Materials/";

    [MenuItem("Zemheri/Build/Monster Figures (flesh creature)")]
    public static void ReplaceFigures()
    {
        if (!Available) { Debug.LogWarning("[Zemheri] Monster FBX missing."); return; }
        foreach (string n in new[] { "Figure_Window", "Figure_Door", "Figure_Behind", "Figure_Stalker" })
        {
            GameObject f = GameObject.Find(n);
            if (f == null) { f = FindInactive(n); }
            if (f == null) { Debug.LogWarning("[Zemheri] Missing " + n); continue; }
            for (int i = f.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(f.transform.GetChild(i).gameObject);
            Attach(f.transform, n == "Figure_Stalker", 1.8f);
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Monster figures replaced.");
    }

    private static GameObject FindInactive(string name)
    {
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            if (t.name == name && t.gameObject.scene.IsValid()) return t.gameObject;
        return null;
    }

    public static bool Available => AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "Idle.fbx") != null;

    /// <summary>Creates (or reuses) the material and the two controllers. Safe to call repeatedly.</summary>
    public static void Prepare(out Material mat, out RuntimeAnimatorController idle, out RuntimeAnimatorController run)
    {
        Texture2D albedo = Tex("test_StingrayPBS1SG_AlbedoTransparency.png", false);
        Texture2D metal = Tex("test_StingrayPBS1SG_MetallicSmoothness.png", false);
        Texture2D normal = Tex("test_StingrayPBS1SG_Normal.png", true);

        string matPath = OutDir + "Monster_Flesh.mat";
        mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.SetTexture("_BaseMap", albedo);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_BumpMap", normal);
        mat.EnableKeyword("_NORMALMAP");
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.35f);
        mat.SetFloat("_Cull", 0f);   // two-sided: the mesh has open edges
        EditorUtility.SetDirty(mat);
        if (metal != null) { /* smoothness comes from the albedo alpha in the source; kept as a constant for the dark look */ }

        SetLoop("Idle.fbx");
        SetLoop("Run.fbx");
        idle = Controller("Monster_Idle", "Idle.fbx");
        run = Controller("Monster_Run", "Run.fbx");
    }

    /// <summary>Puts the creature under <paramref name="root"/> (feet on the root's origin, facing the root's +Z).</summary>
    public static GameObject Attach(Transform root, bool running, float height)
    {
        Material mat; RuntimeAnimatorController idle, run;
        Prepare(out mat, out idle, out run);
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + (running ? "Run.fbx" : "Idle.fbx"));
        GameObject m = (GameObject)PrefabUtility.InstantiatePrefab(src);
        m.name = "Karakoncolos";
        m.transform.SetParent(root, false);
        m.transform.localRotation = Quaternion.identity;
        m.transform.localScale = Vector3.one * (height / 2.17f);
        foreach (Renderer r in m.GetComponentsInChildren<Renderer>())
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Animator a = m.GetComponent<Animator>();
        if (a == null) a = m.AddComponent<Animator>();
        a.runtimeAnimatorController = running ? run : idle;
        a.cullingMode = AnimatorCullingMode.CullCompletely;
        return m;
    }

    private static Texture2D Tex(string file, bool normal)
    {
        string path = Dir + file;
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return null;
        bool changed = false;
        TextureImporterType want = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (ti.textureType != want) { ti.textureType = want; changed = true; }
        if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; changed = true; }   // 4K sources: 2K is plenty
        if (!ti.crunchedCompression) { ti.crunchedCompression = true; ti.compressionQuality = 60; changed = true; }
        if (changed) ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void SetLoop(string fbx)
    {
        ModelImporter mi = AssetImporter.GetAtPath(Dir + fbx) as ModelImporter;
        if (mi == null) return;
        ModelImporterClipAnimation[] clips = mi.clipAnimations;
        if (clips == null || clips.Length == 0) clips = mi.defaultClipAnimations;
        bool changed = false;
        for (int i = 0; i < clips.Length; i++) if (!clips[i].loopTime) { clips[i].loopTime = true; changed = true; }
        if (!changed) return;
        mi.clipAnimations = clips;
        mi.SaveAndReimport();
    }

    private static RuntimeAnimatorController Controller(string name, string fbx)
    {
        string path = OutDir + name + ".controller";
        AnimatorController c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (c != null) return c;
        AnimationClip clip = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(Dir + fbx))
            if (o is AnimationClip ac && !ac.name.StartsWith("__preview")) clip = ac;
        c = AnimatorController.CreateAnimatorControllerAtPath(path);
        AnimatorState s = c.layers[0].stateMachine.AddState(name);
        s.motion = clip;
        c.layers[0].stateMachine.defaultState = s;
        return c;
    }
}
