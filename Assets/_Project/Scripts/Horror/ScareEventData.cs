using System;
using System.Collections.Generic;
using UnityEngine;

public enum ScareTrigger
{
    /// <summary>Fires when the night clock reaches <c>TriggerTime</c> seconds.</summary>
    NightTime,
    /// <summary>Fires when the player enters a ScareZone with the same zone id.</summary>
    Zone,
    /// <summary>Only fires when code / another event asks for it by id.</summary>
    Manual
}

public enum StoveCondition
{
    Any,
    /// <summary>Only while the stove is burning.</summary>
    Lit,
    /// <summary>Only after the stove has gone out.</summary>
    Out
}

public enum ScareActionType
{
    /// <summary>Wait only (use <c>Delay</c>).</summary>
    Wait,
    /// <summary>Play a clip (or placeholder) at an anchor.</summary>
    PlaySound,
    /// <summary>Knock sequence at an anchor (Intensity = number of knocks).</summary>
    Knock,
    /// <summary>Stutter the player's flashlight for Duration seconds.</summary>
    FlickerFlashlight,
    /// <summary>Flicker a light group (AnchorId = group id) for Duration seconds.</summary>
    FlickerLights,
    /// <summary>Switch a light group off for Duration seconds (&lt;= 0: stay off).</summary>
    LightsOut,
    /// <summary>Close a door by id (AnchorId) with a bang.</summary>
    DoorSlam,
    /// <summary>Raise fear-tremble in the hands to Intensity for Duration seconds.</summary>
    Tremble,
    /// <summary>Show subtitle Text for Duration seconds.</summary>
    Subtitle,
    /// <summary>Begin a door-voice encounter (Voice).</summary>
    StartDoorVoice,
    /// <summary>Show the object of anchor AnchorId (a silhouette) for Duration seconds.</summary>
    Apparition,
    /// <summary>Open a door by id (AnchorId) by itself.</summary>
    OpenDoor,
    /// <summary>Show anchor AnchorId behind the player (Intensity = distance in metres) until it is looked at or Duration passes.</summary>
    AppearBehind,
    /// <summary>The creature stands close behind the player and touches them: tremble, flicker, thump, then gone.</summary>
    Touch,
    /// <summary>Begin the final interrogation (night 12).</summary>
    StartInterrogation,
    /// <summary>The phone rings with the call in <c>Call</c>.</summary>
    RingPhone,
    /// <summary>Snuffs a candle/lamp anchor (AnchorId) for Duration seconds (&lt;= 0 stays out).</summary>
    ExtinguishCandle,
    /// <summary>Subtly shifts and rotates a prop anchor (AnchorId) by Intensity metres with a wood scrape.</summary>
    ShiftProp,
    /// <summary>Plays a short sequence of distant footsteps (Intensity = step count; Clip optional) at AnchorId.</summary>
    DistantFootsteps
}

/// <summary>One step of a scare event. Steps run in order; each waits <c>Delay</c> seconds first.</summary>
[Serializable]
public class ScareAction
{
    public ScareActionType Type;
    [Tooltip("Seconds to wait before this step runs.")] public float Delay;
    [Tooltip("Anchor / light group / door id used by this step.")] public string AnchorId;
    public AudioClip Clip;
    [Tooltip("Used when Clip is empty.")] public ProceduralSound Placeholder = ProceduralSound.None;
    [Range(0f, 1f)] public float Volume = 1f;
    public float Duration = 3f;
    public float Intensity = 0.5f;
    [TextArea] public string Text;
    public DoorVoiceData Voice;
    public PhoneCallData Call;
}

/// <summary>
/// A data-driven scare: trigger -> conditions -> actions. Designers create these as assets
/// (Create > Zemheri > Scare Event) and list them in a NightData; no code needed.
/// </summary>
[CreateAssetMenu(menuName = "Zemheri/Scare Event", fileName = "Scare_")]
public class ScareEventData : ScriptableObject
{
    [SerializeField] private string _id;
    [SerializeField] private ScareTrigger _trigger = ScareTrigger.NightTime;
    [SerializeField] private float _triggerTime = 60f;
    [SerializeField] private string _zoneId;
    [SerializeField] private StoveCondition _stoveCondition = StoveCondition.Any;
    [SerializeField] private bool _once = true;
    [Tooltip("Counts toward the per-night jump-scare budget (design rule: at most 1-2 per night).")]
    [SerializeField] private bool _isJumpScare;
    [SerializeField] private List<ScareAction> _actions = new List<ScareAction>();

    [Header("Ambient pool (TensionDirector); weight 0 = not part of the pool")]
    [SerializeField] private float _poolWeight;
    [Tooltip("Only played while the player's tension is at least this (0..1).")]
    [SerializeField, Range(0f, 1f)] private float _minTension;
    [Tooltip("Not played while the player's tension is above this (0..1): let them breathe.")]
    [SerializeField, Range(0f, 1f)] private float _maxTension = 1f;
    [Tooltip("Seconds before this event may be picked again.")]
    [SerializeField] private float _cooldown = 90f;
    [Tooltip("How much it raises the player's tension once it has played (0..1).")]
    [SerializeField, Range(0f, 1f)] private float _fright = 0.2f;

    public float PoolWeight => _poolWeight;
    public float MinTension => _minTension;
    public float MaxTension => _maxTension;
    public float Cooldown => _cooldown;
    public float Fright => _fright;

    public string Id => string.IsNullOrEmpty(_id) ? name : _id;
    public ScareTrigger Trigger => _trigger;
    public float TriggerTime => _triggerTime;
    public string ZoneId => _zoneId;
    public StoveCondition StoveCondition => _stoveCondition;
    public bool Once => _once;
    public bool IsJumpScare => _isJumpScare;
    public IReadOnlyList<ScareAction> Actions => _actions;
}
