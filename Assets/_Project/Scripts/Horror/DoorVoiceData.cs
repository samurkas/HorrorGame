using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One thing the voice at the door says.</summary>
[Serializable]
public class DoorVoiceLine
{
    [Tooltip("Dialogue id from Docs/Lore/Diyaloglar.md, e.g. N01_DOOR_MOTHER_01")] public string Id;
    public AudioClip Clip;
    [Tooltip("Optional localized voice overrides; falls back to Clip (authentic Turkish).")] public LocalizedVoiceClip LocalizedClip;
    [Tooltip("Localization key, e.g. #voice.N01_DOOR_MOTHER_01")] public string Text;
    [Tooltip("Seconds the line is shown when there is no clip.")] public float FallbackSeconds = 3.2f;
    [Tooltip("Silence after the line.")] public float PauseAfter = 2.0f;
    [Tooltip("Said only when this flag is set. Empty = always.")] public string OnlyIfFlag;
    [Tooltip("Left out when this flag is set. Empty = never.")] public string NotIfFlag;

    /// <summary>What has happened tonight allows this line.</summary>
    public bool Applies => (string.IsNullOrEmpty(OnlyIfFlag) || GameFlags.Has(OnlyIfFlag))
        && (string.IsNullOrEmpty(NotIfFlag) || !GameFlags.Has(NotIfFlag));

    public AudioClip ResolveClip() => LocalizedAudio.Resolve(Clip, LocalizedClip);
    public AudioClip ResolveClip(out string resolvedLocale) => LocalizedAudio.Resolve(Clip, LocalizedClip, out resolvedLocale);
}

/// <summary>Who really stands outside.</summary>
public enum DoorCaller
{
    /// <summary>It borrows a voice, wants the door opened, and an answer costs the player.</summary>
    Imitation,
    /// <summary>Somebody who means no harm. Never asks for the door; an answer is what they came for.</summary>
    Living
}

/// <summary>
/// A voice at the door (mother, grandfather...). The player may open (always fatal), answer or stay silent.
/// What an answer does depends on who is there (<see cref="Caller"/>). The game never says which of the two it
/// was; there are two fair signs. An imitation asks for the door to be opened, and it always knocks the same way.
/// </summary>
[CreateAssetMenu(menuName = "Zemheri/Door Voice", fileName = "DoorVoice_")]
public class DoorVoiceData : ScriptableObject
{
    [SerializeField] private string _speaker = "#speaker.mother";
    [SerializeField] private int _knockCount = 3;
    [SerializeField] private List<DoorVoiceLine> _lines = new List<DoorVoiceLine>();
    [Tooltip("After the last line the player has this long to keep quiet before the voice leaves.")]
    [SerializeField] private float _patienceSeconds = 8f;

    [Header("Consequences")]
    [Tooltip("Fear tremble (0..1) and its duration when the player answers.")]
    [SerializeField, Range(0f, 1f)] private float _fearOnAnswer = 0.6f;
    [SerializeField] private float _fearSeconds = 45f;
    [SerializeField] private ScareEventData _onAnswer;
    [SerializeField] private string _answeredSubtitle = "#sys.answered";
    [SerializeField] private string _endingTitle = "#end.door.title";
    [SerializeField, TextArea] private string _endingBody = "#end.door.body";
    [SerializeField] private string _resolvedSubtitle = "#sys.resolved";

    [Header("Who is there")]
    [SerializeField] private DoorCaller _caller = DoorCaller.Imitation;
    [Tooltip("Names this visit in the save: answered_door_<id> or silent_door_<id>. Empty for the two oldest voices, which go by the night.")]
    [SerializeField] private string _visitId = "";

    [Header("Own knock")]
    [Tooltip("Seconds to wait before each further knock, e.g. 0.28 / 0.8 = knock-knock ... knock. Empty = the imitation's even knock.")]
    [SerializeField] private float[] _knockGaps = new float[0];
    [SerializeField, Range(0.1f, 1f)] private float _knockVolume = 1f;
    [Tooltip("Metres below the usual height. A child cannot reach up.")]
    [SerializeField, Range(0f, 1.2f)] private float _knockLower;

    [Header("A living caller's leave")]
    [Tooltip("Said after the player answered.")]
    [SerializeField] private List<DoorVoiceLine> _answeredLines = new List<DoorVoiceLine>();
    [Tooltip("Said when nobody answered.")]
    [SerializeField] private List<DoorVoiceLine> _silentLines = new List<DoorVoiceLine>();
    [Tooltip("The answer is answered with the same knock once more.")]
    [SerializeField] private bool _knocksBack;

    public DoorCaller Caller => _caller;
    public string VisitId => _visitId;
    public IReadOnlyList<float> KnockGaps => _knockGaps;
    public bool HasOwnKnock => _knockGaps != null && _knockGaps.Length > 0;
    public float KnockVolume => _knockVolume;
    public float KnockLower => _knockLower;
    public IReadOnlyList<DoorVoiceLine> AnsweredLines => _answeredLines;
    public IReadOnlyList<DoorVoiceLine> SilentLines => _silentLines;
    public bool KnocksBack => _knocksBack;

    public string Speaker => _speaker;
    public int KnockCount => _knockCount;
    public IReadOnlyList<DoorVoiceLine> Lines => _lines;
    public float PatienceSeconds => _patienceSeconds;
    public float FearOnAnswer => _fearOnAnswer;
    public float FearSeconds => _fearSeconds;
    public ScareEventData OnAnswer => _onAnswer;
    public string AnsweredSubtitle => _answeredSubtitle;
    public string EndingTitle => _endingTitle;
    public string EndingBody => _endingBody;
    public string ResolvedSubtitle => _resolvedSubtitle;
}
