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
        foreach (string n in new[] { "Figure_Window", "Figure_Door", "Figure_Behind", "Figure_Peeker", "Figure_Stalker" })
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
        mat.SetColor("_BaseColor", new Color(0.46f, 0.42f, 0.40f));   // dark sunken skin that blends horrifyingly into pitch shadows
        mat.SetTexture("_BumpMap", normal);
        mat.EnableKeyword("_NORMALMAP");
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.28f);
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
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;   // casts massive terrifying shadows in flashlight beams!
        }
        AttachEerieEyes(m.transform);
        AttachIronWoolComb(m.transform);
        Animator a = m.GetComponent<Animator>();
        if (a == null) a = m.AddComponent<Animator>();
        a.runtimeAnimatorController = running ? run : idle;
        // AlwaysAnimate prevents frozen frames when the player whips around to face the monster behind them!
        a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        return m;
    }

    /// <summary>Equips Karakoncolos with its folkloric dark iron wool comb in its right hand.</summary>
    private static void AttachIronWoolComb(Transform monsterRoot)
    {
        Material ironMat = AssetDatabase.LoadAssetAtPath<Material>(OutDir + "Monster_IronComb.mat");
        if (ironMat == null)
        {
            ironMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(ironMat, OutDir + "Monster_IronComb.mat");
        }
        ironMat.SetColor("_BaseColor", new Color(0.16f, 0.17f, 0.20f));
        ironMat.SetFloat("_Metallic", 0.85f);
        ironMat.SetFloat("_Smoothness", 0.52f);
        EditorUtility.SetDirty(ironMat);

        Transform handBone = null;
        foreach (Transform t in monsterRoot.GetComponentsInChildren<Transform>(true))
        {
            string ln = t.name.ToLowerInvariant();
            if ((ln.Contains("hand") || ln.Contains("wrist") || ln.Contains("palm")) && (ln.Contains("r") || ln.Contains("right")))
            {
                handBone = t;
                break;
            }
        }

        GameObject comb = new GameObject("Monster_IronComb");
        if (handBone != null)
        {
            comb.transform.SetParent(handBone, false);
            comb.transform.localPosition = new Vector3(0.02f, 0.04f, 0.04f);
            comb.transform.localEulerAngles = new Vector3(15f, 80f, 10f);
            comb.transform.localScale = Vector3.one * 0.85f;
        }
        else
        {
            comb.transform.SetParent(monsterRoot, false);
            comb.transform.localPosition = new Vector3(0.42f, 0.88f, 0.28f);
            comb.transform.localEulerAngles = new Vector3(18f, 12f, -15f);
        }

        GameObject spine = GameObject.CreatePrimitive(PrimitiveType.Cube);
        spine.name = "Spine";
        Object.DestroyImmediate(spine.GetComponent<Collider>());
        spine.transform.SetParent(comb.transform, false);
        spine.transform.localScale = new Vector3(0.035f, 0.032f, 0.24f);
        spine.GetComponent<MeshRenderer>().sharedMaterial = ironMat;

        for (int i = 0; i < 6; i++)
        {
            float z = Mathf.Lerp(-0.10f, 0.10f, i / 5f);
            GameObject tooth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tooth.name = "Tooth_" + i;
            Object.DestroyImmediate(tooth.GetComponent<Collider>());
            tooth.transform.SetParent(comb.transform, false);
            tooth.transform.localPosition = new Vector3(0f, -0.065f, z);
            tooth.transform.localScale = new Vector3(0.010f, 0.11f, 0.010f);
            tooth.GetComponent<MeshRenderer>().sharedMaterial = ironMat;
        }
    }

    /// <summary>Adds two faint, deeply unsettling pale sunken eyes so the entity is terrifying even in near-total darkness.</summary>
    private static void AttachEerieEyes(Transform monsterRoot)
    {
        const string eyeMatPath = "Assets/_Project/Materials/Monster_Eyes.mat";
        Material eyeMat = AssetDatabase.LoadAssetAtPath<Material>(eyeMatPath);
        if (eyeMat == null)
        {
            eyeMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(eyeMat, eyeMatPath);
        }
        eyeMat.SetColor("_BaseColor", new Color(0.76f, 0.86f, 0.95f) * 1.18f);
        EditorUtility.SetDirty(eyeMat);

        // Parent directly onto the animated skull bone (parent of "Jaw" in OpenGameArt HorrorMonster rig)
        // so the sunken pale eyes track head sway and running animation perfectly inside the sockets!
        Transform headParent = monsterRoot;
        Vector3 baseOffset = new Vector3(0f, 1.86f, 0.14f);
        float eyeSep = 0.040f;
        float eyeSize = 0.015f;
        foreach (Transform t in monsterRoot.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Jaw" && t.parent != null)
            {
                headParent = t.parent;
                baseOffset = new Vector3(0f, 0.082f, 0.092f);
                eyeSep = 0.030f;
                eyeSize = 0.013f;
                break;
            }
            if (t.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                headParent = t;
                baseOffset = new Vector3(0f, 0.06f, 0.11f);
            }
        }

        foreach (float side in new[] { -eyeSep, eyeSep })
        {
            GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            eye.name = side < 0f ? "Eye_L" : "Eye_R";
            Object.DestroyImmediate(eye.GetComponent<Collider>());
            eye.transform.SetParent(headParent, false);
            eye.transform.localPosition = baseOffset + new Vector3(side, 0f, 0f);
            eye.transform.localScale = Vector3.one * eyeSize;
            MeshRenderer mr = eye.GetComponent<MeshRenderer>();
            mr.sharedMaterial = eyeMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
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
