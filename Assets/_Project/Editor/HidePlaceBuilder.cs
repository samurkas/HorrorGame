using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// Adds the low hiding places under Kitchen_Table and Bed_Grandfather on the finished scaled house:
/// creates HidePlace_Kitchen and HidePlace_Bed beside their furniture with prompt trigger boxes, and
/// splits the west-facing cloth/valance triangles into toggleable HideCloth_Down and HideCloth_Up meshes
/// saved with the prefix "Hide_". Safe to run repeatedly without cutting twice.
/// Menu: Zemheri/Build/Hiding Places.
/// </summary>
public static class HidePlaceBuilder
{
    private const string MeshDir = "Assets/_Project/Models/Generated/";
    private const string SfxDir = "Assets/_Project/Audio/SFX/";
    private const string ClothDownName = "HideCloth_Down";
    private const string ClothUpName = "HideCloth_Up";
    private const string KitchenSpotName = "HidePlace_Kitchen";
    private const string BedSpotName = "HidePlace_Bed";

    private const float TriggerSideMarginWorld = 0.02f;
    private const float TriggerTopInsetWorld = 0.12f;
    private const float CurtainEndFalloffWorld = 0.20f;

    [MenuItem("Zemheri/Build/Hiding Places")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Zemheri] Leave Play mode first."); return; }
        GameObject houseRoot = GameObject.Find("HouseRoot");
        if (houseRoot == null) { Debug.LogWarning("[Zemheri] Hiding places: open the house scene first."); return; }

        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models/Generated");

        AudioClip enterClip = LoadClip("cloth_drag_1.mp3");
        AudioClip exitClip = LoadClip("cloth_drag_2.mp3");
        AudioClip tornClip = LoadClip("cloth_drag_4.mp3");
        AudioClip gaspClip = LoadClip("breath_hold_gasp.wav");

        bool builtKitchen = BuildKitchen(houseRoot.transform, enterClip, exitClip, tornClip, gaspClip, out int kitchenTris);
        bool builtBed = BuildBed(houseRoot.transform, enterClip, exitClip, tornClip, gaspClip, out int bedTris);

        Physics.SyncTransforms();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(houseRoot.scene);
        EditorSceneManager.SaveOpenScenes();

