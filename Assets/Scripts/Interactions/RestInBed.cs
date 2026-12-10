using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// REST IN BED (Day 1 bed, Day 2 papag = Events/RestOnPapag)
// Triggered by: the action button "Magpahinga / Rest" at the bed.
//   Day 1: needs the biscuit offered + Lola talked to.  Day 2 ("day2" ticked): needs Day2Progress.Yawned.
// Does: Omar lies down -> (Day 2) says his last line -> eyes close / screen fades black
//       -> a title shows on black (e.g. "Ika-2 Araw"), or with no title just a short black hold.
// Triggers: loads Next Scene (Day 2 after Day 1; Day 3 after Day 2, where WakeUpSequence wakes Omar).
public class RestInBed : Interactable
{
    public LocalizedText label = new LocalizedText("Magpahinga", "Rest");
    public LocalizedText dayTitle = new LocalizedText("Ika-2 Araw", "Day 2");

    [Header("Scene")]
    public Transform bed;
    [Tooltip("Scene to load (use the full scene path).")]
    public string nextScene = "Assets/Scenes/03 Day 2/Day 2.unity";
    public GameObject[] hideDuringScene;
    [Tooltip("Only allow resting after the biscuit was offered at the anthill.")]
    public bool requireOffering = true;
    [Tooltip("Only allow resting after talking to Lola.")]
    public bool requireLolaTalk = true;

    [Header("Day 2")]
    [Tooltip("Day 2 bed: resting is allowed after the sleepy line (Day2Progress.Yawned).")]
    public bool day2;
    [Tooltip("Optional line Omar says while lying down, before his eyes close.")]
    public VoicedDialogue lyingDialogue;
    [Tooltip("Eyelids close slowly instead of a plain fade to black.")]
    public bool closeEyes;

    [Header("Timing")]
    public float lieDownTime = 1.4f;
    public float fadeTime = 1.2f;
    public float titleTime = 2.2f;
    [Tooltip("When the title is empty: how long the screen stays black before the next scene loads (the next scene's wake-up adds its own black time on top).")]
    public float blackHoldTime = 1f;
    [Tooltip("Size of the text shown on the black screen.")]
    public float titleSize = 96f;
    public Color titleColor = new Color(0.85f, 0.15f, 0.15f);

    bool busy;

    public override Vector3 Point
    {
        get
        {
            Renderer r = bed != null ? bed.GetComponentInChildren<Renderer>() : null;
            if (r != null) return r.bounds.center;
            return bed != null ? bed.position : transform.position;
        }
    }

    public override bool Available
    {
        get
        {
            if (busy) return false;
            if (day2) return Day2Progress.Yawned;

            bool offeringOk = !requireOffering || Day1Progress.BiscuitOffered;
            bool lolaOk = !requireLolaTalk || Day1Progress.TalkedToLola;
            return offeringOk && lolaOk;
        }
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

        yield return LieDown(player);

        // Day 2: one last thought while lying there
        if (lyingDialogue != null)
        {
            lyingDialogue.Play();
            yield return null;
            while (lyingDialogue.IsRunning) yield return null;
        }

        bool eyesClosed = false;
        if (closeEyes)
        {
            yield return CloseEyes();
            eyesClosed = true;
        }

        yield return ShowTitleAndLoad(eyesClosed);
    }

    // The view sinks onto the bed and tips back to look at the ceiling
    IEnumerator LieDown(OmarController player)
    {
        Transform camT = player.cameraTransform;
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        Renderer bedRenderer = bed.GetComponentInChildren<Renderer>();
        Vector3 bedTop = new Vector3(bedRenderer.bounds.center.x, bedRenderer.bounds.max.y, bedRenderer.bounds.center.z);
        float eyeHeight = camT.position.y - player.transform.position.y;
        Vector3 startPos = player.transform.position;
        Vector3 lyingPos = new Vector3(bedTop.x, bedTop.y + 0.35f - eyeHeight, bedTop.z);
        float startPitch = camT.localEulerAngles.x;
        if (startPitch > 180f) startPitch -= 360f;

        for (float t = 0f; t < lieDownTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / lieDownTime);
            player.transform.position = Vector3.Lerp(startPos, lyingPos, k);
            camT.localRotation = Quaternion.Euler(Mathf.Lerp(startPitch, -75f, k), 0f, 0f);
            yield return null;
        }
    }

    // Sleepy eyes: half closed, a slow blink open, then shut (stays black until the scene loads)
    IEnumerator CloseEyes()
    {
        var eyes = new Eyelids();
        eyes.Set(0f);
        yield return eyes.Move(0f, 0.6f, 1.6f);
        yield return eyes.Move(0.6f, 0.2f, 0.7f);
        yield return new WaitForSeconds(0.3f);
        yield return eyes.Move(0.2f, 1f, 2.2f);
        yield return new WaitForSeconds(0.6f);
    }

    // Black screen with the title, then load the next scene
    IEnumerator ShowTitleAndLoad(bool alreadyBlack)
    {
        Image black;
        TMP_Text title;
        GameObject overlay = BuildOverlay(out black, out title);
        DontDestroyOnLoad(overlay); // stays black while the next scene loads

        if (!alreadyBlack)
        {
            for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
            {
                black.color = new Color(0f, 0f, 0f, t / fadeTime);
                yield return null;
            }
        }
        black.color = Color.black;

        // No title (Day 2 -> Day 3): just stay black for a moment, then load
        string text = dayTitle.Get();
        if (string.IsNullOrEmpty(text))
        {
            yield return new WaitForSecondsRealtime(blackHoldTime);
            overlay.AddComponent<DestroyAfterLoad>();
            SceneManager.LoadScene(nextScene);
            yield break;
        }

        title.text = text;
        title.fontSize = titleSize;
        title.color = new Color(titleColor.r, titleColor.g, titleColor.b, 0f);

        for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
        {
            title.alpha = t / 0.6f;
            yield return null;
        }
        title.alpha = 1f;

        yield return new WaitForSecondsRealtime(titleTime);

        for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
        {
            title.alpha = 1f - t / 0.6f;
            yield return null;
        }
        title.alpha = 0f;

        overlay.AddComponent<DestroyAfterLoad>();
        SceneManager.LoadScene(nextScene);
    }

    static GameObject BuildOverlay(out Image black, out TMP_Text title)
    {
        var go = new GameObject("DayTransition");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32500;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Full-screen black (starts see-through)
        var blackGo = new GameObject("Black", typeof(RectTransform));
        blackGo.transform.SetParent(go.transform, false);
        StretchFull((RectTransform)blackGo.transform);
        black = blackGo.AddComponent<Image>();
        black.color = new Color(0f, 0f, 0f, 0f);
        black.raycastTarget = false;

        // Title text in the middle
        var titleGo = new GameObject("Title", typeof(RectTransform));
        titleGo.transform.SetParent(go.transform, false);
        StretchFull((RectTransform)titleGo.transform);
        var text = titleGo.AddComponent<TextMeshProUGUI>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 96;
        text.fontStyle = FontStyles.Bold;
        text.color = new Color(0.85f, 0.15f, 0.15f);
        text.alpha = 0f;
        text.raycastTarget = false;
        title = text;

        return go;
    }

    static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}

// Keeps the black screen up while a scene loads, then removes it once the new scene has started
public class DestroyAfterLoad : MonoBehaviour
{
    void Awake()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(RemoveNextFrame());
    }

    IEnumerator RemoveNextFrame()
    {
        yield return null; // one frame, so the new scene's own black screen is already up
        Destroy(gameObject);
    }
}
