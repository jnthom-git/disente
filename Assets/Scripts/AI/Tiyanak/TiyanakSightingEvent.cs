using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// TIYANAK SIGHTING EVENT (Day 2, on the way to the well)
// PART 1 - Triggered by: Omar walking through the "HeardCrying" box.
//   A baby starts crying by the old house (looping 3D sound). The camera turns toward it and
//   Omar says "Huh? ano yung umiiyak?..." (heardDialogue).
// PART 2 - Triggered by: Omar stepping into the "SeeTiyanak" box after Part 1.
//   The camera stares at the trash pile -> the tiyanak pops out (sting) -> stares at Omar ->
//   crawls off into the trees (the crying follows it) and vanishes -> Omar reacts.
// Triggers: On Finished (the "stay on the muddy path" objective).
// Saved: which part was reached (ISaveState), so loading doesn't replay it.
public class TiyanakSightingEvent : MonoBehaviour, ISaveState
{
    [Header("Player")]
    public OmarController player;
    [Tooltip("UI hidden while the camera is taken over (e.g. joystick, action button).")]
    public GameObject[] hideDuringScene;

    [Header("Part 1: hears crying")]
    [Tooltip("Box Omar walks through. Invisible in-game.")]
    public Transform heardZone;
    public AudioClip cryingSound;
    [Range(0f, 1f)] public float cryingVolume = 1f;
    [Tooltip("Metres: full volume inside this distance, fading out to Max Distance.")]
    public float cryingMinDistance = 6f;
    public float cryingMaxDistance = 60f;
    public VoicedDialogue heardDialogue;
    [Tooltip("Field of view while Omar looks toward the sound.")]
    public float heardFov = 42f;

    [Header("Part 2: sees the tiyanak")]
    [Tooltip("Box Omar steps into. Invisible in-game.")]
    public Transform seeZone;
    [Tooltip("What Omar stares at before the tiyanak pops out (the trash pile).")]
    public Transform lookTarget;
    [Tooltip("Seconds Omar stares at the trash pile before it pops out.")]
    public float stareAtPile = 2f;
    public float pileFov = 34f;

    [Header("Tiyanak")]
    [Tooltip("The tiyanak in the scene (placed where it hides). Hidden until it pops out.")]
    public Transform tiyanak;
    public Animator tiyanakAnimator;
    [Tooltip("How far it rises out of the trash pile.")]
    public float popRise = 1.0f;
    public float popTime = 0.18f;
    [Tooltip("Seconds it stares at Omar.")]
    public float stareTime = 2f;
    public float stareFov = 26f;
    [Tooltip("Where it runs to (behind a tree). It vanishes there.")]
    public Transform runTo;
    public float runSpeed = 7f;
    [Tooltip("Playback speed of the crawl animation while running.")]
    public float crawlAnimSpeed = 1.6f;
    [Tooltip("Seconds the camera keeps staring where it vanished.")]
    public float vanishStare = 0.8f;
    public AudioClip popSting;
    [Range(0f, 1f)] public float stingVolume = 1f;

    [Header("Reaction")]
    public VoicedDialogue reactionDialogue;

    [Header("Camera")]
    public float trackSharpness = 5f;
    public float bobPitch = 0.7f;
    public float bobYaw = 0.45f;
    public float bobSpeed = 0.55f;
    public float returnTime = 0.8f;

    [Header("Events")]
    [Tooltip("Runs once Part 2 is over and the controls are back (the objective is hooked here).")]
    public UnityEvent onFinished;

    bool part1Started;
    bool part1Done;
    bool part2Started;
    AudioSource crying;
    Vector3 hidePos;
    bool[] hudWasShowing;

    Camera cam;
    Transform camT;
    float yaw;
    float pitch;
    float startFov;
    float bobTime;

