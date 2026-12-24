using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Runtime light and exterior-visibility budget manager. Smoothly disables distant secondary realtime
/// lights (respecting stove, flashlight, and ScareDirector-controlled groups) and enforces strict
/// light limits on mobile platforms to stay well within URP's per-object light budget.
/// Auto-initializes in gameplay scenes so no scene wiring is required.
/// </summary>
public class RoomLightBudget : MonoBehaviour
{
    private struct ManagedLight
    {
        public Light Light;
        public float BaseIntensity;
        public bool IsMobileShadowCandidate;
    }

    private const float CheckInterval = 0.25f;
    private const float DesktopCullDistance = 26f;
    private const float MobileCullDistance = 15f;

    private Transform _player;
    private ColdSystem _cold;
    private readonly List<ManagedLight> _lights = new List<ManagedLight>();
    private Renderer[] _spruceRenderers;
    private bool _sprucesHidden;
    private float _timer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureInScene();
    }

    private static void EnsureInScene()
    {
        ColdSystem cold = FindAnyObjectByType<ColdSystem>();
        if (cold == null) return;
        if (FindAnyObjectByType<RoomLightBudget>() != null) return;
        GameObject host = new GameObject("RoomLightBudget");
        host.AddComponent<RoomLightBudget>();
    }

    private void Start()
    {
        _cold = FindAnyObjectByType<ColdSystem>();
        if (_cold != null) _player = _cold.transform;

        // The stove's fire light is not under the stove in the hierarchy; Stove.Update would fight the culling.
        Stove[] stoves = FindObjectsByType<Stove>(FindObjectsInactive.Include);

        Light[] allLights = FindObjectsByType<Light>(FindObjectsInactive.Include);
        for (int i = 0; i < allLights.Length; i++)
        {
            Light l = allLights[i];
            if (l == null || l.type == LightType.Directional) continue;
            if (IsFireLight(stoves, l)) continue;
            // Never interfere with the player's flashlight, hand fill light, stove light, or baked lights.
            if (l.GetComponentInParent<Flashlight>() != null) continue;
            if (l.GetComponentInParent<HandsRig>() != null || l.name == "HandFill") continue;
            if (l.GetComponentInParent<Stove>() != null) continue;
            // The television's glow and its hidden 1985 set are switched by their own scripts, and the set is far away by design.
            if (l.GetComponentInParent<HauntedTelevision>() != null || l.GetComponentInParent<TVFeedDirector>() != null) continue;
            if (l.bakingOutput.lightmapBakeType == LightmapBakeType.Baked) continue;

            // On mobile, strip realtime shadows from secondary room lights to avoid GPU stalls.
            if (Application.isMobilePlatform && l.shadows != LightShadows.None)
                l.shadows = LightShadows.None;

            _lights.Add(new ManagedLight
            {
                Light = l,
                BaseIntensity = l.intensity,
                IsMobileShadowCandidate = false
            });
        }

        // Cache exterior spruce renderers so deep cellar interiors skip drawing them even before occlusion bake.
        GameObject exterior = GameObject.Find("Exterior");
        if (exterior != null)
        {
            List<Renderer> trees = new List<Renderer>();
            foreach (Renderer r in exterior.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("Spruce")) trees.Add(r);
            }
            _spruceRenderers = trees.ToArray();
        }
    }

    private static bool IsFireLight(Stove[] stoves, Light light)
    {
        for (int i = 0; i < stoves.Length; i++)
            if (stoves[i] != null && stoves[i].FireLight == light) return true;
        return false;
    }

    private void Update()
    {
        if (_player == null) return;
        _timer -= Time.unscaledDeltaTime;
        if (_timer > 0f) return;
        _timer = CheckInterval;

        UpdateLightCulling();
        UpdateCellarTreeCulling();
    }

    private void UpdateLightCulling()
    {
        Vector3 p = _player.position;
        float maxDist = Application.isMobilePlatform ? MobileCullDistance : DesktopCullDistance;
        float maxSqr = maxDist * maxDist;

        for (int i = 0; i < _lights.Count; i++)
        {
            Light l = _lights[i].Light;
            if (l == null) continue;
            // Preserve ScareDirector power-cut (intensity == 0) without re-enabling cut lights.
            if (l.intensity <= 0.0001f) continue;

            Vector3 diff = l.transform.position - p;
            bool verticalSeparated = Mathf.Abs(diff.y) > 5.5f; // cellar vs main floor
            bool inRange = !verticalSeparated && diff.sqrMagnitude <= maxSqr;
            if (l.enabled != inRange) l.enabled = inRange;
        }
    }

    private void UpdateCellarTreeCulling()
    {
        if (_spruceRenderers == null || _spruceRenderers.Length == 0) return;
        bool inCellar = _player.position.y < -1.1f;
        if (inCellar == _sprucesHidden) return;
        _sprucesHidden = inCellar;
        for (int i = 0; i < _spruceRenderers.Length; i++)
            if (_spruceRenderers[i] != null) _spruceRenderers[i].enabled = !inCellar;
    }
}
