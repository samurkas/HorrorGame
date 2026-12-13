using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everything that makes one night different: length, storm, cold, and the scare events it runs.
/// Nights in the story: 1, 3, 7, 11, 12 (see Docs/Lore/Zemheri_Hikaye.md).
/// </summary>
[CreateAssetMenu(menuName = "Zemheri/Night", fileName = "Night_")]
public class NightData : ScriptableObject
{
    [SerializeField] private int _nightNumber = 1;
    [SerializeField] private string _title = "Night 1";
    [SerializeField, TextArea] private string _subtitle = "After the funeral";
    [SerializeField, TextArea] private string _completedText = "You made it to the morning.";

    [Header("Length")]
    [SerializeField] private float _durationSeconds = 420f;

    [Header("Weather and cold")]
    [SerializeField, Range(0f, 1f)] private float _stormStart = 0.3f;
    [SerializeField, Range(0f, 1f)] private float _stormEnd = 0.8f;
    [SerializeField] private float _stoveBurnMultiplier = 1f;
    [SerializeField] private float _coldMultiplier = 1f;

    [Header("Objective")]
    [Tooltip("Localization key of the hint shown when the night starts.")]
    [SerializeField] private string _objectiveHint;
    [Tooltip("Story flags that must be set before dawn, or the night is lost and restarts.")]
    [SerializeField] private List<string> _requiredFlags = new List<string>();
    [SerializeField] private string _failTitle = "#fail.title";
    [SerializeField] private string _failBody = "#fail.body";

    [Header("Scares")]
    [SerializeField] private int _maxJumpScares = 1;
    [SerializeField] private List<ScareEventData> _events = new List<ScareEventData>();

    [Header("Tension director + phone")]
    [Tooltip("Small ambient events the TensionDirector may play when it suits the player's state.")]
    [SerializeField] private List<ScareEventData> _ambientPool = new List<ScareEventData>();
    [Tooltip("Frequency multiplier for pool events (1 = normal, 0 = none).")]
    [SerializeField, Range(0f, 3f)] private float _tensionPace = 1f;
    [Tooltip("Scales phone signal for the whole night (0 = the phone is dead).")]
    [SerializeField, Range(0f, 1f)] private float _phoneSignal = 1f;

    public IReadOnlyList<ScareEventData> AmbientPool => _ambientPool;
    public float TensionPace => _tensionPace;
    public float PhoneSignal => _phoneSignal;

    public int NightNumber => _nightNumber;
    public string Title => _title;
    public string Subtitle => _subtitle;
    public string CompletedText => _completedText;
    public float DurationSeconds => _durationSeconds;
    public float StormStart => _stormStart;
    public float StormEnd => _stormEnd;
    public float StoveBurnMultiplier => _stoveBurnMultiplier;
    public float ColdMultiplier => _coldMultiplier;
    public int MaxJumpScares => _maxJumpScares;
    public IReadOnlyList<ScareEventData> Events => _events;
    public string ObjectiveHint => _objectiveHint;
    public IReadOnlyList<string> RequiredFlags => _requiredFlags;
    public string FailTitle => _failTitle;
    public string FailBody => _failBody;
}
