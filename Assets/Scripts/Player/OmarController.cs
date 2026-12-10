using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

// OMAR CONTROLLER (on Omar, the player)
// Triggered by: touches / mouse / WASD every frame (only while this component is enabled).
// Does: left half of the screen = joystick to walk, right half = swipe to look around.
//       Tapping the action button calls onInteract (DoorInteractor listens).
// Other scripts turn it off during cutscenes (enabled = false), slow it down (speedMultiplier)
// or lock the camera (lookLocked), and call SetLookAngles() after moving the camera themselves.
[RequireComponent(typeof(CharacterController))]
public class OmarController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 4f;
    public float gravity = -25f;

    [Header("Look")]
    public Transform cameraTransform;
    [Tooltip("Degrees turned when dragging one full screen height.")]
    public float lookSensitivity = 130f;
    public float minPitch = -80f;
    public float maxPitch = 80f;

    [Header("Mobile UI")]
    public VirtualJoystick joystick;

    // The action button (set by DoorInteractor). Tapping it calls onInteract.
    [HideInInspector] public RectTransform interactButton;
    public event System.Action onInteract;

    // Changed by cutscenes: walk slower, or let the cutscene control the camera
    [HideInInspector] public float speedMultiplier = 1f;
    [HideInInspector] public bool lookLocked;

    // UI buttons (like |||) where a touch should not move or turn Omar
    public static readonly List<RectTransform> TouchBlockers = new List<RectTransform>();

    const int NoFinger = int.MinValue;

    CharacterController controller;
    float verticalSpeed;
    float pitch;

    int joystickFinger = NoFinger;
    int lookFinger = NoFinger;
    bool joystickFingerSeen;
    bool lookFingerSeen;
    Vector2 lookDelta;

    void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (cameraTransform == null)
        {
            Camera cam = GetComponentInChildren<Camera>();
            if (cam != null) cameraTransform = cam.transform;
        }

        if (cameraTransform != null)
        {
            pitch = cameraTransform.localEulerAngles.x;
            if (pitch > 180f) pitch -= 360f;
        }
    }

    void Update()
    {
        if (Time.timeScale == 0f) return; // game paused (options open)

        ReadFingers();
        Look();
        Move();
    }

    // ---------- Input ----------

    void ReadFingers()
    {
        joystickFingerSeen = false;
        lookFingerSeen = false;
        bool anyTouch = false;

        // Phone: every finger on the screen
        Touchscreen screen = Touchscreen.current;
        if (screen != null)
        {
            foreach (var touch in screen.touches)
            {
                TouchPhase phase = touch.phase.ReadValue();
                if (phase == TouchPhase.None) continue;
                anyTouch = true;

                bool began = phase == TouchPhase.Began;
                bool ended = phase == TouchPhase.Ended || phase == TouchPhase.Canceled;
                HandleFinger(touch.touchId.ReadValue(), touch.position.ReadValue(), touch.delta.ReadValue(), began, ended);
            }
        }

        // PC: the mouse acts like one finger
        Mouse mouse = Mouse.current;
        if (!anyTouch && mouse != null)
        {
            bool began = mouse.leftButton.wasPressedThisFrame;
            bool ended = mouse.leftButton.wasReleasedThisFrame;
            if (mouse.leftButton.isPressed || ended)
                HandleFinger(-1, mouse.position.ReadValue(), mouse.delta.ReadValue(), began, ended);
        }

        // A finger disappeared without "ended": let go of it
        if (joystickFinger != NoFinger && !joystickFingerSeen)
        {
            if (joystick != null) joystick.End();
            joystickFinger = NoFinger;
        }
        if (lookFinger != NoFinger && !lookFingerSeen) lookFinger = NoFinger;
    }

    void HandleFinger(int id, Vector2 pos, Vector2 delta, bool began, bool ended)
    {
        if (began)
        {
            if (IsOverActionButton(pos))
            {
                // Tap on the action button: do the action, nothing else
                if (onInteract != null) onInteract();
            }
            else if (IsOverBlocker(pos))
            {
                // On a UI button (like |||): let the UI handle it
            }
            else if (pos.x < Screen.width * 0.5f)
            {
                // Left half: start the joystick
                if (joystickFinger == NoFinger && joystick != null)
                {
                    joystickFinger = id;
                    joystick.Begin(pos);
                }
            }
            else if (lookFinger == NoFinger)
            {
                // Right half: start looking around
                lookFinger = id;
            }
        }

        if (id == joystickFinger)
        {
            if (ended)
            {
                joystick.End();
                joystickFinger = NoFinger;
            }
            else
            {
                joystick.Drag(pos);
                joystickFingerSeen = true;
            }
        }
        else if (id == lookFinger)
        {
            if (ended)
            {
                lookFinger = NoFinger;
            }
            else
            {
                lookDelta += delta;
                lookFingerSeen = true;
            }
        }
    }

    static bool IsOverBlocker(Vector2 screenPos)
    {
        foreach (var rect in TouchBlockers)
        {
            if (rect == null || !rect.gameObject.activeInHierarchy) continue;
            if (RectTransformUtility.RectangleContainsScreenPoint(rect, screenPos, null)) return true;
        }
        return false;
    }

    bool IsOverActionButton(Vector2 screenPos)
    {
        if (interactButton == null || !interactButton.gameObject.activeInHierarchy) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(interactButton, screenPos, null);
    }

    // ---------- Looking and walking ----------

    void Look()
    {
        // Sensitivity from the options slider is applied here
        Vector2 turn = lookDelta * (lookSensitivity * CameraSensitivity.Value / Screen.height);
        lookDelta = Vector2.zero;

        if (lookLocked || cameraTransform == null) return;

        transform.Rotate(0f, turn.x, 0f, Space.Self); // left / right turns Omar
        pitch = Mathf.Clamp(pitch - turn.y, minPitch, maxPitch); // up / down tilts the camera
        cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void Move()
    {
        Vector2 input = joystick != null ? joystick.Direction : Vector2.zero;

        // WASD for testing on PC
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.dKey.isPressed) input.x += 1f;
            if (kb.aKey.isPressed) input.x -= 1f;
            if (kb.wKey.isPressed) input.y += 1f;
            if (kb.sKey.isPressed) input.y -= 1f;
        }
        input = Vector2.ClampMagnitude(input, 1f);

        Vector3 motion = (transform.right * input.x + transform.forward * input.y) * moveSpeed * speedMultiplier;

        // Gravity
        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += gravity * Time.deltaTime;
        motion.y = verticalSpeed;

        controller.Move(motion * Time.deltaTime);
    }

    // Called after a cutscene moved the camera, so the player continues from that view
    public void SetLookAngles(float yaw, float newPitch)
    {
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        pitch = Mathf.Clamp(newPitch, minPitch, maxPitch);
        if (cameraTransform != null) cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        lookDelta = Vector2.zero;
    }
}
