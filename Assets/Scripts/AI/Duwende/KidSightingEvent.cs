using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// KID SIGHTING EVENT (Day 1, Events/KidSightingEvent)
// PART 1 - Triggered by: Omar walking into the trigger box.
//   Controls lock, the camera follows Duwende 02 as it runs across the road to a tree and vanishes,
//   then pans to Duwende 01 in the bucket (it laughs). KidSeenDialogue plays over this.
// PART 2 - Triggered by: Omar walking a few steps toward the bucket after Part 1.
//   Omar can still walk slowly, but the camera stays on the bucket while Duwende 01 drops into it
//   and KidVanishedDialogue plays. "Hide During Part 2" (the ||| button) is hidden meanwhile.
// Triggers: On Finished after Part 2 (the next story step).
public class KidSightingEvent : MonoBehaviour
{
    [Header("Player")]
    public OmarController player;
    [Tooltip("UI hidden during Part 1 (e.g. the joystick).")]
    public GameObject[] hideDuringPart1;
    [Tooltip("UI hidden while the kid ducks into the bucket (e.g. the options button), so only the joystick is left.")]
    public GameObject[] hideDuringPart2;

    [Header("Part 1 trigger")]
    [Tooltip("Box the player walks into. Invisible in-game.")]
    public Transform triggerZone;

    [Header("Duwende 02 (runs to the tree)")]
    public Transform duwende2;
    public Animator duwende2Animator;
    [Tooltip("Spot behind the tree it runs to.")]
    public Transform hideSpot;
    [Tooltip("Spot beside the tree it peeks out from.")]
    public Transform peekSpot;
    public float runSpeed = 6f;
    [Tooltip("Playback speed of the scurry animation while running.")]
    public float scurryAnimSpeed = 1f;
    [Tooltip("Off: vanishes the moment it reaches the tree. On: sneaks out and peeks first.")]
    public bool peekBeforeVanishing = false;
    [Tooltip("Seconds the camera keeps staring at the tree after it vanishes.")]
    public float vanishStare = 0.8f;
    [Tooltip("Seconds to sneak from behind the tree to the peek spot.")]
    public float sneakTime = 0.6f;
    [Tooltip("Seconds it stares before vanishing.")]
    public float peekHold = 2f;

    [Header("Duwende 01 (in the bucket)")]
    public Transform duwende1;
    public Animator duwende1Animator;
    [Tooltip("How far it drops down into the bucket.")]
    public float sinkDepth = 1.6f;
    [Tooltip("Seconds the drop takes.")]
    public float sinkTime = 0.35f;

    [Header("Dialogue")]
    public VoicedDialogue kidSeenDialogue;
    public VoicedDialogue kidVanishedDialogue;

    [Header("Laughs")]
    public AudioClip duwende1Laugh;
    public AudioClip duwende2Laugh;
    [Range(0f, 1f)] public float laughVolume = 1f;
    [Tooltip("0 = same loudness everywhere, 1 = fully 3D.")]
    [Range(0f, 1f)] public float laughSpatial = 0.6f;
    [Tooltip("Seconds of Duwende 01's laugh before Omar says \"Lapitan ko nga.\"")]
    public float laughBeforeLine = 1.3f;
    [Tooltip("Duwende 01 also giggles as it ducks into the bucket.")]
    public bool duwende1LaughsWhenHiding = true;

    [Header("Suspense stings")]
    [Tooltip("Plays as Duwende 02 runs across the road.")]
    public AudioClip duwende2Sting;
    [Tooltip("Plays just before Duwende 01 ducks into the bucket.")]
    public AudioClip duwende1Sting;
    [Range(0f, 1f)] public float stingVolume = 1f;
    [Tooltip("Seconds into the Duwende 01 sting where its hit lands; the drop is timed to it.")]
    public float duwende1StingHit = 0.8f;

    [Header("Part 2 trigger")]
    [Tooltip("Metres Omar must walk toward the bucket.")]
    public float approachDistance = 4.5f;
    [Tooltip("Walking speed while the camera is locked on the bucket.")]
    [Range(0.1f, 1f)] public float slowWalk = 0.35f;

    [Header("Camera")]
    public float followFov = 34f;
    [Tooltip("Zoom when the camera pans to the bucket in Part 1.")]
    public float bucketFov = 24f;
    [Tooltip("Zoom while Duwende 01 drops into the bucket.")]
    public float sinkFov = 20f;
    [Tooltip("How quickly the camera follows its target. Higher = snappier.")]
    public float trackSharpness = 5f;
    public float bobPitch = 0.7f;
    public float bobYaw = 0.45f;
    public float bobSpeed = 0.55f;
    public float returnTime = 0.8f;

