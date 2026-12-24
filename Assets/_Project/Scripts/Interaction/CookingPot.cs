using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The pot on the stove. With all ingredients in the inventory and the stove lit, it cooks for a
/// while and then puts the result (kuymak) into the player's inventory.
/// </summary>
public class CookingPot : MonoBehaviour, IInteractable
{
    [SerializeField] private List<ItemData> _ingredients = new List<ItemData>();
    [SerializeField] private ItemData _result;
    [SerializeField] private Stove _stove;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private float _cookSeconds = 12f;

    [Header("Texts (localization keys)")]
    [SerializeField] private string _promptCook = "#ui.cook";
    [SerializeField] private string _needFire = "#ui.cook_need_fire";
    [SerializeField] private string _needIngredients = "#ui.cook_need_ingredients";
    [SerializeField] private string _started = "#ui.cook_started";
    [SerializeField] private string _ready = "#ui.cook_ready";

    [Header("Feedback (optional)")]
    [SerializeField] private AudioClip _boilClip;
    [SerializeField] private ParticleSystem _steam;

    private const string CookedFlag = "kuymak_cooked";

    private bool _cooking;
    private bool _done;
    private AudioSource _audio;
    private Coroutine _cookRoutine;

    private void Start()
    {
        if (GameFlags.Has(CookedFlag) || GameFlags.Has("kuymak_left"))
            _done = true;
        else if (_result != null)
        {
            Inventory inv = FindAnyObjectByType<Inventory>();
            if (inv != null && inv.Has(_result)) _done = true;
        }
    }

    private void OnDisable()
    {
        if (_cookRoutine != null) { StopCoroutine(_cookRoutine); _cookRoutine = null; }
        if (_steam != null) _steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (_audio != null) _audio.Stop();
        _cooking = false;
    }

    private void Awake()
    {
        _audio = GetComponent<AudioSource>();
        if (_audio == null) _audio = gameObject.AddComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.loop = true;
        _audio.spatialBlend = 1f;
        _audio.minDistance = 1f;
        _audio.maxDistance = 8f;
        _audio.volume = 0.45f;
        AudioRouting.Route(_audio, AudioRouting.Bus.Sfx);
        _audio.clip = _boilClip != null ? _boilClip : FoleyBank.Get(Foley.PotBoilLoop);
        if (_audio.clip == null)
        {
            // No recording: the fire crackle, sped up, passes for bubbling.
            _audio.clip = ProceduralAudio.Crackle(4f);
            _audio.pitch = 1.45f;
        }

        if (_steam == null) _steam = BuildSteamParticles();
        if (_steam != null) _steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private ParticleSystem BuildSteamParticles()
    {
        GameObject steamGo = new GameObject("KuymakSteam");
        steamGo.transform.SetParent(transform, false);
        steamGo.transform.localPosition = new Vector3(0f, 0.16f, 0f);

        ParticleSystem ps = steamGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.startColor = new Color(0.92f, 0.9f, 0.86f, 0.28f);
        main.maxParticles = 32;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 9f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.08f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.25f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var rend = ps.GetComponent<ParticleSystemRenderer>();
        // Soft alpha-blended wisps (a bare Particles/Unlit material is opaque: the steam drew as solid squares).
        // Opacity comes from the start colour and fade gradient above, so the tint itself stays opaque.
        Material mat = RuntimeParticleMaterial.CreateSoftAlpha(new Color(0.95f, 0.93f, 0.88f, 1f));
        if (mat != null) rend.sharedMaterial = mat;
        return ps;
    }

    public string GetPrompt()
    {
        if (_done || _cooking) return string.Empty;
        return Loc.T(_promptCook);
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (_cooking || _done || interactor == null || interactor.Inventory == null) return;
        if (_stove != null && !_stove.IsLit) { Say(_needFire); return; }
        if (!HasAllIngredients(interactor.Inventory)) { Say(_needIngredients); return; }

        Say(_started);
        _cookRoutine = StartCoroutine(Cook(interactor.Inventory));
    }

    private bool HasAllIngredients(Inventory inventory)
    {
        if (inventory == null) return false;
        Dictionary<ItemData, int> needed = new Dictionary<ItemData, int>();
        for (int i = 0; i < _ingredients.Count; i++)
        {
            ItemData ing = _ingredients[i];
            if (ing == null) continue;
            needed.TryGetValue(ing, out int count);
            needed[ing] = count + 1;
        }
        foreach (var kv in needed)
            if (inventory.Count(kv.Key) < kv.Value) return false;
        return true;
    }

    private IEnumerator Cook(Inventory inventory)
    {
        _cooking = true;
        if (_steam != null) _steam.Play();
        if (_audio != null && _audio.clip != null) _audio.Play();

        float elapsed = 0f;
        while (elapsed < _cookSeconds)
        {
            if (_stove != null && !_stove.IsLit)
            {
                if (_steam != null) _steam.Stop();
                if (_audio != null) _audio.Stop();
                _cooking = false;
                _cookRoutine = null;
                Say(_needFire);
                yield break;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (_steam != null) _steam.Stop();
        if (_audio != null) _audio.Stop();
        _cooking = false;
        _cookRoutine = null;

        if (!HasAllIngredients(inventory))
        {
            Say(_needIngredients);
            yield break;
        }

        // Remove ingredients only upon completion so dying or quitting mid-cook can never softlock.
        foreach (ItemData ing in _ingredients)
            if (ing != null) inventory.Remove(ing);
        _done = true;
        GameFlags.Set(CookedFlag);
        if (_result != null) inventory.Add(_result);
        Say(_ready);
    }

    private void Say(string key)
    {
        if (_hud != null) _hud.ShowSubtitle(Loc.T(key), 3.5f, true);
    }
}
