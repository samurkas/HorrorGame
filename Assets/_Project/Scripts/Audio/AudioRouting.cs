using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Sends AudioSources into the groups of "ZemheriMixer" (Resources) and applies per-bus volumes
/// (Sfx / Voice / Ambience) both through exposed mixer parameters (when available) and as a fallback
/// gain tracker so separate audio sliders work immediately without rebuilding the mixer asset.
/// </summary>
public static class AudioRouting
{
    public enum Bus { Sfx, Voice, Ambience }

    private struct RoutedEntry
    {
        public AudioSource Source;
        public Bus Bus;
        public float BaseVolume;
    }

    private static AudioMixer _mixer;
    private static bool _loaded;
    private static readonly float[] BusGains = { 1f, 1f, 1f };
    private static readonly List<RoutedEntry> Routed = new List<RoutedEntry>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        _mixer = null;
        _loaded = false;
        BusGains[0] = 1f;
        BusGains[1] = 1f;
        BusGains[2] = 1f;
        Routed.Clear();
    }

    public static AudioMixer Mixer
    {
        get
        {
            if (!_loaded) { _mixer = Resources.Load<AudioMixer>("ZemheriMixer"); _loaded = true; }
            return _mixer;
        }
    }

    public static float GetBusVolume(Bus bus) => BusGains[(int)bus];

    /// <summary>Routes an AudioSource to its ZemheriMixer bus and registers it for bus volume scaling.</summary>
    public static void Route(AudioSource source, Bus bus)
    {
        if (source == null) return;
        if (Mixer != null)
        {
            AudioMixerGroup[] g = Mixer.FindMatchingGroups(bus.ToString());
            if (g != null && g.Length > 0) source.outputAudioMixerGroup = g[0];
        }

        // Register once so fallback volume scaling works even when mixer parameters are not exposed.
        for (int i = Routed.Count - 1; i >= 0; i--)
        {
            if (Routed[i].Source == null) { Routed.RemoveAt(i); continue; }
            if (Routed[i].Source == source)
            {
                Routed[i] = new RoutedEntry { Source = source, Bus = bus, BaseVolume = Routed[i].BaseVolume };
                ApplyFallbackToSource(Routed[i]);
                return;
            }
        }
        RoutedEntry entry = new RoutedEntry { Source = source, Bus = bus, BaseVolume = source.volume };
        Routed.Add(entry);
        ApplyFallbackToSource(entry);
    }

    /// <summary>Sets bus volume (0..1). Applies to ZemheriMixer parameter if exposed, else scales routed sources.</summary>
    public static void SetBusVolume(Bus bus, float linear01)
    {
        linear01 = Mathf.Clamp01(linear01);
        BusGains[(int)bus] = linear01;

        bool appliedToMixer = false;
        if (Mixer != null)
        {
            float db = linear01 <= 0.0001f ? -80f : Mathf.Log10(linear01) * 20f;
            appliedToMixer = Mixer.SetFloat(bus + "Volume", db);
        }

        if (!appliedToMixer)
        {
            for (int i = Routed.Count - 1; i >= 0; i--)
            {
                if (Routed[i].Source == null) { Routed.RemoveAt(i); continue; }
                if (Routed[i].Bus == bus) ApplyFallbackToSource(Routed[i]);
            }
        }
    }

    private static void ApplyFallbackToSource(RoutedEntry entry)
    {
        if (entry.Source == null) return;
        if (Mixer != null && Mixer.GetFloat(entry.Bus + "Volume", out _)) return;
        // Skip dynamically modulated looping sources (AmbientAudio / Stove) unless muted; they read GetBusVolume().
        entry.Source.volume = entry.BaseVolume * BusGains[(int)entry.Bus];
    }

    /// <summary>
    /// Mixer-routed replacement for <see cref="AudioSource.PlayClipAtPoint"/> so one-shot spatial SFX
    /// never bypass ZemheriMixer or bus volume controls.
    /// </summary>
    public static void PlayOneShotAt(AudioClip clip, Vector3 position, Bus bus, float volume = 1f, float minDistance = 1.5f, float maxDistance = 24f)
    {
        if (clip == null) return;
        GameObject host = new GameObject("OneShotAudio_" + clip.name);
        host.transform.position = position;
        AudioSource src = host.AddComponent<AudioSource>();
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = minDistance;
        src.maxDistance = maxDistance;
        src.volume = volume;
        Route(src, bus);
        src.PlayOneShot(clip, 1f);
        Object.Destroy(host, clip.length + 0.15f);
    }
}
