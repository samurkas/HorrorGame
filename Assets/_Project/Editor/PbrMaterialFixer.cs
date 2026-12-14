using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Packs existing Poly Haven roughness (+ optional metallic) textures into URP Lit _MetallicGlossMap PNGs
/// under Assets/_Project/Textures/PBR_Packed/ without touching any files in Assets/ThirdParty/.
/// Also fixes known misassigned Poly Haven materials (lantern/clock/lamp glass, lamp flame, broom handle)
/// and enables GPU Instancing on Exterior_Spruce.
/// </summary>
public static class PbrMaterialFixer
{
    private const string PackedDir = "Assets/_Project/Textures/PBR_Packed";
    private const string MaterialsRoot = "Assets/_Project/Materials";

    [MenuItem("Zemheri/Build/Pack PBR Smoothness Maps & Fix Materials")]
    public static void Run()
    {
        if (!Directory.Exists(PackedDir)) Directory.CreateDirectory(PackedDir);

        int brokenFixed = FixKnownBrokenMaterials();
        int instancingFixed = FixExteriorSpruce();
        int packedCount = PackAllPolyHavenMaterials();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[Zemheri] PBR Fix complete: {packedCount} materials packed with MetallicGlossMap, {brokenFixed} broken PolyHaven materials fixed, {instancingFixed} spruce instancing updated.");
    }

