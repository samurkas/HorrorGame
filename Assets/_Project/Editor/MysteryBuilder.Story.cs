using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The story's item chain: the key on its string at the yard well, the covered mirror in Grandfather's room and
/// the child in the cellar. Called from BuildPuzzles; positions are plan metres (before HouseScaler.Flatten).
/// </summary>
public static partial class MysteryBuilder
{
    private const string SfxDir = "Assets/_Project/Audio/SFX/";
    private const string FontDir = "Assets/_Project/Fonts/";

    // ---------- Well ----------

    // The well itself is built by Phase5Builder.BuildExterior, which runs before this builder.
    private static void BuildWellKey(ItemData key, Material brass)
    {
        GameObject well = GameObject.Find("Well_Base");
        WellInteractable interactable = well != null ? well.GetComponent<WellInteractable>() : null;
        if (interactable == null || key == null)
        {
            Debug.LogError("[Zemheri] Well_Base or Item_GrandfatherKey is missing: the grandfather's key cannot be obtained.");
            return;
        }

        Transform old = well.transform.Find("Well_HangingKey");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject root = new GameObject("Well_HangingKey");
        root.transform.SetParent(well.transform, false);

        Material cord = HouseBlockoutBuilder.Mat("Mystery_Cord", new Color(0.36f, 0.09f, 0.06f), 0.1f);
        // Tied round the post, down to the rim, and over into the shaft.
        Decoration("Knot", new Vector3(-0.55f, 0.62f, 0f), new Vector3(0.14f, 0.03f, 0.14f), cord, root.transform);
        Decoration("CordDown", new Vector3(-0.49f, 0.51f, 0f), new Vector3(0.012f, 0.22f, 0.012f), cord, root.transform);
        Decoration("CordAcross", new Vector3(-0.29f, 0.408f, 0f), new Vector3(0.41f, 0.01f, 0.012f), cord, root.transform);
        Decoration("CordEnd", new Vector3(-0.07f, 0.41f, 0f), new Vector3(0.05f, 0.014f, 0.03f), brass, root.transform);

        P(interactable, "_keyItem", key);
        P(interactable, "_hangingKey", root);
        SerializedObject answering = new SerializedObject(interactable);
        Phase3Builder.SetFinaleVoice(answering.FindProperty("_answer"), "WELL_GRANDFATHER_01");
        answering.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(interactable);
    }

    // ---------- Covered mirror ----------

    private static void BuildCoveredMirror(Transform root, ItemData barnKey, Material keyM, Material tapeM,
        Material wood, NoteData tape4, NoteReaderUI reader)
    {
        int layer = HandMirrorBuilder.EnsureMirrorLayer();

        // Grandfather's west wall, facing into the room (the object's -Z axis is its front).
        GameObject mirror = new GameObject("Covered_Mirror");
        mirror.transform.SetParent(root, false);
        mirror.transform.localPosition = new Vector3(8.66f, 1.25f, 7.8f);
        mirror.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
        BoxCollider box = mirror.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0f, -0.03f);
        box.size = new Vector3(0.98f, 1.6f, 0.14f);

        Transform t = mirror.transform;
        Decoration("Backing", Vector3.zero, new Vector3(0.80f, 1.18f, 0.04f), wood, t);
        Decoration("FrameTop", new Vector3(0f, 0.575f, -0.02f), new Vector3(0.86f, 0.07f, 0.06f), wood, t);
        Decoration("FrameBot", new Vector3(0f, -0.575f, -0.02f), new Vector3(0.86f, 0.07f, 0.06f), wood, t);
        Decoration("FrameL", new Vector3(-0.40f, 0f, -0.02f), new Vector3(0.07f, 1.22f, 0.06f), wood, t);
        Decoration("FrameR", new Vector3(0.40f, 0f, -0.02f), new Vector3(0.07f, 1.22f, 0.06f), wood, t);
        foreach (float x in new[] { -0.40f, 0.40f })
        {
            Decoration("Leg", new Vector3(x, -0.92f, 0f), new Vector3(0.06f, 0.64f, 0.06f), wood, t);
            Decoration("Foot", new Vector3(x, -1.225f, 0f), new Vector3(0.08f, 0.05f, 0.30f), wood, t);
        }

        // The glass: PlanarMirror is added to this object at runtime, once the sheet comes off.
        GameObject surface = new GameObject("TallMirrorSurface");
        surface.transform.SetParent(t, false);
        GameObject glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glass.name = "MirrorGlass";
        glass.transform.SetParent(surface.transform, false);
        glass.transform.localPosition = new Vector3(0f, 0f, -0.035f);
        glass.transform.localScale = new Vector3(0.72f, 1.08f, 1f);   // 2:3 like the reflection texture
        Object.DestroyImmediate(glass.GetComponent<Collider>());
        MeshRenderer glassRenderer = glass.GetComponent<MeshRenderer>();
        glassRenderer.sharedMaterial = HouseBlockoutBuilder.Mat("Mystery_TallMirror", new Color(0.12f, 0.14f, 0.16f), 0.85f);
        glassRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        surface.SetActive(false);

