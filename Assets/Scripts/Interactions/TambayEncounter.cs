using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// TAMBAY ENCOUNTER (Day 1, at the sari-sari store)
// Triggered by: Omar walking into the trigger box in front of the store.
// Does: Omar faces the store and calls out "Tao po!..." -> mid-shout the Tambay pops up on his
//       right (jumpscare sound, camera whips to him and shakes) -> the rest of the talk plays.
// Triggers: On Finished (the Tambay walks to his seat, the biscuit is handed over during the talk).
public class TambayEncounter : MonoBehaviour
{
    [Header("Player")]
    public OmarController player;
    public GameObject[] hideDuringScene;

    [Header("Trigger")]
    [Tooltip("Box the player walks into. Invisible in-game.")]
    public Transform triggerZone;

    [Header("Store")]
    [Tooltip("What Omar looks at while calling out (the store front).")]
    public Transform callTarget;

    [Header("Tambay")]
    public Transform tambay;
    public Animator tambayAnimator;
    [Tooltip("How far to Omar's right the Tambay appears.")]
    public float popRight = 1.6f;
    [Tooltip("How far in front of Omar the Tambay appears.")]
    public float popForward = 0.5f;

    [Header("Conversation")]
    public Conversation conversation;

    [Header("Jumpscare")]
    public AudioClip jumpscareSound;
    [Range(0f, 1f)] public float jumpscareVolume = 1f;
    [Tooltip("Seconds the camera takes to whip to the Tambay.")]
    public float whipTime = 0.18f;
    [Tooltip("Degrees of camera shake right after the scare.")]
    public float shake = 2.2f;
    public float shakeTime = 0.6f;

    [Header("Camera")]
    public float callFov = 46f;
    [Tooltip("Zoom punch at the moment of the scare (lower = closer).")]
    public float scareFov = 32f;
    public float talkFov = 40f;
    public float trackSharpness = 5f;
    public float bobPitch = 0.6f;
    public float bobYaw = 0.4f;
    public float bobSpeed = 0.5f;
    public float returnTime = 0.8f;

    [Header("Events")]
    public UnityEvent onFinished;

    bool started;
    Transform camT;
    Camera cam;
    float yaw;
    float pitch;
    float startFov;
    float bobTime;

    void Awake()
    {
        // The trigger box is only an area, hide its cube
        if (triggerZone != null)
        {
            Renderer r = triggerZone.GetComponent<Renderer>();
            if (r != null) r.enabled = false;
            Collider c = triggerZone.GetComponent<Collider>();
            if (c != null) c.enabled = false;
        }
        if (tambay != null) tambay.gameObject.SetActive(false); // nobody's there... yet
        if (tambayAnimator != null) tambayAnimator.applyRootMotion = false;
    }

    void Update()
    {
        if (started || player == null || !player.enabled || triggerZone == null) return;

        // Is Omar inside the box?
        Vector3 local = triggerZone.InverseTransformPoint(player.transform.position);
        if (Mathf.Abs(local.x) <= 0.5f && Mathf.Abs(local.z) <= 0.5f) StartCoroutine(Run());
    }

