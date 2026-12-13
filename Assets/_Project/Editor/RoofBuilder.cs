using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds a simple gabled roof with a snow layer on top of the house so it no longer looks like a flat box.
/// The ridge runs along X. Lives inside HouseRoot (local coordinates), so house scaling keeps working.
/// </summary>
public static class RoofBuilder
{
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
        float x0 = -0.9f, x1 = 15.9f, z0 = -0.9f, z1 = 14.6f, zMid = (z0 + z1) * 0.5f;
        float eave = 3.45f, rise = 1.7f;

        Material wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Blockout_Ceiling.mat");
        Material snow = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Exterior_Snow.mat");

        GameObject roof = new GameObject("Roof");
        roof.transform.SetParent(houseRoot.transform, false);

        // Wedge under the slopes: closes the gable ends and the underside.
        Mesh m = new Mesh { name = "RoofWedge" };
        Vector3[] v =
        {
            new Vector3(x0, eave, z0), new Vector3(x0, eave, z1), new Vector3(x0, eave + rise, zMid),   // west gable
            new Vector3(x1, eave, z0), new Vector3(x1, eave, z1), new Vector3(x1, eave + rise, zMid),   // east gable
        };
        for (int i = 0; i < v.Length; i++) v[i] /= s;
        m.vertices = v;
        m.triangles = new[]
        {
            0,2,1,  3,4,5,                 // gables
            0,1,4, 0,4,3,                  // underside
            0,3,5, 0,5,2,                  // south slope
            1,2,5, 1,5,4,                  // north slope
        };
        m.RecalculateNormals(); m.RecalculateBounds();
        GameObject wedge = new GameObject("RoofWedge", typeof(MeshFilter), typeof(MeshRenderer));
        wedge.transform.SetParent(roof.transform, false);
        wedge.GetComponent<MeshFilter>().sharedMesh = m;
        wedge.GetComponent<MeshRenderer>().sharedMaterial = wood;

        // Snow blankets on both slopes (thin boxes rotated to the slope).
        float half = (z1 - z0) * 0.5f;
        float slope = Mathf.Sqrt(half * half + rise * rise);
        float angle = Mathf.Atan2(rise, half) * Mathf.Rad2Deg;
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject sl = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sl.name = side < 0 ? "SnowSouth" : "SnowNorth";
            Object.DestroyImmediate(sl.GetComponent<Collider>());
            sl.transform.SetParent(roof.transform, false);
            Vector3 center = new Vector3((x0 + x1) * 0.5f, eave + rise * 0.5f + 0.1f, zMid + side * half * 0.5f) / s;
            sl.transform.localPosition = center;
            sl.transform.localRotation = Quaternion.Euler(side < 0 ? angle : -angle, 0f, 0f);
            sl.transform.localScale = new Vector3((x1 - x0), 0.22f, slope + 0.1f) / s;
            sl.GetComponent<MeshRenderer>().sharedMaterial = snow;
        }
        foreach (Transform t in roof.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Gabled roof built.");
    }
}
