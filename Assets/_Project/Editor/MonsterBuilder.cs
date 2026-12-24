using System.Collections.Generic;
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
            Attach(f.transform, n == "Figure_Stalker", Height(n));
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Monster figures replaced.");
    }

    /// <summary>
    /// Tall and starved: it has to stoop under the front door's lintel, and at the window it fills the pane.
    /// </summary>
    private static float Height(string figure)
    {
        switch (figure)
        {
            case "Figure_Door": return 2.12f;
            case "Figure_Window": return 2.2f;
            case "Figure_Stalker": return 2.25f;
            default: return 2.15f;
        }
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
        Transform skull = Find(m.transform, "joint4", null);
        Transform jaw = Find(m.transform, "Jaw", null);
        // The upper face is skinned to joint20 (under joint19, under the skull joint4): the eyes ride on it.
        Transform face = Find(m.transform, "joint20", null);
        Renderer[] eyes = AttachEyes(m.transform, face != null ? face : skull, m.GetComponentInChildren<SkinnedMeshRenderer>());
        AttachIronWoolComb(m.transform);
        AttachClaws(m.transform);
        AttachFur(m);
        Animator a = m.GetComponent<Animator>();
        if (a == null) a = m.AddComponent<Animator>();
        a.runtimeAnimatorController = running ? run : idle;
        // AlwaysAnimate prevents frozen frames when the player whips around to face the monster behind them!
        a.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        MonsterPresence presence = m.AddComponent<MonsterPresence>();
        SerializedObject so = new SerializedObject(presence);
        so.FindProperty("_animator").objectReferenceValue = a;
        so.FindProperty("_skull").objectReferenceValue = skull;
        so.FindProperty("_jaw").objectReferenceValue = jaw;
        SerializedProperty ep = so.FindProperty("_eyes");
        ep.arraySize = eyes.Length;
        for (int i = 0; i < eyes.Length; i++) ep.GetArrayElementAtIndex(i).objectReferenceValue = eyes[i];
        so.ApplyModifiedPropertiesWithoutUndo();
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

        Transform handBone = Find(monsterRoot, "joint13", "Clav_R");

        GameObject comb = new GameObject("Monster_IronComb");
        if (handBone != null)
        {
            // Placed in the bind pose in world space (held under the palm, teeth down), then parented, so the
            // bone's own axes do not matter.
            comb.transform.SetParent(monsterRoot, false);
            comb.transform.position = handBone.position - monsterRoot.up * 0.06f * monsterRoot.lossyScale.y;
            comb.transform.rotation = monsterRoot.rotation;
            comb.transform.localScale = Vector3.one * 0.85f;
            comb.transform.SetParent(handBone, true);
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

    /// <summary>Finds <paramref name="name"/> under <paramref name="root"/>, optionally only below a bone called <paramref name="under"/>.</summary>
    private static Transform Find(Transform root, string name, string under)
    {
        Transform scope = root;
        if (under != null)
        {
            scope = null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == under) { scope = t; break; }
            if (scope == null) return null;
        }
        foreach (Transform t in scope.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }

    /// <summary>
    /// Two small eyes in the sockets, on the skull bone so they follow every twitch. Unlit, coloured at runtime by
    /// MonsterPresence: dull embers in the dark, a red flare when the flashlight finds them.
    /// </summary>
    private static Renderer[] AttachEyes(Transform monsterRoot, Transform skull, SkinnedMeshRenderer body)
    {
        const string eyeMatPath = "Assets/_Project/Materials/Monster_Eyes.mat";
        Material eyeMat = AssetDatabase.LoadAssetAtPath<Material>(eyeMatPath);
        if (eyeMat == null)
        {
            eyeMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(eyeMat, eyeMatPath);
        }
        eyeMat.SetColor("_BaseColor", new Color(1f, 0.12f, 0.04f) * 0.18f);
        eyeMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/Monster_Eye.png"));   // Tools/gen_monster_eye.py
        Mesh dome = EyeDome();
        EditorUtility.SetDirty(eyeMat);

        Renderer[] eyes = new Renderer[2];
        float s = monsterRoot.lossyScale.y;
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            eye.name = i == 0 ? "Eye_L" : "Eye_R";
            Object.DestroyImmediate(eye.GetComponent<Collider>());
            // Sockets just under the brow at the front of the narrow skull, in mesh space; the bone's bind pose
            // carries them into bone space (the FBX's default pose is not the bind pose, so world placement drifts).
            Vector3 meshPoint = new Vector3(side * 0.036f, 1.758f, 0.098f);
            eye.GetComponent<MeshFilter>().sharedMesh = dome;
            int bi = body != null && skull != null ? System.Array.IndexOf(body.bones, skull) : -1;
            if (bi >= 0)
            {
                eye.transform.SetParent(skull, false);
                eye.transform.localPosition = body.sharedMesh.bindposes[bi].MultiplyPoint3x4(meshPoint);
                eye.transform.localRotation = body.sharedMesh.bindposes[bi].rotation * Quaternion.Euler(0f, side * 7f, 0f);
                eye.transform.localScale = Vector3.one * 0.02f * s / Mathf.Max(1e-4f, skull.lossyScale.x);
            }
            else
            {
                eye.transform.SetParent(monsterRoot, false);
                eye.transform.localPosition = meshPoint;
                eye.transform.localScale = Vector3.one * 0.018f;
            }
            MeshRenderer mr = eye.GetComponent<MeshRenderer>();
            mr.sharedMaterial = eyeMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            eyes[i] = mr;
        }
        return eyes;
    }

    /// <summary>A flattened half ball facing +Z with the picture projected from the front, so that the pupil sits in the middle.</summary>
    private static Mesh EyeDome()
    {
        const string path = OutDir + "Monster_EyeDome.asset";
        const int rings = 8, sides = 24;
        List<Vector3> v = new List<Vector3> { new Vector3(0f, 0f, 0.36f) };
        List<Vector2> uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
        List<int> tris = new List<int>();
        for (int r = 1; r <= rings; r++)
        {
            float a = r / (float)rings * Mathf.PI * 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float b = i / (float)sides * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(b) * Mathf.Sin(a) * 0.5f, Mathf.Sin(b) * Mathf.Sin(a) * 0.5f, Mathf.Cos(a) * 0.36f);
                v.Add(p);
                uv.Add(new Vector2(0.5f - p.x, 0.5f + p.y));
                int here = 1 + (r - 1) * sides + i, next = 1 + (r - 1) * sides + (i + 1) % sides;
                if (r == 1) { tris.Add(0); tris.Add(here); tris.Add(next); }
                else
                {
                    int up = here - sides, upNext = next - sides;
                    tris.Add(up); tris.Add(here); tris.Add(next);
                    tris.Add(up); tris.Add(next); tris.Add(upNext);
                }
            }
        }
        Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool fresh = m == null;
        if (fresh) m = new Mesh();
        m.Clear();
        m.name = "Monster_EyeDome";
        m.SetVertices(v);
        m.SetUVs(0, uv);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Long black nails on every fingertip, along the direction of the last finger bone.</summary>
    private static void AttachClaws(Transform monsterRoot)
    {
        Material nail = AssetDatabase.LoadAssetAtPath<Material>(OutDir + "Monster_Nail.mat");
        if (nail == null)
        {
            nail = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(nail, OutDir + "Monster_Nail.mat");
        }
        nail.SetColor("_BaseColor", new Color(0.03f, 0.025f, 0.02f));
        nail.SetFloat("_Smoothness", 0.7f);
        EditorUtility.SetDirty(nail);

        foreach (Transform t in monsterRoot.GetComponentsInChildren<Transform>(true))
        {
            if ((t.name != "joint25" && t.name != "joint29" && t.name != "Thumb3" && t.name != "joint32") || t.parent == null) continue;
            Vector3 dir = (t.position - t.parent.position).normalized;
            if (dir.sqrMagnitude < 0.5f) continue;
            float len = 0.1f * monsterRoot.lossyScale.y;
            GameObject claw = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            claw.name = "Claw";
            Object.DestroyImmediate(claw.GetComponent<Collider>());
            claw.transform.SetParent(monsterRoot, true);
            claw.transform.position = t.position + dir * len * 0.45f;
            claw.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir);
            claw.transform.localScale = new Vector3(0.012f, len * 0.5f / monsterRoot.lossyScale.y, 0.009f);
            claw.transform.SetParent(t, true);
            MeshRenderer mr = claw.GetComponent<MeshRenderer>();
            mr.sharedMaterial = nail;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    // ------------------------------------------------------------------ fur

    private const int FurShells = 5;

    /// <summary>
    /// Matted dark hair over the body (the folklore's "kıllı" Karakoncolos), as shells: copies of the skinned
    /// mesh pushed out along the normals and a little downward, each cut out of a strand-noise texture at a
    /// higher threshold, so fewer strands reach the outer shells. Face, hands and feet stay bare.
    /// </summary>
    private static void AttachFur(GameObject monster)
    {
        SkinnedMeshRenderer body = monster.GetComponentInChildren<SkinnedMeshRenderer>();
        if (body == null) return;
        GameObject furGo = new GameObject("Fur");
        furGo.transform.SetParent(body.transform.parent, false);
        furGo.transform.localPosition = body.transform.localPosition;
        furGo.transform.localRotation = body.transform.localRotation;
        furGo.transform.localScale = body.transform.localScale;
        SkinnedMeshRenderer fur = furGo.AddComponent<SkinnedMeshRenderer>();
        fur.sharedMesh = FurMesh(body.sharedMesh, body.bones);
        fur.bones = body.bones;
        fur.rootBone = body.rootBone;
        fur.localBounds = body.localBounds;
        fur.sharedMaterials = FurMaterials();
        fur.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static Mesh FurMesh(Mesh src, Transform[] bones)
    {
        // One fur mesh per source file (Idle.fbx / Run.fbx carry their own copy of the body).
        string tag = System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(src));
        string path = "Assets/_Project/Models/Monster_Fur_" + tag + ".asset";
        bool[] bare = new bool[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            Transform b = bones[i];
            if (b == null) { bare[i] = true; continue; }
            string n = b.name;
            bool hand = false;
            for (Transform p = b; p != null; p = p.parent) if (p.name == "joint13") { hand = true; break; }
            bare[i] = hand || n == "Jaw" || n == "joint18" || n == "joint19" || n == "joint20" || n == "joint8" || n == "joint9" || n == "joint65";
        }

        Vector3[] v = src.vertices;
        Vector3[] nrm = src.normals;
        Vector2[] uv = src.uv;
        BoneWeight[] bw = src.boneWeights;
        int count = v.Length;
        bool[] keep = new bool[count];
        float[] droop = new float[count];
        for (int i = 0; i < count; i++)
        {
            BoneWeight w = bw[i];
            int dom = w.boneIndex0; float best = w.weight0;
            if (w.weight1 > best) { best = w.weight1; dom = w.boneIndex1; }
            if (w.weight2 > best) { best = w.weight2; dom = w.boneIndex2; }
            if (w.weight3 > best) { dom = w.boneIndex3; }
            keep[i] = dom >= 0 && dom < bare.Length && !bare[dom];
            string dn = dom >= 0 && dom < bones.Length && bones[dom] != null ? bones[dom].name : "";
            droop[i] = dn == "joint4" || dn == "joint15" || dn == "joint16" ? 0.05f : 0.6f;
        }

        var verts = new Vector3[count * FurShells];
        var norms = new Vector3[count * FurShells];
        var uvs = new Vector2[count * FurShells];
        var weights = new BoneWeight[count * FurShells];
        for (int k = 0; k < FurShells; k++)
        {
            float h = Mathf.Lerp(0.006f, 0.085f, k / (float)(FurShells - 1));
            for (int i = 0; i < count; i++)
            {
                int j = k * count + i;
                // Out along the normal, sagging a little: hair that hangs, not a hedgehog.
                verts[j] = v[i] + nrm[i] * h + Vector3.down * h * droop[i];
                norms[j] = nrm[i];
                uvs[j] = uv[i];
                weights[j] = bw[i];
            }
        }

        Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool create = m == null;
        if (create) m = new Mesh();
        m.Clear();
        m.name = "Monster_Fur_" + tag;
        m.vertices = verts;
        m.normals = norms;
        m.uv = uvs;
        m.boneWeights = weights;
        m.bindposes = src.bindposes;
        m.subMeshCount = FurShells;
        int[] tris = src.triangles;
        for (int k = 0; k < FurShells; k++)
        {
            var list = new System.Collections.Generic.List<int>(tris.Length);
            for (int t = 0; t + 2 < tris.Length; t += 3)
                if (keep[tris[t]] && keep[tris[t + 1]] && keep[tris[t + 2]])
                {
                    list.Add(k * count + tris[t]); list.Add(k * count + tris[t + 1]); list.Add(k * count + tris[t + 2]);
                }
            m.SetTriangles(list, k);
        }
        m.RecalculateBounds();
        if (create)
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Models")) AssetDatabase.CreateFolder("Assets/_Project", "Models");
            AssetDatabase.CreateAsset(m, path);
        }
        else EditorUtility.SetDirty(m);
        return m;
    }

    private static Material[] FurMaterials()
    {
        Texture2D strands = FurTexture();
        var mats = new Material[FurShells];
        for (int k = 0; k < FurShells; k++)
        {
            float t = k / (float)(FurShells - 1);
            string path = OutDir + "Monster_Fur_" + k + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", strands);
            m.SetTextureScale("_BaseMap", new Vector2(6f, 3f));
            m.SetColor("_BaseColor", Color.Lerp(new Color(0.016f, 0.013f, 0.011f), new Color(0.055f, 0.044f, 0.036f), t));
            m.SetFloat("_Smoothness", 0.12f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_AlphaClip", 1f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cutoff", Mathf.Lerp(0.3f, 0.86f, t));
            m.SetFloat("_Cull", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest + k;
            EditorUtility.SetDirty(m);
            mats[k] = m;
        }
        return mats;
    }

    /// <summary>Strand noise: clumps of hair (alpha) with a little shade variation, tileable.</summary>
    private static Texture2D FurTexture()
    {
        const string path = "Assets/_Project/Textures/Monster_FurStrands.png";
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var rng = new System.Random(1985);
        // Per column a strand strength (so hair reads as long lines along V), broken up by matted clumps.
        float[] column = new float[size];
        for (int x = 0; x < size; x++) column[x] = (float)rng.NextDouble();
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float clump = Mathf.PerlinNoise(x * 0.05f + 3.1f, y * 0.018f);
                float wobble = column[(x + (int)(Mathf.PerlinNoise(y * 0.04f, x * 0.01f) * 6f)) % size];
                float a = Mathf.Clamp01(wobble * 0.7f + clump * 0.55f - 0.12f + ((float)rng.NextDouble() - 0.5f) * 0.12f);
                float shade = 0.7f + 0.3f * wobble;
                tex.SetPixel(x, y, new Color(shade, shade * 0.94f, shade * 0.88f, a));
            }
        tex.Apply();
        if (!AssetDatabase.IsValidFolder("Assets/_Project/Textures")) AssetDatabase.CreateFolder("Assets/_Project", "Textures");
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.alphaIsTransparency = false;
        ti.mipmapEnabled = true;
        ti.mipMapsPreserveCoverage = true;
        ti.alphaTestReferenceValue = 0.5f;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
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