    [Header("Events")]
    [Tooltip("Runs after Part 2, when the controls are fully back.")]
    public UnityEvent onFinished;

    bool part1Started;
    bool part1Done;
    bool part2Started;
    float distanceAtPart1End;

    Camera cam;
    Transform camT;
    float yaw;
    float pitch;
    float startFov;
    float bobTime;

    void Awake()
    {
        // The cube is only a marker for the trigger area
        if (triggerZone != null)
        {
            Renderer r = triggerZone.GetComponent<Renderer>();
            if (r != null) r.enabled = false;
            Collider c = triggerZone.GetComponent<Collider>();
            if (c != null) c.enabled = false;
        }
        if (duwende1Animator != null) duwende1Animator.applyRootMotion = false;
        if (duwende2Animator != null) duwende2Animator.applyRootMotion = false;
    }

    void Update()
    {
        if (player == null || !player.enabled) return;

        // Part 1: Omar enters the box
        if (!part1Started && triggerZone != null && InsideZone(player.transform.position))
        {
            StartCoroutine(Part1());
        }
        // Part 2: Omar walked far enough toward the bucket
        else if (part1Done && !part2Started && !player.lookLocked && duwende1 != null)
        {
            float walkedCloser = distanceAtPart1End - FlatDistance(player.transform.position, duwende1.position);
            if (walkedCloser >= approachDistance) StartCoroutine(Part2());
        }
    }

    bool InsideZone(Vector3 point)
    {
        Vector3 local = triggerZone.InverseTransformPoint(point);
        return Mathf.Abs(local.x) <= 0.5f && Mathf.Abs(local.z) <= 0.5f;
    }

    // ---------- Part 1 ----------

    IEnumerator Part1()
    {
        part1Started = true;
        player.enabled = false;
        UIFade.HideAll(hideDuringPart1);
        StartCamera();

        if (kidSeenDialogue != null) kidSeenDialogue.Play();

        yield return Duwende2RunsToTree();
        yield return PanToBucketAndLaugh();

        Vector3 bucketTarget = HeadOf(duwende1);
        yield return HandCameraBack(bucketTarget);
        player.enabled = true;
        UIFade.ShowAll(this, hideDuringPart1);

        distanceAtPart1End = FlatDistance(player.transform.position, duwende1.position);
        part1Done = true;
    }

    IEnumerator Duwende2RunsToTree()
    {
        PlayAnim(duwende2Animator, "Scurry");

        // Give the camera a split second to find it first
        for (float wait = 0.25f; wait > 0f; wait -= Time.deltaTime)
        {
            Track(HeadOf(duwende2), followFov);
            yield return null;
        }

        // Run across the road (camera whips to follow)
        Vector3 target = Ground(hideSpot.position);
        SetAnimSpeed(duwende2Animator, scurryAnimSpeed);
        PlayLaugh(duwende2Laugh, duwende2);
        PlaySting(duwende2Sting);
        while (FlatDistance(duwende2.position, target) > 0.05f)
        {
            Vector3 next = Vector3.MoveTowards(Flat(duwende2.position), Flat(target), runSpeed * Time.deltaTime);
            TurnToward(duwende2, next - Flat(duwende2.position), 20f);
            duwende2.position = Ground(next);
            Track(HeadOf(duwende2), followFov, trackSharpness * 1.8f);
            yield return null;
        }

        // Optional: sneak out and stare at Omar first
        if (peekBeforeVanishing && peekSpot != null)
        {
            Vector3 from = duwende2.position;
            Vector3 to = Ground(peekSpot.position);
            SetAnimSpeed(duwende2Animator, 0.5f);
            for (float t = 0f; t < sneakTime; t += Time.deltaTime)
            {
                duwende2.position = Ground(Vector3.Lerp(from, to, t / sneakTime));
                TurnToward(duwende2, camT.position - duwende2.position, 10f);
                Track(HeadOf(duwende2), followFov);
                yield return null;
            }
            SetAnimSpeed(duwende2Animator, 1f);
            PlayAnim(duwende2Animator, "Peek");
            for (float t = 0f; t < peekHold; t += Time.deltaTime)
            {
                TurnToward(duwende2, camT.position - duwende2.position, 10f);
                Track(HeadOf(duwende2), followFov);
                yield return null;
            }
        }

        // Gone in an instant; keep staring at the tree a moment
        Vector3 lastSeen = HeadOf(duwende2);
        duwende2.gameObject.SetActive(false);
        SetAnimSpeed(duwende2Animator, 1f);
        for (float t = 0f; t < vanishStare; t += Time.deltaTime)
        {
            Track(lastSeen, followFov);
            yield return null;
        }
    }

