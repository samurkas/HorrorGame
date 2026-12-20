using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Puts the case journal in the house: a small wooden side table right of the corridor landline with the open
/// journal on it (<see cref="CaseJournalStation"/>). Coordinates are unscaled house space (inside HouseRoot,
/// which is scaled 1.25). Safe to run again: the old station is replaced.
/// </summary>
public static class JournalStationBuilder
{
    private const string RootName = "CaseJournalStation";
    private const string CoverMatPath = "Assets/_Project/Materials/CaseJournal_Cover.mat";

    [MenuItem("Zemheri/Build/Case Journal Station")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }
        GameObject houseRoot = GameObject.Find("HouseRoot");
        if (houseRoot == null) { Debug.LogError("[Zemheri] HouseRoot not found; open House_Blockout first."); return; }

        Transform old = houseRoot.transform.Find(RootName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        Material wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Landline_Stand.mat");
        Material paper = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Blockout_Paper.mat");
        Material cover = CoverMaterial();

        // Landline stand: x 5.72..6.28, z 5.15..5.55 (house space), wall face at z 5.10. Table to its right.
        GameObject root = new GameObject(RootName);
        root.transform.SetParent(houseRoot.transform, false);
        root.transform.localPosition = new Vector3(6.56f, 0f, 5.30f);

        const float topY = 0.68f;
        Vector3 topSize = new Vector3(0.34f, 0.03f, 0.30f);
        HouseBlockoutBuilder.Box("Table_Top", new Vector3(0f, topY - topSize.y * 0.5f, 0f), topSize, wood, root.transform);
        float lx = topSize.x * 0.5f - 0.03f, lz = topSize.z * 0.5f - 0.03f, legH = topY - topSize.y;
        foreach (Vector2 c in new[] { new Vector2(-lx, -lz), new Vector2(lx, -lz), new Vector2(-lx, lz), new Vector2(lx, lz) })
        {
            GameObject leg = HouseBlockoutBuilder.Box("Table_Leg", new Vector3(c.x, legH * 0.5f, c.y), new Vector3(0.035f, legH, 0.035f), wood, root.transform);
            Object.DestroyImmediate(leg.GetComponent<Collider>());
        }

        // Open journal: leather cover under two slightly raised page blocks, turned toward the corridor.
        GameObject book = new GameObject("CaseJournal_Book");
        book.transform.SetParent(root.transform, false);
        book.transform.localPosition = new Vector3(0f, topY, 0.01f);
        book.transform.localRotation = Quaternion.Euler(0f, 8f, 0f);
        HouseBlockoutBuilder.Box("Cover", new Vector3(0f, 0.004f, 0f), new Vector3(0.25f, 0.008f, 0.17f), cover, book.transform);
        GameObject left = HouseBlockoutBuilder.Box("Pages_L", new Vector3(-0.059f, 0.014f, 0f), new Vector3(0.112f, 0.012f, 0.158f), paper, book.transform);
        left.transform.localRotation = Quaternion.Euler(0f, 0f, 4f);
        GameObject right = HouseBlockoutBuilder.Box("Pages_R", new Vector3(0.059f, 0.014f, 0f), new Vector3(0.112f, 0.012f, 0.158f), paper, book.transform);
        right.transform.localRotation = Quaternion.Euler(0f, 0f, -4f);
        foreach (Collider c in book.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

        // One generous trigger-free collider so the crosshair finds the book easily.
        BoxCollider hit = book.AddComponent<BoxCollider>();
        hit.center = new Vector3(0f, 0.03f, 0f);
        hit.size = new Vector3(0.30f, 0.08f, 0.22f);

        // Soft warm light over the pages; it pulses while unread entries wait.
        GameObject glowGo = new GameObject("JournalGlow");
        glowGo.transform.SetParent(root.transform, false);
        glowGo.transform.localPosition = new Vector3(0f, topY + 0.32f, 0.08f);
        Light glow = glowGo.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.range = 0.9f;
        glow.intensity = 0.12f;
        glow.color = new Color(1f, 0.74f, 0.45f);
        glow.shadows = LightShadows.None;
        glow.lightmapBakeType = LightmapBakeType.Realtime;

        CaseJournalStation station = book.AddComponent<CaseJournalStation>();
        HouseBlockoutBuilder.SetProp(station, "_glow", glow);

        EditorSceneManager.MarkSceneDirty(houseRoot.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Case journal station built next to the corridor landline.");
    }

    private static Material CoverMaterial()
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(CoverMatPath);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "CaseJournal_Cover" };
        m.SetColor("_BaseColor", new Color(0.24f, 0.09f, 0.06f));
        m.SetFloat("_Smoothness", 0.32f);
        AssetDatabase.CreateAsset(m, CoverMatPath);
        AssetDatabase.SaveAssets();
        return m;
    }
}
