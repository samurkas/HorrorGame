using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// First-person hands and flashlight rig setup for PlayerAndPropsBuilder.
/// </summary>
public static partial class PlayerAndPropsBuilder
{
    public static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localEulerAngles = euler;
        g.transform.localScale = scale;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Object.DestroyImmediate(g.GetComponent<Collider>());   // hands must never block rays or movement
        return g;
    }

    public static void BuildHands(Transform camRoot, out Transform handsRoot, out Transform lightMount)
    {
        Material skin = HouseBlockoutBuilder.Mat("Hands_Wool_Glove", new Color(0.10f, 0.085f, 0.075f), 0.03f);
        Material sleeve = HouseBlockoutBuilder.Mat("Hands_Sleeve", new Color(0.11f, 0.13f, 0.17f), 0.08f);
        Material metal = HouseBlockoutBuilder.Mat("Hands_Flashlight", new Color(0.13f, 0.13f, 0.14f), 0.55f);
        Material lens = HouseBlockoutBuilder.Mat("Hands_FlashlightLens", new Color(0.9f, 0.88f, 0.75f), 0.9f);
        lens.EnableKeyword("_EMISSION");
        lens.SetColor("_EmissionColor", new Color(0.6f, 0.55f, 0.4f));

        GameObject root = new GameObject("Hands");
        root.transform.SetParent(camRoot, false);
        handsRoot = root.transform;

        // Right hand: holds the flashlight, pointing forward.
        GameObject r = new GameObject("Hand_R");
        r.transform.SetParent(root.transform, false);
        r.transform.localPosition = new Vector3(0.2f, -0.2f, 0.45f);
        r.transform.localEulerAngles = new Vector3(-6f, -8f, 0f);
        BuildArm(r.transform, skin, sleeve, true);
        Part(PrimitiveType.Cylinder, "FlashlightBody", r.transform, new Vector3(0f, 0f, 0.07f), new Vector3(90f, 0f, 0f), new Vector3(0.052f, 0.09f, 0.052f), metal);
        Part(PrimitiveType.Cylinder, "FlashlightHead", r.transform, new Vector3(0f, 0f, 0.175f), new Vector3(90f, 0f, 0f), new Vector3(0.07f, 0.015f, 0.07f), metal);
        Part(PrimitiveType.Cylinder, "FlashlightLens", r.transform, new Vector3(0f, 0f, 0.192f), new Vector3(90f, 0f, 0f), new Vector3(0.06f, 0.002f, 0.06f), lens);
        PointLight("HandFill", root.transform, camRoot.position + new Vector3(0f, -0.05f, 0.1f), new Color(1f, 0.8f, 0.6f), 0.18f, 1.3f, LightShadows.None);
        GameObject mount = new GameObject("LightMount");
        mount.transform.SetParent(r.transform, false);
        mount.transform.localPosition = new Vector3(0f, 0f, 0.2f);
        lightMount = mount.transform;

        // Left hand: relaxed, slightly cupped.
        GameObject l = new GameObject("Hand_L");
        l.transform.SetParent(root.transform, false);
        l.transform.localPosition = new Vector3(-0.2f, -0.21f, 0.43f);
        l.transform.localEulerAngles = new Vector3(-10f, 12f, 0f);
        BuildArm(l.transform, skin, sleeve, false);
    }

    public static void BuildArm(Transform hand, Material skin, Material sleeve, bool gripping)
    {
        // Hand mesh authored in Blender (Models/Hand_R|L.fbx). The models face -Z, so turn them around.
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/" + (gripping ? "Hand_R" : "Hand_L") + ".fbx");
        if (prefab != null)
        {
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.name = "HandModel"; model.transform.localScale = Vector3.one * 0.9f;
            model.transform.SetParent(hand, false);
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            model.transform.localPosition = new Vector3(0f, gripping ? 0.03f : 0f, -0.02f);
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = skin;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
        Part(PrimitiveType.Cylinder, "Sleeve", hand, new Vector3(0f, -0.005f, -0.3f), new Vector3(90f, 0f, 0f), new Vector3(0.1f, 0.1f, 0.1f), sleeve);
    }
}
