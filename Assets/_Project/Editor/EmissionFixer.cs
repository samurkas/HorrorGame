using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Since Unity 6.7 URP keeps a material's _EMISSION keyword only when its GI flags contain RealtimeDirectEmission;
/// with the older flags the keyword is dropped again on every import, and the shader variant is missing from the build.
/// This last build step sets that flag on every material that is meant to glow. Menu: Zemheri/Build/Emission.
/// </summary>
public static class EmissionFixer
{
    private static readonly string[] Glowing =
    {
        "Candle_Wax", "Lamp_Glow", "Stove_Embers", "Stove_CharredLog", "Window_Glass", "Window_Glass_Clear", "Hands_FlashlightLens", "Phone_Screen",
        "Funeral_LanternGlow", "GraveDigger_LanternGlow", "GraveDigger_EyeGlint", "Figure_Dark", "Figure_Stalker", "Menu_MirrorGlass",
        "vintage_oil_lamp_vintage_oil_lamp_flame",
    };

    [MenuItem("Zemheri/Build/Emission")]
    public static void Run()
    {
        List<string> done = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Project", "Assets/ThirdParty" }))
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m == null || !m.HasProperty("_EmissionColor") || System.Array.IndexOf(Glowing, m.name) < 0) continue;
            Enable(m);
            done.Add(m.name);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Emission on for " + done.Count + ": " + string.Join(", ", done));
    }

    public static void Enable(Material m)
    {
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
        m.EnableKeyword("_EMISSION");
        EditorUtility.SetDirty(m);
    }
}
