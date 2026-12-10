using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// DAY 2 LOLA TALK (Day 2, Lola at the clothesline)
// Triggered by: Day2Progress.HasWater becoming true -> Lola is moved to the clothesline.
//               Then the action button "Kausapin si Lola / Talk to Lola" near her.
// Does: camera turns to Lola, she turns to Omar, the conversation plays (Omar gives the water).
// Triggers: Day2Progress.GaveWater (starts YawnAfterMoving), clears the objective, On Finished.
public class Day2LolaTalk : Interactable
{
    public LocalizedText label = new LocalizedText("Kausapin si Lola", "Talk to Lola");

    [Header("Scene")]
    public Transform lola;
    [Tooltip("Where Lola stands after the well (position and facing).")]
    public Transform clotheslineSpot;
    public Conversation conversation;
    public GameObject[] hideDuringScene;

    [Header("Lola")]
    public float lolaTurnSpeed = 180f;

    [Header("Camera")]
    public float talkFov = 40f;
    public float trackSharpness = 5f;
    public float returnTime = 0.8f;

    [Tooltip("Objective cleared when the water is handed over.")]
    public bool clearObjective = true;
    public UnityEvent onFinished;

    bool busy;
    bool lolaMoved;

    public override Vector3 Point { get { return lola != null ? lola.position + Vector3.up : transform.position; } }
    public override bool Available
    {
        get { return !busy && lolaMoved && conversation != null && Day2Progress.HasWater && !Day2Progress.GaveWater; }
    }
    public override string Label { get { return label.Get(); } }

    void Start()
    {
        Day2Progress.Changed += OnProgressChanged;
        OnProgressChanged(); // also covers loading a save made after the well
    }

    void OnDestroy()
    {
        Day2Progress.Changed -= OnProgressChanged;
    }

    void OnProgressChanged()
    {
        if (!lolaMoved && Day2Progress.HasWater) MoveToClothesline();
    }

    // Puts Lola at the clothesline, facing it (Omar is still at the well, so nobody sees it)
    public void MoveToClothesline()
    {
        lolaMoved = true;
        if (lola == null || clotheslineSpot == null) return;
        lola.gameObject.SetActive(true);
        lola.SetPositionAndRotation(clotheslineSpot.position, clotheslineSpot.rotation);
    }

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

        // 1. "Sa wakasss! Nakauwi ng buhay!..." / "Huh? Bat mo nasabi yan..."
        conversation.Play();
        yield return null;
        while (conversation.IsRunning)
        {
            TalkToLola.TurnToFace(lola, player.transform.position, lolaTurnSpeed);
            view.LookAt(CutsceneCamera.HeadOf(lola), talkFov, trackSharpness);
            yield return null;
        }
        Day2Progress.GaveWater = true;
        if (clearObjective) ObjectiveHUD.Clear();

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
}
