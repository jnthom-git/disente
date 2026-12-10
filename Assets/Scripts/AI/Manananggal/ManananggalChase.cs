using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// MANANANGGAL CHASE + CONFRONTATION (Day 3, Events/ManananggalChase)
// Triggered by: Omar stepping out of Lola's house after Lola's plan (Day3Progress.HeardPlan).
// RUN: 4 legs, each with a time limit (run time + 2 s): Lola's door -> payag 1 -> payag 2 -> payag 3 -> EndBox.
//      Under a payag roof in time = safe (the manananggal flies over), the next leg starts when he steps out.
//      Too slow = the manananggal mauls him -> black -> back at the last safe spot (Lola's door or the last payag).
// END (no controls): stepping on EndBox -> Omar walks to CharacterWalkEnd -> the manananggal on ManananggalStand
//      -> the Josefina conversation -> "PATAYIN ANG MANANANGGAL" button -> Omar walks to the lower body and puts
//      the salt + garlic on it -> halfway down, instant black screen -> 1 s later the Epilogue scene
//      (typewriter narration, then the Main Menu).
// Triggers: Day3Progress.PayagReached, Day3Progress.KilledManananggal, the objectives.
public class ManananggalChase : MonoBehaviour
{
    [Header("Player")]
    public OmarController player;
    public GameObject[] hideDuringScene;
    [Tooltip("Box covering the inside of Lola's house (stepping out of it starts the first leg).")]
    public Transform lolaHouseInside;
    [Tooltip("Where Omar respawns if he dies on the first leg (just outside Lola's front door).")]
    public Transform lolaDoorRespawn;

    [Header("Run")]
    [Tooltip("The 3 payag (waiting sheds) in order. Standing under one = safe.")]
    public Renderer[] payag;
    [Tooltip("The cube at the old house that ends the run.")]
    public Renderer endBox;
    [Tooltip("Seconds for each leg: door->payag1, payag1->2, 2->3, 3->EndBox (walk time + 2 s).")]
    public float[] legTimes = { 7.5f, 5.9f, 6.0f, 6.7f };
    public TMP_Text timerText;
    public AudioClip chaseLoop;
    [Range(0f, 1f)] public float chaseVolume = 0.8f;
    public AudioClip screech;
    public LocalizedText hideObjective = new LocalizedText("Magtago sa payag", "Hide in the waiting shed");
    public LocalizedText oldHouseObjective = new LocalizedText("Pumunta sa lumang bahay", "Go to the old house");

    [Header("Manananggal")]
    public Transform manananggal;
    public Animator manananggalAnimator;

    [Header("Death")]
    public AudioClip maulSound;
    public float faceDistance = 1.1f;
    public float maulTime = 1.4f;
    public float shake = 3.5f;
    public float blackHold = 1.5f;

    [Header("End: confrontation")]
    public Transform walkEnd;
    public Transform manananggalStand;
    public float walkSpeed = 3f;
    public Conversation confrontation;
    public float talkFov = 32f;

    [Header("End: kill")]
    public GameObject killButton;
    public TMP_Text killButtonText;
    public LocalizedText killText = new LocalizedText("PATAYIN ANG MANANANGGAL", "KILL THE MANANANGGAL");
    public Transform lowerBody;
    [Tooltip("Salt shaker and garlic (Day3NightEvent's props) - copies get put on the lower body.")]
    public Transform saltShaker;
    public Transform garlic;
    public float placeTime = 1f;
    [Tooltip("How far through putting the items down the screen cuts to black (0.5 = halfway).")]
    [Range(0f, 1f)] public float cutToBlackAt = 0.5f;
    [Tooltip("Seconds on the black screen before the epilogue starts.")]
    public float afterBlackDelay = 1f;
    [Tooltip("Scene loaded after the black screen (the epilogue narration, which then goes to the Main Menu).")]
    public string afterBlackScene = "Assets/Scenes/05 Epilogue/Epilogue.unity";

