using UnityEngine;

// VIRTUAL JOYSTICK (OmarMobileUI/JoystickZone)
// Triggered by: OmarController, which calls Begin / Drag / End when a finger touches the left side.
// Does: moves the joystick under the finger and works out the direction.
// Read by: OmarController reads Direction every frame to walk.
public class VirtualJoystick : MonoBehaviour
{
    public RectTransform background;
    public RectTransform handle;
    public float radius = 105f;
    [Range(0f, 0.5f)] public float deadZone = 0.1f;
    [Range(0f, 1f)] public float idleAlpha = 0.5f;

    // -1..1 on each axis; (0,0) when not touched
    public Vector2 Direction { get; private set; }

    CanvasGroup group;
    Vector2 restPosition;

    void Awake()
    {
        restPosition = background.anchoredPosition;
        group = background.GetComponent<CanvasGroup>();
        if (group == null) group = background.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.alpha = idleAlpha;
    }

    void OnDisable()
    {
        if (group != null) End();
    }

    // Finger went down: move the joystick to it
    public void Begin(Vector2 screenPos)
    {
        Vector2 local;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screenPos, null, out local))
            background.anchoredPosition = local;

        group.alpha = 1f;
        Drag(screenPos);
    }

    // Finger moved: move the handle and update Direction
    public void Drag(Vector2 screenPos)
    {
        Vector2 offset;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(background, screenPos, null, out offset);
        offset = Vector2.ClampMagnitude(offset, radius);
        handle.anchoredPosition = offset;

        Vector2 amount = offset / radius;
        float length = amount.magnitude;

        // Small movements near the middle count as nothing
        if (length < deadZone) Direction = Vector2.zero;
        else Direction = amount.normalized * ((length - deadZone) / (1f - deadZone));
    }

    // Finger lifted: put everything back
    public void End()
    {
        Direction = Vector2.zero;
        handle.anchoredPosition = Vector2.zero;
        background.anchoredPosition = restPosition;
        group.alpha = idleAlpha;
    }
}
