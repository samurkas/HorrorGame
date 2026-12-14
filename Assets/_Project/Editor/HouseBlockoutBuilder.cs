using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only tool that (re)builds the gray-box village house geometry, doors, materials and demo
/// data assets in the open scene. Kept in the repo so the blockout is reproducible.
/// Menu: Zemheri / Build / House Blockout (geometry + doors).
/// </summary>
public static partial class HouseBlockoutBuilder
{
    private const float WallHeight = 2.6f;
    private const float WallThickness = 0.2f;
    private const float DoorWidth = 1.0f;
    private const float DoorHeight = 2.1f;

    [MenuItem("Zemheri/Build/House Blockout")]
    public static void Build()
    {
        HouseScaler.Unflatten();
        EnsureFolder("Assets/_Project/Materials");
        EnsureFolder("Assets/_Project/ScriptableObjects");
        EnsureFolder("Assets/_Project/ScriptableObjects/Notes");
        EnsureFolder("Assets/_Project/ScriptableObjects/Items");

        Material wallM = MatTex("Blockout_Wall", "worn_plaster_wall", 2f, new Color(0.8f, 0.78f, 0.74f), 0.1f);
        Material floorM = MatTex("Blockout_Floor", "old_wooden_floor_02", 2f, new Color(0.7f, 0.68f, 0.65f), 0.2f);
        Material ceilM = MatTex("Blockout_Ceiling", "weathered_planks", 2f, new Color(0.55f, 0.52f, 0.5f), 0.1f);
        Material doorM = MatTex("Blockout_Door", "dark_wood", 1f, new Color(0.85f, 0.8f, 0.75f), 0.15f);
        MatTex("Blockout_Furniture", "wood_table_worn", 1f, new Color(0.8f, 0.76f, 0.7f), 0.15f);
        Mat("Blockout_Stove", new Color(0.1f, 0.1f, 0.11f), 0.3f);
        Mat("Blockout_Paper", new Color(0.8f, 0.75f, 0.6f), 0.05f);
        Mat("Blockout_Key", new Color(0.8f, 0.65f, 0.2f), 0.6f);
        Mat("Blockout_Comb", new Color(0.45f, 0.45f, 0.5f), 0.5f);

        MakeNote("Note_Journal_01", "#note.journal01.title", "#note.journal01.body");
        MakeNote("Note_TornPage_01", "#note.torn01.title", "#note.torn01.body");
        ItemData keyItem = MakeItem("Item_PantryKey", "#item.pantry_key", "#item.pantry_key.desc");
        MakeItem("Item_WoolComb", "#item.comb", "#item.comb.desc");
        AssetDatabase.SaveAssets();

        DestroyIfExists("Blockout");
        DestroyIfExists("Doors");
        GameObject blockout = new GameObject("Blockout");
        GameObject doorsRoot = new GameObject("Doors");

        // Exterior walls
        Wall(blockout, true, 0f, 0f, 12f, new[] { 3f, 11f }, wallM);
        Wall(blockout, true, 11f, 0f, 12f, new float[0], wallM);
        Wall(blockout, false, 0f, 0f, 11f, new[] { 6f }, wallM);                // west wall: yard door at the corridor end
        Wall(blockout, false, 12f, 0f, 11f, new float[0], wallM);
        // Interior walls
        Wall(blockout, false, 6f, 0f, 5f, new[] { 2.5f }, wallM);              // living | kitchen
        Wall(blockout, true, 5f, 0f, 12f, new[] { 3f, 9f }, wallM);            // rooms | corridor
        Wall(blockout, true, 7f, 0f, 12f, new[] { 2.5f, 6.75f, 10.25f }, wallM);
        Wall(blockout, false, 5f, 7f, 11f, new float[0], wallM);               // bedroom | pantry
        Wall(blockout, false, 8.5f, 7f, 11f, new float[0], wallM);             // pantry | grandfather's room

        Box("Floor", new Vector3(6f, -0.1f, 5.5f), new Vector3(12.4f, 0.2f, 11.4f), floorM, blockout.transform).isStatic = true;
        Box("Ceiling", new Vector3(6f, 2.7f, 5.5f), new Vector3(12.4f, 0.2f, 11.4f), ceilM, blockout.transform).isStatic = true;

        MakeDoor(doorsRoot, doorM, "Door_Front", 0f, 3f, true, null, "#ui.locked");
        MakeDoor(doorsRoot, doorM, "Door_Bedroom", 7f, 2.5f, false, null, "#ui.locked");
        MakeDoor(doorsRoot, doorM, "Door_Pantry", 7f, 6.75f, true, keyItem, "#ui.locked_key");
        MakeDoor(doorsRoot, doorM, "Door_Grandfather", 7f, 10.25f, false, null, "#ui.locked");
        MakeDoor(doorsRoot, doorM, "Door_Barn", 0f, 11f, false, null, "#ui.locked");
        MakeDoorZ(doorsRoot, doorM, "Door_Yard", 0f, 6f);

        HouseScaler.Flatten(false);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[Zemheri] House blockout built.");
    }

