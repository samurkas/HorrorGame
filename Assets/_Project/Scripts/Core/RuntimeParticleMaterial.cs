using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Particle materials made in code (kuymak steam, blood droplets, main-menu snow).
/// URP's Particles/Unlit shader is opaque by default, so a bare <c>new Material(shader)</c> draws every
/// particle as a solid square and ignores its alpha. This builds the same soft, alpha-blended setup the
/// scene's Particle_Soft.mat uses, whose transparent shader variant is already part of every build.
/// </summary>
[NoAutoStaticsCleanup]
public static class RuntimeParticleMaterial
{
    private const string ShaderName = "Universal Render Pipeline/Particles/Unlit";
    // Kept across Play sessions on purpose (DontSave texture, nothing session-specific in it); if Unity
    // ever destroys it, the null check in Dot() simply builds a new one.
    private static Texture2D _dot;

    /// <summary>A round, alpha-blended particle material tinted <paramref name="tint"/>; null if URP is missing.</summary>
    public static Material CreateSoftAlpha(Color tint)
    {
        Shader shader = Shader.Find(ShaderName);
        if (shader == null) return null;

        Material m = new Material(shader) { name = "RuntimeSoftParticle" };
        m.SetTexture("_BaseMap", Dot());
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Surface", 1f);   // transparent
        m.SetFloat("_Blend", 0f);     // alpha
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        return m;
    }

    /// <summary>White disc, solid in the middle with a smooth edge, shared by every runtime particle material.</summary>
    private static Texture2D Dot()
    {
        if (_dot != null) return _dot;
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "RuntimeSoftDot",
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        Color32[] px = new Color32[size * size];
        float r = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - r) * (x - r) + (y - r) * (y - r)) / r;  // 0 centre .. 1 edge
                float a = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.45f, 1f, d));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        _dot = tex;
        return tex;
    }
}
