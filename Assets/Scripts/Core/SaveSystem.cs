using System;
using System.Collections.Generic;
using System.IO;
using SQLite;                    // sqlite-net (gilzoide's "SQLite-net for Unity" package)
using UnityEngine;
using UnityEngine.SceneManagement;

// A component that saves something extra of its own (e.g. where the offered biscuit sits).
// SaveSystem.Capture() calls CaptureState(), SaveRestorer calls RestoreState().
public interface ISaveState
{
    string CaptureState();
    void RestoreState(string state);
}

[Serializable]
public class SaveEntry
{
    public string id;
    public string value;
}

[Serializable]
public class DoorSave
{
    public string id;
    public bool open;
    public bool locked;
}

// Everything one save slot remembers (still used in memory by SaveRestorer / SaveSlotsUI)
[Serializable]
public class SaveData
{
    public int version = 1;
    public string scene;
    public int day;
    public string savedAt;
    public Vector3 playerPos;
    public float playerYaw;
    public float playerPitch;
    public List<string> flags = new List<string>();
    public List<string> done = new List<string>();
    public bool hasObjective;
    public string objectiveTagalog;
    public string objectiveEnglish;
    public List<DoorSave> doors = new List<DoorSave>();
    public List<SaveEntry> states = new List<SaveEntry>();

    // The save time in the phone's local time (for the slot label)
    public DateTime SavedTime
    {
        get
        {
            DateTime time;
            if (DateTime.TryParse(savedAt, null, System.Globalization.DateTimeStyles.RoundtripKind, out time))
                return time.ToLocalTime();
            return DateTime.MinValue;
        }
    }
}

// ---------------------------------------------------------------------------
// DATABASE TABLES (one row class per table; sqlite-net maps public properties)
// [Preserve] stops IL2CPP (Android / iOS builds) from stripping the setters.
// ---------------------------------------------------------------------------

// One row per save slot: the main info + the screenshot as a PNG blob
[Preserve, Table("save_slots")]
public class SlotRow
{
    [PrimaryKey] public int Slot { get; set; }
    public int Version { get; set; }
    public string Scene { get; set; }
    public int Day { get; set; }
    public string SavedAt { get; set; }
    public float PosX { get; set; }
    public float PosY { get; set; }
    public float PosZ { get; set; }
    public float Yaw { get; set; }
    public float Pitch { get; set; }
    public bool HasObjective { get; set; }
    public string ObjectiveTagalog { get; set; }
    public string ObjectiveEnglish { get; set; }
    public byte[] Screenshot { get; set; }
}

[Preserve, Table("save_flags")]
public class FlagRow
{
    [PrimaryKey, AutoIncrement] public int Id { get; set; }
    [Indexed] public int Slot { get; set; }
    public string Flag { get; set; }
}

[Preserve, Table("save_done_events")]
public class DoneRow
{
    [PrimaryKey, AutoIncrement] public int Id { get; set; }
    [Indexed] public int Slot { get; set; }
    public string EventId { get; set; }
}

[Preserve, Table("save_doors")]
public class DoorRow
{
    [PrimaryKey, AutoIncrement] public int Id { get; set; }
    [Indexed] public int Slot { get; set; }
    public string DoorId { get; set; }
    public bool Open { get; set; }
    public bool Locked { get; set; }
}

[Preserve, Table("save_states")]
public class StateRow
{
    [PrimaryKey, AutoIncrement] public int Id { get; set; }
    [Indexed] public int Slot { get; set; }
    public string Key { get; set; }
    public string Value { get; set; }
}

// SAVE SYSTEM
// Called by: SaveSlotsUI (the SAVE / LOAD slots in the options and on the main menu).
// Does: writes and reads the 4 save slots in saves.db (SQLite) in the game's private folder.
// Triggers: LoadSlot() loads the saved day with a fade; then SaveRestorer in that scene restores it.
public static class SaveSystem
{
    public const int SlotCount = 4;

    // The save waiting to be applied by the next scene's SaveRestorer
    public static SaveData Pending;

    // Screenshot taken when the options menu opened (used when saving)
    public static Texture2D LastShot;

