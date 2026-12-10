using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// WAKE UP SEQUENCE (Day 2 start, Events/WakeUpSequence)
// Triggered by: the scene starting (skipped when a save is loaded, see SaveableEvent).
// Does: black screen -> Omar lying on the papag looking at the ceiling -> eyes open with two
//       slow blinks -> he gets up and stands beside the bed -> controls come back.
// Triggers: On Finished (the first line of the day: "Na-uuhaw ako...").
public class WakeUpSequence : MonoBehaviour
{
    public OmarController player;
    public Transform bed;
    [Tooltip("Where Omar stands after getting up (blue arrow = the way he faces).")]
    public Transform standSpot;
    public GameObject[] hideDuringScene;

    [Header("Timing")]
    public float startBlack = 1.0f;
    public float getUpTime = 1.8f;

    [Tooltip("Runs once Omar is standing and the controls are back.")]
    public UnityEvent onFinished;

    void Start()
    {
        if (player != null) StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        player.enabled = false;
        UIFade.HideAll(hideDuringScene);
        var eyes = new Eyelids();
        eyes.Set(1f); // start with eyes closed

        // 1. Put Omar lying on the bed, looking up
        Transform camT = player.cameraTransform;
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        Renderer bedRenderer = bed.GetComponentInChildren<Renderer>();
        Vector3 bedTop = new Vector3(bedRenderer.bounds.center.x, bedRenderer.bounds.max.y, bedRenderer.bounds.center.z);
        float eyeHeight = camT.position.y - player.transform.position.y;
        Vector3 lyingPos = new Vector3(bedTop.x, bedTop.y + 0.35f - eyeHeight, bedTop.z);
        float standYaw = standSpot != null ? standSpot.eulerAngles.y : player.transform.eulerAngles.y;

        player.transform.SetPositionAndRotation(lyingPos, Quaternion.Euler(0f, standYaw, 0f));
        camT.localRotation = Quaternion.Euler(-75f, 0f, 0f);

        yield return new WaitForSeconds(startBlack);

        // 2. Eyes open... blink... open... blink... open
        yield return eyes.Move(1f, 0.55f, 1.4f);
        yield return eyes.Move(0.55f, 1f, 0.35f);
        yield return new WaitForSeconds(0.4f);
        yield return eyes.Move(1f, 0.25f, 1.0f);
        yield return eyes.Move(0.25f, 1f, 0.25f);
        yield return new WaitForSeconds(0.25f);
        yield return eyes.Move(1f, 0f, 1.1f);

        // 3. Sit up and stand beside the bed
        Vector3 standPos = standSpot != null ? standSpot.position : lyingPos + Vector3.up * 0.5f;
        Vector3 from = player.transform.position;
        for (float t = 0f; t < getUpTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / getUpTime);
            player.transform.position = Vector3.Lerp(from, standPos, k);
            camT.localRotation = Quaternion.Euler(Mathf.Lerp(-75f, 5f, k), 0f, 0f);
            yield return null;
        }
        player.transform.position = standPos;

        // 4. Give control back
        if (cc != null) cc.enabled = true;
        player.SetLookAngles(standYaw, 5f);
        player.enabled = true;
        UIFade.ShowAll(this, hideDuringScene);
        eyes.Remove();
        if (onFinished != null) onFinished.Invoke();
    }

    // Green marker in the Scene view where Omar stands up
    void OnDrawGizmos()
    {
        if (standSpot == null) return;
        Gizmos.color = new Color(0.5f, 1f, 0.6f, 0.9f);
        Gizmos.DrawWireSphere(standSpot.position, 0.3f);
        Gizmos.DrawLine(standSpot.position, standSpot.position + standSpot.forward);
    }
}