    public static void Wall(GameObject root, bool alongX, float fixedC, float a, float b, float[] gaps, Material mat)
    {
        List<float> gs = new List<float>(gaps);
        gs.Sort();
        float cur = a;
        int idx = 0;
        foreach (float g in gs)
        {
            Segment(root, alongX, fixedC, cur, g - DoorWidth * 0.5f, mat, ref idx);
            float lh = WallHeight - DoorHeight;
            Vector3 lp = alongX ? new Vector3(g, DoorHeight + lh * 0.5f, fixedC) : new Vector3(fixedC, DoorHeight + lh * 0.5f, g);
            Vector3 ls = alongX ? new Vector3(DoorWidth, lh, WallThickness) : new Vector3(WallThickness, lh, DoorWidth);
            Box("Lintel_" + (idx++), lp, ls, mat, root.transform).isStatic = true;
            cur = g + DoorWidth * 0.5f;
        }
        Segment(root, alongX, fixedC, cur, b, mat, ref idx);
    }

    public static void Segment(GameObject root, bool alongX, float fixedC, float s, float e, Material mat, ref int idx)
    {
        if (e - s < 0.01f) return;
        float mid = (s + e) * 0.5f, len = e - s;
        Vector3 pos = alongX ? new Vector3(mid, WallHeight * 0.5f, fixedC) : new Vector3(fixedC, WallHeight * 0.5f, mid);
        Vector3 size = alongX ? new Vector3(len, WallHeight, WallThickness) : new Vector3(WallThickness, WallHeight, len);
        Box("Wall_" + (alongX ? "X" : "Z") + fixedC + "_" + (idx++), pos, size, mat, root.transform).isStatic = true;
    }

    // Door in a wall running along X: hinge sits half a door width before the gap centre.
    public static void MakeDoor(GameObject root, Material mat, string name, float z, float gapX, bool locked, ItemData key, string lockedPrompt)
    {
        GameObject pivot = new GameObject(name);
        pivot.transform.SetParent(root.transform, false);
        pivot.transform.position = new Vector3(gapX - 0.5f, 0f, z);
        Box("Mesh", new Vector3(0.47f, DoorHeight * 0.5f, 0f), new Vector3(0.94f, DoorHeight, 0.06f), mat, pivot.transform);
        Door d = pivot.AddComponent<Door>();
        SetProp(d, "_locked", locked);
        SetProp(d, "_requiredKey", key);
        SetProp(d, "_lockedPrompt", lockedPrompt);
    }

    // Door in a wall running along Z (hinge sits half a door width before the gap centre, door swings about world Y).
    public static void MakeDoorZ(GameObject root, Material mat, string name, float x, float gapZ)
    {
        GameObject pivot = new GameObject(name);
        pivot.transform.SetParent(root.transform, false);
        pivot.transform.position = new Vector3(x, 0f, gapZ - 0.5f);
        pivot.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
        Box("Mesh", new Vector3(0.47f, DoorHeight * 0.5f, 0f), new Vector3(0.94f, DoorHeight, 0.06f), mat, pivot.transform);
        Door d = pivot.AddComponent<Door>();
        SetProp(d, "_locked", false);
        SetProp(d, "_lockedPrompt", "#ui.locked");
    }
}