        // What was behind the cloth.
        GameObject ledge = Decoration("Mirror_KeyLedge", new Vector3(0f, -0.66f, -0.1f), new Vector3(0.74f, 0.03f, 0.18f), wood, t);
        GameObject barnKeyPick = MakePickup("Pickup_BarnKey", t, new Vector3(-0.18f, -0.631f, -0.12f), new Vector3(0.16f, 0.028f, 0.06f), keyM, barnKey, 80f);
        GameObject t4 = PaperExact("Tape4", t, new Vector3(0.2f, -0.634f, -0.12f), new Vector3(0.11f, 0.022f, 0.07f), tapeM, 104f);
        MakeReadable(t4, tape4, "tape_4", reader);

        // Writing on the opposite wall, mirrored so it reads correctly in the glass. The eye never sees it.
        GameObject writing = new GameObject("MirrorWriting_Grandfather");
        writing.transform.SetParent(root, false);
        TextMeshPro text = writing.AddComponent<TextMeshPro>();   // swaps Transform for RectTransform
        writing.transform.localPosition = new Vector3(11.885f, 1.55f, 7.95f);
        writing.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        writing.transform.localScale = new Vector3(-1f, 1f, 1f);
        text.rectTransform.sizeDelta = new Vector2(1.7f, 1.1f);
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Zemheri_Display_SDF.asset");
        if (font != null) text.font = font;
        text.fontSize = 3.2f;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.color = new Color(0.56f, 0.52f, 0.46f, 0.95f);
        LocText loc = writing.AddComponent<LocText>();
        P(loc, "_key", "mirror.text.grandfather");
        if (layer >= 0) writing.layer = layer;

        ledge.SetActive(false); barnKeyPick.SetActive(false); t4.SetActive(false); writing.SetActive(false);

        // Old linen, dark enough not to burn out white when the torch is held to it.
        Material sheet = HouseBlockoutBuilder.Mat("Mystery_MirrorSheet", new Color(0.33f, 0.31f, 0.27f), 0.02f);
        Material linen = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Dress_Sheet.mat");
        if (linen != null)
        {
            sheet.CopyPropertiesFromMaterial(linen);
            sheet.SetColor("_BaseColor", new Color(0.36f, 0.34f, 0.29f));
            EditorUtility.SetDirty(sheet);
        }
        sheet.SetFloat("_Cull", 0f);   // seen from both sides once it is heaped on the floor
        EditorUtility.SetDirty(sheet);