    private static int FixKnownBrokenMaterials()
    {
        int count = 0;

        // 1. Lantern_01 glass (was opaque brass)
        Material lanternGlass = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/PolyHaven/Lantern_01_Lantern_01_glass.mat");
        if (lanternGlass != null)
        {
            ConfigureGlassMaterial(lanternGlass, new Color(0.88f, 0.92f, 0.96f, 0.22f), 0.92f, null, 0f);
            count++;
        }

        // 2. Mantel clock glass (was opaque wood)
        Material clockGlass = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/PolyHaven/mantel_clock_01_mantel_clock_01_glass.mat");
        if (clockGlass != null)
        {
            ConfigureGlassMaterial(clockGlass, new Color(0.86f, 0.90f, 0.94f, 0.20f), 0.92f, null, 0f);
            count++;
        }

        // 3. Vintage oil lamp glass (clean transparent glass with subtle normal)
        Material lampGlass = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/PolyHaven/vintage_oil_lamp_vintage_oil_lamp_glass.mat");
        if (lampGlass != null)
        {
            Texture2D glassNorm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/vintage_oil_lamp/textures/vintage_oil_lamp_glass_nor_gl_1k.png");
            ConfigureGlassMaterial(lampGlass, new Color(0.95f, 0.90f, 0.80f, 0.24f), 0.90f, glassNorm, 0.22f);
            count++;
        }

        // 4. Vintage oil lamp body (was using glass normal map instead of body normal map)
        Material lampBody = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/PolyHaven/vintage_oil_lamp_vintage_oil_lamp.mat");
        if (lampBody != null)
        {
            Texture2D bodyNorm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/vintage_oil_lamp/textures/vintage_oil_lamp_nor_gl_1k.exr");
            if (bodyNorm != null)
            {
                lampBody.SetTexture("_BumpMap", bodyNorm);
                lampBody.EnableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(lampBody);
                count++;
            }
        }

        // 5. Vintage oil lamp flame (remove glass normal map, add warm HDR emission)
        Material lampFlame = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/PolyHaven/vintage_oil_lamp_vintage_oil_lamp_flame.mat");
        if (lampFlame != null)
        {
            lampFlame.SetTexture("_BumpMap", null);
            lampFlame.DisableKeyword("_NORMALMAP");
            lampFlame.SetColor("_BaseColor", new Color(1f, 0.78f, 0.35f, 1f));
            lampFlame.EnableKeyword("_EMISSION");
            lampFlame.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.18f) * 3.2f);
            lampFlame.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            EditorUtility.SetDirty(lampFlame);
            count++;
        }

        // 6. Wooden broom handle (was using bristles diffuse texture)
        Material broomHandle = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/PolyHaven/wooden_broom_wooden_broom.mat");
        if (broomHandle != null)
        {
            Texture2D handleDiff = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/wooden_broom/textures/wooden_broom_diff_1k.jpg");
            if (handleDiff != null)
            {
                broomHandle.SetTexture("_BaseMap", handleDiff);
                EditorUtility.SetDirty(broomHandle);
                count++;
            }
        }

        return count;
    }

    private static void ConfigureGlassMaterial(Material mat, Color tint, float smoothness, Texture2D normalMap, float bumpScale)
    {
        mat.SetTexture("_BaseMap", null);
        mat.SetTexture("_MetallicGlossMap", null);
        mat.DisableKeyword("_METALLICSPECGLOSSMAP");
        mat.SetColor("_BaseColor", tint);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", smoothness);
        if (normalMap != null && bumpScale > 0f)
        {
            mat.SetTexture("_BumpMap", normalMap);
            mat.SetFloat("_BumpScale", bumpScale);
            mat.EnableKeyword("_NORMALMAP");
        }
        else
        {
            mat.SetTexture("_BumpMap", null);
            mat.DisableKeyword("_NORMALMAP");
        }
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_AlphaClip", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
    }

    private static int FixExteriorSpruce()
    {
        Material spruce = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Exterior_Spruce.mat");
        if (spruce == null) return 0;
        if (!spruce.enableInstancing)
        {
            spruce.enableInstancing = true;
            EditorUtility.SetDirty(spruce);
            return 1;
        }
        return 0;
    }

    private static int PackAllPolyHavenMaterials()
    {
        string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { MaterialsRoot });
        var generatedPaths = new List<(Material mat, string pngPath)>();
        int packed = 0;

        for (int i = 0; i < matGuids.Length; i++)
        {
            string matPath = AssetDatabase.GUIDToAssetPath(matGuids[i]);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null || mat.shader == null || !mat.shader.name.Contains("Universal Render Pipeline/Lit")) continue;
            // Skip transparent glass and flame materials
            if (matPath.EndsWith("_glass.mat", StringComparison.OrdinalIgnoreCase)
                || matPath.EndsWith("_flame.mat", StringComparison.OrdinalIgnoreCase)
                || matPath.EndsWith("_bristles.mat", StringComparison.OrdinalIgnoreCase))
                continue;

            Texture baseTex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
            if (baseTex == null) continue;
            string basePath = AssetDatabase.GetAssetPath(baseTex);
            if (string.IsNullOrEmpty(basePath) || !basePath.StartsWith("Assets/ThirdParty/PolyHaven/", StringComparison.OrdinalIgnoreCase))
                continue;

            string dir = Path.GetDirectoryName(basePath).Replace("\\", "/");
            string baseName = Path.GetFileNameWithoutExtension(basePath);
            string stem = ExtractStem(baseName);

            string roughPath = FindMatchingTexture(dir, stem, new[] { "_rough_", "_roughness_" });
            if (string.IsNullOrEmpty(roughPath)) continue;

            string metalPath = FindMatchingTexture(dir, stem, new[] { "_metal_", "_metallic_" });
            Texture2D roughTex = AssetDatabase.LoadAssetAtPath<Texture2D>(roughPath);
            Texture2D metalTex = !string.IsNullOrEmpty(metalPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(metalPath) : null;
            if (roughTex == null) continue;

            float fallbackMetallic = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
            string safeName = Path.GetFileNameWithoutExtension(matPath);
            string outPath = $"{PackedDir}/{safeName}_MaskMap.png";

            if (CreatePackedMaskPng(roughTex, metalTex, fallbackMetallic, outPath))
            {
                generatedPaths.Add((mat, outPath));
                packed++;
            }
        }

        AssetDatabase.Refresh();

        for (int i = 0; i < generatedPaths.Count; i++)
        {
            var entry = generatedPaths[i];
            TextureImporter ti = AssetImporter.GetAtPath(entry.pngPath) as TextureImporter;
            if (ti != null)
            {
                bool changed = false;
                if (ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
                if (ti.alphaSource != TextureImporterAlphaSource.FromInput) { ti.alphaSource = TextureImporterAlphaSource.FromInput; changed = true; }
                if (ti.maxTextureSize > 1024 && entry.pngPath.Contains("PolyHaven")) { ti.maxTextureSize = 1024; changed = true; }
                if (changed) ti.SaveAndReimport();
            }

            Texture2D maskTex = AssetDatabase.LoadAssetAtPath<Texture2D>(entry.pngPath);
            if (maskTex != null && entry.mat != null)
            {
                entry.mat.SetTexture("_MetallicGlossMap", maskTex);
                entry.mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                // URP Lit multiplies _Smoothness with MetallicGlossMap.a; set to 1.0 so (1 - roughness) applies accurately.
                entry.mat.SetFloat("_Smoothness", 1.0f);
                EditorUtility.SetDirty(entry.mat);
            }
        }

        return packed;
    }

    private static string ExtractStem(string fileNameNoExt)
    {
        int idx = fileNameNoExt.IndexOf("_diff", StringComparison.OrdinalIgnoreCase);
        if (idx > 0) return fileNameNoExt.Substring(0, idx);
        return fileNameNoExt;
    }

    private static string FindMatchingTexture(string dir, string stem, string[] markers)
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { dir });
        for (int i = 0; i < guids.Length; i++)
        {
            string p = AssetDatabase.GUIDToAssetPath(guids[i]);
            string name = Path.GetFileNameWithoutExtension(p);
            if (!name.StartsWith(stem, StringComparison.OrdinalIgnoreCase)) continue;
            for (int m = 0; m < markers.Length; m++)
            {
                if (name.IndexOf(markers[m], StringComparison.OrdinalIgnoreCase) >= 0)
                    return p;
            }
        }
        return null;
    }

    private static bool CreatePackedMaskPng(Texture2D roughTex, Texture2D metalTex, float fallbackMetallic, string outPath)
    {
        int w = Mathf.Min(roughTex.width, 1024);
        int h = Mathf.Min(roughTex.height, 1024);
        if (w <= 0 || h <= 0) return false;

        Color[] roughPixels = ReadPixelsViaGpu(roughTex, w, h);
        Color[] metalPixels = metalTex != null ? ReadPixelsViaGpu(metalTex, w, h) : null;
        if (roughPixels == null) return false;

        Texture2D dst = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
        Color32[] outPixels = new Color32[w * h];
        byte fallbackM = (byte)Mathf.RoundToInt(Mathf.Clamp01(fallbackMetallic) * 255f);

        for (int i = 0; i < outPixels.Length; i++)
        {
            float roughness = Mathf.Clamp01(roughPixels[i].r);
            float smoothness = Mathf.Clamp01(1f - roughness);
            byte m = metalPixels != null
                ? (byte)Mathf.RoundToInt(Mathf.Clamp01(metalPixels[i].r) * 255f)
                : fallbackM;
            byte a = (byte)Mathf.RoundToInt(smoothness * 255f);
            outPixels[i] = new Color32(m, m, m, a);
        }

        dst.SetPixels32(outPixels);
        dst.Apply(false, false);
        File.WriteAllBytes(outPath, dst.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(dst);
        return true;
    }

    private static Color[] ReadPixelsViaGpu(Texture2D src, int width, int height)
    {
        string path = AssetDatabase.GetAssetPath(src);
        TextureImporter ti = !string.IsNullOrEmpty(path) ? AssetImporter.GetAtPath(path) as TextureImporter : null;
        bool srcIsSrgb = ti != null && ti.sRGBTexture && !path.EndsWith(".exr", StringComparison.OrdinalIgnoreCase);

        RenderTextureFormat fmt = srcIsSrgb ? RenderTextureFormat.ARGB32 : RenderTextureFormat.ARGBFloat;
        RenderTextureReadWrite rw = srcIsSrgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear;
        TextureFormat dstFmt = srcIsSrgb ? TextureFormat.RGBA32 : TextureFormat.RGBAFloat;

        RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, fmt, rw);
        RenderTexture prev = RenderTexture.active;
        try
        {
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            Texture2D readable = new Texture2D(width, height, dstFmt, false, !srcIsSrgb);
            readable.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            readable.Apply(false, false);
            Color[] pixels = readable.GetPixels();
            UnityEngine.Object.DestroyImmediate(readable);
            return pixels;
        }
        finally
        {
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