    static string Folder { get { return Application.persistentDataPath; } }
    public static string DbPath { get { return Path.Combine(Folder, "saves.db"); } }

    // Old JSON save files (only used to import saves made before the switch to SQLite)
    public static string JsonPath(int slot) { return Path.Combine(Folder, "save_" + (slot + 1) + ".json"); }
    public static string ShotPath(int slot) { return Path.Combine(Folder, "save_" + (slot + 1) + ".png"); }

    // ---------------- Connection ----------------

    static SQLiteConnection db;

    // Opens the database the first time it is needed and creates the tables if missing
    static SQLiteConnection Db
    {
        get
        {
            if (db != null) return db;

            Directory.CreateDirectory(Folder);
            db = new SQLiteConnection(DbPath);
            db.CreateTable<SlotRow>();
            db.CreateTable<FlagRow>();
            db.CreateTable<DoneRow>();
            db.CreateTable<DoorRow>();
            db.CreateTable<StateRow>();

            Application.quitting += Close;
            ImportOldJsonSaves();
            return db;
        }
    }

    public static void Close()
    {
        if (db == null) return;
        db.Close();
        db = null;
    }

    // ---------------- Read / write ----------------

    public static bool Exists(int slot)
    {
        try { return Db.Find<SlotRow>(slot) != null; }
        catch (Exception e)
        {
            Debug.LogWarning("Save database couldn't be read: " + e.Message);
            return false;
        }
    }

    public static SaveData Read(int slot)
    {
        try
        {
            SlotRow row = Db.Find<SlotRow>(slot);
            if (row == null) return null;

            var data = new SaveData();
            data.version = row.Version;
            data.scene = row.Scene;
            data.day = row.Day;
            data.savedAt = row.SavedAt;
            data.playerPos = new Vector3(row.PosX, row.PosY, row.PosZ);
            data.playerYaw = row.Yaw;
            data.playerPitch = row.Pitch;
            data.hasObjective = row.HasObjective;
            data.objectiveTagalog = row.ObjectiveTagalog;
            data.objectiveEnglish = row.ObjectiveEnglish;

            foreach (var f in Db.Query<FlagRow>("SELECT * FROM save_flags WHERE Slot = ? ORDER BY Id", slot))
                data.flags.Add(f.Flag);

            foreach (var d in Db.Query<DoneRow>("SELECT * FROM save_done_events WHERE Slot = ? ORDER BY Id", slot))
                data.done.Add(d.EventId);

            foreach (var d in Db.Query<DoorRow>("SELECT * FROM save_doors WHERE Slot = ? ORDER BY Id", slot))
                data.doors.Add(new DoorSave { id = d.DoorId, open = d.Open, locked = d.Locked });

            foreach (var s in Db.Query<StateRow>("SELECT * FROM save_states WHERE Slot = ? ORDER BY Id", slot))
                data.states.Add(new SaveEntry { id = s.Key, value = s.Value });

            return data;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Save slot " + (slot + 1) + " couldn't be read: " + e.Message);
            return null;
        }
    }

    public static Texture2D ReadShot(int slot)
    {
        SlotRow row;
        try { row = Db.Find<SlotRow>(slot); }
        catch (Exception e)
        {
            Debug.LogWarning("Save slot " + (slot + 1) + " screenshot couldn't be read: " + e.Message);
            return null;
        }
        if (row == null || row.Screenshot == null || row.Screenshot.Length == 0) return null;

        var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
        if (tex.LoadImage(row.Screenshot)) return tex;
        return null;
    }