        CoveredMirror covered = mirror.AddComponent<CoveredMirror>();
        P(covered, "_glass", surface);
        P(covered, "_sheetMaterial", sheet);
        SetObjects(covered, "_reveal", ledge, barnKeyPick, t4, writing);
        SetClips(covered, "_clothDrag", "cloth_drag");
        SetClips(covered, "_clothFall", "cloth_fall");
    }

    // ---------- Cellar child ----------

    private static void BuildCellarChild(Transform root, GameObject lockbox, Transform hud)
    {
        GameObject host = new GameObject("CellarChild");
        host.transform.SetParent(root, false);
        host.transform.localPosition = new Vector3(9.25f, -2.4f, -4.3f);

        // Where the lines come from: child height, far from each other.
        Vector3[] cornerSpots =
        {
            new Vector3(6.7f, -2.0f, -4.45f), new Vector3(6.7f, -2.0f, -0.7f),
            new Vector3(10.1f, -2.0f, -0.7f), new Vector3(10.2f, -2.0f, -3.2f),
        };
        Transform[] corners = new Transform[cornerSpots.Length];
        for (int i = 0; i < cornerSpots.Length; i++)
        {
            GameObject c = new GameObject("ChildCorner_" + (i + 1));
            c.transform.SetParent(root, false);
            c.transform.localPosition = cornerSpots[i];
            corners[i] = c.transform;
        }

        // position, size, resting x/z after the fall (y follows from the size)
        float[][] layout =
        {
            // front rows
            new[] { 9.04f, -2.60f, -4.29f, 0.28f, 0.20f, 0.18f, 8.75f, -3.95f },
            new[] { 9.32f, -2.60f, -4.29f, 0.27f, 0.20f, 0.19f, 9.15f, -3.75f },
            new[] { 9.59f, -2.60f, -4.29f, 0.27f, 0.20f, 0.18f, 9.75f, -4.00f },
            new[] { 9.00f, -2.40f, -4.29f, 0.22f, 0.20f, 0.17f, 8.70f, -3.45f },
            new[] { 9.27f, -2.40f, -4.29f, 0.32f, 0.20f, 0.18f, 9.45f, -3.45f },
            new[] { 9.57f, -2.40f, -4.29f, 0.28f, 0.20f, 0.18f, 10.05f, -3.70f },
            new[] { 9.06f, -2.21f, -4.29f, 0.30f, 0.18f, 0.17f, 8.95f, -3.15f },
            new[] { 9.36f, -2.21f, -4.29f, 0.30f, 0.18f, 0.17f, 9.65f, -3.05f },
            new[] { 9.61f, -2.21f, -4.29f, 0.22f, 0.18f, 0.16f, 10.15f, -3.30f },
            // on top of the box
            new[] { 9.08f, -2.14f, -4.52f, 0.34f, 0.12f, 0.36f, 9.15f, -3.35f },
            new[] { 9.42f, -2.14f, -4.55f, 0.36f, 0.13f, 0.34f, 9.85f, -3.55f },
            // both ends
            new[] { 8.82f, -2.46f, -4.60f, 0.17f, 0.46f, 0.40f, 8.65f, -4.45f },
            new[] { 9.69f, -2.48f, -4.60f, 0.18f, 0.42f, 0.40f, 10.05f, -4.55f },
        };

        Material stoneA = HouseBlockoutBuilder.Mat("Mystery_LooseStone", new Color(0.31f, 0.30f, 0.29f), 0.08f);
        Material stoneB = HouseBlockoutBuilder.Mat("Mystery_LooseStoneDark", new Color(0.22f, 0.22f, 0.23f), 0.1f);
        Transform[] stones = new Transform[layout.Length];
        Vector3[] rest = new Vector3[layout.Length];
        for (int i = 0; i < layout.Length; i++)
        {
            float[] s = layout[i];
            GameObject stone = HouseBlockoutBuilder.Box("LooseStone_" + (i + 1), new Vector3(s[0], s[1], s[2]),
                new Vector3(s[3], s[4], s[5]), i % 3 == 1 ? stoneB : stoneA, root);
            stone.transform.localRotation = Quaternion.Euler((i * 7) % 5 - 2f, (i * 11) % 9 - 4f, (i * 5) % 7 - 3f);
            stones[i] = stone.transform;
            // Tall end stones topple onto their side, so they rest on the floor by their thinnest half.
            rest[i] = new Vector3(s[6], -2.7f + Mathf.Min(s[3], s[4], s[5]) * 0.5f, s[7]);
        }

        CellarChild child = host.AddComponent<CellarChild>();
        SerializedObject so = new SerializedObject(child);
        SerializedProperty cornerList = so.FindProperty("_corners");
        cornerList.arraySize = corners.Length;
        for (int i = 0; i < corners.Length; i++) cornerList.GetArrayElementAtIndex(i).objectReferenceValue = corners[i];
        SerializedProperty stoneList = so.FindProperty("_stones");
        SerializedProperty restList = so.FindProperty("_stoneRestPositions");
        stoneList.arraySize = stones.Length;
        restList.arraySize = rest.Length;
        for (int i = 0; i < stones.Length; i++)
        {
            stoneList.GetArrayElementAtIndex(i).objectReferenceValue = stones[i];
            restList.GetArrayElementAtIndex(i).vector3Value = rest[i];
        }
        so.ApplyModifiedProperties();

        P(child, "_lockbox", lockbox);
        P(child, "_hudRoot", hud);
        P(child, "_font", AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Zemheri_Body_SDF.asset"));
        SetClips(child, "_childRunWood", "child_run_wood");
        SetClips(child, "_childHum", "child_hum");
    }

    // ---------- Helpers ----------

    private static GameObject Decoration(string name, Vector3 localPos, Vector3 size, Material mat, Transform parent)
    {
        GameObject g = HouseBlockoutBuilder.Box(name, localPos, size, mat, parent);
        Object.DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }

    /// <summary>Fills an AudioClip[] field with "name" and its numbered takes "name_1".."name_8", whichever exist.</summary>
    private static void SetClips(Object target, string prop, string name)
    {
        List<AudioClip> clips = new List<AudioClip>();
        for (int i = 0; i <= 8; i++)
        {
            string path = SfxDir + name + (i == 0 ? string.Empty : "_" + i);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path + ".mp3");
            if (clip == null) clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path + ".wav");
            if (clip != null) clips.Add(clip);
        }

        SerializedObject so = new SerializedObject(target);
        SerializedProperty list = so.FindProperty(prop);
        list.arraySize = clips.Count;
        for (int i = 0; i < clips.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
        so.ApplyModifiedProperties();
    }

    // The full build wires the catalog afterwards; this covers running the Mystery menu on its own.
    private static void AddToCatalog(ItemData item)
    {
        GameObject player = GameObject.Find("Player");
        Inventory inventory = player != null ? player.GetComponent<Inventory>() : null;
        if (inventory == null || item == null) return;
        SerializedObject so = new SerializedObject(inventory);
        SerializedProperty catalog = so.FindProperty("_catalog");
        for (int i = 0; i < catalog.arraySize; i++)
            if (catalog.GetArrayElementAtIndex(i).objectReferenceValue == item) return;
        catalog.arraySize++;
        catalog.GetArrayElementAtIndex(catalog.arraySize - 1).objectReferenceValue = item;
        so.ApplyModifiedProperties();
    }
}
