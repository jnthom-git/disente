using System;
using UnityEngine;

// DAY 2 PROGRESS
// Set by: DrinkWater (DrankWater), LolaYardEvent (TalkedToLola, HasBucket), WellMinigame (HasWater),
//         Day2LolaTalk (GaveWater), YawnAfterMoving (Yawned), SaveRestorer when a save is loaded.
// Read by: the doors, LolaYardEvent, WellMinigame, Day2LolaTalk, YawnAfterMoving, RestInBed, SaveSystem.
// Triggers: the Changed event every time one of the values changes (the bucket HUD icon listens).
public static class Day2Progress
{
    public static event Action Changed;

    static bool drankWater;
    static bool talkedToLola;
    static bool hasBucket;
    static bool hasWater;
    static bool gaveWater;
    static bool yawned;

    // Omar drank water in the kitchen after waking up
    public static bool DrankWater
    {
        get { return drankWater; }
        set { Set(ref drankWater, value); }
    }

    // The talk with Lola and Josefina in the yard is done
    public static bool TalkedToLola
    {
        get { return talkedToLola; }
        set { Set(ref talkedToLola, value); }
    }

    // Lola gave Omar the bucket
    public static bool HasBucket
    {
        get { return hasBucket; }
        set { Set(ref hasBucket, value); }
    }

    // Omar filled the bucket at the well
    public static bool HasWater
    {
        get { return hasWater; }
        set { Set(ref hasWater, value); }
    }

    // Omar gave the water to Lola at the clothesline
    public static bool GaveWater
    {
        get { return gaveWater; }
        set { Set(ref gaveWater, value); }
    }

    // The sleepy line played, so Omar can rest on the papag
    public static bool Yawned
    {
        get { return yawned; }
        set { Set(ref yawned, value); }
    }

    static void Set(ref bool field, bool value)
    {
        if (field == value) return;
        field = value;
        Changed?.Invoke();
    }

    // Starts Day 2 over
    public static void ResetDay()
    {
        ClearAll();
        Changed?.Invoke();
    }

    static void ClearAll()
    {
        drankWater = false;
        talkedToLola = false;
        hasBucket = false;
        hasWater = false;
        gaveWater = false;
        yawned = false;
    }

    // Static values stay between Play sessions in the editor, so clear them at startup
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnStart()
    {
        ClearAll();
        Changed = null;
    }
}
