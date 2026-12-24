using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the three bodies the encounters and the hunt share ("EncounterActors": Karakoncolos, the Frozen, the
/// child) and the "HuntDirector" object, and wires them. Safe to run again: the objects and their components are
/// kept (other references survive), only the figures under them are rebuilt. World units, scene root, scale 1.
/// Menu: Zemheri / Build / Encounter Actors.
/// </summary>
public static class ActorBuilder
{
    private const string ActorsName = "EncounterActors";
    private const string HuntName = "HuntDirector";
    private const string OldManDir = "Assets/ThirdParty/AssetStore/OldManZombie";
    private const string OldManModel = OldManDir + "/OldManZombie.fbx";
    private const string SkinMaterial = OldManDir + "/OldManZombie_Skin_MAT_URP_V1.mat";
    private const string ClothesMaterial = OldManDir + "/OldManZombie_Clothes_MAT_URP_V1.mat";
    private const string ChildModel = "Assets/_Project/Models/Child/Child.fbx";
    private const string SfxDir = "Assets/_Project/Audio/SFX/";
    private const string AnimDir = "Assets/_Project/Animation";
    private const string RetargetDir = AnimDir + "/Retarget";
    private const string ClipSource = "Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/UAL2_Standard.fbx";
    private const string IdleSourceClip = "Zombie_Idle_Loop";
    private const string WalkSourceClip = "Zombie_Walk_Fwd_Loop";

    private const float KarakoncolosHeight = 2.7f;
    private const float FrozenHeight = 1.75f;
    private const float ChildHeight = 1.15f;
    private static readonly Vector3 Parked = new Vector3(0f, -40f, 0f);

    [MenuItem("Zemheri/Build/Encounter Actors")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }

        EncounterActors actors = FindOrCreate<EncounterActors>(ActorsName);
        Transform root = actors.transform;
        for (int i = root.childCount - 1; i >= 0; i--)
            if (root.GetChild(i).name.StartsWith("Actor_")) Object.DestroyImmediate(root.GetChild(i).gameObject);

        GameObject karakoncolos = BuildKarakoncolos(root);
        GameObject frozen = BuildFrozen(root);
        GameObject child = BuildChild(root);

        SerializedObject so = new SerializedObject(actors);
        so.FindProperty("_karakoncolos").objectReferenceValue = karakoncolos;
        so.FindProperty("_frozen").objectReferenceValue = frozen;
        so.FindProperty("_child").objectReferenceValue = child;
        so.ApplyModifiedPropertiesWithoutUndo();

        BuildHuntDirector(actors);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(actors.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Encounter actors and hunt director built.");
    }

    // An existing component on its own root object is reused so that references to it stay valid.
    private static T FindOrCreate<T>(string name) where T : Component
    {
        T found = Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
        if (found != null && found.gameObject.name != name)
        {
            Object.DestroyImmediate(found);
            found = null;
        }
        if (found == null) found = new GameObject(name).AddComponent<T>();
        Transform t = found.transform;
        t.SetParent(null, false);
        t.position = Vector3.zero;
        t.rotation = Quaternion.identity;
        t.localScale = Vector3.one;
        found.gameObject.SetActive(true);
        return found;
    }

    private static GameObject Holder(Transform root, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root, false);
        return go;
    }

    // Figures are built at the origin while active, then parked far below the house and switched off.
    private static void Park(GameObject actor)
    {
        actor.transform.localPosition = Parked;
        actor.SetActive(false);
    }

    // ------------------------------------------------------------------ figures

    private static GameObject BuildKarakoncolos(Transform root)
    {
        if (!MonsterBuilder.Available) { Debug.LogWarning("[Zemheri] Monster FBX missing: no Karakoncolos actor."); return null; }
        GameObject actor = Holder(root, "Actor_Karakoncolos");
        GameObject body = MonsterBuilder.Attach(actor.transform, false, KarakoncolosHeight);
        Animator animator = body.GetComponent<Animator>();
        if (animator != null) animator.applyRootMotion = false;
        Park(actor);
        return actor;
    }

    private static GameObject BuildFrozen(Transform root)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OldManModel);
        if (prefab == null) { Debug.LogWarning("[Zemheri] Missing " + OldManModel + ": no Frozen actor."); return null; }
        ShrinkTextures();

        GameObject actor = Holder(root, "Actor_Frozen");
        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.name = "OldMan";
        model.transform.SetParent(actor.transform, false);

        Dress(model);

        Animator animator = model.GetComponent<Animator>();
        if (animator == null) animator = model.AddComponent<Animator>();
        Avatar avatar = LoadAvatar(OldManModel);
        if (animator.avatar == null) animator.avatar = avatar;
        bool humanoid = animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman;

        Transform spine = Bone(animator, humanoid, HumanBodyBones.Spine, "spine_01");
        Transform chest = Bone(animator, humanoid, HumanBodyBones.Chest, "spine_02");
        Transform neck = Bone(animator, humanoid, HumanBodyBones.Neck, "neck_01");
        Transform head = Bone(animator, humanoid, HumanBodyBones.Head, "head");
        Transform leftArm = Bone(animator, humanoid, HumanBodyBones.LeftUpperArm, "upperarm_l");
        Transform leftFore = Bone(animator, humanoid, HumanBodyBones.LeftLowerArm, "lowerarm_l");
        Transform leftHand = Bone(animator, humanoid, HumanBodyBones.LeftHand, "hand_l");
        Transform rightArm = Bone(animator, humanoid, HumanBodyBones.RightUpperArm, "upperarm_r");
        Transform rightFore = Bone(animator, humanoid, HumanBodyBones.RightLowerArm, "lowerarm_r");
        Transform rightHand = Bone(animator, humanoid, HumanBodyBones.RightHand, "hand_r");
        Transform leftThigh = Bone(animator, humanoid, HumanBodyBones.LeftUpperLeg, "thigh_l");
        Transform leftCalf = Bone(animator, humanoid, HumanBodyBones.LeftLowerLeg, "calf_l");
        Transform rightThigh = Bone(animator, humanoid, HumanBodyBones.RightUpperLeg, "thigh_r");
        Transform rightCalf = Bone(animator, humanoid, HumanBodyBones.RightLowerLeg, "calf_r");

        FaceForward(model.transform, actor.transform, leftThigh, rightThigh);
        Fit(model, actor.transform, FrozenHeight);

        AnimationClip idle = null, walk = null;
        bool clips = humanoid && TryRetargetClips(out idle, out walk);
        if (clips)
        {
            FaceForward(idle);
            FaceForward(walk);
            animator.runtimeAnimatorController = FrozenController(idle, walk);
        }
        else
        {
            animator.runtimeAnimatorController = null;
            Debug.LogWarning("[Zemheri] Frozen: no retargeted clips (humanoid avatar " + humanoid + "); FrozenPresence animates him in code.");
        }
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        float walkSpeed = clips ? walk.averageSpeed.magnitude : 0f;
        if (walkSpeed < 0.2f) walkSpeed = 0.7f;

        FrozenPresence presence = actor.AddComponent<FrozenPresence>();
        SerializedObject so = new SerializedObject(presence);
        so.FindProperty("_animator").objectReferenceValue = animator;
        so.FindProperty("_hasClips").boolValue = clips;
        so.FindProperty("_walkClipSpeed").floatValue = walkSpeed;
        so.FindProperty("_spine").objectReferenceValue = spine;
        so.FindProperty("_chest").objectReferenceValue = chest;
        so.FindProperty("_neck").objectReferenceValue = neck;
        so.FindProperty("_head").objectReferenceValue = head;
        so.FindProperty("_leftUpperArm").objectReferenceValue = leftArm;
        so.FindProperty("_leftForeArm").objectReferenceValue = leftFore;
        so.FindProperty("_leftHand").objectReferenceValue = leftHand;
        so.FindProperty("_rightUpperArm").objectReferenceValue = rightArm;
        so.FindProperty("_rightForeArm").objectReferenceValue = rightFore;
        so.FindProperty("_rightHand").objectReferenceValue = rightHand;
        so.FindProperty("_leftThigh").objectReferenceValue = leftThigh;
        so.FindProperty("_leftCalf").objectReferenceValue = leftCalf;
        so.FindProperty("_rightThigh").objectReferenceValue = rightThigh;
        so.FindProperty("_rightCalf").objectReferenceValue = rightCalf;
        so.ApplyModifiedPropertiesWithoutUndo();

        if (head == null || leftArm == null || leftThigh == null)
            Debug.LogWarning("[Zemheri] Frozen: some bones were not found on " + OldManModel + ".");
        Park(actor);
        return actor;
    }

    private static GameObject BuildChild(Transform root)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChildModel);
        if (prefab == null)
        {
            Debug.Log("[Zemheri] " + ChildModel + " not found: the child actor slot stays empty.");
            return null;
        }
        GameObject actor = Holder(root, "Actor_Child");
        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.name = "Child";
        model.transform.SetParent(actor.transform, false);
        Animator animator = model.GetComponent<Animator>();
        if (animator == null) animator = model.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.runtimeAnimatorController = ChildController();
        DressChild(model);
        Fit(model, actor.transform, ChildHeight);

        ChildPresence presence = actor.AddComponent<ChildPresence>();
        SerializedObject so = new SerializedObject(presence);
        so.FindProperty("_animator").objectReferenceValue = animator;
        so.FindProperty("_head").objectReferenceValue = Named(model, "Head");
        so.FindProperty("_leftUpperArm").objectReferenceValue = Named(model, "UpperArm_L");
        so.FindProperty("_leftForeArm").objectReferenceValue = Named(model, "LowerArm_L");
        so.FindProperty("_rightUpperArm").objectReferenceValue = Named(model, "UpperArm_R");
        so.FindProperty("_rightForeArm").objectReferenceValue = Named(model, "LowerArm_R");
        so.ApplyModifiedPropertiesWithoutUndo();
        Park(actor);
        return actor;
    }

    // ------------------------------------------------------------------ the child

    private static Transform Named(GameObject model, string name)
    {
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        Debug.LogWarning("[Zemheri] Child: no bone called " + name + ".");
        return null;
    }

    private static RuntimeAnimatorController ChildController()
    {
        ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(ChildModel);
        ModelImporterClipAnimation[] clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
        bool changed = importer.clipAnimations.Length == 0;
        foreach (ModelImporterClipAnimation c in clips)
            if (!c.loopTime) { c.loopTime = true; changed = true; }
        if (changed) { importer.clipAnimations = clips; importer.SaveAndReimport(); }

        AnimationClip idle = null, run = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(ChildModel))
        {
            AnimationClip clip = o as AnimationClip;
            if (clip == null || clip.name.StartsWith("__preview")) continue;
            if (clip.name.EndsWith("Child_Idle")) idle = clip;
            else if (clip.name.EndsWith("Child_Run")) run = clip;
        }
        if (idle == null || run == null) Debug.LogWarning("[Zemheri] Child: idle or run clip missing in " + ChildModel + ".");

        if (!AssetDatabase.IsValidFolder(AnimDir)) AssetDatabase.CreateFolder("Assets/_Project", "Animation");
        string path = AnimDir + "/Child.controller";
        AssetDatabase.DeleteAsset(path);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idleState = sm.AddState("Idle");
        idleState.motion = idle;
        sm.AddState("Run").motion = run;
        sm.defaultState = idleState;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    // The model carries plain slots named Child_*; each gets a cloth texture the project already has.
    private static void DressChild(GameObject model)
    {
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string slot = mats[i] != null ? mats[i].name : string.Empty;
                if (slot.Contains("Knit")) mats[i] = ChildMaterial("Child_Knit", new Color(0.24f, 0.25f, 0.30f), 0.05f, "Fabric048", 3f);
                else if (slot.Contains("Trouser")) mats[i] = ChildMaterial("Child_Trouser", new Color(0.13f, 0.12f, 0.13f), 0.05f, "Fabric030", 3f);
                else if (slot.Contains("Sock")) mats[i] = ChildMaterial("Child_Sock", new Color(0.52f, 0.49f, 0.45f), 0.04f, "Fabric048", 3f);
                else if (slot.Contains("Scarf")) mats[i] = ChildMaterial("Child_Scarf", new Color(0.62f, 0.035f, 0.03f), 0.05f, "Fabric048", 2f);
                else if (slot.Contains("Hair")) mats[i] = ChildMaterial("Child_Hair", new Color(0.035f, 0.028f, 0.025f), 0.38f, null, 1f);
                else if (slot.Contains("Eye")) mats[i] = ChildMaterial("Child_Eye", new Color(0.01f, 0.01f, 0.012f), 0.92f, null, 1f);
                else mats[i] = ChildMaterial("Child_Skin", new Color(0.62f, 0.56f, 0.55f), 0.32f, null, 1f);
            }
            r.sharedMaterials = mats;
        }
    }

    private static Material ChildMaterial(string name, Color tint, float smoothness, string fabric, float tiling)
    {
        const string dir = "Assets/_Project/Materials/Child";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/_Project/Materials", "Child");
        string path = dir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Smoothness", smoothness);
        if (fabric != null)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/ThirdParty/AmbientCG/" + fabric }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                if (p.Contains("NormalGL")) { m.SetTexture("_BumpMap", tex); m.SetFloat("_BumpScale", 1.4f); m.EnableKeyword("_NORMALMAP"); }
                else if (p.Contains("AmbientOcclusion")) { m.SetTexture("_OcclusionMap", tex); m.EnableKeyword("_OCCLUSIONMAP"); }
            }
            m.SetTextureScale("_BaseMap", Vector2.one * tiling);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ the old man

    private static void Dress(GameObject model)
    {
        Material skin = AssetDatabase.LoadAssetAtPath<Material>(SkinMaterial);
        Material clothes = AssetDatabase.LoadAssetAtPath<Material>(ClothesMaterial);
        if (skin == null || clothes == null) { Debug.LogWarning("[Zemheri] OldMan URP materials missing."); return; }
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string name = ((mats[i] != null ? mats[i].name : "") + " " + r.name).ToLowerInvariant();
                string slot = mats[i] != null ? mats[i].name.ToLowerInvariant() : name;
                if (slot.Contains("skin")) mats[i] = skin;
                else if (slot.Contains("cloth")) mats[i] = clothes;
                else mats[i] = name.Contains("cloth") ? clothes : skin;
            }
            r.sharedMaterials = mats;
        }
    }

    private static void ShrinkTextures()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { OldManDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            bool changed = false;
            if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; changed = true; }
            if (path.Contains("_Normal") && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
            if (changed) ti.SaveAndReimport();
        }
    }

    private static Avatar LoadAvatar(string path)
    {
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is Avatar avatar) return avatar;
        return null;
    }

    private static Transform Bone(Animator animator, bool humanoid, HumanBodyBones id, string name)
    {
        Transform bone = humanoid ? animator.GetBoneTransform(id) : null;
        if (bone != null) return bone;
        foreach (Transform t in animator.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    // Turns the model so that the actor's +Z is the way he faces, worked out from where his hips are.
    private static void FaceForward(Transform model, Transform actor, Transform leftThigh, Transform rightThigh)
    {
        if (leftThigh == null || rightThigh == null) return;
        Vector3 right = rightThigh.position - leftThigh.position;
        right.y = 0f;
        if (right.sqrMagnitude < 0.0001f) return;
        Vector3 forward = Vector3.Cross(right.normalized, Vector3.up);
        model.RotateAround(actor.position, Vector3.up, Vector3.SignedAngle(forward, actor.forward, Vector3.up));
    }

    // Scales the model to a height and stands it on the actor's origin.
    private static void Fit(GameObject model, Transform actor, float height)
    {
        Bounds b;
        if (!TryBounds(model, out b) || b.size.y < 0.01f) return;
        model.transform.localScale *= height / b.size.y;
        TryBounds(model, out b);
        model.transform.position += Vector3.up * (actor.position.y - b.min.y);
    }

    private static bool TryBounds(GameObject model, out Bounds bounds)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds();
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return renderers.Length > 0;
    }

    // ------------------------------------------------------------------ clips

    /// <summary>
    /// The CC0 library is imported as Generic (and other builders rely on that), so a temporary copy is imported as
    /// Humanoid, the two muscle clips are saved into the project and the copy is deleted.
    /// </summary>
    private static bool TryRetargetClips(out AnimationClip idle, out AnimationClip walk)
    {
        string idlePath = AnimDir + "/Frozen_Idle.anim";
        string walkPath = AnimDir + "/Frozen_Walk.anim";
        idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(idlePath);
        walk = AssetDatabase.LoadAssetAtPath<AnimationClip>(walkPath);
        if (idle != null && walk != null && idle.isHumanMotion && walk.isHumanMotion) return true;

        if (!AssetDatabase.IsValidFolder(AnimDir)) AssetDatabase.CreateFolder("Assets/_Project", "Animation");
        if (!AssetDatabase.IsValidFolder(RetargetDir)) AssetDatabase.CreateFolder(AnimDir, "Retarget");
        string temp = RetargetDir + "/UAL2_Humanoid.fbx";
        try
        {
            if (AssetImporter.GetAtPath(temp) == null && !AssetDatabase.CopyAsset(ClipSource, temp)) return false;
            ModelImporter mi = AssetImporter.GetAtPath(temp) as ModelImporter;
            if (mi == null) return false;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.SaveAndReimport();

            List<ModelImporterClipAnimation> wanted = new List<ModelImporterClipAnimation>();
            foreach (ModelImporterClipAnimation c in mi.defaultClipAnimations)
            {
                if (!c.name.Contains(IdleSourceClip) && !c.name.Contains(WalkSourceClip)) continue;
                c.loopTime = true;
                c.lockRootRotation = true;
                c.keepOriginalOrientation = true;
                c.lockRootHeightY = true;
                c.keepOriginalPositionY = false;
                c.heightFromFeet = true;
                wanted.Add(c);
            }
            if (wanted.Count == 0) return false;
            mi.clipAnimations = wanted.ToArray();
            mi.SaveAndReimport();

            idle = SaveClip(temp, IdleSourceClip, idlePath, "Frozen_Idle");
            walk = SaveClip(temp, WalkSourceClip, walkPath, "Frozen_Walk");
            return idle != null && walk != null;
        }
        finally
        {
            AssetDatabase.DeleteAsset(RetargetDir);
        }
    }

    // The library's zombie looks down -Z; retargeted as it is, the Frozen walks backwards and shows people his neck.
    private static void FaceForward(AnimationClip clip)
    {
        AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(clip);
        s.loopBlendOrientation = true;
        s.keepOriginalOrientation = true;
        s.orientationOffsetY = 180f;
        AnimationUtility.SetAnimationClipSettings(clip, s);
        EditorUtility.SetDirty(clip);
    }

    private static AnimationClip SaveClip(string fbx, string contains, string path, string name)
    {
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(fbx))
        {
            AnimationClip clip = o as AnimationClip;
            if (clip == null || clip.name.StartsWith("__preview") || !clip.name.Contains(contains) || !clip.isHumanMotion) continue;
            AssetDatabase.DeleteAsset(path);
            AnimationClip copy = Object.Instantiate(clip);
            copy.name = name;
            AssetDatabase.CreateAsset(copy, path);
            return copy;
        }
        return null;
    }

    private static RuntimeAnimatorController FrozenController(AnimationClip idle, AnimationClip walk)
    {
        string path = AnimDir + "/Frozen.controller";
        AssetDatabase.DeleteAsset(path);
        AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(path);
        c.AddParameter(new AnimatorControllerParameter { name = "Pace", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        AnimatorStateMachine sm = c.layers[0].stateMachine;
        AnimatorState idleState = sm.AddState("Idle");
        idleState.motion = idle;
        idleState.speed = 0.45f;          // nothing about him is quick
        AnimatorState walkState = sm.AddState("Walk");
        walkState.motion = walk;
        walkState.speedParameterActive = true;
        walkState.speedParameter = "Pace";
        sm.defaultState = idleState;
        EditorUtility.SetDirty(c);
        return c;
    }

    // ------------------------------------------------------------------ hunt director

    private static void BuildHuntDirector(EncounterActors actors)
    {
        HuntDirector hunt = FindOrCreate<HuntDirector>(HuntName);
        SerializedObject so = new SerializedObject(hunt);
        so.FindProperty("_actors").objectReferenceValue = actors;

        if (MonsterBuilder.Available)
        {
            Material material;
            RuntimeAnimatorController idle, run;
            MonsterBuilder.Prepare(out material, out idle, out run);
            so.FindProperty("_karakoncolosIdle").objectReferenceValue = idle;
            so.FindProperty("_karakoncolosRun").objectReferenceValue = run;
        }

        // Single clips: the field name in snake_case is the file name (_monsterStingDark -> monster_sting_dark).
        SerializedProperty p = so.GetIterator();
        bool enter = true;
        while (p.NextVisible(enter))
        {
            enter = false;
            if (p.propertyType != SerializedPropertyType.ObjectReference || p.type != "PPtr<$AudioClip>") continue;
            string file = Snake(p.name);
            AudioClip clip = Sfx(file);
            for (int take = 1; clip == null && take <= 4; take++) clip = Sfx(file + "_" + take);   // SoundVariantBank picks among the takes
            if (clip != null) p.objectReferenceValue = clip;
            else Debug.Log("[Zemheri] Hunt: no sound file for " + p.name + " yet.");
        }

        List<AudioClip> steps = new List<AudioClip>();
        for (int i = 1; i <= 5; i++)
        {
            AudioClip clip = Sfx("step_wood_" + i);
            if (clip != null) steps.Add(clip);
        }
        SerializedProperty array = so.FindProperty("_stepWood");
        array.arraySize = steps.Count;
        for (int i = 0; i < steps.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = steps[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static AudioClip Sfx(string name)
    {
        foreach (string extension in new[] { ".wav", ".mp3", ".ogg" })
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + name + extension);
            if (clip != null) return clip;
        }
        return null;
    }

    private static string Snake(string field)
    {
        StringBuilder sb = new StringBuilder();
        foreach (char c in field.TrimStart('_'))
        {
            if (char.IsUpper(c) && sb.Length > 0) sb.Append('_');
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }
}