    // Camera pans to Duwende 01 in the bucket; it laughs; then Omar says "Lapitan ko nga."
    IEnumerator PanToBucketAndLaugh()
    {
        bool lineResumed = false;
        bool laughed = false;
        float laughTimer = 0f;
        Vector3 bucketTarget = HeadOf(duwende1);

        while ((kidSeenDialogue != null && kidSeenDialogue.IsRunning) || !lineResumed)
        {
            Track(bucketTarget, bucketFov, trackSharpness * 0.6f);

            // Laugh once the camera is pointing at it
            if (!laughed && AimError(bucketTarget) < 3f)
            {
                laughed = true;
                PlayLaugh(duwende1Laugh, duwende1);
                StartCoroutine(PlayThenIdle(duwende1Animator, "Laugh", 1.5f));
            }

            // After the laugh, let the dialogue go on to Omar's line
            if (laughed && !lineResumed)
            {
                laughTimer += Time.deltaTime;
                float waitTime = duwende1Laugh != null ? laughBeforeLine : 0f;
                if (laughTimer >= waitTime)
                {
                    lineResumed = true;
                    if (kidSeenDialogue != null) kidSeenDialogue.Resume();
                }
            }

            if (kidSeenDialogue == null && lineResumed) break;
            yield return null;
        }
    }

    // ---------- Part 2 ----------

    IEnumerator Part2()
    {
        part2Started = true;

        // Omar can still walk (slowly), but the camera belongs to the cutscene
        player.speedMultiplier = slowWalk;
        player.lookLocked = true;
        StartCamera();
        UIFade.HideAll(hideDuringPart2); // only the joystick stays

        // The sting builds while the camera locks on; the drop lands on its hit
        Vector3 bucketTarget = HeadOf(duwende1);
        PlaySting(duwende1Sting);
        float lead = duwende1Sting != null ? Mathf.Max(0.6f, duwende1StingHit) : 0.6f;
        for (float t = 0f; t < lead; t += Time.deltaTime)
        {
            Track(bucketTarget, sinkFov);
            yield return null;
        }

        // Duwende 01 ducks down into the bucket, fast
        if (kidVanishedDialogue != null) kidVanishedDialogue.Play();
        PlayAnim(duwende1Animator, "Scurry");
        SetAnimSpeed(duwende1Animator, 2f);
        if (duwende1LaughsWhenHiding) PlayLaugh(duwende1Laugh, duwende1);

        Vector3 start = duwende1.position;
        Vector3 end = start + Vector3.down * sinkDepth;
        for (float t = 0f; t < sinkTime; t += Time.deltaTime)
        {
            float k = t / sinkTime;
            duwende1.position = Vector3.Lerp(start, end, k * k); // speeds up as it drops
            Track(bucketTarget, sinkFov);
            yield return null;
        }
        duwende1.gameObject.SetActive(false);

        // Keep looking at the bucket until Omar finishes talking
        yield return null;
        while (kidVanishedDialogue != null && kidVanishedDialogue.IsRunning)
        {
            Track(bucketTarget, sinkFov);
            yield return null;
        }

        yield return HandCameraBack(bucketTarget);
        player.speedMultiplier = 1f;
        player.lookLocked = false;
        UIFade.ShowAll(this, hideDuringPart2);
        if (onFinished != null) onFinished.Invoke();
    }

    // ---------- Camera ----------

    void StartCamera()
    {
        camT = player.cameraTransform;
        cam = camT.GetComponent<Camera>();
        startFov = cam.fieldOfView;
        yaw = player.transform.eulerAngles.y;
        pitch = camT.localEulerAngles.x;
        if (pitch > 180f) pitch -= 360f;
        bobTime = 0f;
    }