    enum State { Waiting, Running, Safe, Busy, Done }
    State state = State.Waiting;
    int leg;
    float timeLeft;
    AudioSource chaseSource;
    bool killPressed;

    void Awake()
    {
        Hide(endBox);
        foreach (var t in new[] { walkEnd, manananggalStand })
            if (t != null) Hide(t.GetComponent<Renderer>());
        if (timerText != null) timerText.gameObject.SetActive(false);
        if (killButton != null)
        {
            killButton.SetActive(false);
            Button b = killButton.GetComponentInChildren<Button>();
            if (b != null) b.onClick.AddListener(() => killPressed = true);
        }
    }

    static void Hide(Renderer r)
    {
        if (r == null) return;
        r.enabled = false;
        Collider c = r.GetComponent<Collider>();
        if (c != null) c.isTrigger = true; // never blocks Omar
    }

    void Start()
    {
        if (Day3Progress.KilledManananggal) state = State.Done;
        leg = Day3Progress.PayagReached;
    }

    void Update()
    {
        if (player == null || state == State.Busy || state == State.Done) return;
        if (!Day3Progress.HeardPlan) return;
        Vector3 p = player.transform.position;

        switch (state)
        {
            case State.Waiting:
                // Leg starts when he leaves his safe spot (Lola's house, or the payag he's in)
                if (!player.enabled) return;
                bool stillSafe = leg == 0 ? (lolaHouseInside != null && InBox(lolaHouseInside, p)) : UnderPayag(leg - 1, p);
                if (!stillSafe) StartLeg();
                break;

            case State.Running:
                timeLeft -= Time.deltaTime;
                if (timerText != null) timerText.text = Mathf.CeilToInt(Mathf.Max(0f, timeLeft)).ToString();
                if (chaseSource != null) chaseSource.volume = chaseVolume * Mathf.Lerp(1f, 0.35f, timeLeft / legTimes[leg]);

                if (leg < payag.Length && UnderPayag(leg, p)) ReachedPayag();
                else if (leg == payag.Length && endBox != null && InBounds(EndBounds(), p)) StartCoroutine(EndScene());
                else if (timeLeft <= 0f) StartCoroutine(Maul());
                break;
        }
    }

    // ---------- The run ----------

    void StartLeg()
    {
        state = State.Running;
        timeLeft = legTimes[Mathf.Min(leg, legTimes.Length - 1)];
        if (timerText != null) timerText.gameObject.SetActive(true);
        ObjectiveHUD.Show(leg < payag.Length
            ? new LocalizedText(hideObjective.tagalog + " (" + (leg + 1) + "/3)", hideObjective.english + " (" + (leg + 1) + "/3)")
            : oldHouseObjective);

        if (chaseLoop != null && chaseSource == null)
        {
            chaseSource = new GameObject("Chase Music").AddComponent<AudioSource>();
            chaseSource.clip = chaseLoop;
            chaseSource.loop = true;
            chaseSource.spatialBlend = 0f;
            chaseSource.volume = chaseVolume * 0.35f;
            chaseSource.Play();
        }
    }

    void ReachedPayag()
    {
        Day3Progress.PayagReached = leg + 1;
        leg++;
        state = State.Safe;
        if (timerText != null) timerText.gameObject.SetActive(false);
        StartCoroutine(FlyOver(payag[leg - 1].bounds));
    }

    // The manananggal swoops over the payag roof, screeching, then he can go on
    IEnumerator FlyOver(Bounds shed)
    {
        if (chaseSource != null) chaseSource.volume = chaseVolume * 0.3f;
        if (manananggal != null)
        {
            Vector3 across = player.transform.right;
            Vector3 from = shed.center - across * 30f + Vector3.up * (shed.extents.y + 6f);
            Vector3 to = shed.center + across * 30f + Vector3.up * (shed.extents.y + 6f);
            manananggal.position = from;
            manananggal.rotation = Quaternion.LookRotation(across);
            manananggal.gameObject.SetActive(true);
            PlayAnim("Fly");
            PlaySound(screech, 0.8f);
            for (float t = 0f; t < 2.2f; t += Time.deltaTime)
            {
                manananggal.position = Vector3.Lerp(from, to, t / 2.2f) + Vector3.up * Mathf.Sin(t * 3f) * 0.4f;
                yield return null;
            }
            manananggal.gameObject.SetActive(false);
        }
        state = State.Waiting; // next leg starts when he steps out
    }

