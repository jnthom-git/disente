using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// YAWN AFTER MOVING (Day 2, after giving Lola the water)
// Triggered by: Day2Progress.GaveWater + Omar starting to walk -> 2 seconds later.
// Does: locks the controls, plays "(Yawns) Siguro matutulog narin muna ako...", gives control back.
// Triggers: Day2Progress.Yawned (the papag "Rest" button appears), the objective
//           "Magpahinga sa papag / Rest on the papag", On Finished.
public class YawnAfterMoving : MonoBehaviour
{
    public OmarController player;
    public VoicedDialogue dialogue;
    public GameObject[] hideDuringScene;
    [Tooltip("Seconds after Omar starts moving before the line plays.")]
    public float delay = 2f;
    [Tooltip("How far Omar must walk (metres) to count as moving.")]
    public float moveThreshold = 0.15f;
    public LocalizedText nextObjective = new LocalizedText("Magpahinga sa papag", "Rest on the papag");
    public UnityEvent onFinished;

    bool waitingForMove; // true once we've noted where Omar was standing
    bool moved;
    bool running;
    Vector3 startPosition;
    float timer;

    void Update()
    {
        if (running || player == null || dialogue == null) return;

        // Only between giving the water and the yawn
        if (!Day2Progress.GaveWater || Day2Progress.Yawned)
        {
            waitingForMove = false;
            return;
        }
        if (!player.enabled) return;

        // Remember where Omar is standing
        if (!waitingForMove)
        {
            waitingForMove = true;
            moved = false;
            timer = 0f;
            startPosition = player.transform.position;
            return;
        }

        // Wait until he has walked a little
        if (!moved)
        {
            Vector3 offset = player.transform.position - startPosition;
            offset.y = 0f;
            if (offset.magnitude >= moveThreshold) moved = true;
            return;
        }

        // Then count the delay
        timer += Time.deltaTime;
        if (timer >= delay) StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        running = true;
        player.enabled = false;
        UIFade.HideAll(hideDuringScene);

        dialogue.Play();
        yield return null;
        while (dialogue.IsRunning)
        {
            player.enabled = false;
            yield return null;
        }

        Day2Progress.Yawned = true;
        player.enabled = true;
        UIFade.ShowAll(this, hideDuringScene);
        ObjectiveHUD.Show(nextObjective);
        running = false;
        if (onFinished != null) onFinished.Invoke();
    }
}
