using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

// DOOR INTERACTOR = THE ACTION BUTTON (Events/...DoorInteractor + OmarMobileUI/DoorButton)
// Triggered by: every frame it looks for the closest Interactable that Omar is near and facing.
// Does: shows the button with that thing's text ("OPEN", "Talk to Lola", "Rest"...),
//       hides it when there's nothing.
// Triggers: tapping the button (or pressing E) calls that Interactable's Interact().
public class DoorInteractor : MonoBehaviour
{
    public OmarController player;
    [Tooltip("Not needed any more: every Interactable in the scene is picked up automatically.")]
    public InteractableDoor[] doors;

    [Header("Button")]
    public RectTransform button;
    public TMP_Text label;

    Interactable current;
    CanvasGroup group;

    // What the button acts on right now (null = nothing)
    public Interactable Current { get { return current; } }

    void Awake()
    {
        if (button != null)
        {
            group = button.GetComponent<CanvasGroup>();
            if (group == null) group = button.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            button.gameObject.SetActive(false);
        }

        // OmarController tells us when the button is tapped
        if (player != null)
        {
            player.interactButton = button;
            player.onInteract += Interact;
        }
    }

    void OnDestroy()
    {
        if (player != null) player.onInteract -= Interact;
    }

    void Update()
    {
        // No button during cutscenes
        bool canAct = player != null && player.enabled && !player.lookLocked;
        current = canAct ? FindClosest() : null;

        if (button != null) UpdateButton();

        Keyboard kb = Keyboard.current;
        if (current != null && kb != null && kb.eKey.wasPressedThisFrame) Interact();
    }

    void UpdateButton()
    {
        bool show = current != null;
        if (show && !button.gameObject.activeSelf) button.gameObject.SetActive(true);

        // Quick fade in / out
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.deltaTime / 0.15f);
        if (!show && group.alpha <= 0f && button.gameObject.activeSelf) button.gameObject.SetActive(false);

        if (show && label != null) label.text = current.Label;
    }

    // Does the current action (what the button does)
    public void Interact()
    {
        if (current != null) current.Interact(player);
    }

    Interactable FindClosest()
    {
        Interactable best = null;
        float bestDistance = float.MaxValue;

        Vector3 playerPos = player.transform.position;
        Vector3 forward = player.cameraTransform != null ? player.cameraTransform.forward : player.transform.forward;
        forward.y = 0f;
        forward.Normalize();

        foreach (var thing in Interactable.All)
        {
            if (thing == null || !thing.isActiveAndEnabled || !thing.Available) continue;

            Vector3 toThing = thing.Point - playerPos;
            toThing.y = 0f;
            float distance = toThing.magnitude;

            if (distance > thing.range || distance >= bestDistance) continue; // too far
            if (distance > 0.5f && Vector3.Dot(forward, toThing / distance) < thing.facing) continue; // not facing it

            best = thing;
            bestDistance = distance;
        }
        return best;
    }
}
