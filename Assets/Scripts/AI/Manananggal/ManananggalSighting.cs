using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// MANANANGGAL SIGHTING (Day 3, Events/ManananggalSighting)
// Triggered by: Omar stepping off the porch (trigger box) after talking to Lola.
// Does: the camera looks up at a neighbour's roof where the manananggal hovers, then it glides
//       to the next house (looking for prey), turns to Omar and SCREAMS.
//       Then "RUN INSIDE THE HOUSE" + a 3-second countdown, and Omar can move.
// Inside in time: the front door slams shut + locks, Day3Progress.Escaped, the "Tell Lola" objective, On Escaped.
// Too slow:       it flies into his face (jumpscare) -> black -> Day 3 starts over.
public class ManananggalSighting : MonoBehaviour
{
    [Header("Player")]
    public OmarController player;
    public GameObject[] hideDuringScene;

    [Header("Areas")]
    [Tooltip("Box just outside the front door. Stepping in starts the sighting. Invisible in-game.")]
    public Transform porchZone;
    [Tooltip("Box covering the inside of Lola's house. Being in here means safe. Invisible in-game.")]
    public Transform insideZone;

    [Header("Manananggal")]
    [Tooltip("The manananggal in the scene (hidden until the sighting).")]
    public Transform manananggal;
    public Animator manananggalAnimator;
    [Tooltip("Roof spots it hovers over, in order (it glides from the first to the last).")]
    public Transform[] roofSpots;
    public float hoverTime = 2f;
    public float glideSpeed = 5f;
    public float lookFov = 38f;
    public float trackSharpness = 3f;

    [Header("Scream")]
    public AudioClip screamSound;
    [Range(0f, 1f)] public float screamVolume = 1f;
    public float screamTime = 1.5f;

    [Header("Run inside")]
    public CanvasGroup runPrompt;
    public TMP_Text runText;
    public TMP_Text countdownText;
    public LocalizedText runMessage = new LocalizedText("TUMAKBO PAPASOK SA BAHAY", "RUN INSIDE THE HOUSE");
    public float timeLimit = 3f;
    public LocalizedText tellLolaObjective = new LocalizedText("Sabihan si Lola", "Tell Lola");
    [Tooltip("Front door: slams shut (and locks) once Omar is back inside.")]
    public InteractableDoor frontDoor;
    public float doorSlamTime = 0.2f;

    [Header("Caught (jumpscare)")]
    public AudioClip jumpscareSound;
    [Range(0f, 1f)] public float jumpscareVolume = 1f;
    [Tooltip("How far in front of the camera its face ends up (metres).")]
    public float faceDistance = 0.9f;
    public float caughtTime = 1.4f;
    public float shake = 3.5f;
    public float blackHold = 1.5f;
    public float reloadFadeIn = 3f;

    public UnityEvent onEscaped;

    bool started;

