using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// WELL MINI-GAME (Day 2, Events/WellMinigame)
// Triggered by: the action button "Kumuha ng tubig sa balon / Get water from the well"
//               near the Well (needs the bucket from Lola, and no water yet).
// Does: camera turns to the well -> Omar's intro line -> timing bar: a needle sweeps left/right,
//       tap PULL (or anywhere) when it's in the green. Hit = +1 and a sound. Miss = back to 0
//       and the bucket-falling sound. 5 hits in a row wins.
// Triggers: Day2Progress.HasWater (Lola moves to the clothesline, HUD shows "Bucket full of water"),
//           the "You got" pop-up, Omar's "Sa wakas! Tubig!" line, the "Go back home" objective, On Filled.
public class WellMinigame : Interactable
{
    public LocalizedText label = new LocalizedText("Kumuha ng tubig sa balon", "Get water from the well");

    [Header("Scene")]
    public OmarController player;
    public Transform well;
    public GameObject[] hideDuringScene;
    public float focusFov = 45f;
    public float trackSharpness = 4f;

    [Header("Dialogue")]
    [Tooltip("\"Eto na nga ata yung sinasabi ni Lola na Balon...\" (before the mini-game)")]
    public VoicedDialogue introDialogue;
    [Tooltip("\"Sa wakas! Tubig!...\" (after the bucket is full)")]
    public VoicedDialogue doneDialogue;

    [Header("Mini-game UI")]
    public CanvasGroup gameUI;
    public RectTransform bar;
    public Image barImage;
    public RectTransform greenZone;
    public RectTransform needle;
    public TMP_Text counterText;
    public Button pullButton;
    public TMP_Text pullLabel;
    public Button tapArea;
    public LocalizedText pullText = new LocalizedText("HILA!", "PULL!");
    public TMP_Text hintText;
    public LocalizedText hint = new LocalizedText("Pindutin kapag nasa berde ang karayom", "Tap when the needle is in the green");

    [Header("Rules")]
    public int hitsNeeded = 5;
    [Tooltip("Needle speed in full bar widths per second, at the start.")]
    public float needleSpeed = 0.8f;
    [Tooltip("Extra speed added after each hit in a row.")]
    public float speedUpPerHit = 0.12f;
    [Tooltip("Width of the green zone as a share of the bar.")]
    [Range(0.05f, 0.5f)] public float zoneWidth = 0.14f;
    public Color barColor = new Color(0.12f, 0.12f, 0.12f, 0.9f);
    public Color missColor = new Color(0.55f, 0.05f, 0.05f, 0.95f);

    [Header("Sounds")]
    public AudioClip hitSound;
    [Range(0f, 1f)] public float hitVolume = 1f;
    [Tooltip("Bucket falling back down into the well.")]
    public AudioClip failSound;
    [Range(0f, 1f)] public float failVolume = 1f;

    [Header("Done")]
    public CanvasGroup popup;
    public TMP_Text popupText;
    public LocalizedText popupMessage = new LocalizedText("Nakuha mo: Timbang may tubig", "You got: Bucket full of water");
    public float popupTime = 2.2f;
    public LocalizedText nextObjective = new LocalizedText("Umuwi na sa bahay", "Go back home");
    public UnityEvent onFilled;

    bool busy;
    bool playing;      // the timing bar is up
    bool waiting;      // short pause after a hit or a miss (taps ignored)
    int hits;
    float needlePos;   // 0 = left end of the bar, 1 = right end
    float needleDir = 1f;
    float zoneCenter;
    float speed;
    AudioSource sfx;
    CutsceneCamera view;

    public override Vector3 Point
    {
        get
        {
            Renderer r = well != null ? well.GetComponentInChildren<Renderer>() : null;
            if (r != null) return r.bounds.center;
            return well != null ? well.position : transform.position;
        }
    }

    public override bool Available { get { return !busy && Day2Progress.HasBucket && !Day2Progress.HasWater; } }
    public override string Label { get { return label.Get(); } }

    void Awake()
    {
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        sfx.spatialBlend = 0f;

        if (gameUI != null)
        {
            gameUI.alpha = 0f;
            gameUI.gameObject.SetActive(false);
        }
        if (popup != null)
        {
            popup.alpha = 0f;
            popup.gameObject.SetActive(false);
        }
        if (pullButton != null) pullButton.onClick.AddListener(Tap);
        if (tapArea != null) tapArea.onClick.AddListener(Tap);
    }

    public override void Interact(OmarController p)
    {
        if (!Available) return;
        if (p != null) player = p;
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        busy = true;
        player.enabled = false;
        UIFade.HideAll(hideDuringScene);
        view = new CutsceneCamera(player);
        Vector3 lookPoint = Point;

        // 1. Turn to the well
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            view.LookAt(lookPoint, focusFov, trackSharpness);
            yield return null;
        }

        // 2. "Eto na nga ata yung sinasabi ni Lola na Balon, simulan ko na mag-igib."
        yield return PlayDialogue(introDialogue, lookPoint);

        // 3. The timing bar, until 5 hits in a row
        yield return PlayTimingBar(lookPoint);

        // 4. Bucket full
        Day2Progress.HasWater = true;
        if (popup != null) StartCoroutine(UIFade.ItemPopup(popup, popupText, popupMessage.Get(), popupTime));

        // 5. "Sa wakas! Tubig!..."
        yield return PlayDialogue(doneDialogue, lookPoint);