    void Awake()
    {
        HideZoneCube(heardZone);
        HideZoneCube(seeZone);

        if (tiyanak != null)
        {
            hidePos = tiyanak.position;
            tiyanak.gameObject.SetActive(false);
        }
        if (tiyanakAnimator != null)
        {
            tiyanakAnimator.applyRootMotion = false;
            tiyanakAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
    }

    // The trigger boxes are only areas: hide their cubes
    static void HideZoneCube(Transform zone)
    {
        if (zone == null) return;
        Renderer r = zone.GetComponent<Renderer>();
        if (r != null) r.enabled = false;
        Collider c = zone.GetComponent<Collider>();
        if (c != null) c.enabled = false;
    }

    void Update()
    {
        if (player == null || !player.enabled) return;

        Vector3 pos = player.transform.position;
        if (!part1Started && heardZone != null && IsInside(heardZone, pos)) StartCoroutine(Part1());
        else if (part1Done && !part2Started && seeZone != null && IsInside(seeZone, pos)) StartCoroutine(Part2());
    }

    static bool IsInside(Transform zone, Vector3 point)
    {
        Vector3 local = zone.InverseTransformPoint(point);
        return Mathf.Abs(local.x) <= 0.5f && Mathf.Abs(local.z) <= 0.5f;
    }

    // ---------- Part 1: hears the crying ----------

    IEnumerator Part1()
    {
        part1Started = true;
        StartCrying();
        player.enabled = false;
        HideHud();
        StartCamera();

        Vector3 soundSpot;
        if (lookTarget != null) soundSpot = CenterOf(lookTarget);
        else if (tiyanak != null) soundSpot = hidePos;
        else soundSpot = player.transform.position;

        // Let the crying register for a moment
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            Sway(1f);
            yield return null;
        }

        // Turn toward it while Omar talks
        if (heardDialogue != null) heardDialogue.Play();
        yield return null;
        float minimumTurnTime = 1.4f;
        while ((heardDialogue != null && heardDialogue.IsRunning) || minimumTurnTime > 0f)
        {
            minimumTurnTime -= Time.deltaTime;
            Track(soundSpot, heardFov, trackSharpness * 0.5f);
            yield return null;
        }

        yield return HandCameraBack(soundSpot);
        player.enabled = true;
        ShowHud();
        part1Done = true;
    }

    // ---------- Part 2: sees the tiyanak ----------

    IEnumerator Part2()
    {
        part2Started = true;
        player.enabled = false;
        HideHud();
        StartCamera();

        // 1. Staring at the trash pile...
        Vector3 lookPoint = lookTarget != null ? CenterOf(lookTarget) : hidePos;
        for (float t = 0f; t < stareAtPile; t += Time.deltaTime)
        {
            Track(lookPoint, pileFov, trackSharpness * 0.7f);
            yield return null;
        }

        if (tiyanak != null)
        {
            yield return PopOut();
            yield return StareAtOmar();
            if (runTo != null) yield return RunToTrees();

            // Gone
            Vector3 lastSeen = HeadOfTiyanak();
            tiyanak.gameObject.SetActive(false);
            StopCrying();
            for (float t = 0f; t < vanishStare; t += Time.deltaTime)
            {
                Track(lastSeen, pileFov);
                yield return null;
            }
            lookPoint = lastSeen;
        }

        // 5. Omar's reaction
        StopCrying(); // in case there was no tiyanak to take the crying with it
        if (reactionDialogue != null) reactionDialogue.Play();
        yield return null;
        while (reactionDialogue != null && reactionDialogue.IsRunning)
        {
            Track(lookPoint, pileFov, trackSharpness * 0.5f);
            yield return null;
        }

        yield return HandCameraBack(lookPoint);
        player.enabled = true;
        ShowHud();
        if (onFinished != null) onFinished.Invoke();
    }

    // 2. It pops up out of the pile (still crying)
    IEnumerator PopOut()
    {
        PlaySting(popSting);
        tiyanak.position = hidePos;
        FaceCamera(1000f);
        tiyanak.gameObject.SetActive(true);
        PlayAnim("Screech", 1f);

        Vector3 top = hidePos + Vector3.up * popRise;
        for (float t = 0f; t < popTime; t += Time.deltaTime)
        {
            float k = t / popTime;
            float easeOut = 1f - (1f - k) * (1f - k); // fast then slowing down
            tiyanak.position = Vector3.Lerp(hidePos, top, easeOut);
            Track(HeadOfTiyanak(), stareFov, trackSharpness * 2f);
            yield return null;
        }
        tiyanak.position = top;
    }

    // 3. It stares at Omar
    IEnumerator StareAtOmar()
    {
        for (float t = 0f; t < stareTime; t += Time.deltaTime)
        {
            FaceCamera(12f);
            Track(HeadOfTiyanak(), stareFov, trackSharpness * 1.5f);
            yield return null;
        }
    }

    // 4. It crawls off into the trees; the crying goes with it
    IEnumerator RunToTrees()
    {
        PlayAnim("Crawl", crawlAnimSpeed);
        Vector3 target = Ground(runTo.position);
        while (FlatDistance(tiyanak.position, target) > 0.1f)
        {
            Vector3 current = tiyanak.position;
            Vector3 next = Vector3.MoveTowards(Flat(current), Flat(target), runSpeed * Time.deltaTime);
            TurnTiyanak(next - Flat(current), 15f);

            // Drops off the pile, then hugs the ground
            next.y = Mathf.MoveTowards(current.y, Ground(next).y, 9f * Time.deltaTime);
            tiyanak.position = next;

            if (crying != null) crying.transform.position = HeadOfTiyanak();
            Track(HeadOfTiyanak(), Mathf.Lerp(stareFov, pileFov, 0.5f), trackSharpness * 1.8f);
            yield return null;
        }
    }

