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
    [SerializeField] private string _promptBusy = "#ui.cooking";
    [SerializeField] private string _needFire = "#ui.cook_need_fire";
    [SerializeField] private string _needIngredients = "#ui.cook_need_ingredients";
    [SerializeField] private string _started = "#ui.cook_started";
    [SerializeField] private string _ready = "#ui.cook_ready";

    [Header("Feedback (optional)")]
    [SerializeField] private AudioClip _boilClip;
    [SerializeField] private ParticleSystem _steam;

    private bool _cooking;
    private bool _done;
    private AudioSource _audio;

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
        _audio.clip = _boilClip != null ? _boilClip : ProceduralAudio.Crackle(4f);
        _audio.pitch = 1.45f;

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
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
        if (sh != null)
        {
            Material mat = new Material(sh);
            mat.color = new Color(0.95f, 0.93f, 0.88f, 0.3f);
            rend.sharedMaterial = mat;
        }
        return ps;
    }

    public string GetPrompt()
    {
        if (_done) return string.Empty;
        return Loc.T(_cooking ? _promptBusy : _promptCook);
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (_cooking || _done || interactor.Inventory == null) return;
        if (_stove != null && !_stove.IsLit) { Say(_needFire); return; }
        foreach (ItemData ing in _ingredients)
            if (!interactor.Inventory.Has(ing)) { Say(_needIngredients); return; }

        foreach (ItemData ing in _ingredients) interactor.Inventory.Remove(ing);
        Say(_started);
        StartCoroutine(Cook(interactor.Inventory));
    }

    private IEnumerator Cook(Inventory inventory)
    {
        _cooking = true;
        if (_steam != null) _steam.Play();
        if (_audio != null && _audio.clip != null) _audio.Play();
        yield return new WaitForSeconds(_cookSeconds);
        if (_steam != null) _steam.Stop();
        if (_audio != null) _audio.Stop();
        _cooking = false;
        _done = true;
        inventory.Add(_result);
        Say(_ready);
    }

    private void Say(string key)
    {
        if (_hud != null) _hud.ShowSubtitle(Loc.T(key), 3.5f, true);
    }
}
