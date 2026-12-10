using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// TALK TO LOLA (Day 1, at Lola's house)
// Triggered by: the action button "Kausapin si Lola / Talk to Lola" near Lola
//               (only after the biscuit was offered at the anthill).
// Does: camera turns to Lola's face, Lola turns to Omar, the conversation plays.
// Triggers: Day1Progress.TalkedToLola (this lets Omar rest in bed), then On Finished.
public class TalkToLola : Interactable
{
    public LocalizedText label = new LocalizedText("Kausapin si Lola", "Talk to Lola");

    [Header("Scene")]
    public Transform lola;
    public Conversation conversation;
    public GameObject[] hideDuringScene;

    [Header("Lola")]
    [Tooltip("Degrees per second Lola turns to face Omar.")]
    public float lolaTurnSpeed = 180f;

    [Header("Camera")]
    public float talkFov = 40f;
    public float trackSharpness = 5f;
    public float returnTime = 0.8f;

    public UnityEvent onFinished;

    bool busy;

    public override Vector3 Point { get { return lola != null ? lola.position + Vector3.up : transform.position; } }
    public override bool Available
    {
        get { return !busy && lola != null && conversation != null && Day1Progress.BiscuitOffered && !Day1Progress.TalkedToLola; }
    }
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
        var view = new CutsceneCamera(player);

        // 1. Talk: Lola faces Omar, camera stays on her face
        conversation.Play();
        yield return null;
        while (conversation.IsRunning)
        {
            TurnToFace(lola, player.transform.position, lolaTurnSpeed);
            view.LookAt(CutsceneCamera.HeadOf(lola), talkFov, trackSharpness);
            yield return null;
        }
        Day1Progress.TalkedToLola = true;

        // 2. Zoom back out and give control back
        float fromFov = view.cam.fieldOfView;
        Vector3 lastLook = CutsceneCamera.HeadOf(lola);
        for (float t = 0f; t < returnTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / returnTime);
            view.LookAt(lastLook, Mathf.Lerp(fromFov, view.startFov, k), trackSharpness);
            view.cam.fieldOfView = Mathf.Lerp(fromFov, view.startFov, k);
            yield return null;
        }
        view.HandBack();
        player.enabled = true;
        UIFade.ShowAll(this, hideDuringScene);
        busy = false;
        if (onFinished != null) onFinished.Invoke();
    }

    // Slowly turns a character toward a point (only left/right)
    public static void TurnToFace(Transform who, Vector3 target, float speed)
    {
        Vector3 toTarget = target - who.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.0001f) return;
        who.rotation = Quaternion.RotateTowards(who.rotation, Quaternion.LookRotation(toTarget), speed * Time.deltaTime);
    }
}