    IEnumerator Maul()
    {
        state = State.Busy;
        if (timerText != null) timerText.gameObject.SetActive(false);
        player.enabled = false;
        UIFade.HideAll(hideDuringScene);

        Transform camT = player.cameraTransform;
        Camera cam = camT.GetComponent<Camera>();
        Quaternion body = player.transform.rotation;
        Quaternion camRot = camT.localRotation;
        float fov = cam.fieldOfView;

        // It dives out of the sky in front of him, tongue out
        manananggal.gameObject.SetActive(true);
        Vector3 start = camT.position + camT.forward * 14f + Vector3.up * 10f;
        manananggal.position = start;
        PlayAnim("TongueExtend");
        PlaySound(maulSound, 1f);
        Transform head = FindHead(manananggal);
        for (float t = 0f; t < maulTime; t += Time.deltaTime)
        {
            manananggal.rotation = Quaternion.LookRotation(Flat(camT.position - manananggal.position));
            Vector3 headOffset = head != null ? head.position - manananggal.position + Vector3.up * 0.12f * manananggal.lossyScale.y : Vector3.up * 0.6f;
            manananggal.position = Vector3.Lerp(start, camT.position + camT.forward * faceDistance - headOffset, Mathf.Clamp01(t / 0.3f));
            float s = shake * Mathf.Lerp(1f, 0.5f, t / maulTime);
            player.transform.rotation = body * Quaternion.Euler(0f, Random.Range(-s, s), 0f);
            camT.localRotation = camRot * Quaternion.Euler(Random.Range(-s, s), 0f, Random.Range(-s, s) * 2f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 40f, 1f - Mathf.Exp(-20f * Time.deltaTime));
            yield return null;
        }

        // Black, then back at the last safe spot
        CanvasGroup black = BuildBlack();
        black.alpha = 1f;
        manananggal.gameObject.SetActive(false);
        yield return new WaitForSeconds(blackHold);

        Vector3 respawn = leg == 0
            ? (lolaDoorRespawn != null ? lolaDoorRespawn.position : player.transform.position)
            : payag[leg - 1].bounds.center;
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = new Vector3(respawn.x, respawn.y + 1.2f, respawn.z);
        if (cc != null) cc.enabled = true;
        player.transform.rotation = body;
        camT.localRotation = Quaternion.identity;
        cam.fieldOfView = fov;
        player.SetLookAngles(body.eulerAngles.y, 0f);

        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            black.alpha = 1f - t;
            yield return null;
        }
        Destroy(black.transform.root.gameObject);
        player.enabled = true;
        UIFade.ShowAll(this, hideDuringScene);
        state = State.Waiting; // timer starts again once he leaves the safe spot
        if (leg == 0) StartLeg(); // respawned outside the door: go right away
    }

    // ---------- The end: Josefina ----------

    IEnumerator EndScene()
    {
        state = State.Busy;
        if (timerText != null) timerText.gameObject.SetActive(false);
        StartCoroutine(FadeOutChase());
        player.enabled = false;
        UIFade.HideAll(hideDuringScene);
        ObjectiveHUD.Clear();

        // 1. Omar walks to CharacterWalkEnd by himself
        yield return WalkTo(walkEnd.position, 0.3f);

        // 2. The manananggal on ManananggalStand; the camera turns to her
        manananggal.position = manananggalStand.position;
        manananggal.rotation = Quaternion.LookRotation(Flat(player.transform.position - manananggal.position));
        manananggal.gameObject.SetActive(true);
        PlayAnim("Hover");
        var view = new CutsceneCamera(player);
        Vector3 basePos = manananggal.position;
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            manananggal.position = basePos + Vector3.up * Mathf.Sin(Time.time * 2.2f) * 0.25f;
            view.LookAt(FaceOf(manananggal), talkFov, 4f);
            yield return null;
        }

        // 3. The conversation
        if (confrontation != null)
        {
            confrontation.Play();
            yield return null;
            while (confrontation.IsRunning)
            {
                manananggal.position = basePos + Vector3.up * Mathf.Sin(Time.time * 2.2f) * 0.25f;
                view.LookAt(FaceOf(manananggal), talkFov, 4f);
                yield return null;
            }
        }

        // 4. "PATAYIN ANG MANANANGGAL"
        killPressed = false;
        if (killButtonText != null) killButtonText.text = killText.Get();
        if (killButton != null) killButton.SetActive(true);
        while (!killPressed)
        {
            manananggal.position = basePos + Vector3.up * Mathf.Sin(Time.time * 2.2f) * 0.25f;
            view.LookAt(FaceOf(manananggal), talkFov, 4f);
            yield return null;
        }
        if (killButton != null) killButton.SetActive(false);

        // 5. Walk to the lower body, look down at it, put the salt and garlic on top
        float fromFov = view.cam.fieldOfView;
        view.HandBack();
        view.cam.fieldOfView = view.startFov;
        Vector3 bodyTop = TopOf(lowerBody);
        Vector3 standAt = bodyTop + Flat(player.transform.position - bodyTop).normalized * 1.1f;
        yield return WalkTo(standAt, 0.15f);
        view = new CutsceneCamera(player);
        for (float t = 0f; t < 0.7f; t += Time.deltaTime)
        {
            view.LookAt(bodyTop, view.startFov, 6f);
            yield return null;
        }
        // 6. Halfway through putting them down: INSTANT black (what happens next comes later)
        yield return PlaceItems(view, bodyTop, cutToBlackAt);
        Day3Progress.HasSaltGarlic = false; // used up (HUD icon goes away)
        Day3Progress.KilledManananggal = true;
        state = State.Done;

        // 7. Hold the black, then the epilogue narration (it goes to the Main Menu after)
        yield return new WaitForSeconds(afterBlackDelay);
        UnityEngine.SceneManagement.SceneManager.LoadScene(afterBlackScene);
    }

    IEnumerator WalkTo(Vector3 target, float stopDistance)
    {
        var cc = player.GetComponent<CharacterController>();
        Transform camT = player.cameraTransform;
        for (float guard = 0f; guard < 20f; guard += Time.deltaTime)
        {
            Vector3 to = Flat(target - player.transform.position);
            if (to.magnitude <= stopDistance) break;
            Quaternion face = Quaternion.LookRotation(to);
            player.transform.rotation = Quaternion.Slerp(player.transform.rotation, face, 1f - Mathf.Exp(-8f * Time.deltaTime));
            camT.localRotation = Quaternion.Slerp(camT.localRotation, Quaternion.identity, 1f - Mathf.Exp(-6f * Time.deltaTime));
            Vector3 step = to.normalized * Mathf.Min(walkSpeed * Time.deltaTime, to.magnitude) + Vector3.down * 5f * Time.deltaTime;
            if (cc != null && cc.enabled) cc.Move(step);
            else player.transform.position += step;
            yield return null;
        }
        player.SetLookAngles(player.transform.eulerAngles.y, 0f);
    }

    // The salt shaker and garlic come into view and get set down on top of the lower body.
    // At cutAt (0-1 of the way down) the screen cuts straight to black.
    IEnumerator PlaceItems(CutsceneCamera view, Vector3 bodyTop, float cutAt)
    {
        Transform[] src = { saltShaker, garlic };
        float[] side = { -0.07f, 0.07f };
        Transform[] items = new Transform[2];
        Vector3[] from = new Vector3[2];
        Vector3[] to = new Vector3[2];
        Transform camT = view.camT;
        Vector3 right = Vector3.Cross(Vector3.up, Flat(bodyTop - camT.position).normalized);
        for (int i = 0; i < 2; i++)
        {
            if (src[i] == null) continue;
            items[i] = Instantiate(src[i].gameObject).transform;
            items[i].gameObject.SetActive(true);
            items[i].localScale = src[i].lossyScale;
            from[i] = camT.position + camT.forward * 0.5f - camT.up * 0.15f + camT.right * side[i];
            float halfHeight = 0f;
            Renderer r = items[i].GetComponentInChildren<Renderer>();
            items[i].rotation = Quaternion.identity;
            if (r != null) halfHeight = items[i].position.y - r.bounds.min.y;
            to[i] = bodyTop + right * side[i] + Vector3.up * halfHeight;
        }
        for (float t = 0f; t < placeTime; t += Time.deltaTime)
        {
            if (t / placeTime >= cutAt)
            {
                BuildBlack().alpha = 1f; // instant, no fade
                yield break;
            }
            float k = Mathf.SmoothStep(0f, 1f, t / placeTime);
            for (int i = 0; i < 2; i++)
            {
                if (items[i] == null) continue;
                items[i].position = Vector3.Lerp(from[i], to[i], k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.12f;
                items[i].rotation = Quaternion.Euler(0f, 30f * i, 0f);
            }
            view.LookAt(bodyTop, view.startFov, 6f);
            yield return null;
        }
        for (int i = 0; i < 2; i++)
            if (items[i] != null) items[i].position = to[i];
    }

    // ---------- Helpers ----------

    bool UnderPayag(int index, Vector3 p)
    {
        if (index < 0 || index >= payag.Length || payag[index] == null) return false;
        Bounds b = payag[index].bounds;
        b.Expand(new Vector3(-1.5f, 4f, -1.5f)); // a bit inside the roof edge
        return InBounds(b, p);
    }

    // EndBox's renderer is hidden, so use its (trigger) collider
    Bounds EndBounds()
    {
        Collider c = endBox.GetComponent<Collider>();
        return c != null ? c.bounds : endBox.bounds;
    }

    static bool InBounds(Bounds b, Vector3 p)
    {
        return p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z && p.y >= b.min.y - 2f && p.y <= b.max.y + 2f;
    }

    static bool InBox(Transform box, Vector3 p)
    {
        Vector3 l = box.InverseTransformPoint(p);
        return Mathf.Abs(l.x) <= 0.5f && Mathf.Abs(l.y) <= 0.5f && Mathf.Abs(l.z) <= 0.5f;
    }

    static Vector3 TopOf(Transform t)
    {
        Renderer[] rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return t.position;
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return new Vector3(b.center.x, b.max.y, b.center.z);
    }

    Vector3 FaceOf(Transform m)
    {
        Transform head = FindHead(m);
        return head != null ? head.position + Vector3.up * 0.12f * m.lossyScale.y : m.position + Vector3.up;
    }

    static Transform FindHead(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name.ToLower().Contains("head") && !t.name.ToLower().Contains("end")) return t;
        return null;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v : Vector3.forward;
    }

    void PlayAnim(string s)
    {
        if (manananggalAnimator != null && manananggalAnimator.isActiveAndEnabled) manananggalAnimator.CrossFadeInFixedTime(s, 0.2f);
    }

    void PlaySound(AudioClip clip, float volume)
    {
        if (clip == null) return;
        var src = new GameObject("Manananggal Sound").AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = volume;
        src.spatialBlend = 0f;
        src.Play();
        Destroy(src.gameObject, clip.length + 0.1f);
    }

    IEnumerator FadeOutChase()
    {
        if (chaseSource == null) yield break;
        AudioSource s = chaseSource;
        chaseSource = null;
        float v = s.volume;
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            s.volume = Mathf.Lerp(v, 0f, t / 1.5f);
            yield return null;
        }
        Destroy(s.gameObject);
    }

    static CanvasGroup BuildBlack()
    {
        var go = new GameObject("Chase Black", typeof(Canvas), typeof(CanvasGroup));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32600;
        var img = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
        img.transform.SetParent(go.transform, false);
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        img.color = Color.black;
        img.raycastTarget = false;
        var group = go.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        return group;
    }
}
