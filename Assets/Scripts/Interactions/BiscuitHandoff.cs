using System.Collections;
using UnityEngine;
using TMPro;

// BISCUIT HANDOFF (Day 1, during the Tambay conversation)
// Triggered by: the Tambay conversation reaching the hand-off line (or being skipped before it).
// Does: the biscuit appears in the Tambay's hand and floats up to Omar, then "pockets".
// Triggers: Day1Progress.HasBiscuit = true, the "You got: Biscuit" pop-up, the biscuit HUD icon.
public class BiscuitHandoff : MonoBehaviour
{
    public Conversation conversation;
    [Tooltip("Index of the line where the Tambay hands over the biscuit.")]
    public int handoffLine = 15;
    public Animator giver;
    public OmarController player;

    [Header("Biscuit")]
    [Tooltip("The biscuit pack object (hidden until the hand-off).")]
    public Transform biscuit;
    public float flyTime = 1.1f;
    [Tooltip("How far in front of Omar's eyes the biscuit ends up.")]
    public float holdDistance = 0.9f;
    public float holdTime = 0.6f;

    [Header("UI")]
    public CanvasGroup popup;
    public TMP_Text popupText;
    public LocalizedText popupMessage = new LocalizedText("Nakuha mo: Biskwit", "You got: Biscuit");
    public float popupTime = 2.2f;
    [Tooltip("The biscuit icon on the HUD, shown while Omar carries it.")]
    public GameObject hudIcon;
    public TMP_Text hudLabel;
    public LocalizedText hudName = new LocalizedText("BISKWIT", "BISCUIT");

    bool handedOver;
    bool conversationStarted;

    void Start()
    {
        if (biscuit != null) biscuit.gameObject.SetActive(false);
        if (popup != null)
        {
            popup.alpha = 0f;
            popup.gameObject.SetActive(false);
        }
        RefreshHud();
        Day1Progress.Changed += RefreshHud; // icon follows HasBiscuit
    }

    void OnDestroy()
    {
        Day1Progress.Changed -= RefreshHud;
    }

    void Update()
    {
        if (handedOver || conversation == null) return;

        if (conversation.IsRunning)
        {
            conversationStarted = true;
            if (conversation.CurrentLine == handoffLine) StartCoroutine(HandOver(true));
        }
        else if (conversationStarted)
        {
            // Conversation was skipped before the hand-off line: still give the biscuit
            StartCoroutine(HandOver(false));
        }
    }

    IEnumerator HandOver(bool animate)
    {
        handedOver = true;
        if (animate && biscuit != null && player != null) yield return FlyToOmar();

        Day1Progress.HasBiscuit = true;
        if (popup != null) StartCoroutine(UIFade.ItemPopup(popup, popupText, popupMessage.Get(), popupTime));
    }

    IEnumerator FlyToOmar()
    {
        Transform cam = player.cameraTransform;

        // Start in the Tambay's right hand (or near him)
        Vector3 start;
        Transform hand = giver != null && giver.isHuman ? giver.GetBoneTransform(HumanBodyBones.RightHand) : null;
        if (hand != null) start = hand.position;
        else if (giver != null) start = giver.transform.position + Vector3.up;
        else start = cam.position + cam.forward * 2f;

        Vector3 normalSize = biscuit.localScale;
        biscuit.position = start;
        biscuit.gameObject.SetActive(true);

        // Fly in a small arc to in front of Omar's eyes
        for (float t = 0f; t < flyTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / flyTime);
            Vector3 pos = Vector3.Lerp(start, HoldPoint(cam), k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.25f;
            biscuit.position = pos;
            biscuit.rotation = Quaternion.LookRotation(cam.position - pos) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3f) * 8f);
            yield return null;
        }

        // Hold it for a moment
        for (float t = 0f; t < holdTime; t += Time.deltaTime)
        {
            biscuit.position = HoldPoint(cam) + Vector3.up * Mathf.Sin(t * 4f) * 0.01f;
            biscuit.rotation = Quaternion.LookRotation(cam.position - HoldPoint(cam));
            yield return null;
        }

        // Shrink and drop out of view = pocketed
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            biscuit.localScale = normalSize * (1f - t / 0.25f);
            biscuit.position = cam.position + cam.forward * holdDistance - cam.up * (0.18f + t);
            yield return null;
        }
        biscuit.gameObject.SetActive(false);
        biscuit.localScale = normalSize;
    }

    Vector3 HoldPoint(Transform cam)
    {
        return cam.position + cam.forward * holdDistance - cam.up * 0.18f;
    }

    void RefreshHud()
    {
        if (hudIcon != null) hudIcon.SetActive(Day1Progress.HasBiscuit);
        if (hudLabel != null) hudLabel.text = hudName.Get();
    }
}
