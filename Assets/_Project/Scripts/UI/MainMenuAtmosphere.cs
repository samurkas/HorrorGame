using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The quiet winter wind of the main menu and the fallback for the Brightness setting. The picture behind the menu
/// is a static set in the scene (MenuDioramaBuilder) and is animated by MenuDiorama.
/// </summary>
public class MainMenuAtmosphere : MonoBehaviour
{
    [SerializeField] private AudioClip _windClipOverride;
    [SerializeField, Range(0f, 1f)] private float _windVolume = 0.22f;

    private Volume _brightnessVolume;
    private ColorAdjustments _brightnessAdjustments;

    public static void EnsureInScene()
    {
        if (FindAnyObjectByType<MainMenuAtmosphere>() != null) return;
        GameObject root = new GameObject("MainMenuAtmosphere");
        root.AddComponent<MainMenuAtmosphere>();
    }

    private void Start()
    {
        BuildWindAudio();
        BuildBrightnessVolume();
    }

    // GameSettings.ApplyBrightness only touches volumes that have an authored profile. A menu scene without one
    // still follows the slider through this exposure-only volume; it sits below the authored grade, which wins.
    private void BuildBrightnessVolume()
    {
        GameObject go = new GameObject("MenuBrightnessVolume");
        go.transform.SetParent(transform, false);
        _brightnessVolume = go.AddComponent<Volume>();
        _brightnessVolume.isGlobal = true;
        _brightnessVolume.priority = -1f;
        _brightnessAdjustments = _brightnessVolume.profile.Add<ColorAdjustments>(false);
        ApplyMenuBrightness();
        GameSettings.SettingsChanged += ApplyMenuBrightness;
    }

    private void ApplyMenuBrightness()
    {
        if (_brightnessAdjustments == null) return;
        _brightnessAdjustments.postExposure.overrideState = true;
        _brightnessAdjustments.postExposure.value = GameSettings.Brightness;
    }

    private void OnDestroy() => GameSettings.SettingsChanged -= ApplyMenuBrightness;

    private void BuildWindAudio()
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.clip = _windClipOverride != null ? _windClipOverride : ProceduralAudio.Wind();
        src.loop = true;
        src.spatialBlend = 0f;
        src.volume = _windVolume;
        AudioRouting.Route(src, AudioRouting.Bus.Ambience);
        src.Play();
    }
}
