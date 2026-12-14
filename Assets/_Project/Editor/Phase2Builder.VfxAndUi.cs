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
        Vector3[] spots =
        {
            new Vector3(1.3f, 1.5f, -0.8f), new Vector3(4.8f, 1.5f, -0.8f), new Vector3(9.0f, 1.5f, -0.8f),
            new Vector3(2.5f, 1.5f, 11.8f), new Vector3(10.25f, 1.5f, 11.8f)
        };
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
            main.maxParticles = 300;
            ParticleSystem.EmissionModule em = ps.emission; em.rateOverTime = 70f;
            ParticleSystem.ShapeModule shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(2.4f, 2.4f, 1.4f);
            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1.4f, -0.5f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.0f, -0.4f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            ParticleSystem.NoiseModule noise = ps.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.8f;
            ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
