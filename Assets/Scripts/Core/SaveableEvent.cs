using UnityEngine;
using UnityEngine.Events;

// SAVEABLE EVENT (next to a story event, e.g. Events/WakeUpSequence)
// Triggered by: the story event's "On Finished" calling MarkDone().
// Read by: SaveSystem (which events are done) and SaveRestorer (calls RestoreDone() when loading).
// Does on load: switches off/hides/shows the listed things and runs On Restore,
//               so the event doesn't replay and the world looks like it already happened.
public class SaveableEvent : MonoBehaviour
{
    [Tooltip("Unique name for this event within the day.")]
    public string id;
    [Tooltip("Restore order (lower first).")]
    public int order;

    [Header("After-state when loading a save")]
    public Behaviour[] disableOnRestore;
    public GameObject[] hideOnRestore;
    public GameObject[] showOnRestore;
    public UnityEvent onRestore;

    public bool Done { get; private set; }

    public void MarkDone()
    {
        Done = true;
    }

    public void RestoreDone()
    {
        Done = true;

        if (disableOnRestore != null)
            foreach (var b in disableOnRestore)
                if (b != null) b.enabled = false;

        if (hideOnRestore != null)
            foreach (var go in hideOnRestore)
                if (go != null) go.SetActive(false);

        if (showOnRestore != null)
            foreach (var go in showOnRestore)
                if (go != null) go.SetActive(true);

        if (onRestore != null) onRestore.Invoke();
    }
}
