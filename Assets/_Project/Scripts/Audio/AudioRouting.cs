using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Sends an AudioSource into one of the groups of the "ZemheriMixer" (Resources). Done in code so sources that
/// are created at runtime (doors, anchors, footsteps) are routed too, with no scene wiring.
/// Missing mixer = nothing happens (sources keep playing straight to the listener).
/// </summary>
public static class AudioRouting
{
    public enum Bus { Sfx, Voice, Ambience }

    private static AudioMixer _mixer;
    private static bool _loaded;

    public static AudioMixer Mixer
    {
        get
        {
            if (!_loaded) { _mixer = Resources.Load<AudioMixer>("ZemheriMixer"); _loaded = true; }
            return _mixer;
        }
    }

    public static void Route(AudioSource source, Bus bus)
    {
        if (source == null || Mixer == null) return;
        AudioMixerGroup[] g = Mixer.FindMatchingGroups(bus.ToString());
        if (g != null && g.Length > 0) source.outputAudioMixerGroup = g[0];
    }
}
