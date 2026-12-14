using System;
using System.Collections.Generic;
using UnityEngine;

public enum AnswerOutcome
{
    /// <summary>A false answer: the questions go on, the ending will be bad.</summary>
    Wrong,
    /// <summary>The true answer.</summary>
    Correct,
    /// <summary>The player gives their own name (Deniz): immediate bad ending.</summary>
    Self,
    /// <summary>The player repeats the brother's name (Yusuf): secret loop ending.</summary>
    Brother
}

[Serializable]
public class InterrogationOption
{
    [Tooltip("Localization key of the answer text.")] public string TextKey;
    public AnswerOutcome Outcome;
    [Tooltip("Story flag (a clue the player has read) needed to be able to say this. Empty = always available.")]
    public string RequiredFlag;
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

[Serializable]
public class InterrogationEndingText
{
    public string TitleKey;
    public string BodyKey;
}

/// <summary>
/// The final three questions of the Karakoncolos folklore: "What is your name? Where do you come
/// from? Where are you going?" Answers are only speakable if the player has found the clue.
/// </summary>
[CreateAssetMenu(menuName = "Zemheri/Interrogation", fileName = "Interrogation_")]
public class InterrogationData : ScriptableObject
{
    [SerializeField] private string _speakerKey = "#speaker.karakoncolos";
    [SerializeField] private List<InterrogationQuestion> _questions = new List<InterrogationQuestion>();
    [SerializeField] private InterrogationEndingText _good;
    [SerializeField] private InterrogationEndingText _self;
    [SerializeField] private InterrogationEndingText _brother;
    [SerializeField] private InterrogationEndingText _comb;

    public string SpeakerKey => _speakerKey;
    public IReadOnlyList<InterrogationQuestion> Questions => _questions;
    public InterrogationEndingText Good => _good;
    public InterrogationEndingText Self => _self;
    public InterrogationEndingText Brother => _brother;
    public InterrogationEndingText Comb => _comb;
}
