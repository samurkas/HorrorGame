using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using MemoryMesh = FinaleBuilder.MemoryMesh;

/// <summary>
/// House props, room decor, windows, and URP post-processing/fog setup for PlayerAndPropsBuilder.
/// </summary>
public static partial class PlayerAndPropsBuilder
{
    private static void BuildProps(NoteReaderUI reader)
    {
        Material furn = HouseBlockoutBuilder.LoadMat("Blockout_Furniture");
        Material stoveM = HouseBlockoutBuilder.LoadMat("Blockout_Stove");
        Material paperM = HouseBlockoutBuilder.LoadMat("Blockout_Paper");
        Material keyM = HouseBlockoutBuilder.LoadMat("Blockout_Key");
        Material combM = HouseBlockoutBuilder.LoadMat("Blockout_Comb");
        NoteData journal = AssetDatabase.LoadAssetAtPath<NoteData>("Assets/_Project/ScriptableObjects/Notes/Note_Journal_01.asset");
        NoteData torn = AssetDatabase.LoadAssetAtPath<NoteData>("Assets/_Project/ScriptableObjects/Notes/Note_TornPage_01.asset");
        ItemData key = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/ScriptableObjects/Items/Item_PantryKey.asset");
        ItemData comb = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/ScriptableObjects/Items/Item_WoolComb.asset");

        GameObject props = new GameObject("Props");

        // Stove (ocak) in the living room — warm intimate ember hearth surrounded by deep room shadows
        GameObject stove = HouseBlockoutBuilder.Box("Ocak_Stove", new Vector3(0.55f, 0.4f, 2.5f), new Vector3(0.8f, 0.8f, 1f), stoveM, props.transform);
        GameObject stoveLightGo = new GameObject("Ocak_Light");
        stoveLightGo.transform.SetParent(stove.transform, false);
        // In front of the grate, level with the flames: from above, the stove threw huge wing shadows across the floor.
        stoveLightGo.transform.position = new Vector3(1.45f, 0.55f, 2.5f);
        Light stoveLight = stoveLightGo.AddComponent<Light>();
        stoveLight.type = LightType.Point; stoveLight.color = new Color(1f, 0.56f, 0.22f);
        stoveLight.intensity = 3.0f; stoveLight.range = 6.8f;
        stoveLight.shadows = LightShadows.Soft;
        stoveLight.shadowStrength = 0.6f;
        var stoveUrp = stoveLightGo.GetComponent<UniversalAdditionalLightData>()
            ?? stoveLightGo.AddComponent<UniversalAdditionalLightData>();
        P(stoveUrp, "m_AdditionalLightsShadowResolutionTier", 0); // Low (256px/face) -> 6x256 + 512 fits cleanly in 2048 atlas!

        // Glowing stove firebox on east face (+X): cast-iron frame, grate bars, burning logs, and bright HDR ember bed
        Material emberMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Stove_Embers.mat");
        if (emberMat == null)
        {
            emberMat = HouseBlockoutBuilder.Mat("Stove_Embers", new Color(0.95f, 0.28f, 0.06f), 0.15f);
        }
        emberMat.SetColor("_BaseColor", new Color(0.1f, 0.03f, 0.01f, 1f));   // dark: the fire's own light sits right in front of it
        emberMat.EnableKeyword("_EMISSION");
        emberMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
        emberMat.SetColor("_EmissionColor", new Color(1f, 0.34f, 0.07f) * 1.9f);
        EditorUtility.SetDirty(emberMat);

        GameObject emberFace = HouseBlockoutBuilder.Box("Stove_Embers", new Vector3(0.41f, -0.06f, 0f), new Vector3(0.03f, 0.34f, 0.48f), emberMat, stove.transform);
        Object.DestroyImmediate(emberFace.GetComponent<Collider>());

        // Cast-iron firebox surround & vertical grate bars so the fire reads unmistakably as a burning stove hearth
        Material ironDark = HouseBlockoutBuilder.Mat("Stove_IronGrate", new Color(0.12f, 0.112f, 0.105f), 0.45f);
        ironDark.SetFloat("_Metallic", 0.5f);
        EditorUtility.SetDirty(ironDark);
        void GratePart(string n, Vector3 lp, Vector3 ls, Vector3? rot = null)
        {
            GameObject p = HouseBlockoutBuilder.Box(n, lp, ls, ironDark, stove.transform);
            if (rot.HasValue) p.transform.localEulerAngles = rot.Value;
            Object.DestroyImmediate(p.GetComponent<Collider>());
        }
        GratePart("Firebox_Top", new Vector3(0.43f, 0.125f, 0f), new Vector3(0.05f, 0.04f, 0.56f));
        GratePart("Firebox_Bot", new Vector3(0.43f, -0.245f, 0f), new Vector3(0.06f, 0.045f, 0.56f));
        GratePart("Firebox_L", new Vector3(0.43f, -0.06f, -0.26f), new Vector3(0.05f, 0.40f, 0.04f));
        GratePart("Firebox_R", new Vector3(0.43f, -0.06f, 0.26f), new Vector3(0.05f, 0.40f, 0.04f));
        for (int g = 0; g < 4; g++)
        {
            float gz = Mathf.Lerp(-0.16f, 0.16f, g / 3f);
            GratePart("Firebox_Grate_" + g, new Vector3(0.445f, -0.06f, gz), new Vector3(0.018f, 0.35f, 0.018f));
        }
        // Charred burning logs nestled at the base of the firebox
        Material charredLog = HouseBlockoutBuilder.Mat("Stove_CharredLog", new Color(0.14f, 0.07f, 0.04f), 0.12f);
        charredLog.EnableKeyword("_EMISSION");
        charredLog.SetColor("_EmissionColor", new Color(0.85f, 0.20f, 0.03f) * 1.6f);
        EditorUtility.SetDirty(charredLog);
        GameObject log1 = HouseBlockoutBuilder.Box("Stove_Log_0", new Vector3(0.425f, -0.18f, -0.06f), new Vector3(0.07f, 0.065f, 0.26f), charredLog, stove.transform);
        log1.transform.localEulerAngles = new Vector3(14f, 18f, 6f);
        Object.DestroyImmediate(log1.GetComponent<Collider>());
        GameObject log2 = HouseBlockoutBuilder.Box("Stove_Log_1", new Vector3(0.425f, -0.17f, 0.08f), new Vector3(0.07f, 0.06f, 0.24f), charredLog, stove.transform);
        log2.transform.localEulerAngles = new Vector3(-16f, -15f, -4f);
        Object.DestroyImmediate(log2.GetComponent<Collider>());

        // Kitchen table + journal note + dim warm kitchen bulb (leaves corners & barn door in dread shadow)
        HouseBlockoutBuilder.Box("Kitchen_Table", new Vector3(8.9f, 0.4f, 2.15f), new Vector3(1.6f, 0.8f, 0.9f), furn, props.transform);
        GameObject journalGo = HouseBlockoutBuilder.Box("Note_Journal", new Vector3(8.95f, 0.815f, 2.15f), new Vector3(0.3f, 0.02f, 0.2f), paperM, props.transform);
        NoteInteractable ni = journalGo.AddComponent<NoteInteractable>();
        P(ni, "_note", journal); P(ni, "_reader", reader);
        GameObject kitchenLight = new GameObject("Kitchen_Light");
        kitchenLight.transform.SetParent(props.transform, false);
        kitchenLight.transform.position = new Vector3(8.9f, 2.15f, 2.25f);
        Light kl = kitchenLight.AddComponent<Light>();
        kl.type = LightType.Point; kl.color = new Color(1f, 0.62f, 0.28f); kl.intensity = 1.35f; kl.range = 4.6f; kl.shadows = LightShadows.None;
        kitchenLight.AddComponent<OilLampFlicker>();

        // Kitchen cabinet with drawer (holds the pantry key)
        GameObject cab = new GameObject("Cabinet");
        cab.transform.SetParent(props.transform, false);
        cab.transform.position = new Vector3(11.6f, 0f, 2.5f);
        HouseBlockoutBuilder.Box("Bottom", new Vector3(0f, 0.025f, 0f), new Vector3(0.5f, 0.05f, 1.2f), furn, cab.transform);
        HouseBlockoutBuilder.Box("Top", new Vector3(0f, 0.875f, 0f), new Vector3(0.5f, 0.05f, 1.2f), furn, cab.transform);
        HouseBlockoutBuilder.Box("Back", new Vector3(0.23f, 0.45f, 0f), new Vector3(0.04f, 0.8f, 1.2f), furn, cab.transform);
        HouseBlockoutBuilder.Box("SideL", new Vector3(0f, 0.45f, -0.58f), new Vector3(0.5f, 0.8f, 0.04f), furn, cab.transform);
        HouseBlockoutBuilder.Box("SideR", new Vector3(0f, 0.45f, 0.58f), new Vector3(0.5f, 0.8f, 0.04f), furn, cab.transform);
        GameObject drawer = new GameObject("Drawer");
        drawer.transform.SetParent(cab.transform, false);
        HouseBlockoutBuilder.Box("Front", new Vector3(-0.235f, 0.68f, 0f), new Vector3(0.03f, 0.25f, 1.12f), furn, drawer.transform);
        HouseBlockoutBuilder.Box("Tray", new Vector3(-0.04f, 0.57f, 0f), new Vector3(0.4f, 0.03f, 1.1f), furn, drawer.transform);
        Drawer dr = drawer.AddComponent<Drawer>();
        P(dr, "_openOffset", new Vector3(-0.45f, 0f, 0f));
        GameObject keyGo = HouseBlockoutBuilder.Box("Pickup_PantryKey", new Vector3(-0.05f, 0.605f, 0f), new Vector3(0.14f, 0.02f, 0.05f), keyM, drawer.transform);
        PickupItem keyPick = keyGo.AddComponent<PickupItem>();
        P(keyPick, "_item", key);

        // Bedroom: hollow interactive HideSpot Wardrobe along east wall (the mattress is built by BuildBedding, once
        // the bed frame it has to lie on is there).
        GameObject wardrobe = new GameObject("Wardrobe");
        wardrobe.transform.SetParent(props.transform, false);
        wardrobe.transform.localPosition = new Vector3(4.55f, 0f, 8.25f);
        // Hollow wooden sanctuary cabinet with slatted front doors & central vertical peek gap facing -X into Bedroom
        HouseBlockoutBuilder.Box("W_Back", new Vector3(0.28f, 1.0f, 0f), new Vector3(0.05f, 2.0f, 1.20f), furn, wardrobe.transform);
        HouseBlockoutBuilder.Box("W_Top", new Vector3(0f, 1.98f, 0f), new Vector3(0.62f, 0.05f, 1.22f), furn, wardrobe.transform);
        HouseBlockoutBuilder.Box("W_SideL", new Vector3(0f, 1.0f, -0.58f), new Vector3(0.60f, 2.0f, 0.05f), furn, wardrobe.transform);
        HouseBlockoutBuilder.Box("W_SideR", new Vector3(0f, 1.0f, 0.58f), new Vector3(0.60f, 2.0f, 0.05f), furn, wardrobe.transform);
        // Left & right doors leaving an atmospheric 15cm center viewing gap at eye height!
        HouseBlockoutBuilder.Box("W_DoorL", new Vector3(-0.29f, 1.0f, -0.33f), new Vector3(0.04f, 1.94f, 0.46f), furn, wardrobe.transform);
        HouseBlockoutBuilder.Box("W_DoorR", new Vector3(-0.29f, 1.0f, 0.33f), new Vector3(0.04f, 1.94f, 0.46f), furn, wardrobe.transform);
        HouseBlockoutBuilder.Box("W_TopTrim", new Vector3(-0.29f, 1.85f, 0f), new Vector3(0.045f, 0.22f, 0.24f), furn, wardrobe.transform).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("W_BotTrim", new Vector3(-0.29f, 0.45f, 0f), new Vector3(0.045f, 0.90f, 0.24f), furn, wardrobe.transform).GetComponent<Collider>().enabled = false;
        HideSpot hideSpot = wardrobe.AddComponent<HideSpot>();
        P(hideSpot, "_hideLocalOffset", new Vector3(0.04f, 0f, 0f));
        P(hideSpot, "_exitLocalOffset", new Vector3(-0.82f, 0f, 0f));
        P(hideSpot, "_peekLocalForward", new Vector3(-1f, 0f, 0f));
        P(hideSpot, "_doorCreakClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/door_open.mp3"));
        P(hideSpot, "_gaspClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/breath_hold_gasp.wav"));

        // Pantry: shelves clear of Wall_Z8.5 (X=8.4..8.6); Shelf_High lowered to 1.16 (scaled 1.45m < 1.55m eye height) so top items are unobstructed
        HouseBlockoutBuilder.Box("Shelf_Low", new Vector3(8.12f, 0.8f, 9.25f), new Vector3(0.44f, 0.06f, 2.5f), furn, props.transform);
        HouseBlockoutBuilder.Box("Shelf_High", new Vector3(8.12f, 1.16f, 9.25f), new Vector3(0.44f, 0.06f, 2.5f), furn, props.transform);
        GameObject combGo = HouseBlockoutBuilder.Box("Pickup_WoolComb", new Vector3(8.08f, 0.85f, 8.95f), new Vector3(0.25f, 0.03f, 0.08f), combM, props.transform);
        PickupItem combPick = combGo.AddComponent<PickupItem>();
        P(combPick, "_item", comb);
        PointLight("Pantry_Light", props.transform, new Vector3(6.75f, 2.15f, 9.0f), new Color(1f, 0.62f, 0.30f), 0.62f, 3.4f, LightShadows.None, true);

        // Grandfather's room: bed along east wall + TornPage_01 cleanly on GF_Table (Chest_North is the coded chest)
        HouseBlockoutBuilder.Box("Bed_Grandfather", new Vector3(11.35f, 0.25f, 9.55f), new Vector3(0.95f, 0.5f, 1.95f), furn, props.transform);
        GameObject tornGo = HouseBlockoutBuilder.Box("Note_TornPage", new Vector3(9.20f, 0.815f, 8.38f), new Vector3(0.26f, 0.015f, 0.18f), paperM, props.transform);
        NoteInteractable tni = tornGo.AddComponent<NoteInteractable>();
        P(tni, "_note", torn); P(tni, "_reader", reader);

        BuildDecor(props.transform);
    }

    public static GameObject Cyl(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject g = Part(PrimitiveType.Cylinder, name, parent, pos, Vector3.zero, scale, mat);
        g.AddComponent<CapsuleCollider>().height = 2f;
        g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        return g;
    }

    public static Light PointLight(string name, Transform parent, Vector3 pos, Color color, float intensity, float range, LightShadows shadows, bool flicker = false)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        Light l = g.AddComponent<Light>();
        l.type = LightType.Point; l.color = color; l.intensity = intensity; l.range = range; l.shadows = shadows;
        if (flicker) g.AddComponent<OilLampFlicker>();
        return l;
    }

    // Window on an interior wall face: dark cold glass, frame, cross bars, sill and a faint cold light patch.
    public static void Window(Transform parent, Material door, Material glass, Vector3 center, bool wallAlongX, float inward)
    {
        float w = 1.0f, h = 1.1f, t = 0.06f;
        // inward: +1 / -1 direction the room lies in, perpendicular to the wall
        Vector3 n = wallAlongX ? new Vector3(0f, 0f, inward) : new Vector3(inward, 0f, 0f);
        Vector3 across = wallAlongX ? Vector3.right : Vector3.forward;
        Vector3 sz(float along, float up, float depth) => wallAlongX ? new Vector3(along, up, depth) : new Vector3(depth, up, along);

        Transform g = new GameObject("Window").transform;
        g.SetParent(parent, false);
        HouseBlockoutBuilder.Box("Glass", center + n * 0.01f, sz(w, h, 0.02f), glass, g).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("FrameTop", center + n * 0.03f + Vector3.up * (h * 0.5f), sz(w + 0.12f, t, 0.08f), door, g);
        HouseBlockoutBuilder.Box("FrameBottom", center + n * 0.03f + Vector3.down * (h * 0.5f), sz(w + 0.12f, t, 0.08f), door, g);
        HouseBlockoutBuilder.Box("FrameL", center + n * 0.03f - across * (w * 0.5f), sz(t, h, 0.08f), door, g);
        HouseBlockoutBuilder.Box("FrameR", center + n * 0.03f + across * (w * 0.5f), sz(t, h, 0.08f), door, g);
        HouseBlockoutBuilder.Box("BarV", center + n * 0.03f, sz(0.04f, h, 0.05f), door, g);
        HouseBlockoutBuilder.Box("BarH", center + n * 0.03f, sz(w, 0.04f, 0.05f), door, g);
        HouseBlockoutBuilder.Box("Sill", center + n * 0.08f + Vector3.down * (h * 0.5f + 0.04f), sz(w + 0.25f, 0.04f, 0.2f), door, g);
        PointLight("WindowGlow", g, center + n * 0.48f, new Color(0.28f, 0.42f, 0.78f), 0.22f, 2.5f, LightShadows.None);
    }

    public static GameObject BuildCandle(Transform parent, string name, Vector3 pos, float intensity, float range, Material waxMat, Material flameMat)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        body.name = "Wax";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        body.transform.localScale = new Vector3(0.045f, 0.06f, 0.045f);
        body.GetComponent<MeshRenderer>().sharedMaterial = waxMat;
        Object.DestroyImmediate(body.GetComponent<Collider>());
        GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        flame.name = "Flame";
        flame.transform.SetParent(root.transform, false);
        flame.transform.localPosition = new Vector3(0f, 0.14f, 0f);
        flame.transform.localScale = new Vector3(0.026f, 0.045f, 0.026f);
        flame.GetComponent<MeshRenderer>().sharedMaterial = flameMat;
        Object.DestroyImmediate(flame.GetComponent<Collider>());
        GameObject lightGo = new GameObject("Light");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.22f, 0f);
        Light l = lightGo.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.56f, 0.20f);
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        lightGo.AddComponent<OilLampFlicker>();
        return root;
    }

    public static void BuildDecor(Transform props)
    {
        Material furn = HouseBlockoutBuilder.LoadMat("Blockout_Furniture");
        Material door = HouseBlockoutBuilder.LoadMat("Blockout_Door");
        Material stoveM = HouseBlockoutBuilder.LoadMat("Blockout_Stove");
        Material glass = HouseBlockoutBuilder.Mat("Window_Glass", new Color(0.02f, 0.03f, 0.05f), 0.9f);
        glass.EnableKeyword("_EMISSION");
        glass.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // "black" would switch the keyword off again
        glass.SetColor("_EmissionColor", new Color(0.10f, 0.16f, 0.30f));
        Material redRug = HouseBlockoutBuilder.Mat("Rug_Red", new Color(0.34f, 0.07f, 0.06f), 0.05f);
        Material creamRug = HouseBlockoutBuilder.Mat("Rug_Cream", new Color(0.55f, 0.46f, 0.32f), 0.05f);
        Material darkRug = HouseBlockoutBuilder.Mat("Rug_Dark", new Color(0.16f, 0.07f, 0.09f), 0.05f);
        Material cloth = HouseBlockoutBuilder.Mat("Cloth_Blue", new Color(0.16f, 0.2f, 0.3f), 0.05f);
        Material cloth2 = HouseBlockoutBuilder.Mat("Cloth_Wool", new Color(0.42f, 0.34f, 0.26f), 0.05f);
        HouseBlockoutBuilder.Mat("Sack", new Color(0.45f, 0.38f, 0.26f), 0.03f);   // the set dressing's sacks use it
        Material copper = HouseBlockoutBuilder.Mat("Copper", new Color(0.72f, 0.38f, 0.2f), 0.75f);
        copper.SetFloat("_Metallic", 0.85f);
        Material lampGlow = HouseBlockoutBuilder.Mat("Lamp_Glow", new Color(1f, 0.65f, 0.3f), 0.5f);
        lampGlow.EnableKeyword("_EMISSION");
        lampGlow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        lampGlow.SetColor("_EmissionColor", new Color(2.2f, 1.1f, 0.4f));

        GameObject decor = new GameObject("Decor");
        decor.transform.SetParent(props, false);
        Transform d = decor.transform;

        // Ceiling beams
        float by = 2.49f;
        foreach (float z in new[] { 1.5f, 3.5f }) { HouseBlockoutBuilder.Box("Beam_L" + z, new Vector3(3f, by, z), new Vector3(5.8f, 0.22f, 0.18f), door, d); HouseBlockoutBuilder.Box("Beam_K" + z, new Vector3(9f, by, z), new Vector3(5.8f, 0.22f, 0.18f), door, d); }
        HouseBlockoutBuilder.Box("Beam_Corridor", new Vector3(6f, by, 6f), new Vector3(11.8f, 0.22f, 0.18f), door, d);
        foreach (float z in new[] { 8.5f, 10f }) { HouseBlockoutBuilder.Box("Beam_B" + z, new Vector3(2.5f, by, z), new Vector3(4.8f, 0.22f, 0.18f), door, d); HouseBlockoutBuilder.Box("Beam_G" + z, new Vector3(10.25f, by, z), new Vector3(3.3f, 0.22f, 0.18f), door, d); }
        HouseBlockoutBuilder.Box("Beam_P", new Vector3(6.75f, by, 9f), new Vector3(3.2f, 0.22f, 0.18f), door, d);

        // Windows (glass faces sit on the inner wall faces)
        Window(d, door, glass, new Vector3(1.3f, 1.5f, 0.1f), true, 1f);
        Window(d, door, glass, new Vector3(4.8f, 1.5f, 0.1f), true, 1f);
        Window(d, door, glass, new Vector3(9.0f, 1.5f, 0.1f), true, 1f);
        Window(d, door, glass, new Vector3(2.5f, 1.5f, 10.9f), true, -1f);
        Window(d, door, glass, new Vector3(10.25f, 1.5f, 10.9f), true, -1f);

        // Living room: kilim rug, sedir (NEATLY WEST OF X=2.5..3.5 ARCHWAY), low tray table, stove pipe, warm candle
        HouseBlockoutBuilder.Box("Rug_Outer", new Vector3(2.95f, 0.011f, 2.75f), new Vector3(2.6f, 0.02f, 1.8f), redRug, d).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("Rug_Mid", new Vector3(2.95f, 0.013f, 2.75f), new Vector3(2.3f, 0.02f, 1.5f), creamRug, d).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("Rug_Inner", new Vector3(2.95f, 0.015f, 2.75f), new Vector3(2.0f, 0.02f, 1.2f), darkRug, d).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("Sedir_Base", new Vector3(1.25f, 0.225f, 4.55f), new Vector3(1.8f, 0.45f, 0.55f), furn, d);
        HouseBlockoutBuilder.Box("Sedir_Cushion", new Vector3(1.25f, 0.5f, 4.55f), new Vector3(1.72f, 0.1f, 0.5f), cloth, d);
        HouseBlockoutBuilder.Box("Sedir_Back", new Vector3(1.25f, 0.84f, 4.82f), new Vector3(1.8f, 0.58f, 0.08f), cloth2, d);
        Cyl("TrayTable", d, new Vector3(2.95f, 0.2f, 2.75f), new Vector3(0.62f, 0.1f, 0.62f), furn);
        Cyl("StovePipe", d, new Vector3(0.55f, 1.7f, 2.5f), new Vector3(0.14f, 0.9f, 0.14f), stoveM);
        HouseBlockoutBuilder.Box("WoodPile", new Vector3(0.45f, 0.2f, 1.15f), new Vector3(0.6f, 0.4f, 0.8f), furn, d);
        BuildCandle(d, "Candle_Living", new Vector3(4.65f, 0.62f, 0.85f), 0.72f, 3.2f, creamRug, lampGlow);

        // Kitchen: counter moved OFF Door_Barn to south-west wall under PotShelf!
        HouseBlockoutBuilder.Box("Counter", new Vector3(7.6f, 0.45f, 0.45f), new Vector3(1.6f, 0.9f, 0.6f), furn, d);
        HouseBlockoutBuilder.Box("Stool_A", new Vector3(8.4f, 0.225f, 3.05f), new Vector3(0.35f, 0.45f, 0.35f), furn, d);
        HouseBlockoutBuilder.Box("Stool_B", new Vector3(9.4f, 0.225f, 1.2f), new Vector3(0.35f, 0.45f, 0.35f), furn, d);
        HouseBlockoutBuilder.Box("PotShelf", new Vector3(7.6f, 1.55f, 0.25f), new Vector3(1.6f, 0.04f, 0.25f), furn, d);
        for (int i = 0; i < 3; i++) Cyl("CopperPot" + i, d, new Vector3(7.1f + i * 0.5f, 1.63f, 0.25f), new Vector3(0.2f, 0.06f, 0.2f), copper);
        Cyl("BigPot", d, new Vector3(8.05f, 0.98f, 0.45f), new Vector3(0.38f, 0.08f, 0.38f), copper);

        // Bedroom: warm oil lamp
        HouseBlockoutBuilder.Box("Bedside", new Vector3(2.25f, 0.25f, 10.45f), new Vector3(0.5f, 0.5f, 0.5f), furn, d);
        Cyl("OilLamp_Base_B", d, new Vector3(2.40f, 0.53f, 10.45f), new Vector3(0.12f, 0.03f, 0.12f), stoveM);
        Cyl("OilLamp_Glass_B", d, new Vector3(2.40f, 0.62f, 10.45f), new Vector3(0.09f, 0.06f, 0.09f), lampGlow);
        PointLight("OilLamp_Light_B", d, new Vector3(2.40f, 1.05f, 10.30f), new Color(1f, 0.56f, 0.22f), 1.05f, 4.1f, LightShadows.None, true);
        HouseBlockoutBuilder.Box("Rug_Bedroom", new Vector3(2.8f, 0.011f, 8.9f), new Vector3(1.6f, 0.02f, 1.0f), creamRug, d).GetComponent<Collider>().enabled = false;

        // Pantry: crate and barrel along the west wall (the sacks are SetDressingBuilder's)
        HouseBlockoutBuilder.Box("Crate", new Vector3(5.55f, 0.2f, 8.85f), new Vector3(0.5f, 0.4f, 0.5f), furn, d);
        Cyl("Barrel", d, new Vector3(5.55f, 0.4f, 10.35f), new Vector3(0.55f, 0.4f, 0.55f), furn);

        // Grandfather's room: table clear of Door_Grandfather swing + warm gas lamp
        HouseBlockoutBuilder.Box("GF_Table", new Vector3(9.08f, 0.4f, 8.55f), new Vector3(0.80f, 0.8f, 0.60f), furn, d);
        Cyl("GasLamp_Base", d, new Vector3(8.85f, 0.83f, 8.45f), new Vector3(0.12f, 0.03f, 0.12f), stoveM);
        Cyl("GasLamp_Glass", d, new Vector3(8.85f, 0.93f, 8.45f), new Vector3(0.1f, 0.08f, 0.1f), lampGlow);
        PointLight("GasLamp_Light", d, new Vector3(9.05f, 1.35f, 8.55f), new Color(1f, 0.58f, 0.24f), 1.15f, 4.3f, LightShadows.None, true);
        HouseBlockoutBuilder.Box("GF_Chair", new Vector3(9.15f, 0.225f, 9.35f), new Vector3(0.4f, 0.45f, 0.4f), furn, d);

        // Corridor runner + warm wall sconces (illuminating the entire hall + scare candle anchors!)
        HouseBlockoutBuilder.Box("Runner", new Vector3(6f, 0.011f, 6f), new Vector3(8f, 0.02f, 0.9f), darkRug, d).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("Runner_Edge", new Vector3(6f, 0.013f, 6f), new Vector3(7.8f, 0.02f, 0.7f), creamRug, d).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("Runner_Core", new Vector3(6f, 0.015f, 6f), new Vector3(7.6f, 0.02f, 0.5f), redRug, d).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("Sconce_W", new Vector3(1.55f, 1.72f, 6.84f), new Vector3(0.24f, 0.04f, 0.18f), furn, d).GetComponent<Collider>().enabled = false;
        BuildCandle(d, "Candle_Corridor_W", new Vector3(1.55f, 1.74f, 6.80f), 0.68f, 3.4f, creamRug, lampGlow);
        HouseBlockoutBuilder.Box("Sconce_E", new Vector3(8.45f, 1.72f, 6.84f), new Vector3(0.24f, 0.04f, 0.18f), furn, d).GetComponent<Collider>().enabled = false;
        BuildCandle(d, "Candle_Corridor_E", new Vector3(8.45f, 1.74f, 6.80f), 0.68f, 3.4f, creamRug, lampGlow);
        BuildCandle(d, "Candle_Phone", new Vector3(5.82f, 0.76f, 5.35f), 0.50f, 2.5f, creamRug, lampGlow);

        // Real (Poly Haven, CC0) models replace the matching primitive stand-ins
        ModelDecorBuilder.Build(d);
        BuildBedding(props, d);
    }

    // ------------------------------------------------------------------ beds

    // The mattress of the bedroom lies on the wire springs of the model, wherever they are; both beds get a woven wool
    // blanket and a linen pillow. "Blanket" and "GF_Blanket" are found by name at run time (BedShape).
    private static void BuildBedding(Transform props, Transform decor)
    {
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models/Generated");

        float springs = SpringHeight(decor);
        const float thick = 0.17f;
        float low = springs - 0.012f, top = low + thick;
        HouseBlockoutBuilder.Box("Bed_Bedroom", new Vector3(1.15f, low + thick * 0.5f, 9.65f), new Vector3(0.92f, thick, 1.85f),
            HouseBlockoutBuilder.LoadMat("Blockout_Furniture"), props);

        Material wool = Cloth("Bed_Wool", new Color(0.74f, 0.40f, 0.32f), 2.2f);
        Material woolGf = Cloth("Bed_Wool_GF", new Color(0.55f, 0.52f, 0.42f), 2.2f);
        Material linen = Cloth("Bed_Linen", new Color(0.88f, 0.84f, 0.72f), 3.2f);
        Pillow(decor, "Pillow", new Vector3(1.15f, top, 10.36f), new Vector3(0.25f, 0.1f, 0.16f), linen);
        Blanket(decor, "Blanket", new Vector3(1.15f, top, 9.35f), wool);
        // Grandfather's bed ends at 0.5 (the Bed_Grandfather box above).
        Pillow(decor, "GF_Pillow", new Vector3(11.35f, 0.5f, 10.25f), new Vector3(0.25f, 0.095f, 0.17f), linen);
        Blanket(decor, "GF_Blanket", new Vector3(11.35f, 0.5f, 9.25f), woolGf);
    }

    // The highest thing across the middle of the bed frame, clear of head, foot and side rails. Triangles, not points:
    // a wire runs from rail to rail and has no vertex in the middle.
    private static float SpringHeight(Transform decor)
    {
        const float fallback = 0.44f;
        Transform frame = decor.Find("Models/old_bed_frame");
        float top = 0f;
        if (frame != null)
            foreach (MeshFilter filter in frame.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null) continue;
                Vector3[] v = mesh.vertices;
                if (v.Length == 0) continue;
                Matrix4x4 plan = decor.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                int[] t = mesh.triangles;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Vector3 a = plan.MultiplyPoint3x4(v[t[i]]), b = plan.MultiplyPoint3x4(v[t[i + 1]]), c = plan.MultiplyPoint3x4(v[t[i + 2]]);
                    if (Mathf.Min(a.x, b.x, c.x) > 1.3f || Mathf.Max(a.x, b.x, c.x) < 1.0f) continue;
                    if (Mathf.Min(a.z, b.z, c.z) > 10.05f || Mathf.Max(a.z, b.z, c.z) < 9.25f) continue;
                    float y = Mathf.Max(a.y, b.y, c.y);
                    if (y < 0.7f) top = Mathf.Max(top, y);
                }
            }
        float springs = top > 0.2f ? Mathf.Min(top, 0.6f) : fallback;
        Debug.Log("[Zemheri] Bed springs at " + springs.ToString("F3") + (top > 0.2f ? "" : " (not measured)") + " plan metres.");
        return springs;
    }

    private static Material Cloth(string name, Color tint, float tiles)
    {
        Material m = FinaleBuilder.Textured(name, "fabric_pattern_07", tint, 0.03f);
        m.SetTextureScale("_BaseMap", Vector2.one * tiles);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static GameObject Soft(Transform parent, string name, Vector3 at, MemoryMesh mesh, Material mat)
    {
        GameObject g = FinaleBuilder.Node(name, parent, mesh.Save("Bed_" + name), mat);
        g.transform.localPosition = at;
        g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        return g;
    }

    // Rows run along +z, columns along +x; the faces look up (and outward where the sheet hangs down).
    private static void Sheet(MemoryMesh m, Vector3[,] p, Vector2[,] uv)
    {
        int nx = p.GetLength(0), nz = p.GetLength(1), first = m.Count;
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
                m.Add(p[i, j], uv[i, j]);
        for (int j = 0; j < nz - 1; j++)
            for (int i = 0; i < nx - 1; i++)
            {
                int a = first + j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                m.Triangle(0, a, c, b);
                m.Triangle(0, b, c, d);
            }
    }

    private static void Pillow(Transform parent, string name, Vector3 at, Vector3 half, Material mat)
    {
        const int nx = 17, nz = 13;
        Vector3[,] p = new Vector3[nx, nz];
        Vector2[,] uv = new Vector2[nx, nz];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                float u = i / (nx - 1f) * 2f - 1f, v = j / (nz - 1f) * 2f - 1f;
                float puff = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u * u * u)) * Mathf.Sqrt(Mathf.Max(0f, 1f - v * v * v * v));
                puff *= 1f - 0.3f * Mathf.Exp(-(u * u + v * v) * 3f);       // where a head has lain
                puff *= 0.9f + 0.2f * Mathf.PerlinNoise(u * 2.3f + 5f, v * 2.3f + 1f);
                p[i, j] = new Vector3(u * half.x * (1f - 0.07f * (1f - v * v)), 0.004f + half.y * puff, v * half.z * (1f - 0.09f * (1f - u * u)));
                uv[i, j] = new Vector2(p[i, j].x, p[i, j].z);
            }
        MemoryMesh m = new MemoryMesh();
        Sheet(m, p, uv);
        Soft(parent, name, at, m, mat);
    }

    // "at" is the top of the mattress under the middle of the blanket. The blanket hangs over both long sides and is
    // turned back once at the head.
    private static void Blanket(Transform parent, string name, Vector3 at, Material mat)
    {
        const float flat = 0.43f, bend = 0.035f, hang = 0.09f, length = 1.15f;
        const int across = 29, along = 47;
        float arc = bend * Mathf.PI * 0.5f, half = flat + arc + hang;

        Vector3[,] p = new Vector3[across, along];
        Vector2[,] uv = new Vector2[across, along];
        for (int i = 0; i < across; i++)
            for (int j = 0; j < along; j++)
            {
                float s = Mathf.Lerp(-half, half, i / (across - 1f)), z = Mathf.Lerp(-length * 0.5f, length * 0.5f, j / (along - 1f));
                float side = Mathf.Sign(s), from = Mathf.Abs(s);
                float high = 0.029f + (Mathf.PerlinNoise(s * 9f + 3f + at.x, z * 7f) - 0.5f) * 0.014f;
                if (z > length * 0.5f - 0.16f) high += 0.007f;
                high = Mathf.Min(high, Mathf.Lerp(0.006f, 0.044f, Mathf.Clamp01((length * 0.5f - Mathf.Abs(z)) / 0.03f)));

                float x = from, y = high;
                if (from > flat)
                {
                    float over = from - flat, angle = Mathf.Min(over, arc) / bend, below = Mathf.Max(0f, over - arc);
                    x = flat + bend * Mathf.Sin(angle) + (Mathf.Sin(z * 23f + side * 2f) * 0.5f + 0.5f) * 0.014f * (below / hang);
                    y = high - bend + bend * Mathf.Cos(angle) - below;
                }
                p[i, j] = new Vector3(x * side, y, z);
                uv[i, j] = new Vector2(s, z);
            }
        MemoryMesh m = new MemoryMesh();
        Sheet(m, p, uv);
        GameObject g = Soft(parent, name, at, m, mat);

        // Thin and flat on top: the cards that are laid on the bed come to rest on the blanket, not under it.
        BoxCollider box = g.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.023f, 0f);
        box.size = new Vector3(0.86f, 0.046f, length);
    }

    public static void BuildAtmosphere(GameObject camGo)
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.022f;
        RenderSettings.fogColor = new Color(0.020f, 0.027f, 0.043f);

        string dir = "Assets/_Project/Settings";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/_Project", "Settings");
        string path = dir + "/Zemheri_PostFX.asset";
        AssetDatabase.DeleteAsset(path);
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        Vignette vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.31f); vig.smoothness.Override(0.52f);
        FilmGrain grain = profile.Add<FilmGrain>(true);
        grain.type.Override(FilmGrainLookup.Thin1); grain.intensity.Override(0.20f);
        ColorAdjustments ca = profile.Add<ColorAdjustments>(true);
        ca.postExposure.Override(0.8f); ca.contrast.Override(2f); ca.saturation.Override(-12f);
        ca.colorFilter.Override(new Color(0.97f, 0.985f, 1.0f));
        // Cold in the dark, warm where something burns.
        SplitToning split = profile.Add<SplitToning>(true);
        split.shadows.Override(new Color(0.42f, 0.50f, 0.60f)); split.highlights.Override(new Color(0.56f, 0.50f, 0.43f)); split.balance.Override(-12f);
        LiftGammaGain lgg = profile.Add<LiftGammaGain>(true);
        lgg.lift.Override(new Vector4(0.98f, 0.99f, 1.02f, 0.0f));
        lgg.gamma.Override(new Vector4(1.0f, 1.0f, 1.0f, 0.0f));
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.95f); bloom.intensity.Override(0.5f); bloom.scatter.Override(0.68f);
        ChromaticAberration chroma = profile.Add<ChromaticAberration>(true);
        chroma.intensity.Override(0.03f);
        Tonemapping tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);
        foreach (VolumeComponent vc in profile.components) AssetDatabase.AddObjectToAsset(vc, profile);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        GameObject volGo = new GameObject("Global Volume");
        Volume vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = profile;

        UniversalAdditionalCameraData data = camGo.GetComponent<UniversalAdditionalCameraData>();
        if (data == null) data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.dithering = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
    }
}
