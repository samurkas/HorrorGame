using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// HUD overlay helpers and particle VFX builders (breath vapor + window snow) for Phase2Builder.
/// </summary>
public static partial class Phase2Builder
{
    public static Image MakeFullImage(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color; img.raycastTarget = false;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        return img;
    }

    public static TextMeshProUGUI MakeHudText(Transform parent, string name, float size, TextAlignmentOptions align, Vector2 anchor, Vector2 pos, Vector2 rect)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = size; t.alignment = align; t.raycastTarget = false; t.text = string.Empty;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, anchor.y == 0f ? 0f : 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = rect;
        return t;
    }

    public static Material MakeParticleMaterial()
    {
        string texPath = "Assets/_Project/Textures/SoftCircle.png";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null)
        {
            Texture2D t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float dx = (x + 0.5f) / 32f - 1f, dy = (y + 0.5f) / 32f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            t.Apply();
            System.IO.File.WriteAllBytes(texPath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(texPath);
        }
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

        string matPath = "Assets/_Project/Materials/Particle_Soft.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(m, matPath);
        }
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    public static Material MakeAdditiveFireMaterial()
    {
        string texPath = "Assets/_Project/Textures/FireFlame.png";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null)
        {
            Texture2D t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float u = (x + 0.5f) / 32f - 1f;
                    float v = (y + 0.5f) / 32f - 1f;
                    // Teardrop/tongue flame silhouette (wider at bottom, tapered upward)
                    float width = Mathf.Lerp(0.92f, 0.22f, Mathf.Clamp01((v + 1f) * 0.5f));
                    float dx = u / Mathf.Max(0.15f, width);
                    float dy = (v + 0.18f) * 0.92f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    float core = a * a * (0.7f + 0.3f * Mathf.PerlinNoise(x * 0.18f + 3f, y * 0.18f + 5f));
                    t.SetPixel(x, y, new Color(1f, 0.92f, 0.78f, Mathf.Clamp01(core)));
                }
            }
            t.Apply();
            System.IO.File.WriteAllBytes(texPath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
        }
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

        string matPath = "Assets/_Project/Materials/Particle_FireAdditive.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(m, matPath);
        }
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", new Color(1.45f, 1.15f, 0.85f, 1f));
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f); // Additive
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent + 2;
        EditorUtility.SetDirty(m);
        return m;
    }

    public static void ConfigureBreath(ParticleSystem ps, Material mat)
    {
        ParticleSystem.MainModule main = ps.main;
        main.loop = false; main.playOnAwake = false;
        main.startLifetime = 1.7f; main.startSpeed = 0.28f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.13f);
        main.startColor = new Color(0.85f, 0.92f, 1f, 0.28f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystem.EmissionModule em = ps.emission; em.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 12f; shape.radius = 0.02f;
        shape.rotation = new Vector3(0f, 0f, 0f);
        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime; sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 3f)));
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime; col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    public static void BuildSnow(Material mat)
    {
        GameObject root = new GameObject("SnowFX");
        // World-space positions calibrated for 1.25x HouseRoot (Blockout X:[-0.25..15.25], Z:[-0.25..14.0]; Annex/Barn X:[7.25..15.25], Z:[-6.5..0.25]).
        // Every emitter stays cleanly outside walls and barn, with wind blowing toward -X.
        Vector3[] spots =
        {
            new Vector3(1.63f, 2.2f, -1.6f),     // Living room south window 1 (outside)
            new Vector3(5.40f, 2.2f, -1.6f),     // Living room south window 2 (outside, clear of barn)
            new Vector3(-3.80f, 2.8f, 5.5f),     // Yard blizzard volume (outside west wall)
            new Vector3(3.13f, 2.2f, 15.2f),     // Bedroom north window (outside)
            new Vector3(12.81f, 2.2f, 15.2f)     // Grandfather room north window (outside)
        };
        Vector3[] shapes =
        {
            new Vector3(2.2f, 2.6f, 1.0f),
            new Vector3(2.2f, 2.6f, 1.0f),
            new Vector3(4.5f, 3.0f, 9.0f),
            new Vector3(2.8f, 2.6f, 1.0f),
            new Vector3(2.8f, 2.6f, 1.0f)
        };
        float[] rates = { 65f, 65f, 110f, 65f, 65f };

        for (int i = 0; i < spots.Length; i++)
        {
            GameObject g = new GameObject("Snow_" + i);
            g.transform.SetParent(root.transform, false);
            g.transform.position = spots[i];
            ParticleSystem ps = g.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = 2.6f; main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startColor = new Color(0.9f, 0.95f, 1f, 0.9f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = i == 2 ? 420 : 280;
            ParticleSystem.EmissionModule em = ps.emission; em.rateOverTime = rates[i];
            ParticleSystem.ShapeModule shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = shapes[i];
            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1.4f, -0.5f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.0f, -0.4f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
            ParticleSystem.NoiseModule noise = ps.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.8f;
            ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
