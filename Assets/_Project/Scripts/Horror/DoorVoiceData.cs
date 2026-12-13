using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One thing the voice at the door says.</summary>
[Serializable]
public class DoorVoiceLine
{
    [Tooltip("Dialogue id from Docs/Lore/Diyaloglar.md, e.g. N01_DOOR_MOTHER_01")] public string Id;
    public AudioClip Clip;
    [TextArea] public string TextEn;
    [TextArea] public string TextTr;
    [Tooltip("Seconds the line is shown when there is no clip.")] public float FallbackSeconds = 3.2f;
    [Tooltip("Silence after the line.")] public float PauseAfter = 2.0f;
}

/// <summary>
/// A voice at the door (mother, grandfather...). The player may open (fatal), answer (frightening)
/// or stay silent (correct, per the folklore rule: never open, never answer).
/// </summary>
[CreateAssetMenu(menuName = "Zemheri/Door Voice", fileName = "DoorVoice_")]
public class DoorVoiceData : ScriptableObject
{
    [SerializeField] private string _speaker = "Mother";
    [SerializeField] private int _knockCount = 3;
    [SerializeField] private List<DoorVoiceLine> _lines = new List<DoorVoiceLine>();
    [Tooltip("After the last line the player has this long to keep quiet before the voice leaves.")]
    [SerializeField] private float _patienceSeconds = 8f;

    [Header("Consequences")]
    [Tooltip("Fear tremble (0..1) and its duration when the player answers.")]
    [SerializeField, Range(0f, 1f)] private float _fearOnAnswer = 0.6f;
    [SerializeField] private float _fearSeconds = 45f;
    [SerializeField] private ScareEventData _onAnswer;
    [SerializeField] private string _answeredSubtitle = "You answered. It heard you.";
    [SerializeField] private string _endingTitle = "The Door";
    [SerializeField, TextArea] private string _endingBody = "You opened the door to a voice you loved.";
    [SerializeField] private string _resolvedSubtitle = "The voice goes quiet. Footsteps fade into the snow.";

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