    // Smoothly turns and zooms toward a point, with a gentle handheld sway
    void Track(Vector3 point, float fov, float sharpness = -1f, float swayAmount = 1f)
    {
        if (sharpness < 0f) sharpness = trackSharpness;
        float k = 1f - Mathf.Exp(-sharpness * Time.deltaTime);

        Vector3 dir = point - camT.position;
        float wantYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        float wantPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg, player.minPitch, player.maxPitch);
        yaw = Mathf.LerpAngle(yaw, wantYaw, k);
        pitch = Mathf.Lerp(pitch, wantPitch, k);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, k);

        bobTime += Time.deltaTime;
        float wave = bobTime * bobSpeed * Mathf.PI * 2f;
        player.transform.rotation = Quaternion.Euler(0f, yaw + Mathf.Sin(wave * 0.5f) * bobYaw * swayAmount, 0f);
        camT.localRotation = Quaternion.Euler(pitch + Mathf.Sin(wave) * bobPitch * swayAmount, 0f, 0f);
    }

    // Zooms back out and gives the view back without a snap
    IEnumerator HandCameraBack(Vector3 lookPoint)
    {
        float fromFov = cam.fieldOfView;
        for (float t = 0f; t < returnTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / returnTime);
            Track(lookPoint, Mathf.Lerp(fromFov, startFov, k), trackSharpness, 1f - k);
            cam.fieldOfView = Mathf.Lerp(fromFov, startFov, k);
            yield return null;
        }
        cam.fieldOfView = startFov;
        player.SetLookAngles(yaw, pitch);
    }

    // How many degrees the camera is off from looking at a point
    float AimError(Vector3 point)
    {
        return Vector3.Angle(camT.forward, point - camT.position);
    }

    // ---------- Small helpers ----------

    static Vector3 HeadOf(Transform who)
    {
        Renderer r = who.GetComponentInChildren<Renderer>();
        if (r == null) return who.position + Vector3.up;
        return r.bounds.center + Vector3.up * r.bounds.extents.y * 0.5f;
    }

    static Vector3 Ground(Vector3 point)
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null) point.y = terrain.SampleHeight(point) + terrain.transform.position.y;
        return point;
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    static void TurnToward(Transform who, Vector3 direction, float sharpness)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        who.rotation = Quaternion.Slerp(who.rotation, Quaternion.LookRotation(direction), 1f - Mathf.Exp(-sharpness * Time.deltaTime));
    }

    static void PlayAnim(Animator anim, string state)
    {
        if (anim != null && anim.isActiveAndEnabled) anim.CrossFadeInFixedTime(state, 0.12f);
    }

    static void SetAnimSpeed(Animator anim, float speed)
    {
        if (anim != null) anim.speed = speed;
    }

    static IEnumerator PlayThenIdle(Animator anim, string state, float length)
    {
        PlayAnim(anim, state);
        yield return new WaitForSeconds(length);
        if (anim != null && anim.isActiveAndEnabled) PlayAnim(anim, "Idle");
    }

    // A laugh that follows the duwende. It's on its own object so it isn't cut off when the duwende vanishes.
    void PlayLaugh(AudioClip clip, Transform from)
    {
        if (clip == null || from == null) return;
        var go = new GameObject("Duwende Laugh");
        go.transform.position = HeadOf(from);
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = laughVolume;
        src.spatialBlend = laughSpatial;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 5f;
        src.maxDistance = 80f;
        src.playOnAwake = false;
        src.Play();
        StartCoroutine(FollowThenDestroy(go, from, clip.length));
    }

    // A suspense hit, heard the same everywhere
    void PlaySting(AudioClip clip)
    {
        if (clip == null) return;
        var go = new GameObject("Suspense Sting");
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = stingVolume;
        src.spatialBlend = 0f;
        src.playOnAwake = false;
        src.Play();
        Destroy(go, clip.length + 0.1f);
    }

    static IEnumerator FollowThenDestroy(GameObject soundObject, Transform follow, float length)
    {
        for (float t = 0f; t < length + 0.1f; t += Time.deltaTime)
        {
            if (soundObject == null) yield break;
            if (follow != null && follow.gameObject.activeInHierarchy) soundObject.transform.position = HeadOf(follow);
            yield return null;
        }
        if (soundObject != null) Destroy(soundObject);
    }

    // Scene view: the trigger box (red) and the hide/peek spots (yellow)
    void OnDrawGizmos()
    {
        if (triggerZone != null)
        {
            Gizmos.color = new Color(1f, 0.35f, 0.35f, 0.25f);
            Gizmos.matrix = triggerZone.localToWorldMatrix;
            Gizmos.DrawCube(Vector3.zero, Vector3.one);
            Gizmos.matrix = Matrix4x4.identity;
        }
        Gizmos.color = Color.yellow;
        if (hideSpot != null) Gizmos.DrawWireSphere(hideSpot.position + Vector3.up * 0.5f, 0.4f);
        if (peekSpot != null) Gizmos.DrawWireSphere(peekSpot.position + Vector3.up * 0.5f, 0.4f);
    }
}
