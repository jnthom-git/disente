using System.Collections.Generic;
using UnityEngine;

// INTERACTABLE (base class, not used on its own)
// Every "action button" thing inherits from this: doors, drinking water, the anthill offering,
// talking to Lola, the well, resting in bed...
// DoorInteractor checks all of them every frame and shows the button for the closest one
// the player is near and facing. Tapping the button calls Interact().
public abstract class Interactable : MonoBehaviour
{
    // Every active Interactable in the scene (DoorInteractor looks through this list)
    public static readonly List<Interactable> All = new List<Interactable>();

    [Header("Action button")]
    [Tooltip("How close the player must be to Point (metres).")]
    public float range = 3f;
    [Tooltip("How directly the player must face Point. 0 = anywhere in front, 1 = dead on.")]
    [Range(-1f, 1f)] public float facing = 0.3f;

    protected virtual void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    protected virtual void OnDisable()
    {
        All.Remove(this);
    }

    // Where the player needs to be near and facing
    public abstract Vector3 Point { get; }

    // Can the action be done right now? (e.g. "needs the bucket first")
    public virtual bool Available { get { return true; } }

    // Text on the button, in the menu language
    public abstract string Label { get; }

    // What happens when the button is tapped
    public abstract void Interact(OmarController player);
}