    // Replaces everything in the slot in one transaction (all or nothing, so a crash can't half-save)
    public static void Write(int slot, SaveData data, Texture2D shot)
    {
        byte[] png = shot != null ? shot.EncodeToPNG() : null;
        SQLiteConnection c = Db;

        c.RunInTransaction(() =>
        {
            DeleteChildRows(c, slot);

            c.InsertOrReplace(new SlotRow
            {
                Slot = slot,
                Version = data.version,
                Scene = data.scene,
                Day = data.day,
                SavedAt = data.savedAt,
                PosX = data.playerPos.x,
                PosY = data.playerPos.y,
                PosZ = data.playerPos.z,
                Yaw = data.playerYaw,
                Pitch = data.playerPitch,
                HasObjective = data.hasObjective,
                ObjectiveTagalog = data.objectiveTagalog,
                ObjectiveEnglish = data.objectiveEnglish,
                Screenshot = png
            });

            var flags = new List<FlagRow>();
            foreach (string f in data.flags) flags.Add(new FlagRow { Slot = slot, Flag = f });
            c.InsertAll(flags, false);

            var done = new List<DoneRow>();
            foreach (string id in data.done) done.Add(new DoneRow { Slot = slot, EventId = id });
            c.InsertAll(done, false);

            var doors = new List<DoorRow>();
            foreach (DoorSave d in data.doors)
                doors.Add(new DoorRow { Slot = slot, DoorId = d.id, Open = d.open, Locked = d.locked });
            c.InsertAll(doors, false);

            var states = new List<StateRow>();
            foreach (SaveEntry s in data.states)
                states.Add(new StateRow { Slot = slot, Key = s.id, Value = s.value });
            c.InsertAll(states, false);
        });
    }

    // Empties a slot (handy for a "delete save" button)
    public static void Delete(int slot)
    {
        SQLiteConnection c = Db;
        c.RunInTransaction(() =>
        {
            DeleteChildRows(c, slot);
            c.Delete<SlotRow>(slot);
        });
    }

    static void DeleteChildRows(SQLiteConnection c, int slot)
    {
        c.Execute("DELETE FROM save_flags WHERE Slot = ?", slot);
        c.Execute("DELETE FROM save_done_events WHERE Slot = ?", slot);
        c.Execute("DELETE FROM save_doors WHERE Slot = ?", slot);
        c.Execute("DELETE FROM save_states WHERE Slot = ?", slot);
    }