        // 6. Zoom back out and give control back
        float fromFov = view.cam.fieldOfView;
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            view.cam.fieldOfView = Mathf.Lerp(fromFov, view.startFov, Mathf.SmoothStep(0f, 1f, t / 0.8f));
            yield return null;
        }
        view.HandBack();
        player.enabled = true;
        UIFade.ShowAll(this, hideDuringScene);
        ObjectiveHUD.Show(nextObjective);
        busy = false;
        if (onFilled != null) onFilled.Invoke();
    }

    IEnumerator PlayDialogue(VoicedDialogue dialogue, Vector3 lookPoint)
    {
        if (dialogue == null) yield break;
        dialogue.Play();
        yield return null;
        while (dialogue.IsRunning)
        {
            player.enabled = false;
            view.LookAt(lookPoint, focusFov, trackSharpness);
            yield return null;
        }
        player.enabled = false;
    }

    IEnumerator PlayTimingBar(Vector3 lookPoint)
    {
        // Reset everything
        hits = 0;
        speed = needleSpeed;
        needlePos = 0f;
        needleDir = 1f;
        MoveGreenZone();
        UpdateCounter();
        if (pullLabel != null) pullLabel.text = pullText.Get();
        if (hintText != null) hintText.text = hint.Get();
        if (barImage != null) barImage.color = barColor;

        // Fade the bar in
        gameUI.gameObject.SetActive(true);
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            gameUI.alpha = t / 0.3f;
            view.LookAt(lookPoint, focusFov, trackSharpness);
            yield return null;
        }
        gameUI.alpha = 1f;
        playing = true;
        waiting = false;

        // Play until enough hits
        while (hits < hitsNeeded)
        {
            player.enabled = false;
            if (!waiting && Time.timeScale > 0f)
            {
                MoveNeedle();

                // Space also counts as a tap (for testing on PC)
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.spaceKey.wasPressedThisFrame) Tap();
            }
            view.LookAt(lookPoint, focusFov, trackSharpness);
            yield return null;
        }
        playing = false;

        // Fade the bar out
        yield return new WaitForSeconds(0.4f);
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            gameUI.alpha = 1f - t / 0.3f;
            view.LookAt(lookPoint, focusFov, trackSharpness);
            yield return null;
        }
        gameUI.alpha = 0f;
        gameUI.gameObject.SetActive(false);
    }

    // Needle bounces between the two ends of the bar
    void MoveNeedle()
    {
        needlePos += needleDir * speed * Time.deltaTime;
        if (needlePos > 1f)
        {
            needlePos = 2f - needlePos;
            needleDir = -1f;
        }
        if (needlePos < 0f)
        {
            needlePos = -needlePos;
            needleDir = 1f;
        }

        if (needle == null) return;
        needle.anchorMin = new Vector2(needlePos, needle.anchorMin.y);
        needle.anchorMax = new Vector2(needlePos, needle.anchorMax.y);
        needle.anchoredPosition = new Vector2(0f, needle.anchoredPosition.y);
    }

    // The PULL button / a tap anywhere on the screen
    public void Tap()
    {
        if (!playing || waiting || Time.timeScale == 0f) return;

        bool insideGreen = Mathf.Abs(needlePos - zoneCenter) <= zoneWidth * 0.5f;
        if (insideGreen) StartCoroutine(Hit());
        else StartCoroutine(Miss());
    }

    IEnumerator Hit()
    {
        waiting = true;
        hits++;
        UpdateCounter();
        PlaySound(hitSound, hitVolume);
        if (counterText != null) StartCoroutine(PopCounter());

        yield return new WaitForSeconds(0.3f);

        // Next round: faster needle, new green spot
        if (hits < hitsNeeded)
        {
            speed = needleSpeed + speedUpPerHit * hits;
            MoveGreenZone();
        }
        waiting = false;
    }

    IEnumerator Miss()
    {
        waiting = true;
        hits = 0;
        speed = needleSpeed;
        UpdateCounter();
        PlaySound(failSound, failVolume);

        // Bar flashes red and shakes
        Vector2 home = bar.anchoredPosition;
        if (barImage != null) barImage.color = missColor;
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            float shake = Mathf.Sin(t * 70f) * 14f * (1f - t / 0.45f);
            bar.anchoredPosition = home + new Vector2(shake, 0f);
            yield return null;
        }
        bar.anchoredPosition = home;
        if (barImage != null) barImage.color = barColor;

        yield return new WaitForSeconds(0.35f);
        MoveGreenZone();
        waiting = false;
    }

    // Puts the green zone somewhere new, away from where the needle is now
    void MoveGreenZone()
    {
        float half = zoneWidth * 0.5f;
        for (int tries = 0; tries < 10; tries++)
        {
            zoneCenter = Random.Range(half + 0.04f, 1f - half - 0.04f);
            if (Mathf.Abs(zoneCenter - needlePos) > 0.25f) break;
        }

        if (greenZone == null) return;
        greenZone.anchorMin = new Vector2(zoneCenter - half, 0f);
        greenZone.anchorMax = new Vector2(zoneCenter + half, 1f);
        greenZone.offsetMin = Vector2.zero;
        greenZone.offsetMax = Vector2.zero;
    }

    void UpdateCounter()
    {
        if (counterText != null) counterText.text = hits + " / " + hitsNeeded;
    }

    void PlaySound(AudioClip clip, float volume)
    {
        if (clip != null && sfx != null) sfx.PlayOneShot(clip, volume);
    }

    // Counter grows a little and back (feels like a "point!")
    IEnumerator PopCounter()
    {
        RectTransform rt = counterText.rectTransform;
        for (float t = 0f; t < 0.2f; t += Time.deltaTime)
        {
            rt.localScale = Vector3.one * (1f + 0.35f * Mathf.Sin(t / 0.2f * Mathf.PI));
            yield return null;
        }
        rt.localScale = Vector3.one;
    }
}
