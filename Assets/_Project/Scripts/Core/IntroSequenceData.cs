using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One camera/text/audio beat in the New Game opening cinematic.</summary>
[Serializable]
public class IntroBeat
{
    [Tooltip("Length of this beat in seconds (including fade-in and fade-out).")]
    public float Duration = 9.5f;
    public Vector3 CameraStartPos;
    public Vector3 CameraEndPos;
    public Vector3 LookTarget;
    [Tooltip("Optional localization key (#key) for the large card title.")]
    public string TitleKey;
    [Tooltip("Optional localization key (#key) for the card body text.")]
    public string BodyKey;
    [Tooltip("Optional localization key (#key) for a bottom subtitle line.")]
    public string SubtitleKey;
    [Tooltip("Optional existing audio clip played when this beat begins.")]
    public AudioClip Clip;
    [Range(0f, 1f)] public float Volume = 0.85f;
    [Tooltip("Optional secondary SFX clip played partway through the beat (e.g., mirror crack or breath).")]
    public AudioClip SecondaryClip;
    public float SecondaryDelay = 3.5f;
    [Tooltip("If > 0, plays this many procedural knocks partway through the beat.")]
    public int ProceduralKnocks;
    public float KnockDelay = 2.5f;
    public float FadeIn = 1.1f;
    public float FadeOut = 1.0f;
    [Tooltip("Optional temporary 3D intro prop group to activate only during this beat (e.g., Intro_FuneralMourners, Intro_CribSet).")]
    public string ActivateGroupName;
    [Tooltip("Briefly flashes the corridor mirror apparition during this beat.")]
    public bool FlashMirrorGhost;
    [Tooltip("Smoothly rises the dark shadow figure behind the rocking baby crib during this beat.")]
    public bool RevealCribShadow;
}

/// <summary>
/// Data-driven New Game intro sequence. Designers can edit camera beats, timings, audio clips,
/// and localization keys without touching code.
/// </summary>
[CreateAssetMenu(menuName = "Zemheri/Intro Sequence", fileName = "Intro_")]
public class IntroSequenceData : ScriptableObject
{
    [SerializeField] private AudioClip _ambienceLoop;
    [SerializeField, Range(0f, 1f)] private float _ambienceVolume = 0.45f;
    [SerializeField] private string _skipHintKey = "#intro.skip";
    [SerializeField] private List<IntroBeat> _beats = new List<IntroBeat>();

    public AudioClip AmbienceLoop => _ambienceLoop;
    public float AmbienceVolume => _ambienceVolume;
    public string SkipHintKey => _skipHintKey;
    public IReadOnlyList<IntroBeat> Beats => _beats;
}