    public void Begin()
    {
        if (!started) StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        started = true;
        player.enabled = false;
        UIFade.HideAll(hideDuringScene);
        camT = player.cameraTransform;
        cam = camT.GetComponent<Camera>();
        startFov = cam.fieldOfView;
        yaw = player.transform.eulerAngles.y;
        pitch = camT.localEulerAngles.x;
        if (pitch > 180f) pitch -= 360f;

        // 1. Omar faces the store and calls out
        Vector3 storePoint = callTarget != null ? callTarget.position : camT.position + player.transform.forward * 5f;
        storePoint.y = camT.position.y;
        if (conversation != null) conversation.Play();

        // Stay on the store until the shout gets cut off (the next line waits for the scare)
        float safety = 0f;
        while (conversation != null && conversation.IsRunning && !conversation.IsWaiting && safety < 20f)
        {
            safety += Time.deltaTime;
            Track(storePoint, callFov, trackSharpness, 1f, Vector2.zero);
            yield return null;
        }

        // 2. The scare
        PopUpTambay();
        PlayJumpscareSound();

        Vector3 face = CutsceneCamera.HeadOf(tambay);
        cam.fieldOfView = scareFov; // zoom punch
        float whipSharpness = 4.6f / Mathf.Max(0.02f, whipTime);
        for (float t = 0f; t < shakeTime; t += Time.deltaTime)
        {
            float strength = shake * (1f - t / shakeTime);
            Vector2 jolt = new Vector2(Random.Range(-strength, strength), Random.Range(-strength, strength));
            float sharpness = t < whipTime * 2f ? whipSharpness : trackSharpness * 2f;
            Track(face, talkFov, sharpness, 0f, jolt);
            yield return null;
        }

        // 3. Omar's reaction, then the rest of the conversation
        if (conversation != null) conversation.Resume();
        yield return null;
        while (conversation != null && conversation.IsRunning)
        {
            Track(CutsceneCamera.HeadOf(tambay), talkFov, trackSharpness, 1f, Vector2.zero);
            yield return null;
        }

        // 4. Zoom back out and give control back
        float fromFov = cam.fieldOfView;
        Vector3 lastLook = CutsceneCamera.HeadOf(tambay);
        for (float t = 0f; t < returnTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / returnTime);
            Track(lastLook, Mathf.Lerp(fromFov, startFov, k), trackSharpness, 1f - k, Vector2.zero);
            cam.fieldOfView = Mathf.Lerp(fromFov, startFov, k);
            yield return null;
        }
        cam.fieldOfView = startFov;
        player.SetLookAngles(yaw, pitch);
        player.enabled = true;
        UIFade.ShowAll(this, hideDuringScene);
        if (onFinished != null) onFinished.Invoke();
    }

    // The Tambay appears on Omar's right, facing him
    void PopUpTambay()
    {
        Vector3 right = player.transform.right;
        right.y = 0f;
        right.Normalize();
        Vector3 forward = player.transform.forward;
        forward.y = 0f;
        forward.Normalize();

        Vector3 pos = Ground(player.transform.position + right * popRight + forward * popForward);
        tambay.position = pos;

        Vector3 toOmar = player.transform.position - pos;
        toOmar.y = 0f;
        tambay.rotation = Quaternion.LookRotation(toOmar);
        tambay.gameObject.SetActive(true);
    }

    void PlayJumpscareSound()
    {
        if (jumpscareSound == null) return;
        var go = new GameObject("Jumpscare");
        var src = go.AddComponent<AudioSource>();
        src.clip = jumpscareSound;
        src.volume = jumpscareVolume;
        src.spatialBlend = 0f;
        src.Play();
        Destroy(go, jumpscareSound.length + 0.1f);
    }

    // Turns the camera toward a point, with a small handheld sway ("swayAmount") and a shake ("jolt")
    void Track(Vector3 point, float fov, float sharpness, float swayAmount, Vector2 jolt)
    {
        float k = 1f - Mathf.Exp(-sharpness * Time.deltaTime);
        Vector3 dir = point - camT.position;
        float wantYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        float wantPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg, player.minPitch, player.maxPitch);
        yaw = Mathf.LerpAngle(yaw, wantYaw, k);
        pitch = Mathf.Lerp(pitch, wantPitch, k);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, k);

        bobTime += Time.deltaTime;
        float wave = bobTime * bobSpeed * Mathf.PI * 2f;
        float swaySide = Mathf.Sin(wave * 0.5f) * bobYaw * swayAmount;
        float swayUp = Mathf.Sin(wave) * bobPitch * swayAmount;

        player.transform.rotation = Quaternion.Euler(0f, yaw + swaySide + jolt.x, 0f);
        camT.localRotation = Quaternion.Euler(pitch + swayUp + jolt.y, 0f, 0f);
    }

    // Finds the ground under a point (ignores roofs above Omar's head)
    Vector3 Ground(Vector3 point)
    {
        float highest = float.NegativeInfinity;
        foreach (var hit in Physics.RaycastAll(point + Vector3.up * 0.5f, Vector3.down, 10f))
        {
            if (hit.transform.IsChildOf(player.transform)) continue;
            if (tambay != null && hit.transform.IsChildOf(tambay)) continue;
            if (hit.point.y > highest) highest = hit.point.y;
        }

        if (float.IsNegativeInfinity(highest))
        {
            Terrain terrain = Terrain.activeTerrain;
            highest = terrain != null ? terrain.SampleHeight(point) + terrain.transform.position.y : point.y;
        }
        point.y = highest;
        return point;
    }

    // Orange box in the Scene view showing the trigger area
    void OnDrawGizmos()
    {
        if (triggerZone == null) return;
        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.2f);
        Gizmos.matrix = triggerZone.localToWorldMatrix;
        Gizmos.DrawCube(Vector3.zero, Vector3.one);
    }
}