    // Moves saves from the old save_N.json / save_N.png files into the database (runs once per file)
    static void ImportOldJsonSaves()
    {
        for (int slot = 0; slot < SlotCount; slot++)
        {
            string json = JsonPath(slot);
            if (!File.Exists(json)) continue;

            try
            {
                if (db.Find<SlotRow>(slot) == null)
                {
                    SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(json));
                    Texture2D shot = null;
                    if (File.Exists(ShotPath(slot)))
                    {
                        shot = new Texture2D(2, 2, TextureFormat.RGB24, false);
                        if (!shot.LoadImage(File.ReadAllBytes(ShotPath(slot)))) shot = null;
                    }

                    if (data != null) Write(slot, data, shot);
                    if (shot != null) UnityEngine.Object.Destroy(shot);
                }

                // Rename instead of deleting, so nothing is lost if something went wrong
                File.Move(json, json + ".imported");
                if (File.Exists(ShotPath(slot))) File.Move(ShotPath(slot), ShotPath(slot) + ".imported");
            }
            catch (Exception e)
            {
                Debug.LogWarning("Old save slot " + (slot + 1) + " couldn't be imported: " + e.Message);
            }
        }
    }

    // ---------------- Everything below is unchanged ----------------

    // Loads the saved day; SaveRestorer finishes the job when the scene starts
    public static void LoadSlot(int slot)
    {
        SaveData data = Read(slot);
        if (data == null || string.IsNullOrEmpty(data.scene)) return;

        Pending = data;
        Time.timeScale = 1f; // the options menu pauses the game, so unpause first
        SceneFader.LoadSceneWithFadeIn(data.scene, 1.5f);
    }

    public static int DayOf(string scenePath)
    {
        if (scenePath.Contains("Day 1")) return 1;
        if (scenePath.Contains("Day 2")) return 2;
        if (scenePath.Contains("Day 3")) return 3;
        return 0;
    }

    // Reads the current game state into a SaveData
    public static SaveData Capture(OmarController player)
    {
        Scene scene = SceneManager.GetActiveScene();
        var data = new SaveData();
        data.scene = scene.path;
        data.day = DayOf(scene.path);
        data.savedAt = DateTime.UtcNow.ToString("o");

        // Omar's position and where he is looking
        if (player != null)
        {
            data.playerPos = player.transform.position;
            data.playerYaw = player.transform.eulerAngles.y;
            float pitch = player.cameraTransform != null ? player.cameraTransform.localEulerAngles.x : 0f;
            if (pitch > 180f) pitch -= 360f;
            data.playerPitch = pitch;
        }

        // Story progress
        if (Day1Progress.HasBiscuit) data.flags.Add("D1.HasBiscuit");
        if (Day1Progress.BiscuitOffered) data.flags.Add("D1.BiscuitOffered");
        if (Day1Progress.TalkedToLola) data.flags.Add("D1.TalkedToLola");
        if (Day2Progress.DrankWater) data.flags.Add("D2.DrankWater");
        if (Day2Progress.TalkedToLola) data.flags.Add("D2.TalkedToLola");
        if (Day2Progress.HasBucket) data.flags.Add("D2.HasBucket");
        if (Day2Progress.HasWater) data.flags.Add("D2.HasWater");
        if (Day2Progress.GaveWater) data.flags.Add("D2.GaveWater");
        if (Day2Progress.Yawned) data.flags.Add("D2.Yawned");
        if (Day3Progress.CalledMama) data.flags.Add("D3.CalledMama");
        if (Day3Progress.TalkedToLola) data.flags.Add("D3.TalkedToLola");
        if (Day3Progress.Escaped) data.flags.Add("D3.Escaped");
        if (Day3Progress.HasSaltGarlic) data.flags.Add("D3.HasSaltGarlic");
        if (Day3Progress.HeardPlan) data.flags.Add("D3.HeardPlan");
        for (int i = 1; i <= Day3Progress.PayagReached; i++) data.flags.Add("D3.Payag" + i);
        if (Day3Progress.KilledManananggal) data.flags.Add("D3.KilledManananggal");

        // Finished story events
        foreach (var e in UnityEngine.Object.FindObjectsByType<SaveableEvent>(FindObjectsInactive.Include))
            if (e.Done && !string.IsNullOrEmpty(e.id)) data.done.Add(e.id);

        // Current objective
        ObjectiveHUD hud = ObjectiveHUD.Instance;
        if (hud != null && hud.HasObjective)
        {
            data.hasObjective = true;
            data.objectiveTagalog = hud.Current.tagalog;
            data.objectiveEnglish = hud.Current.english;
        }

        // Doors (open / locked)
        foreach (var door in UnityEngine.Object.FindObjectsByType<InteractableDoor>(FindObjectsInactive.Include))
        {
            var d = new DoorSave();
            d.id = PathOf(door.transform);
            d.open = door.IsOpen;
            d.locked = door.locked;
            data.doors.Add(d);
        }

        // Extra states from ISaveState components
        foreach (var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
        {
            var saveable = mb as ISaveState;
            if (saveable == null) continue;
            var entry = new SaveEntry();
            entry.id = KeyOf(mb);
            entry.value = saveable.CaptureState();
            data.states.Add(entry);
        }

        return data;
    }

    // Full hierarchy path of an object, e.g. "Events/LolaHouse_Doors/FrontDoor_Hinge"
    public static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (Transform x = t; x != null; x = x.parent) parts.Insert(0, x.name);
        return string.Join("/", parts);
    }

    public static string KeyOf(MonoBehaviour mb)
    {
        return PathOf(mb.transform) + "#" + mb.GetType().Name;
    }

    // Small picture of what the game camera sees (no UI), for the save slot
    public static Texture2D CaptureShot(Camera cam, int width = 480, int height = 216)
    {
        if (cam == null) return null;

        RenderTexture small = RenderTexture.GetTemporary(width, height, 24);
        if (cam.targetTexture != null)
        {
            // Pixelated camera: it already draws into its own texture, just copy it
            Graphics.Blit(cam.targetTexture, small);
        }
        else
        {
            cam.targetTexture = small;
            cam.Render();
            cam.targetTexture = null;
        }

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = small;
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(small);
        return tex;
    }
}