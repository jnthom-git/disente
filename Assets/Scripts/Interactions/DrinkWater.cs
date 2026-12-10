using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// DRINK WATER (Day 2, kitchen counter)
// Triggered by: the action button "Uminom ng tubig / Drink water" near the cup (before drinking).
// Does: camera turns to the cup -> cup lifts to Omar's face -> tilts as he drinks -> goes back.
// Triggers: Day2Progress.DrankWater, the after-drink dialogue, then On Finished
//           (unlocks the front door).
public class DrinkWater : Interactable
{
    public LocalizedText label = new LocalizedText("Uminom ng tubig", "Drink water");

    [Header("Scene")]
    [Tooltip("The cup on the counter beside the sink.")]
    public Transform cup;
    [Tooltip("Plays after drinking.")]
    public VoicedDialogue afterDrinkDialogue;
    public GameObject[] hideDuringScene;

    [Header("Sound")]
    [Tooltip("Drinking sound (optional). Plays when the cup tilts.")]
    public AudioClip drinkSound;
    [Range(0f, 1f)] public float drinkVolume = 1f;

    [Header("Animation")]
    public float focusTime = 0.6f;
    public float liftTime = 0.9f;
    public float drinkTime = 2f;
    public float putBackTime = 0.8f;
    [Tooltip("How far in front of the eyes the cup is held (metres).")]
    public float holdDistance = 0.35f;
    [Tooltip("How far the cup tips toward Omar while he drinks (degrees).")]
    public float tiltAngle = 110f;
    [Tooltip("Where the cup's base sits while drinking: this far in front of the eyes (metres).")]
    public float drinkDistance = 0.28f;
    [Tooltip("...and this far above eye level (metres).")]
    public float drinkHeight = 0.03f;
    [Tooltip("How far Omar tips his head back while drinking (degrees).")]
    public float headTilt = 12f;
    public float focusFov = 42f;
    public float trackSharpness = 6f;

    public UnityEvent onFinished;

    bool busy;
    CutsceneCamera view;
    Vector3 cupHome;
    Quaternion cupHomeRotation;

    public override Vector3 Point { get { return cup != null ? cup.position : transform.position; } }
    public override bool Available { get { return !busy && cup != null && !Day2Progress.DrankWater; } }
    public override string Label { get { return label.Get(); } }

    public override void Interact(OmarController player)
    {
        if (!Available) return;
        StartCoroutine(Run(player));
    }

    IEnumerator Run(OmarController player)
    {
        busy = true;
        player.enabled = false;
        UIFade.HideAll(hideDuringScene);
        view = new CutsceneCamera(player);
        cupHome = cup.position;
        cupHomeRotation = cup.rotation;

        // 1. Look at the cup
        for (float t = 0f; t < focusTime; t += Time.deltaTime)
        {
            view.LookAt(cupHome, focusFov, trackSharpness);
            yield return null;
        }

        yield return LiftCup();
        yield return Drink();
        yield return PutCupBack();
        Day2Progress.DrankWater = true;

        // 5. "Hayss, katamad naman kumilos..."
        if (afterDrinkDialogue != null)
        {
            afterDrinkDialogue.Play();
            yield return null;
            while (afterDrinkDialogue.IsRunning) yield return null;
        }

        // 6. Zoom back out and give control back
        float fromFov = view.cam.fieldOfView;
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            view.cam.fieldOfView = Mathf.Lerp(fromFov, view.startFov, Mathf.SmoothStep(0f, 1f, t / 0.6f));
            yield return null;
        }
        view.HandBack();
        player.enabled = true;
        UIFade.ShowAll(this, hideDuringScene);
        busy = false;
        if (onFinished != null) onFinished.Invoke();
    }

    // 2. The cup comes up to just below Omar's eyes
    IEnumerator LiftCup()
    {
        float startPitch = view.pitch;
        for (float t = 0f; t < liftTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / liftTime);
            view.pitch = Mathf.Lerp(startPitch, 5f, k); // eyes come up with the cup
            ApplyView();
            cup.position = Vector3.Lerp(cupHome, HoldPoint(), k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.12f;
            cup.rotation = cupHomeRotation;
            yield return null;
        }
    }

    // 3. Tip the cup toward Omar and his head back
    IEnumerator Drink()
    {
        if (drinkSound != null) AudioSource.PlayClipAtPoint(drinkSound, view.camT.position, drinkVolume);

        float basePitch = view.pitch;
        for (float t = 0f; t < drinkTime; t += Time.deltaTime)
        {
            // Goes 0 -> 1 in the first half second, stays, then back to 0 in the last half second
            float tipIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.5f));
            float tipOut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - (drinkTime - 0.5f)) / 0.5f));
            float k = tipIn * (1f - tipOut);

            view.pitch = basePitch - headTilt * k;
            ApplyView();

            Transform camT = view.camT;
            Vector3 drinkPoint = camT.position + camT.forward * drinkDistance + camT.up * drinkHeight;
            Vector3 hold = Vector3.Lerp(HoldPoint(), drinkPoint, k);
            cup.position = hold + camT.up * Mathf.Sin(t * 9f) * 0.003f * k; // little sips
            cup.rotation = Quaternion.AngleAxis(-tiltAngle * k, camT.right) * cupHomeRotation;
            yield return null;
        }
    }

    // 4. Back on the counter
    IEnumerator PutCupBack()
    {
        Vector3 from = cup.position;
        Quaternion fromRotation = cup.rotation;
        for (float t = 0f; t < putBackTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / putBackTime);
            view.LookAt(cupHome, focusFov, trackSharpness);
            cup.position = Vector3.Lerp(from, cupHome, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.08f;
            cup.rotation = Quaternion.Slerp(fromRotation, cupHomeRotation, k);
            yield return null;
        }
        cup.SetPositionAndRotation(cupHome, cupHomeRotation);
    }

    Vector3 HoldPoint()
    {
        return view.camT.position + view.camT.forward * holdDistance - view.camT.up * 0.1f;
    }

    void ApplyView()
    {
        view.player.transform.rotation = Quaternion.Euler(0f, view.yaw, 0f);
        view.camT.localRotation = Quaternion.Euler(view.pitch, 0f, 0f);
    }
}
