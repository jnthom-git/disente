using System.Collections;
using UnityEngine;

// INTERACTABLE DOOR (on each door hinge, e.g. Events/LolaHouse_Doors/FrontDoor_Hinge)
// Triggered by: the action button (OPEN / CLOSE) near the door, or Unlock() from an event
//               (Day 2: drinking water unlocks the front door).
// Does: swings the door open (always away from Omar) or closed, with a sound.
// Saved: open/locked state is saved by SaveSystem and put back by SaveRestorer.
public class InteractableDoor : Interactable
{
    public LocalizedText openText = new LocalizedText("BUKSAN", "OPEN");
    public LocalizedText closeText = new LocalizedText("ISARA", "CLOSE");

    [Tooltip("While locked, the action button doesn't show for this door. Call Unlock() to open it up.")]
    public bool locked;

    [Tooltip("How far the door swings open, in degrees.")]
    public float openAngle = 95f;
    [Tooltip("Seconds to swing open or closed.")]
    public float swingTime = 0.45f;
    public AudioClip openSound;
    public AudioClip closeSound;

    public bool IsOpen { get; private set; }

    Quaternion closedRotation;
    Coroutine swing;
    Renderer rend;
    Vector3 doorwayCenter;

    void Awake()
    {
        closedRotation = transform.localRotation;
        rend = GetComponentInChildren<Renderer>();
        doorwayCenter = Center;
    }

    // ---------- Action button ----------

    public override Vector3 Point { get { return doorwayCenter; } }
    public override bool Available { get { return !locked; } }
    public override string Label { get { return IsOpen ? closeText.Get() : openText.Get(); } }

    public override void Interact(OmarController player)
    {
        if (!locked) Toggle(player.transform.position);
    }

    public void Unlock() { locked = false; }
    public void Lock() { locked = true; }

    // Middle of the door right now (moves as it swings)
    public Vector3 Center { get { return rend != null ? rend.bounds.center : transform.position; } }

    // Middle of the doorway (where the closed door sits)
    public Vector3 Doorway { get { return doorwayCenter; } }

    // ---------- Opening / closing ----------

    public void Toggle(Vector3 from)
    {
        if (IsOpen) Close();
        else Open(from);
    }

    public void Open(Vector3 from)
    {
        IsOpen = true;
        SwingTo(OpenRotation(from), openSound);
    }

    public void Close()
    {
        IsOpen = false;
        SwingTo(closedRotation, closeSound);
    }

    // Opens with no animation (used when loading a save)
    public void OpenImmediate(Vector3 from)
    {
        IsOpen = true;
        if (swing != null) StopCoroutine(swing);
        transform.localRotation = OpenRotation(from);
    }

    // Of the two ways the door can swing, pick the one that ends further from the player
    Quaternion OpenRotation(Vector3 from)
    {
        Quaternion swingA = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
        Quaternion swingB = closedRotation * Quaternion.Euler(0f, -openAngle, 0f);

        Vector3 doorMiddle = transform.InverseTransformPoint(Center);
        Vector3 endA = WhereDoorMiddleEndsUp(swingA, doorMiddle);
        Vector3 endB = WhereDoorMiddleEndsUp(swingB, doorMiddle);

        from.y = 0f;
        endA.y = 0f;
        endB.y = 0f;
        return Vector3.Distance(endA, from) >= Vector3.Distance(endB, from) ? swingA : swingB;
    }

    Vector3 WhereDoorMiddleEndsUp(Quaternion localRotation, Vector3 localPoint)
    {
        Quaternion worldRotation = transform.parent != null ? transform.parent.rotation * localRotation : localRotation;
        return transform.position + worldRotation * Vector3.Scale(localPoint, transform.lossyScale);
    }

    void SwingTo(Quaternion target, AudioClip sound)
    {
        if (swing != null) StopCoroutine(swing);
        swing = StartCoroutine(Swing(target));
        if (sound != null) AudioSource.PlayClipAtPoint(sound, Center);
    }

    IEnumerator Swing(Quaternion target)
    {
        Quaternion start = transform.localRotation;
        for (float t = 0f; t < swingTime; t += Time.deltaTime)
        {
            transform.localRotation = Quaternion.Slerp(start, target, Mathf.SmoothStep(0f, 1f, t / swingTime));
            yield return null;
        }
        transform.localRotation = target;
        swing = null;
    }
}
