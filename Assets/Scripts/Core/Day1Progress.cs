using System;
using UnityEngine;

// DAY 1 PROGRESS
// Set by: BiscuitHandoff (HasBiscuit), OfferAtAnthill (BiscuitOffered), TalkToLola (TalkedToLola),
//         SaveRestorer when a save is loaded.
// Read by: OfferAtAnthill, TalkToLola, RestInBed, the biscuit HUD icon, SaveSystem.
// Triggers: the Changed event every time one of the values changes.
public static class Day1Progress
{
    public static event Action Changed;

    static bool hasBiscuit;
    static bool biscuitOffered;
    static bool talkedToLola;

    // The Tambay gave Omar the biscuit
    public static bool HasBiscuit
    {
        get { return hasBiscuit; }
        set { Set(ref hasBiscuit, value); }
    }

    // Omar left the biscuit on the anthill ("Tabi tabi po")
    public static bool BiscuitOffered
    {
        get { return biscuitOffered; }
        set { Set(ref biscuitOffered, value); }
    }

    // Omar talked to Lola at her house
    public static bool TalkedToLola
    {
        get { return talkedToLola; }
        set { Set(ref talkedToLola, value); }
    }

    static void Set(ref bool field, bool value)
    {
        if (field == value) return;
        field = value;
        Changed?.Invoke();
    }

    // Starts Day 1 over (used by the duwende jumpscare)
    public static void ResetDay()
    {
        hasBiscuit = false;
        biscuitOffered = false;
        talkedToLola = false;
        Changed?.Invoke();
    }

    // Static values stay between Play sessions in the editor, so clear them at startup
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnStart()
    {
        hasBiscuit = false;
        biscuitOffered = false;
        talkedToLola = false;
        Changed = null;
    }
}
