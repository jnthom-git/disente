using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// FOCUS DIALOGUE TRIGGER (Day 1, e.g. near the anthill)
// Triggered by: Omar walking within Trigger Radius of the Focus Target (or Begin() from an event).
// Does: locks the controls, turns and zooms the camera to the target with a gentle sway,
//       plays the dialogue, then zooms back and gives control back.
// Triggers: On Finished (the next story step).
public class FocusDialogueTrigger : MonoBehaviour
{
    [Header("Trigger")]
    public OmarController player;
    public Transform focusTarget;
    [Tooltip("Distance from the target that starts the sequence.")]
    public float triggerRadius = 9f;
    public bool triggerOnce = true;

    [Header("Dialogue")]
    public VoicedDialogue dialogue;
    [Tooltip("UI hidden while the sequence plays (e.g. the joystick).")]
    public GameObject[] hideWhileActive;

    [Header("Camera")]
    [Tooltip("Field of view while focusing. Lower = more zoom.")]
    public float zoomFov = 38f;
    [Tooltip("Seconds to turn and zoom toward the target.")]
    public float turnTime = 1.4f;
    [Tooltip("Seconds to ease the zoom and sway back afterwards.")]
    public float returnTime = 0.8f;
    [Tooltip("Degrees the camera sways up/down.")]
    public float bobPitch = 0.7f;
    [Tooltip("Degrees the camera sways left/right.")]
    public float bobYaw = 0.45f;
    [Tooltip("Sway cycles per second.")]
    public float bobSpeed = 0.55f;

    [Header("Events")]
    [Tooltip("Runs after the controls come back.")]
    public UnityEvent onFinished;

    bool triggered;
    bool running;
    float bobTime;

    public bool IsRunning { get { return running; } }

    Vector3 FocusPoint
    {
        get
        {
            Renderer r = focusTarget.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : focusTarget.position;
        }
    }

    void Update()
    {
        if (running || (triggerOnce && triggered) || player == null || focusTarget == null) return;
        if (!player.enabled) return; // another cutscene is playing

        Vector3 offset = player.transform.position - FocusPoint;
        offset.y = 0f;
        if (offset.magnitude <= triggerRadius) StartCoroutine(Run());
    }

    public void Begin()
    {
        if (!running) StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        running = true;
        triggered = true;
        player.enabled = false;
        UIFade.HideAll(hideWhileActive);

        Transform camT = player.cameraTransform;
        Camera cam = camT.GetComponent<Camera>();
        float startFov = cam.fieldOfView;
        float startYaw = player.transform.eulerAngles.y;
        float startPitch = camT.localEulerAngles.x;
        if (startPitch > 180f) startPitch -= 360f;

        // Angles that look straight at the target
        Vector3 dir = FocusPoint - camT.position;
        float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        float targetPitch = Mathf.Clamp(-Mathf.Asin(dir.normalized.y) * Mathf.Rad2Deg, player.minPitch, player.maxPitch);
        bobTime = 0f;

        // 1. Turn and zoom in, the sway slowly starts
        for (float t = 0f; t < turnTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / turnTime);
            SetView(Mathf.LerpAngle(startYaw, targetYaw, k), Mathf.Lerp(startPitch, targetPitch, k), k);
            cam.fieldOfView = Mathf.Lerp(startFov, zoomFov, k);
            yield return null;
        }
        cam.fieldOfView = zoomFov;

        // 2. Dialogue, camera keeps swaying gently
        if (dialogue != null)
        {
            dialogue.Play();
            yield return null;
            while (dialogue.IsRunning)
            {
                SetView(targetYaw, targetPitch, 1f);
                yield return null;
            }
        }

        // 3. Zoom back out, sway fades away
        for (float t = 0f; t < returnTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / returnTime);
            SetView(targetYaw, targetPitch, 1f - k);
            cam.fieldOfView = Mathf.Lerp(zoomFov, startFov, k);
            yield return null;
        }
        cam.fieldOfView = startFov;

        // 4. Give control back from where the camera ended
        player.SetLookAngles(targetYaw, targetPitch);
        player.enabled = true;
        UIFade.ShowAll(this, hideWhileActive);

        running = false;
        if (onFinished != null) onFinished.Invoke();
    }

    // Points the camera, plus a small breathing-like sway ("swayAmount" 0..1)
    void SetView(float yaw, float pitch, float swayAmount)
    {
        bobTime += Time.deltaTime;
        float wave = bobTime * bobSpeed * Mathf.PI * 2f;
        float swayUp = Mathf.Sin(wave) * bobPitch * swayAmount;
        float swaySide = Mathf.Sin(wave * 0.5f) * bobYaw * swayAmount; // slower side sway

        player.transform.rotation = Quaternion.Euler(0f, yaw + swaySide, 0f);
        player.cameraTransform.localRotation = Quaternion.Euler(pitch + swayUp, 0f, 0f);
    }

    // Red circle in the Scene view showing the trigger range
    void OnDrawGizmosSelected()
    {
        if (focusTarget == null) return;
        Gizmos.color = new Color(1f, 0.4f, 0.4f, 0.8f);
        Vector3 center = FocusPoint;
        center.y = focusTarget.position.y;

        const int segments = 48;
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * Mathf.PI * 2f / segments;
            float a1 = (i + 1) * Mathf.PI * 2f / segments;
            Gizmos.DrawLine(center + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * triggerRadius,
                            center + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * triggerRadius);
        }
    }
}