    void Awake()
    {
        HideZoneCube(porchZone);
        HideZoneCube(insideZone);
        if (runPrompt != null)
        {
            runPrompt.alpha = 0f;
            runPrompt.gameObject.SetActive(false);
        }
        if (manananggal != null) manananggal.gameObject.SetActive(false);
    }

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
        if (started || player == null || !player.enabled || porchZone == null) return;
        if (!Day3Progress.TalkedToLola || Day3Progress.Escaped) return;
        if (IsInside(porchZone, player.transform.position)) StartCoroutine(Run());
    }

    static bool IsInside(Transform zone, Vector3 point)
    {
        Vector3 local = zone.InverseTransformPoint(point);
        return Mathf.Abs(local.x) <= 0.5f && Mathf.Abs(local.y) <= 0.5f && Mathf.Abs(local.z) <= 0.5f;
    }

    IEnumerator Run()
    {
        started = true;
        player.enabled = false;
        UIFade.HideAll(hideDuringScene);
        var view = new CutsceneCamera(player);

        // 1. It hovers over the first roof
        manananggal.position = roofSpots[0].position;
        manananggal.gameObject.SetActive(true);
        PlayAnim("Hover");
        for (float t = 0f; t < hoverTime; t += Time.deltaTime)
        {
            Bob();
            view.LookAt(manananggal.position, lookFov, trackSharpness);
            yield return null;
        }

        // 2. Flies roof to roof looking for prey (Fly keeps the wings flapping)
        PlayAnim("Fly");
        for (int i = 1; i < roofSpots.Length; i++)
        {
            Vector3 target = roofSpots[i].position;
            while (Vector3.Distance(manananggal.position, target) > 0.2f)
            {
                Vector3 step = Vector3.MoveTowards(manananggal.position, target, glideSpeed * Time.deltaTime);
                TurnToward(step - manananggal.position, 4f);
                manananggal.position = step;
                view.LookAt(manananggal.position, lookFov, trackSharpness);
                yield return null;
            }
        }

        // 3. It notices Omar: turns to him and screams
        PlayAnim("Hover");
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            TurnToward(player.transform.position - manananggal.position, 6f);
            Bob();
            view.LookAt(manananggal.position, lookFov, trackSharpness);
            yield return null;
        }
        PlayAnim("Screech");
        PlaySound(screamSound, screamVolume);
        for (float t = 0f; t < screamTime; t += Time.deltaTime)
        {
            float jolt = (1f - t / screamTime) * 1.5f;
            view.LookAt(manananggal.position, lookFov - 6f, trackSharpness * 2f);
            view.camT.localRotation *= Quaternion.Euler(Random.Range(-jolt, jolt), Random.Range(-jolt, jolt), 0f);
            yield return null;
        }

        // 4. RUN! (Omar can move again, the countdown starts)
        view.HandBack();
        player.enabled = true;
        UIFade.ShowAll(this, hideDuringScene);
        PlayAnim("Hover");
        ShowRunPrompt(true);

        float timeLeft = timeLimit;
        while (timeLeft > 0f)
        {
            timeLeft -= Time.deltaTime;
            if (countdownText != null) countdownText.text = Mathf.CeilToInt(Mathf.Max(0f, timeLeft)).ToString();
            TurnToward(player.transform.position - manananggal.position, 6f);
            Bob();

            if (insideZone != null && IsInside(insideZone, player.transform.position))
            {
                yield return Escaped();
                yield break;
            }
            yield return null;
        }

        // 5. Too slow
        yield return Caught();
    }

    IEnumerator Escaped()
    {
        ShowRunPrompt(false);
        Day3Progress.Escaped = true;
        ObjectiveHUD.Show(tellLolaObjective);

        // The front door slams shut behind him and stays locked
        if (frontDoor != null)
        {
            float normalSwing = frontDoor.swingTime;
            frontDoor.swingTime = doorSlamTime;
            frontDoor.Close();
            frontDoor.Lock();
            StartCoroutine(RestoreSwingTime(normalSwing));
        }
        if (onEscaped != null) onEscaped.Invoke(); // right away (Lola's talk waits its own 1 s)

        // It flies off and is gone
        PlayAnim("Fly");
        Vector3 away = manananggal.position + Vector3.up * 25f + manananggal.forward * -20f;
        for (float t = 0f; t < 2f; t += Time.deltaTime)
        {
            manananggal.position = Vector3.MoveTowards(manananggal.position, away, 15f * Time.deltaTime);
            yield return null;
        }
        manananggal.gameObject.SetActive(false);
    }

    IEnumerator Caught()
    {
        ShowRunPrompt(false);
        player.enabled = false;
        UIFade.HideAll(hideDuringScene);

        Transform camT = player.cameraTransform;
        Camera cam = camT.GetComponent<Camera>();
        Quaternion bodyRotation = player.transform.rotation;
        Quaternion camRotation = camT.localRotation;

        // It swoops in front of Omar's face, tongue out
        PlayAnim("TongueExtend");
        PlaySound(jumpscareSound, jumpscareVolume);
        Vector3 start = manananggal.position;
        Transform head = FindHead(manananggal);
        for (float t = 0f; t < caughtTime; t += Time.deltaTime)
        {
            manananggal.rotation = Quaternion.LookRotation(Flat(camT.position - manananggal.position));
            // Put its HEAD (not its body) right in front of Omar's eyes
            // (the head bone sits at the neck, so aim a little higher, at the eyes)
            Vector3 headOffset = head != null ? head.position - manananggal.position + Vector3.up * 0.12f * manananggal.lossyScale.y : Vector3.up * 0.6f;
            Vector3 target = camT.position + camT.forward * faceDistance - headOffset;
            float k = Mathf.Clamp01(t / 0.25f); // gets there very fast
            manananggal.position = Vector3.Lerp(start, target, k);

            float strength = shake * Mathf.Lerp(1f, 0.5f, t / caughtTime);
            player.transform.rotation = bodyRotation * Quaternion.Euler(0f, Random.Range(-strength, strength), 0f);
            camT.localRotation = camRotation * Quaternion.Euler(Random.Range(-strength, strength), 0f, 0f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 40f, 1f - Mathf.Exp(-20f * Time.deltaTime));
            yield return null;
        }

        // Black, then Day 3 starts over
        GameObject black = BuildBlackScreen();
        manananggal.gameObject.SetActive(false);
        yield return new WaitForSecondsRealtime(blackHold);
        Day3Progress.ResetDay();
        SceneFader.LoadSceneWithFadeIn(SceneManager.GetActiveScene().path, reloadFadeIn);
        Destroy(black, 1f);
    }

    // ---------- Helpers ----------

    IEnumerator RestoreSwingTime(float time)
    {
        yield return new WaitForSeconds(doorSlamTime + 0.1f);
        frontDoor.swingTime = time;
    }

    void ShowRunPrompt(bool show)
    {
        if (runPrompt == null) return;
        if (runText != null) runText.text = runMessage.Get();
        runPrompt.gameObject.SetActive(show);
        runPrompt.alpha = show ? 1f : 0f;
    }

    void PlayAnim(string state)
    {
        if (manananggalAnimator != null && manananggalAnimator.isActiveAndEnabled) manananggalAnimator.CrossFadeInFixedTime(state, 0.2f);
    }

    // Slow up-and-down float while hovering
    void Bob()
    {
        manananggal.position += Vector3.up * Mathf.Sin(Time.time * 2.2f) * 0.25f * Time.deltaTime;
    }

    void TurnToward(Vector3 direction, float sharpness)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        manananggal.rotation = Quaternion.Slerp(manananggal.rotation, Quaternion.LookRotation(direction), 1f - Mathf.Exp(-sharpness * Time.deltaTime));
    }

    // The head bone of the model (used to aim the jumpscare at its face)
    static Transform FindHead(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>())
            if (t.name.ToLower().Contains("head") && !t.name.ToLower().Contains("end")) return t;
        return null;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v : Vector3.forward;
    }

    void PlaySound(AudioClip clip, float volume)
    {
        if (clip == null) return;
        var go = new GameObject("Manananggal Sound");
        DontDestroyOnLoad(go); // keeps going into the black screen
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = volume;
        src.spatialBlend = 0f;
        src.Play();
        Destroy(go, clip.length + 0.1f);
    }

    static GameObject BuildBlackScreen()
    {
        var go = new GameObject("Jumpscare Black");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32600;
        var imageGo = new GameObject("Black", typeof(RectTransform));
        imageGo.transform.SetParent(go.transform, false);
        var rt = (RectTransform)imageGo.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var image = imageGo.AddComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;
        return go;
    }

    // Scene view: the porch box (yellow), the safe inside box (green) and the roof spots (red)
    void OnDrawGizmos()
    {
        if (porchZone != null)
        {
            Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.25f);
            Gizmos.matrix = porchZone.localToWorldMatrix;
            Gizmos.DrawCube(Vector3.zero, Vector3.one);
        }
        if (insideZone != null)
        {
            Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.15f);
            Gizmos.matrix = insideZone.localToWorldMatrix;
            Gizmos.DrawCube(Vector3.zero, Vector3.one);
        }
        Gizmos.matrix = Matrix4x4.identity;
        if (roofSpots != null)
        {
            Gizmos.color = Color.red;
            foreach (var spot in roofSpots)
                if (spot != null) Gizmos.DrawWireSphere(spot.position, 0.6f);
        }
    }
}
