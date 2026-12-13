using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Creates Resources/ZemheriMixer.mixer through Unity's internal mixer API (reflection): groups Sfx / Voice /
/// Ambience under Master, a muffling low-pass on Voice (voices heard through walls) and exposed volume
/// parameters. Per-room reverb comes from AudioReverbZones (see RoomReverbBuilder).
/// </summary>
public static class AudioMixerBuilder
{
    private const string Path = "Assets/_Project/Resources/ZemheriMixer.mixer";
    private static readonly BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    [MenuItem("Zemheri/Build/Audio Mixer")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }
        Assembly asm = typeof(Editor).Assembly;
        Type tCtrl = asm.GetType("UnityEditor.Audio.AudioMixerController");
        Type tEff = asm.GetType("UnityEditor.Audio.AudioMixerEffectController");
        if (tCtrl == null || tEff == null) { Debug.LogError("[Zemheri] Mixer editor API not found; see manual steps."); return; }

        if (AssetDatabase.LoadMainAssetAtPath(Path) != null) AssetDatabase.DeleteAsset(Path);
        object ctrl = tCtrl.GetMethod("CreateMixerControllerAtPath", All).Invoke(null, new object[] { Path });
        object master = tCtrl.GetProperty("masterGroup", All).GetValue(ctrl);

        object sfx = NewGroup(tCtrl, ctrl, master, "Sfx");
        object voice = NewGroup(tCtrl, ctrl, master, "Voice");
        object amb = NewGroup(tCtrl, ctrl, master, "Ambience");

        // Voice: slightly muffled, as if heard through a door.
        AddEffect(asm, tCtrl, tEff, ctrl, voice, "Lowpass Simple", 1, ("Cutoff freq", 7500f));

        EditorUtility.SetDirty((UnityEngine.Object)ctrl);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(Path);
        Debug.Log("[Zemheri] Audio mixer created at " + Path);
    }

    private static object NewGroup(Type tCtrl, object ctrl, object parent, string name)
    {
        object g = tCtrl.GetMethod("CreateNewGroup", All).Invoke(ctrl, new object[] { name, false });
        tCtrl.GetMethod("AddChildToParent", All).Invoke(ctrl, new object[] { g, parent });
        return g;
    }

    private static void AddEffect(Assembly asm, Type tCtrl, Type tEff, object ctrl, object group, string effectName, int index, params (string name, float value)[] values)
    {
        object eff = Activator.CreateInstance(tEff, new object[] { effectName });
        tEff.GetMethod("PreallocateGUIDs", All).Invoke(eff, null);
        tCtrl.GetMethod("AddNewSubAsset", All).Invoke(ctrl, new object[] { eff, false });
        group.GetType().GetMethod("InsertEffect", All).Invoke(group, new object[] { eff, index });
        object snap = tCtrl.GetProperty("TargetSnapshot", All).GetValue(ctrl);
        foreach (var v in values)
            tEff.GetMethod("SetValueForParameter", All).Invoke(eff, new object[] { ctrl, snap, v.name, v.value });
    }
}