        Debug.Log("[Zemheri] Hiding places: "
            + (builtKitchen ? KitchenSpotName + " (" + kitchenTris + " tris)" : KitchenSpotName + " skipped") + ", "
            + (builtBed ? BedSpotName + " (" + bedTris + " tris)" : BedSpotName + " skipped") + ".");
    }

    // ------------------------------------------------------------------ kitchen table

    private static bool BuildKitchen(
        Transform houseRoot,
        AudioClip enterClip, AudioClip exitClip, AudioClip tornClip, AudioClip gaspClip,
        out int cutTris)
    {
        cutTris = 0;
        Transform table = FindUnder(houseRoot, "Kitchen_Table");
        if (table == null) { Debug.LogWarning("[Zemheri] Hiding places: Kitchen_Table not found."); return false; }

        BoxCollider box = table.GetComponent<BoxCollider>();
        if (box == null) { Debug.LogWarning("[Zemheri] Hiding places: Kitchen_Table has no BoxCollider."); return false; }

        float floorWorldY = table.TransformPoint(box.center - new Vector3(0f, box.size.y * 0.5f, 0f)).y;
        Vector3 zCornerA = table.TransformPoint(box.center - new Vector3(0f, 0f, box.size.z * 0.5f));
        Vector3 zCornerB = table.TransformPoint(box.center + new Vector3(0f, 0f, box.size.z * 0.5f));
        float zEdgeMin = Mathf.Min(zCornerA.z, zCornerB.z);
        float zEdgeMax = Mathf.Max(zCornerA.z, zCornerB.z);

        // Tablecloth west skirt: vertices at the west rim (-hx) and below the tabletop.
        float westMaxX = box.center.x - box.size.x * 0.5f + 0.005f;
        float belowTop = box.center.y + box.size.y * 0.5f - 0.01f;

        SplitCloth(
            table,
            "Hide_KitchenCloth",
            0,
            (a, b, c) =>
            {
                if (a.x > westMaxX || b.x > westMaxX || c.x > westMaxX) return false;
                if (Mathf.Min(a.y, Mathf.Min(b.y, c.y)) >= belowTop) return false;
                Vector3 n = Vector3.Cross(b - a, c - a);
                return Mathf.Abs(n.x) > Mathf.Abs(n.z);
            },
            floorWorldY,
            zEdgeMin,
            zEdgeMax,
            0.62f,
            0.022f,
            0.012f,
            false,
            out GameObject clothDown,
            out GameObject clothUp,
            out cutTris);

        HideSpot spot = CreateSpot(KitchenSpotName, table, box);
        WireSpot(
            spot,
            new Vector3(-0.50f, 0f, 0.03f),
            new Vector3(-1.33f, 0f, 0.05f),
            new Vector3(-1f, 0f, 0f),
            0.55f,
            34f,
            -22f,
            22f,
            "#ui.hide_table",
            "#ui.hide_out",
            enterClip, exitClip, tornClip, gaspClip,
            clothDown, clothUp);
        return true;
    }

    // ------------------------------------------------------------------ grandfather's bed

    private static bool BuildBed(
        Transform houseRoot,
        AudioClip enterClip, AudioClip exitClip, AudioClip tornClip, AudioClip gaspClip,
        out int cutTris)
    {
        cutTris = 0;
        Transform bed = FindUnder(houseRoot, "Bed_Grandfather");
        if (bed == null) { Debug.LogWarning("[Zemheri] Hiding places: Bed_Grandfather not found."); return false; }

        BoxCollider box = bed.GetComponent<BoxCollider>();
        if (box == null) { Debug.LogWarning("[Zemheri] Hiding places: Bed_Grandfather has no BoxCollider."); return false; }

        float floorWorldY = bed.TransformPoint(box.center - new Vector3(0f, box.size.y * 0.5f, 0f)).y;
        GameObject clothDown = null;
        GameObject clothUp = null;

        Transform dress = bed.Find("Dress");
        if (dress == null)
        {
            Debug.LogWarning("[Zemheri] Hiding places: Bed_Grandfather/Dress not found; run Zemheri/Build/Furniture first.");
        }
        else
        {
            MeshFilter filter = dress.GetComponent<MeshFilter>();
            MeshRenderer renderer = dress.GetComponent<MeshRenderer>();
            int valanceSub = FindSubmeshByMaterial(renderer, "Furn_Valance");
            if (filter == null || filter.sharedMesh == null || valanceSub < 0)
            {
                Debug.LogWarning("[Zemheri] Hiding places: Furn_Valance submesh not found on Bed_Grandfather/Dress.");
            }
            else
            {
                // Measure the west plane from the valance submesh so folds stay included while south/north skirts stay intact.
                float westMaxX = MeasureWestPlane(filter.sharedMesh, valanceSub) + 0.040f;
                SplitCloth(
                    dress,
                    "Hide_BedValance",
                    valanceSub,
                    (a, b, c) =>
                    {
                        if (a.x > westMaxX || b.x > westMaxX || c.x > westMaxX) return false;
                        Vector3 n = Vector3.Cross(b - a, c - a);
                        return Mathf.Abs(n.x) > Mathf.Abs(n.z);
                    },
                    floorWorldY,
                    float.NaN,
                    float.NaN,
                    0.235f,
                    0.008f,
                    0.006f,
                    true,
                    out clothDown,
                    out clothUp,
                    out cutTris);
            }
        }

        HideSpot spot = CreateSpot(BedSpotName, bed, box);
        WireSpot(
            spot,
            new Vector3(-0.20f, 0f, -0.25f),
            new Vector3(-0.93f, 0f, -0.35f),
            new Vector3(-1f, 0f, -0.55f),
            0.17f,
            34f,
            -8f,
            12f,
            "#ui.hide_bed",
            "#ui.hide_out",
            enterClip, exitClip, tornClip, gaspClip,
            clothDown, clothUp);

        // From close up one looks down on the blanket, not at the low edge: the whole bed offers it.
        HideSpotSurface surface = bed.GetComponent<HideSpotSurface>();
        if (surface == null) surface = bed.gameObject.AddComponent<HideSpotSurface>();
        HouseBlockoutBuilder.SetProp(surface, "_spot", spot);
        return true;
    }

    // ------------------------------------------------------------------ spot + trigger setup

    private static HideSpot CreateSpot(string name, Transform furniture, BoxCollider furnitureBox)
    {
        foreach (Transform existing in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (existing != null && existing.name == name) Object.DestroyImmediate(existing.gameObject);

        GameObject go = new GameObject(name);
        go.transform.SetParent(furniture.parent, false);
        float floorLocalY = furniture.localPosition.y + (furnitureBox.center.y - furnitureBox.size.y * 0.5f) * furniture.localScale.y;
        go.transform.localPosition = new Vector3(furniture.localPosition.x, floorLocalY, furniture.localPosition.z);
        go.transform.localRotation = furniture.localRotation;
        go.transform.localScale = Vector3.one;

        Vector3 furnScale = AbsVector(furniture.lossyScale);
        Vector3 spotScale = AbsVector(go.transform.lossyScale);
        Vector3 worldSize = Vector3.Scale(furnitureBox.size, furnScale);

        // Extend 2 cm past the furniture sides so PlayerInteractor hits the trigger before the solid collider,
        // and stop 12 cm below the top so papers and props resting on top keep their own prompts.
        float trigWorldX = worldSize.x + TriggerSideMarginWorld * 2f;
        float trigWorldY = Mathf.Max(0.1f, worldSize.y - TriggerTopInsetWorld);
        float trigWorldZ = worldSize.z + TriggerSideMarginWorld * 2f;

        BoxCollider trigger = go.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(trigWorldX / spotScale.x, trigWorldY / spotScale.y, trigWorldZ / spotScale.z);
        trigger.center = new Vector3(
            furnitureBox.center.x * furnScale.x / spotScale.x,
            trigWorldY * 0.5f / spotScale.y,
            furnitureBox.center.z * furnScale.z / spotScale.z);

        return go.AddComponent<HideSpot>();
    }

    private static void WireSpot(
        HideSpot spot,
        Vector3 hideLocalOffset,
        Vector3 exitLocalOffset,
        Vector3 peekLocalForward,
        float eyeHeight,
        float peekYawLimit,
        float peekPitchMin,
        float peekPitchMax,
        string enterKey,
        string exitKey,
        AudioClip enterClip, AudioClip exitClip, AudioClip tornClip, AudioClip gaspClip,
        GameObject clothDown, GameObject clothUp)
    {
        HouseBlockoutBuilder.SetProp(spot, "_hideLocalOffset", hideLocalOffset);
        HouseBlockoutBuilder.SetProp(spot, "_exitLocalOffset", exitLocalOffset);
        HouseBlockoutBuilder.SetProp(spot, "_peekLocalForward", peekLocalForward);
        HouseBlockoutBuilder.SetProp(spot, "_eyeHeight", eyeHeight);
        HouseBlockoutBuilder.SetProp(spot, "_peekYawLimit", peekYawLimit);
        HouseBlockoutBuilder.SetProp(spot, "_peekPitchMin", peekPitchMin);
        HouseBlockoutBuilder.SetProp(spot, "_peekPitchMax", peekPitchMax);
        HouseBlockoutBuilder.SetProp(spot, "_enterKey", enterKey);
        HouseBlockoutBuilder.SetProp(spot, "_exitKey", exitKey);
        HouseBlockoutBuilder.SetProp(spot, "_doorCreakClip", enterClip);
        HouseBlockoutBuilder.SetProp(spot, "_exitClip", exitClip);
        HouseBlockoutBuilder.SetProp(spot, "_tornClip", tornClip);
        HouseBlockoutBuilder.SetProp(spot, "_gaspClip", gaspClip);
        HouseBlockoutBuilder.SetProp(spot, "_clothDown", clothDown);
        HouseBlockoutBuilder.SetProp(spot, "_clothUp", clothUp);
    }

    // ------------------------------------------------------------------ cloth splitting & curtain lift

    private static bool SplitCloth(
        Transform meshOwner,
        string prefix,
        int submeshIndex,
        Func<Vector3, Vector3, Vector3, bool> isWestTriangle,
        float floorWorldY,
        float zEdgeMinWorld,
        float zEdgeMaxWorld,
        float targetHemWorld,
        float sagWorld,
        float gatherOutwardWorld,
        bool ensureDoubleSided,
        out GameObject clothDown,
        out GameObject clothUp,
        out int cutTriangles)
    {
        clothDown = null;
        clothUp = null;
        cutTriangles = 0;

        MeshFilter filter = meshOwner.GetComponent<MeshFilter>();
        MeshRenderer renderer = meshOwner.GetComponent<MeshRenderer>();
        if (filter == null || renderer == null || filter.sharedMesh == null)
        {
            Debug.LogWarning("[Zemheri] Hiding places: missing MeshFilter/MeshRenderer on " + meshOwner.name + ".");
            return false;
        }

        Material[] sharedMats = renderer.sharedMaterials;
        if (submeshIndex < 0 || submeshIndex >= sharedMats.Length || sharedMats[submeshIndex] == null)
        {
            Debug.LogWarning("[Zemheri] Hiding places: missing cloth material at submesh " + submeshIndex + " on " + meshOwner.name + ".");
            return false;
        }

        Material clothMat = sharedMats[submeshIndex];
        // The player views the lifted cloth and remaining skirts from underneath, so the cloth must render both sides.
        if (ensureDoubleSided && clothMat.HasProperty("_Cull") && clothMat.GetFloat("_Cull") != 0f)
        {
            clothMat.SetFloat("_Cull", 0f);
            clothMat.doubleSidedGI = true;
            EditorUtility.SetDirty(clothMat);
        }

        for (int i = meshOwner.childCount - 1; i >= 0; i--)
        {
            Transform child = meshOwner.GetChild(i);
            if (child.name == ClothDownName || child.name == ClothUpName) Object.DestroyImmediate(child.gameObject);
        }

        Mesh src = filter.sharedMesh;
        Mesh downMesh;
        Mesh upMesh;
        string bodyName = prefix + "_Body";
        string downName = prefix + "_Down";
        string upName = prefix + "_Up";

        // Running this builder alone a second time sees our own Hide_* body mesh and must not cut again.
        if (src.name == bodyName || src.name.StartsWith("Hide_", StringComparison.Ordinal))
        {
            downMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + downName + ".asset");
            if (downMesh == null)
            {
                Debug.LogWarning("[Zemheri] Hiding places: " + meshOwner.name + " is already split but " + downName + ".asset is missing; rebuild Props/Furniture first.");
                return false;
            }
            cutTriangles = downMesh.triangles.Length / 3;
            Vector3[] liftedVerts = LiftCurtainVertices(
                downMesh.vertices, meshOwner, floorWorldY, zEdgeMinWorld, zEdgeMaxWorld,
                targetHemWorld, sagWorld, gatherOutwardWorld);
            upMesh = SaveSingleMesh(upName, liftedVerts, downMesh.uv, null, null, downMesh.triangles, true);
        }
        else
        {
            Vector3[] verts = src.vertices;
            int[] subTris = src.GetTriangles(submeshIndex);
            var keepTris = new List<int>(subTris.Length);
            var cutTris = new List<int>(subTris.Length / 4);

            for (int i = 0; i + 2 < subTris.Length; i += 3)
            {
                int a = subTris[i], b = subTris[i + 1], c = subTris[i + 2];
                if (isWestTriangle(verts[a], verts[b], verts[c]))
                {
                    cutTris.Add(a); cutTris.Add(b); cutTris.Add(c);
                }
                else
                {
                    keepTris.Add(a); keepTris.Add(b); keepTris.Add(c);
                }
            }

            if (cutTris.Count == 0)
            {
                Debug.LogWarning("[Zemheri] Hiding places: no west skirt triangles matched on " + meshOwner.name + ".");
                return false;
            }

            cutTriangles = cutTris.Count / 3;

            // Keep original vertex arrays and fixed normals intact on the body so unrelated joinery faces never re-smooth.
            Mesh bodyMesh = SaveBodyMesh(bodyName, src, submeshIndex, keepTris);
            filter.sharedMesh = bodyMesh;
            EditorUtility.SetDirty(filter);

            ExtractCompact(src, cutTris, out Vector3[] cVerts, out Vector2[] cUvs, out Vector3[] cNormals, out Vector4[] cTangents, out int[] cTris);
            downMesh = SaveSingleMesh(downName, cVerts, cUvs, cNormals, cTangents, cTris, false);

            Vector3[] liftedVerts = LiftCurtainVertices(
                cVerts, meshOwner, floorWorldY, zEdgeMinWorld, zEdgeMaxWorld,
                targetHemWorld, sagWorld, gatherOutwardWorld);
            upMesh = SaveSingleMesh(upName, liftedVerts, cUvs, null, null, cTris, true);
        }

        // Inherit non-breaking static flags; strip GI, batching and occluder so toggling never breaks lighting or culling.
        StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(meshOwner.gameObject)
            & ~(StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);

        clothDown = CreateClothChild(ClothDownName, meshOwner, downMesh, clothMat, renderer.shadowCastingMode, flags, true);
        clothUp = CreateClothChild(ClothUpName, meshOwner, upMesh, clothMat, renderer.shadowCastingMode, flags, false);
        return true;
    }

    private static GameObject CreateClothChild(
        string name, Transform parent, Mesh mesh, Material mat,
        ShadowCastingMode shadows, StaticEditorFlags flags, bool active)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = shadows;
        r.receiveGI = ReceiveGI.LightProbes;

        GameObjectUtility.SetStaticEditorFlags(go, flags);
        go.SetActive(active);
        return go;
    }

    private static Vector3[] LiftCurtainVertices(
        Vector3[] localVerts,
        Transform meshTransform,
        float floorWorldY,
        float zEdgeMinWorld,
        float zEdgeMaxWorld,
        float targetHemWorld,
        float sagWorld,
        float gatherOutwardWorld)
    {
        int n = localVerts.Length;
        Vector3[] world = new Vector3[n];
        float zMin = float.MaxValue, zMax = float.MinValue;
        float yMin = float.MaxValue, yMax = float.MinValue;

        for (int i = 0; i < n; i++)
        {
            Vector3 w = meshTransform.TransformPoint(localVerts[i]);
            world[i] = w;
            if (w.z < zMin) zMin = w.z;
            if (w.z > zMax) zMax = w.z;
            if (w.y < yMin) yMin = w.y;
            if (w.y > yMax) yMax = w.y;
        }

        // Use explicit furniture Z edges when supplied so flared cloth corners stay pinned to adjacent skirts.
        float endMinZ = float.IsNaN(zEdgeMinWorld) ? zMin : zEdgeMinWorld;
        float endMaxZ = float.IsNaN(zEdgeMaxWorld) ? zMax : zEdgeMaxWorld;
        float spanY = yMax - yMin;
        float spanZ = endMaxZ - endMinZ;
        if (spanY < 0.001f || spanZ < 0.001f) return (Vector3[])localVerts.Clone();

        float targetAbsY = floorWorldY + targetHemWorld;
        Vector3[] lifted = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            Vector3 w = world[i];
            float distFromEnd = Mathf.Min(w.z - endMinZ, endMaxZ - w.z);
            float endBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(distFromEnd / CurtainEndFalloffWorld));

            float midT = Mathf.Clamp01((w.z - endMinZ) / spanZ);
            float centerWeight = 1f - 4f * (midT - 0.5f) * (midT - 0.5f);
            float raisedHem = Mathf.Min(yMax - 0.015f, targetAbsY + sagWorld * 0.5f - sagWorld * centerWeight);

            float hemHere = Mathf.Lerp(yMin, raisedHem, endBlend);
            float scaleY = (yMax - hemHere) / spanY;
            float down = Mathf.Clamp01((yMax - w.y) / spanY);
            w.y = yMax - (yMax - w.y) * scaleY;

            // Keep original fold waves and bow the gathered middle slightly outward (-X).
            w.x -= gatherOutwardWorld * endBlend * Mathf.Sin(down * Mathf.PI);

            lifted[i] = meshTransform.InverseTransformPoint(w);
        }
        return lifted;
    }

    private static void ExtractCompact(
        Mesh src, List<int> srcTris,
        out Vector3[] verts, out Vector2[] uvs, out Vector3[] normals, out Vector4[] tangents, out int[] tris)
    {
        Vector3[] srcVerts = src.vertices;
        Vector2[] srcUvs = src.uv;
        Vector3[] srcNormals = src.normals;
        Vector4[] srcTangents = src.tangents;
        bool hasUvs = srcUvs != null && srcUvs.Length == srcVerts.Length;
        bool hasNormals = srcNormals != null && srcNormals.Length == srcVerts.Length;
        bool hasTangents = srcTangents != null && srcTangents.Length == srcVerts.Length;

        int[] remap = new int[srcVerts.Length];
        for (int i = 0; i < remap.Length; i++) remap[i] = -1;

        var vList = new List<Vector3>();
        var uvList = hasUvs ? new List<Vector2>() : null;
        var nList = hasNormals ? new List<Vector3>() : null;
        var tList = hasTangents ? new List<Vector4>() : null;
        tris = new int[srcTris.Count];

        for (int i = 0; i < srcTris.Count; i++)
        {
            int oldIdx = srcTris[i];
            int newIdx = remap[oldIdx];
            if (newIdx < 0)
            {
                newIdx = vList.Count;
                remap[oldIdx] = newIdx;
                vList.Add(srcVerts[oldIdx]);
                if (hasUvs) uvList.Add(srcUvs[oldIdx]);
                if (hasNormals) nList.Add(srcNormals[oldIdx]);
                if (hasTangents) tList.Add(srcTangents[oldIdx]);
            }
            tris[i] = newIdx;
        }

        verts = vList.ToArray();
        uvs = hasUvs ? uvList.ToArray() : null;
        normals = hasNormals ? nList.ToArray() : null;
        tangents = hasTangents ? tList.ToArray() : null;
    }

    private static Mesh SaveBodyMesh(string name, Mesh src, int replacedSubmesh, List<int> keepTris)
    {
        Mesh mesh = LoadOrCreateMesh(name);
        mesh.Clear();
        Vector3[] verts = src.vertices;
        mesh.indexFormat = verts.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.vertices = verts;
        if (src.uv != null && src.uv.Length == verts.Length) mesh.uv = src.uv;
        if (src.uv2 != null && src.uv2.Length == verts.Length) mesh.uv2 = src.uv2;

        mesh.subMeshCount = src.subMeshCount;
        for (int s = 0; s < src.subMeshCount; s++)
        {
            if (s == replacedSubmesh) mesh.SetTriangles(keepTris, s);
            else mesh.SetTriangles(src.GetTriangles(s), s);
        }

        if (src.normals != null && src.normals.Length == verts.Length) mesh.normals = src.normals;
        else mesh.RecalculateNormals();

        if (src.tangents != null && src.tangents.Length == verts.Length) mesh.tangents = src.tangents;
        else mesh.RecalculateTangents();

        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static Mesh SaveSingleMesh(
        string name, Vector3[] verts, Vector2[] uvs, Vector3[] normals, Vector4[] tangents, int[] tris,
        bool recalculateLighting)
    {
        Mesh mesh = LoadOrCreateMesh(name);
        mesh.Clear();
        mesh.indexFormat = verts.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.vertices = verts;
        if (uvs != null && uvs.Length == verts.Length) mesh.uv = uvs;
        mesh.SetTriangles(tris, 0);

        if (!recalculateLighting && normals != null && normals.Length == verts.Length) mesh.normals = normals;
        else mesh.RecalculateNormals();

        if (!recalculateLighting && tangents != null && tangents.Length == verts.Length) mesh.tangents = tangents;
        else mesh.RecalculateTangents();

        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static Mesh LoadOrCreateMesh(string name)
    {
        string path = MeshDir + name + ".asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = name };
            AssetDatabase.CreateAsset(mesh, path);
        }
        return mesh;
    }

    // ------------------------------------------------------------------ helpers

    private static int FindSubmeshByMaterial(MeshRenderer renderer, string materialName)
    {
        if (renderer == null) return -1;
        Material[] mats = renderer.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
            if (mats[i] != null && mats[i].name == materialName) return i;
        return -1;
    }

    private static float MeasureWestPlane(Mesh mesh, int submesh)
    {
        Vector3[] verts = mesh.vertices;
        int[] tris = mesh.GetTriangles(submesh);
        float minX = float.MaxValue;
        for (int i = 0; i < tris.Length; i++)
        {
            float x = verts[tris[i]].x;
            if (x < minX) minX = x;
        }
        return minX;
    }

    private static Transform FindUnder(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t != null && t.name == name) return t;
        return null;
    }

    private static Vector3 AbsVector(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    private static AudioClip LoadClip(string file)
    {
        string path = SfxDir + file;
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null) Debug.LogWarning("[Zemheri] Hiding places: missing clip " + path);
        return clip;
    }
}
