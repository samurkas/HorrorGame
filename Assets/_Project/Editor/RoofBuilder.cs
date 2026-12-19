using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds a proper gabled roof with snow slopes on the main house (and a shed roof over the barn annex).
/// Persists the wedge mesh as an asset so reloads never lose it. Lives inside HouseRoot (local coordinates).
/// </summary>
public static class RoofBuilder
{
    private const string WedgeAssetPath = "Assets/_Project/Models/Generated/RoofWedge.asset";

    [MenuItem("Zemheri/Build/Gabled Roof")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }
        GameObject houseRoot = GameObject.Find("HouseRoot");
        if (houseRoot == null) return;
        Transform old = houseRoot.transform.Find("Roof");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        // World-space design numbers (HouseRoot is scaled 1.25, so local = world / scale).
        float s = houseRoot.transform.localScale.x;
        float x0 = -0.7f, x1 = 15.7f, z0 = -0.6f, z1 = 14.35f, zMid = (z0 + z1) * 0.5f;
        float eave = 3.42f, rise = 3.15f;

        Material wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Blockout_Ceiling.mat");
        Material snow = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Exterior_Snow.mat");

        GameObject roof = new GameObject("Roof");
        roof.transform.SetParent(houseRoot.transform, false);

        // Persistent wedge mesh under the slopes (closes both gable ends and underside cleanly)
        Mesh m = BuildOrUpdateWedgeMesh(s, x0, x1, z0, z1, zMid, eave, rise);
        GameObject wedge = new GameObject("RoofWedge", typeof(MeshFilter), typeof(MeshRenderer));
        wedge.transform.SetParent(roof.transform, false);
        wedge.GetComponent<MeshFilter>().sharedMesh = m;
        wedge.GetComponent<MeshRenderer>().sharedMaterial = wood;

        // Snow blankets resting properly ON BOTH GABLE SLOPES (peaked at ridge zMid, sloping down to eaves!)
        // In Unity left-handed coords around +X: +angle pitches +Z DOWN and -Z UP.
        // Therefore:
        //   South slope (side = -1, z < zMid) must go UP toward +Z (ridge) -> -angle!
        //   North slope (side = +1, z > zMid) must go DOWN toward +Z (north eave) -> +angle!
        float half = (z1 - z0) * 0.5f;
        float slope = Mathf.Sqrt(half * half + rise * rise);
        float angle = Mathf.Atan2(rise, half) * Mathf.Rad2Deg;
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject sl = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sl.name = side < 0 ? "SnowSouth" : "SnowNorth";
            Object.DestroyImmediate(sl.GetComponent<Collider>());
            sl.transform.SetParent(roof.transform, false);
            Vector3 center = new Vector3((x0 + x1) * 0.5f, eave + rise * 0.5f + 0.11f, zMid + side * half * 0.5f) / s;
            sl.transform.localPosition = center;
            sl.transform.localRotation = Quaternion.Euler(side < 0 ? -angle : angle, 0f, 0f);
            sl.transform.localScale = new Vector3((x1 - x0) + 0.2f, 0.22f, slope + 0.25f) / s;
            sl.GetComponent<MeshRenderer>().sharedMaterial = snow;
        }

        // Sloped snow-covered shed roof over the Barn Annex (world X: 7.2..15.6, Z: -6.7..0.1)
        GameObject barnRoof = GameObject.CreatePrimitive(PrimitiveType.Cube);
        barnRoof.name = "BarnRoofSnow";
        Object.DestroyImmediate(barnRoof.GetComponent<Collider>());
        barnRoof.transform.SetParent(roof.transform, false);
        barnRoof.transform.localPosition = new Vector3(11.4f, 3.68f, -3.35f) / s;
        barnRoof.transform.localRotation = Quaternion.Euler(-9f, 0f, 0f);
        barnRoof.transform.localScale = new Vector3(8.5f, 0.22f, 7.2f) / s;
        barnRoof.GetComponent<MeshRenderer>().sharedMaterial = snow;

        foreach (Transform t in roof.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Fixed gabled roof + barn roof built.");
    }

    private static Mesh BuildOrUpdateWedgeMesh(float s, float x0, float x1, float z0, float z1, float zMid, float eave, float rise)
    {
        Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(WedgeAssetPath);
        bool create = m == null;
        if (create) m = new Mesh { name = "RoofWedge" };
        else m.Clear();

        Vector3[] v =
        {
            new Vector3(x0, eave, z0), new Vector3(x0, eave, z1), new Vector3(x0, eave + rise, zMid),   // west gable
            new Vector3(x1, eave, z0), new Vector3(x1, eave, z1), new Vector3(x1, eave + rise, zMid),   // east gable
        };
        for (int i = 0; i < v.Length; i++) v[i] /= s;
        Vector2[] uvs =
        {
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1.5f),
        };
        m.vertices = v;
        m.uv = uvs;
        m.triangles = new[]
        {
            0,2,1,  3,4,5,                 // gables
            0,1,4, 0,4,3,                  // underside
            0,3,5, 0,5,2,                  // south slope
            1,2,5, 1,5,4,                  // north slope
        };
        m.RecalculateNormals();
        m.RecalculateBounds();
        Unwrapping.GenerateSecondaryUVSet(m);

        if (create) AssetDatabase.CreateAsset(m, WedgeAssetPath);
        else EditorUtility.SetDirty(m);
        return m;
    }
}
