using System;
using UnityEngine;

// DAY 3 PROGRESS
// Set by: Day3NightEvent (CalledMama, TalkedToLola), ManananggalSighting (Escaped), Day3NightEvent part 3 (HasSaltGarlic, HeardPlan),
//         SaveRestorer when a save is loaded.
// Read by: Day3NightEvent, ManananggalSighting, SaveSystem.
// Triggers: the Changed event every time one of the values changes.
public static class Day3Progress
{
    public static event Action Changed;

    static bool calledMama;
    static bool talkedToLola;
    static bool escaped;
    static bool hasSaltGarlic;
    static bool heardPlan;
    static int payagReached;
    static bool killedManananggal;

    // The 1AM phone call happened and the roof noise started
    public static bool CalledMama
    {
        get { return calledMama; }
        set { Set(ref calledMama, value); }
    }

    // Lola said "Tama nga sinabi ng mama mo..." in the sala
    public static bool TalkedToLola
    {
        get { return talkedToLola; }
        set { Set(ref talkedToLola, value); }
    }

    // Omar saw the manananggal and made it back inside in time
    public static bool Escaped
    {
        get { return escaped; }
        set { Set(ref escaped, value); }
    }

    // Lola gave Omar the salt and garlic
    public static bool HasSaltGarlic
    {
        get { return hasSaltGarlic; }
        set { Set(ref hasSaltGarlic, value); }
    }

    // Lola told him the plan ("Tumakbo ka doon sa abandonadong bahay...") and the door was unlocked
    public static bool HeardPlan
    {
        get { return heardPlan; }
        set { Set(ref heardPlan, value); }
    }

    // How many payag (waiting sheds) Omar has reached on the run to the old house (0-3) = his checkpoint
    public static int PayagReached
    {
        get { return payagReached; }
        set
        {
            if (payagReached == value) return;
            payagReached = value;
            Changed?.Invoke();
        }
    }

    // Omar put the salt and garlic on the manananggal's lower body
    public static bool KilledManananggal
    {
        get { return killedManananggal; }
        set { Set(ref killedManananggal, value); }
    }

    static void Set(ref bool field, bool value)
    {
        if (field == value) return;
        field = value;
        Changed?.Invoke();
    }

    // Starts Day 3 over (used when the manananggal catches Omar)
    public static void ResetDay()
    {
        ClearAll();
        Changed?.Invoke();
    }

    static void ClearAll()
    {
        calledMama = false;
        talkedToLola = false;
        escaped = false;
        hasSaltGarlic = false;
        heardPlan = false;
        payagReached = 0;
        killedManananggal = false;
    }

    // Static values stay between Play sessions in the editor, so clear them at startup
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnStart()
    {
        ClearAll();
        Changed = null;
    }
}
