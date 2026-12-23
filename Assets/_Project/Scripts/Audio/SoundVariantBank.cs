using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Knows which clips are takes of the same sound (nail_tap_glass_1, _2, _3 ...) and hands out a different one each
/// time, so a sound the player hears often never plays twice the same way. Filled by EncounterBuilder.
/// </summary>
public class SoundVariantBank : MonoBehaviour
{
    [SerializeField, Tooltip("Every numbered take, in any order. Takes are grouped by name without the number.")]
    private AudioClip[] _takes;

    private static readonly Dictionary<AudioClip, AudioClip[]> Groups = new Dictionary<AudioClip, AudioClip[]>();
    private static AudioClip _last;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        Groups.Clear();
        _last = null;
    }

    private void Awake()
    {
        Groups.Clear();
        if (_takes == null) return;
        Dictionary<string, List<AudioClip>> byName = new Dictionary<string, List<AudioClip>>();
        foreach (AudioClip clip in _takes)
        {
            if (clip == null) continue;
            string key = BaseName(clip.name);
            if (!byName.TryGetValue(key, out List<AudioClip> list)) byName[key] = list = new List<AudioClip>();
            list.Add(clip);
        }
        foreach (List<AudioClip> list in byName.Values)
        {
            AudioClip[] takes = list.ToArray();
            foreach (AudioClip clip in takes) Groups[clip] = takes;
        }
    }

    /// <summary>Another take of the same sound, never the one played last. The clip itself when there is only one.</summary>
    public static AudioClip Pick(AudioClip clip)
    {
        if (clip == null || !Groups.TryGetValue(clip, out AudioClip[] takes) || takes.Length < 2) return clip;
        int start = Random.Range(0, takes.Length);
        AudioClip chosen = takes[start] == _last ? takes[(start + 1) % takes.Length] : takes[start];
        _last = chosen;
        return chosen;
    }

    /// <summary>"nail_tap_glass_2" -> "nail_tap_glass".</summary>
    public static string BaseName(string clipName)
    {
        int cut = clipName.LastIndexOf('_');
        return cut > 0 && int.TryParse(clipName.Substring(cut + 1), out _) ? clipName.Substring(0, cut) : clipName;
    }
}
