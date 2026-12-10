using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using TMPro;

// LOLA YARD EVENT (Day 2, outside the house)
// Triggered by: Omar stepping off the front porch (trigger box) after drinking water.
// Does: the talk with Lola and Josefina plays; the camera looks at whoever is speaking.
//       At "Josefina Walk Line" Josefina walks off along her path and disappears.
//       At "Bucket Line" the bucket flies from Lola's hand to Omar ("You got: Bucket").
// Triggers: Day2Progress.HasBucket + TalkedToLola, the bucket HUD icon, On Finished (next objective).
// The bucket icon label also changes to "BUCKET FULL OF WATER" after the well, and hides
// once the water is given to Lola.
public class LolaYardEvent : MonoBehaviour
{
    [Header("Player")]
    public OmarController player;
    public GameObject[] hideDuringScene;

    [Header("Trigger")]
    [Tooltip("Box just past the front porch. Invisible in-game.")]
    public Transform triggerZone;

    [Header("Conversation")]
    public Conversation conversation;
    [Tooltip("Speaker names that mean Lola is talking (camera looks at Lola).")]
    public string[] lolaSpeakers = { "Lola" };
    [Tooltip("Speaker names that mean Josefina is talking (camera looks at Josefina).")]
    public string[] josefinaSpeakers = { "Josefina", "???" };

    [Header("Lola")]
    public Transform lola;
    public Animator lolaAnimator;

    [Header("Josefina")]
    public Transform josefina;
    public Animator josefinaAnimator;
    [Tooltip("Josefina starts walking away when the conversation reaches this line.")]
    public int josefinaWalkLine = 11;
    [Tooltip("Where she walks to; she disappears when she gets there.")]
    public Transform josefinaEnd;
    [Tooltip("Points she walks through in order before her end spot. Empty = straight line.")]
    public Transform[] josefinaPath;
    public float josefinaWalkSpeed = 3.2f;
    public string walkState = "Walk";

    [Header("Bucket hand-off")]
    [Tooltip("Lola hands over the bucket when the conversation reaches this line.")]
    public int bucketLine = 12;
    [Tooltip("The bucket object (hidden until the hand-off).")]
    public Transform bucket;
    public float flyTime = 1.1f;
    public float holdDistance = 1.1f;
    public float holdTime = 0.6f;
    public CanvasGroup popup;
    public TMP_Text popupText;
    public LocalizedText popupMessage = new LocalizedText("Nakuha mo: Timba", "You got: Bucket");
    public float popupTime = 2.2f;
    [Tooltip("The bucket icon on the HUD, shown while Omar carries it.")]
    public GameObject hudIcon;
    public TMP_Text hudLabel;
    public LocalizedText hudName = new LocalizedText("TIMBA", "BUCKET");
    public LocalizedText hudNameWater = new LocalizedText("TIMBANG MAY TUBIG", "BUCKET FULL OF WATER");

    [Header("Camera")]
    public float talkFov = 42f;
    public float trackSharpness = 4f;
    public float turnSpeed = 180f;
    public float returnTime = 0.8f;

    [Header("Events")]
    public UnityEvent onFinished;

