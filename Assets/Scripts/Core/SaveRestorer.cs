using System.Collections.Generic;
using UnityEngine;

// SAVE RESTORER (one in each day scene, on Events/SaveRestorer)
// Triggered by: the scene starting right after SaveSystem.LoadSlot() loaded it.
// Does: puts the saved moment back before any other script starts:
//       progress flags -> finished events -> extra states -> doors -> HUD -> objective -> Omar.
// Runs first (execution order -1000) so the normal intro of the day doesn't play.
[DefaultExecutionOrder(-1000)]
public class SaveRestorer : MonoBehaviour
{
    public OmarController player;
    [Tooltip("The game HUD (joystick, buttons, objective). Turned on after loading, because the intro that normally shows it is skipped.")]
    public GameObject hud;

    public static bool IsRestoring { get; private set; }

    void Start()
    {
        SaveData save = SaveSystem.Pending;

        // Nothing to load, or the save is for another scene
        if (save == null || save.scene != gameObject.scene.path) return;

        SaveSystem.Pending = null;
        IsRestoring = true;
        try
        {
            RestoreFlags(save);
            RestoreFinishedEvents(save);
            RestoreExtraStates(save);
            RestoreDoors(save);

            if (hud != null) hud.SetActive(true);
            if (save.hasObjective) ObjectiveHUD.Show(new LocalizedText(save.objectiveTagalog, save.objectiveEnglish));

            RestorePlayer(save);
        }
        finally
        {
            IsRestoring = false;
        }
    }

    void RestoreFlags(SaveData save)
    {
        var flags = new HashSet<string>(save.flags);

        Day1Progress.HasBiscuit = flags.Contains("D1.HasBiscuit");
        Day1Progress.BiscuitOffered = flags.Contains("D1.BiscuitOffered");
        Day1Progress.TalkedToLola = flags.Contains("D1.TalkedToLola");

        Day2Progress.DrankWater = flags.Contains("D2.DrankWater");
        Day2Progress.TalkedToLola = flags.Contains("D2.TalkedToLola");
        Day2Progress.HasBucket = flags.Contains("D2.HasBucket");
        Day2Progress.HasWater = flags.Contains("D2.HasWater");
        Day2Progress.GaveWater = flags.Contains("D2.GaveWater");
        Day2Progress.Yawned = flags.Contains("D2.Yawned");

        Day3Progress.CalledMama = flags.Contains("D3.CalledMama");
        Day3Progress.TalkedToLola = flags.Contains("D3.TalkedToLola");
        Day3Progress.Escaped = flags.Contains("D3.Escaped");
        Day3Progress.HasSaltGarlic = flags.Contains("D3.HasSaltGarlic");
        Day3Progress.HeardPlan = flags.Contains("D3.HeardPlan");
        Day3Progress.PayagReached = flags.Contains("D3.Payag3") ? 3 : flags.Contains("D3.Payag2") ? 2 : flags.Contains("D3.Payag1") ? 1 : 0;
        Day3Progress.KilledManananggal = flags.Contains("D3.KilledManananggal");
    }

    // Story events that were already finished jump straight to their "after" state
    void RestoreFinishedEvents(SaveData save)
    {
        var done = new HashSet<string>(save.done);
        var events = new List<SaveableEvent>(FindObjectsByType<SaveableEvent>(FindObjectsInactive.Include));
        events.Sort((a, b) => a.order.CompareTo(b.order));

        foreach (var e in events)
            if (done.Contains(e.id)) e.RestoreDone();
    }

    // Components that save something of their own (ISaveState), e.g. the biscuit on the anthill
    void RestoreExtraStates(SaveData save)
    {
        var states = new Dictionary<string, string>();
        foreach (var s in save.states) states[s.id] = s.value;

        foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
        {
            var saveable = mb as ISaveState;
            if (saveable == null) continue;
            if (states.TryGetValue(SaveSystem.KeyOf(mb), out string value)) saveable.RestoreState(value);
        }
    }

    void RestoreDoors(SaveData save)
    {
        var doors = new Dictionary<string, DoorSave>();
        foreach (var d in save.doors) doors[d.id] = d;

        foreach (var door in FindObjectsByType<InteractableDoor>(FindObjectsInactive.Include))
        {
            if (!doors.TryGetValue(SaveSystem.PathOf(door.transform), out DoorSave saved)) continue;
            door.locked = saved.locked;
            if (saved.open && player != null) door.OpenImmediate(player.transform.position);
        }
    }

    void RestorePlayer(SaveData save)
    {
        if (player == null) return;

        // The CharacterController has to be off to move Omar directly
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.SetPositionAndRotation(save.playerPos, Quaternion.Euler(0f, save.playerYaw, 0f));
        if (cc != null) cc.enabled = true;

        player.SetLookAngles(save.playerYaw, save.playerPitch);
        player.enabled = true;
    }
}