    // ---------- Save / load (ISaveState) ----------

    // "0" = nothing yet, "1" = heard the crying, "2" = saw the tiyanak
    public string CaptureState()
    {
        if (part2Started) return "2";
        if (part1Done) return "1";
        return "0";
    }

    public void RestoreState(string state)
    {
        if (state == "1")
        {
            part1Started = true;
            part1Done = true;
            StartCrying(); // it's still crying by the old house
        }
        else if (state == "2")
        {
            part1Started = true;
            part1Done = true;
            part2Started = true;
            if (tiyanak != null) tiyanak.gameObject.SetActive(false);
        }
    }

    // ---------- Sounds ----------

    // Looping 3D crying at the old house
    void StartCrying()
    {
        if (cryingSound == null) return;
        var go = new GameObject("Tiyanak Crying");
        go.transform.position = lookTarget != null ? CenterOf(lookTarget) : hidePos;
        crying = go.AddComponent<AudioSource>();
        crying.clip = cryingSound;
        crying.loop = true;
        crying.volume = cryingVolume;
        crying.spatialBlend = 1f;
        crying.rolloffMode = AudioRolloffMode.Linear;
        crying.minDistance = cryingMinDistance;
        crying.maxDistance = cryingMaxDistance;
        crying.dopplerLevel = 0f;
        crying.Play();
    }

    void StopCrying()
    {
        if (crying == null) return;
        crying.Stop();
        Destroy(crying.gameObject);
        crying = null;
    }

    void PlaySting(AudioClip clip)
    {
        if (clip == null) return;
        var go = new GameObject("Tiyanak Sting");
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = stingVolume;
        src.spatialBlend = 0f;
        src.Play();
        Destroy(go, clip.length + 0.1f);
    }

    // ---------- HUD ----------

    // Hides the HUD and remembers what was showing
    void HideHud()
    {
        if (hideDuringScene == null) return;
        hudWasShowing = new bool[hideDuringScene.Length];
        for (int i = 0; i < hideDuringScene.Length; i++)
        {
            GameObject go = hideDuringScene[i];
            if (go == null) continue;
            hudWasShowing[i] = go.activeSelf;
            go.SetActive(false);
        }
    }

    // Brings back only what was showing before
    void ShowHud()
    {
        if (hideDuringScene == null || hudWasShowing == null) return;
        for (int i = 0; i < hideDuringScene.Length; i++)
        {
            GameObject go = hideDuringScene[i];
            if (go != null && hudWasShowing[i]) StartCoroutine(UIFade.In(go));
        }
    }

    // ---------- The tiyanak ----------

    void PlayAnim(string state, float speed)
    {
        if (tiyanakAnimator == null || !tiyanakAnimator.isActiveAndEnabled || tiyanakAnimator.runtimeAnimatorController == null) return;
        tiyanakAnimator.speed = speed;
        tiyanakAnimator.Play(state, 0, 0f);
    }

    void FaceCamera(float sharpness)
    {
        if (camT == null) return;
        TurnTiyanak(camT.position - tiyanak.position, sharpness);
    }

    void TurnTiyanak(Vector3 direction, float sharpness)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        tiyanak.rotation = Quaternion.Slerp(tiyanak.rotation, Quaternion.LookRotation(direction), 1f - Mathf.Exp(-sharpness * Time.deltaTime));
    }

    Vector3 HeadOfTiyanak()
    {
        Renderer r = tiyanak.GetComponentInChildren<Renderer>();
        if (r == null) return tiyanak.position + Vector3.up * 0.6f;
        return r.bounds.center + Vector3.up * r.bounds.extents.y * 0.4f;
    }

    // ---------- Small helpers ----------

    static Vector3 CenterOf(Transform t)
    {
        Renderer r = t.GetComponentInChildren<Renderer>();
        return r != null ? r.bounds.center : t.position;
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
        Sway(swayAmount);
    }

    // Applies the current angles plus the breathing-like sway
    void Sway(float amount)
    {
        bobTime += Time.deltaTime;
        float wave = bobTime * bobSpeed * Mathf.PI * 2f;
        float swayUp = Mathf.Sin(wave) * bobPitch * amount;
        float swaySide = Mathf.Sin(wave * 0.5f) * bobYaw * amount;
        player.transform.rotation = Quaternion.Euler(0f, yaw + swaySide, 0f);
        camT.localRotation = Quaternion.Euler(pitch + swayUp, 0f, 0f);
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

    // Scene view: where the tiyanak runs to
    void OnDrawGizmos()
    {
        if (runTo == null) return;
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.9f);
        Gizmos.DrawWireSphere(runTo.position, 0.5f);
        if (tiyanak != null) Gizmos.DrawLine(tiyanak.position, runTo.position);
    }
}
