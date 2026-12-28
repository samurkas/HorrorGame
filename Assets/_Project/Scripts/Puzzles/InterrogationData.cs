using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What an answer does. The order is serialized: only append.</summary>
public enum AnswerOutcome
{
    /// <summary>A false answer: the questions go on, the comb ending waits at the end.</summary>
    Wrong,
    /// <summary>A true answer.</summary>
    Correct,
    /// <summary>The player keeps the name "Deniz": the "forty more winters" ending at once.</summary>
    Self,
    /// <summary>The player says "Yusuf": the loop ending at once.</summary>
    Yusuf,
    /// <summary>The player says "Husrev": with the other two answers right, the elder brother takes his name back.</summary>
    Husrev
}

/// <summary>A spoken finale line: the authentic Turkish clip plus optional dubs. Every clip may be missing.</summary>
[Serializable]
public class FinaleVoice
{
    public AudioClip Clip;
    public LocalizedVoiceClip Localized;

    public AudioClip Resolve(out string locale) => LocalizedAudio.Resolve(Clip, Localized, out locale);
}

[Serializable]
public class InterrogationOption
{
    [Tooltip("Localization key of the answer text.")] public string TextKey;
    public AnswerOutcome Outcome;
    [Tooltip("Story flag needed to be able to say this. Empty = always available.")]
    public string RequiredFlag;
    [Tooltip("If true, this option is hidden instead of showing '...' when its RequiredFlag is missing.")]
    public bool HideWhenLocked;
    [Tooltip("Optional story flag set when the player chooses this answer.")]
    public string FlagOnChoose;
    [Tooltip("Optional key of what the creature says when this is chosen.")]
    public string ReactionLineKey;
    public FinaleVoice ReactionVoice;
}

[Serializable]
public class InterrogationQuestion
{
    [Tooltip("Localization key of the question.")] public string PromptKey;
    public AudioClip Voice;
    [Tooltip("Optional localized voice overrides; falls back to Voice (authentic Turkish).")] public LocalizedVoiceClip LocalizedVoice;
    public List<InterrogationOption> Options = new List<InterrogationOption>();

    public AudioClip ResolveVoice() => LocalizedAudio.Resolve(Voice, LocalizedVoice);
    public AudioClip ResolveVoice(out string resolvedLocale) => LocalizedAudio.Resolve(Voice, LocalizedVoice, out resolvedLocale);
}

/// <summary>What it says before the first question, and how long it then lets the player think.</summary>
[Serializable]
public class InterrogationOpening
{
    [Tooltip("Localization key. Empty = it asks at once.")] public string LineKey;
    public FinaleVoice Voice = new FinaleVoice();
    [Tooltip("Seconds for each answer. 0 = the usual time.")] public float QuestionSeconds;
}

[Serializable]
public class InterrogationEndingText
{
    public string TitleKey;
    public string BodyKey;
}

/// <summary>
/// The final three questions of the Karakoncolos folklore: "What is your name? Where do you come
/// from? Where are you going?" The true answers are only speakable if the player has found them.
/// </summary>
[CreateAssetMenu(menuName = "Zemheri/Interrogation", fileName = "Interrogation_")]
public class InterrogationData : ScriptableObject
{
    [SerializeField] private string _speakerKey = "#speaker.karakoncolos";
    [SerializeField] private List<InterrogationQuestion> _questions = new List<InterrogationQuestion>();

    [Header("What the night has taught it")]
    [Tooltip("The player answered a borrowed voice at the door or on the phone.")]
    [SerializeField] private InterrogationOpening _knowsVoice = new InterrogationOpening();
    [Tooltip("The player never answered it, at the door or on the phone.")]
    [SerializeField] private InterrogationOpening _silentNight = new InterrogationOpening();

    [Header("Endings")]
    [SerializeField] private InterrogationEndingText _kara;
    [SerializeField] private InterrogationEndingText _stay;
    [SerializeField] private InterrogationEndingText _brother;
    [SerializeField] private InterrogationEndingText _comb;
    [SerializeField] private InterrogationEndingText _yusuf;

    public string SpeakerKey => _speakerKey;
    public IReadOnlyList<InterrogationQuestion> Questions => _questions;
    public InterrogationOpening KnowsVoice => _knowsVoice;
    public InterrogationOpening SilentNight => _silentNight;
    public InterrogationEndingText Kara => _kara;
    public InterrogationEndingText Stay => _stay;
    public InterrogationEndingText Brother => _brother;
    public InterrogationEndingText Comb => _comb;
    public InterrogationEndingText Yusuf => _yusuf;
}
