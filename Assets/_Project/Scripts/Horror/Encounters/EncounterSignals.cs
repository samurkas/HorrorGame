using System;
using UnityEngine;

/// <summary>Things the player does that the house may answer.</summary>
[Flags]
public enum EncounterTrigger
{
    None = 0,
    Timer = 1 << 0,          // nothing happened for a while
    ModalClosed = 1 << 1,    // a note, lock, journal or inventory was just closed
    ItemTaken = 1 << 2,
    DoorOpened = 1 << 3,
    DoorClosed = 1 << 4,
    LockSolved = 1 << 5,
    RoomEntered = 1 << 6,    // first time in this room
    RoomRevisited = 1 << 7,
    CallEnded = 1 << 8,
    MirrorRaised = 1 << 9,
    MirrorLowered = 1 << 10,
    Crouched = 1 << 11,
    StoodStill = 1 << 12,
    Any = ~0
}

/// <summary>One-way channel from interactions to the encounter director. Raising a signal never causes anything by itself.</summary>
public static class EncounterSignals
{
    public static event Action<EncounterTrigger, Vector3> Raised;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Raised = null;

    public static void Raise(EncounterTrigger trigger, Vector3 where) => Raised?.Invoke(trigger, where);
}