    bool started;
    bool josefinaLeaving;
    bool bucketGiven;
    CutsceneCamera view;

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
        if (bucket != null) bucket.gameObject.SetActive(false);
        if (popup != null)
        {
            popup.alpha = 0f;
            popup.gameObject.SetActive(false);
        }
        if (lolaAnimator != null) lolaAnimator.applyRootMotion = false;
        if (josefinaAnimator != null) josefinaAnimator.applyRootMotion = false;
    }

    void Start()
    {
        RefreshHud();
        Day2Progress.Changed += RefreshHud; // icon follows the bucket / water progress
    }

    void OnDestroy()
    {
        Day2Progress.Changed -= RefreshHud;
    }

    void Update()
    {
        if (started || player == null || !player.enabled || triggerZone == null) return;
        if (!Day2Progress.DrankWater || Day2Progress.TalkedToLola) return;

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
        view = new CutsceneCamera(player);
        Transform lookTarget = lola;

        // 1. The talk
        conversation.Play();
        yield return null;
        while (conversation.IsRunning)
        {
            int line = conversation.CurrentLine;
            if (!josefinaLeaving && line >= josefinaWalkLine) StartCoroutine(JosefinaLeaves());
            if (!bucketGiven && line >= bucketLine) StartCoroutine(GiveBucket(true));

            // Look at whoever is speaking
            if (line >= 0 && line < conversation.lines.Count)
            {
                string speaker = conversation.lines[line].speaker;
                if (NameIsIn(speaker, josefinaSpeakers) && !josefinaLeaving && josefina != null) lookTarget = josefina;
                else if (NameIsIn(speaker, lolaSpeakers) || josefinaLeaving) lookTarget = lola;
            }

            FacePlayer(lola);
            if (!josefinaLeaving) FacePlayer(josefina);

            Animator anim = lookTarget == lola ? lolaAnimator : josefinaAnimator;
            view.LookAt(HeadOf(lookTarget, anim), talkFov, trackSharpness);
            yield return null;
        }

        // Skipped before those lines: still send Josefina off and give the bucket
        if (!josefinaLeaving) StartCoroutine(JosefinaLeaves());
        if (!bucketGiven) StartCoroutine(GiveBucket(false));
        Day2Progress.TalkedToLola = true;

        // 2. Zoom back out and give control back
        float fromFov = view.cam.fieldOfView;
        for (float t = 0f; t < returnTime; t += Time.deltaTime)
        {
            view.cam.fieldOfView = Mathf.Lerp(fromFov, view.startFov, Mathf.SmoothStep(0f, 1f, t / returnTime));
            yield return null;
        }
        view.HandBack();
        player.enabled = true;
        UIFade.ShowAll(this, hideDuringScene);
        if (onFinished != null) onFinished.Invoke();
    }

    // Josefina walks through her path points to the end spot, then disappears
    IEnumerator JosefinaLeaves()
    {
        josefinaLeaving = true;
        if (josefina == null || josefinaEnd == null) yield break;
        if (josefinaAnimator != null && josefinaAnimator.isActiveAndEnabled) josefinaAnimator.CrossFadeInFixedTime(walkState, 0.25f);

        var stops = new List<Vector3>();
        if (josefinaPath != null)
            foreach (var p in josefinaPath)
                if (p != null) stops.Add(Flat(p.position));
        stops.Add(Flat(josefinaEnd.position));

        for (int i = 0; i < stops.Count; i++)
        {
            Vector3 goal = stops[i];
            bool lastStop = i == stops.Count - 1;
            float closeEnough = lastStop ? 0.3f : 0.9f; // cut corners a bit at the middle points

            while (Vector3.Distance(Flat(josefina.position), goal) > closeEnough)
            {
                Vector3 toGoal = goal - Flat(josefina.position);
                josefina.rotation = Quaternion.RotateTowards(josefina.rotation, Quaternion.LookRotation(toGoal.normalized), turnSpeed * Time.deltaTime);

                // Walk the way she's facing, so she curves into turns instead of sliding sideways
                Vector3 forward = Flat(josefina.forward).normalized;
                float facing = Mathf.Clamp01(Vector3.Dot(forward, toGoal.normalized) * 1.5f);
                Vector3 next = Flat(josefina.position) + forward * josefinaWalkSpeed * Mathf.Max(0.25f, facing) * Time.deltaTime;
                josefina.position = Ground(next, josefina);
                yield return null;
            }
        }
        josefina.gameObject.SetActive(false); // out of sight
    }

    // The bucket flies from Lola's hand to Omar, then "You got: Bucket"
    IEnumerator GiveBucket(bool animate)
    {
        bucketGiven = true;

        if (animate && bucket != null)
        {
            Transform camT = view.camT;
            Transform hand = lolaAnimator != null && lolaAnimator.isHuman ? lolaAnimator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            Vector3 start = hand != null ? hand.position : lola.position + Vector3.up * 2f;
            Vector3 normalSize = bucket.localScale;
            bucket.position = start;
            bucket.gameObject.SetActive(true);

            for (float t = 0f; t < flyTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / flyTime);
                Vector3 end = camT.position + camT.forward * holdDistance - camT.up * 0.35f;
                bucket.position = Vector3.Lerp(start, end, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.3f;
                bucket.rotation = Quaternion.Euler(0f, camT.eulerAngles.y + 180f + Mathf.Sin(t * 3f) * 8f, 0f);
                yield return null;
            }

            yield return new WaitForSeconds(holdTime);

            // Shrink and drop out of view = taken
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                bucket.localScale = normalSize * (1f - t / 0.3f);
                bucket.position = camT.position + camT.forward * holdDistance - camT.up * (0.35f + t);
                yield return null;
            }
            bucket.gameObject.SetActive(false);
            bucket.localScale = normalSize;
        }

        Day2Progress.HasBucket = true;
        if (popup != null) StartCoroutine(UIFade.ItemPopup(popup, popupText, popupMessage.Get(), popupTime));
    }

    void RefreshHud()
    {
        if (hudIcon != null) hudIcon.SetActive(Day2Progress.HasBucket && !Day2Progress.GaveWater);
        if (hudLabel != null) hudLabel.text = Day2Progress.HasWater ? hudNameWater.Get() : hudName.Get();
    }

    void FacePlayer(Transform who)
    {
        if (who == null || !who.gameObject.activeInHierarchy) return;
        TalkToLola.TurnToFace(who, player.transform.position, turnSpeed);
    }

    static bool NameIsIn(string speaker, string[] names)
    {
        foreach (var n in names)
            if (string.Equals(n, speaker, System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    // Head position using the given Animator (falls back to the top of the model)
    static Vector3 HeadOf(Transform who, Animator anim)
    {
        if (who == null) return Vector3.zero;
        if (anim != null && anim.isHuman)
        {
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null) return head.position;
        }
        Renderer r = who.GetComponentInChildren<Renderer>();
        if (r == null) return who.position + Vector3.up * 1.6f;
        return r.bounds.center + Vector3.up * r.bounds.extents.y * 0.7f;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    // Height of the terrain under a point
    Vector3 Ground(Vector3 point, Transform ignore)
    {
        float highest = float.NegativeInfinity;
        foreach (var hit in Physics.RaycastAll(point + Vector3.up * 50f, Vector3.down, 100f))
        {
            if (hit.collider.isTrigger || hit.transform.IsChildOf(ignore) || hit.transform.IsChildOf(player.transform)) continue;
            if (hit.collider is TerrainCollider && hit.point.y > highest) highest = hit.point.y;
        }

        if (float.IsNegativeInfinity(highest))
        {
            Terrain terrain = Terrain.activeTerrain;
            highest = terrain != null ? terrain.SampleHeight(point) + terrain.transform.position.y : point.y;
        }
        point.y = highest;
        return point;
    }

    // Scene view: Josefina's route (orange) and the trigger box (blue)
    void OnDrawGizmos()
    {
        if (josefina != null && josefinaEnd != null)
        {
            Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.9f);
            Vector3 previous = josefina.position + Vector3.up * 0.3f;
            if (josefinaPath != null)
            {
                foreach (var p in josefinaPath)
                {
                    if (p == null) continue;
                    Vector3 point = p.position + Vector3.up * 0.3f;
                    Gizmos.DrawLine(previous, point);
                    Gizmos.DrawWireSphere(point, 0.5f);
                    previous = point;
                }
            }
            Gizmos.DrawLine(previous, josefinaEnd.position + Vector3.up * 0.3f);
        }

        if (triggerZone == null) return;
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.2f);
        Gizmos.matrix = triggerZone.localToWorldMatrix;
        Gizmos.DrawCube(Vector3.zero, Vector3.one);
    }
}
