using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One spoken line of a phone call. Text is a localization key ("#phone.xxx").</summary>
[Serializable]
public class PhoneLine
{
    public string Id;
    public string Text;
    public AudioClip Clip;
    [Tooltip("Subtitle time when there is no clip.")] public float FallbackSeconds = 3.5f;
    public float PauseAfter = 1.2f;
    [Tooltip("True when Deniz says it (shown with the player's name).")] public bool FromPlayer;
}

/// <summary>
/// A phone call as data (Create > Zemheri > Phone Call). Incoming calls are started by the
/// RingPhone scare action; an outgoing one can be assigned to PhoneSystem as the "check call".
/// </summary>
[CreateAssetMenu(menuName = "Zemheri/Phone Call", fileName = "Call_")]
public class PhoneCallData : ScriptableObject
{
    [SerializeField] private string _id;
    [Tooltip("Localization key of the caller's name.")]
    [SerializeField] private string _caller = "#speaker.mother";
    [SerializeField] private List<PhoneLine> _lines = new List<PhoneLine>();

    [Header("Signal")]
    [Tooltip("Minimum signal (0..1) for the voice to come through. Below it only static plays.")]
    [SerializeField, Range(0f, 1f)] private float _minSignal = 0.35f;
    [Tooltip("Seconds of bad signal before the call drops.")]
    [SerializeField] private float _dropSeconds = 6f;
    [SerializeField] private float _ringSeconds = 25f;

    [Header("Outcome")]
    [Tooltip("Story flag set when the whole call has been heard.")]
    [SerializeField] private string _doneFlag;
    [Tooltip("The voice is the creature imitating the caller: answering frightens and starts the follow-up event.")]
    [SerializeField] private bool _isFake;
    [SerializeField, Range(0f, 1f)] private float _fearOnAnswer = 0.6f;
    [SerializeField] private float _fearSeconds = 25f;
    [SerializeField] private ScareEventData _onAnswer;
    [Tooltip("Subtitle key shown when nobody picked up.")]
    [SerializeField] private string _missedText = "#phone.missed";

    public string Id => string.IsNullOrEmpty(_id) ? name : _id;
    public string Caller => _caller;
    public IReadOnlyList<PhoneLine> Lines => _lines;
    public float MinSignal => _minSignal;
    public float DropSeconds => _dropSeconds;
    public float RingSeconds => _ringSeconds;
    public string DoneFlag => _doneFlag;
    public bool IsFake => _isFake;
    public float FearOnAnswer => _fearOnAnswer;
    public float FearSeconds => _fearSeconds;
    public ScareEventData OnAnswer => _onAnswer;
    public string MissedText => _missedText;
}
