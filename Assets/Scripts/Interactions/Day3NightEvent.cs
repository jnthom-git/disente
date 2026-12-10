using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// DAY 3 NIGHT EVENT (Day 3, Events/Day3NightEvent)
// PART 1 - Triggered by: the wake-up finishing (WakeUpSequence On Finished -> Begin()).
//   "1AM na!..." -> the phone comes up in Omar's hand -> the call with Mama (her voice sounds
//   like it's coming through a phone) -> Omar is cut off by a bang on the roof -> the roof
//   footsteps start, the camera jolts up -> "Lola! Ano yon!?" -> objective: talk to Lola in the sala.
// PART 2 - Triggered by: Omar walking close to Lola (no button).
//   Lola turns to him: "Tama nga sinabi ng mama mo..." / Omar: "……….".
//   The front door unlocks and the objective becomes "check the roof outside".
// The roof footsteps keep going until Omar opens the front door.
// PART 3 - Triggered by: ManananggalSighting On Escaped -> StartPlanTalk() (Omar made it back inside).
//   After 1 s: "LOLA MAY BABAENG PUTOL..." -> Lola hands over the salt + garlic (they float up to Omar,
//   "Nakuha mo: Asin at Bawang") -> the rest of the talk -> front door unlocks -> objective: go behind
//   the old house and hide in the payag. Triggers: Day3Progress.HasSaltGarlic (+ the HUD icon), Day3Progress.HeardPlan.
// Triggers: Day3Progress.CalledMama, Day3Progress.TalkedToLola, the objectives, On Finished.
public class Day3NightEvent : MonoBehaviour
{
    [Header("Player")]
    public OmarController player;
    public GameObject[] hideDuringScene;

    [Header("Part 1: the phone call")]
    [Tooltip("\"1AM na! bahala na, kailangan ko na tawagan si mama.\"")]
    public VoicedDialogue wakeLine;
    [Tooltip("Omar and Mama. Mama's lines get the phone sound.")]
    public Conversation phoneCall;
    [Tooltip("Speaker name in the call that gets the phone sound.")]
    public string phoneSpeaker = "Ina";
    [Tooltip("The phone in Omar's hand (a child of the camera).")]
    public Transform phone;
    public Vector3 phoneHoldPosition = new Vector3(0.12f, -0.11f, 0.32f);
    public Vector3 phoneHoldRotation = new Vector3(-70f, 0f, 165f);
    public float phoneRaiseTime = 0.6f;

    [Header("Part 1: the roof")]
    public AudioClip roofFootsteps;
    [Range(0f, 1f)] public float roofVolume = 1f;
    [Tooltip("\"Lola! Ano yon!?\"")]
    public VoicedDialogue whatWasThatLine;
    [Tooltip("Degrees the camera jolts up to the ceiling.")]
    public float lookUpAngle = -55f;
    public LocalizedText talkToLolaObjective = new LocalizedText("Kausapin si Lola sa sala", "Talk to Lola in the living room");

    [Header("Part 2: Lola")]
    public Transform lola;
    [Tooltip("How close Omar must get to Lola to start the talk (metres).")]
    public float lolaTalkDistance = 3f;
    [Tooltip("\"Tama nga sinabi ng mama mo...\" / \"……….\"")]
    public Conversation lolaConversation;
    public float lolaTurnSpeed = 180f;
    public float talkFov = 40f;
    public float trackSharpness = 5f;
    [Tooltip("The front door: unlocked after talking to Lola. Opening it stops the roof footsteps.")]
    public InteractableDoor frontDoor;
    public LocalizedText checkRoofObjective = new LocalizedText("Silipin ang bubong sa labas", "Check the roof outside");

    public UnityEvent onFinished;

    [Header("Part 3: Lola's plan (after escaping the manananggal)")]
    [Tooltip("\"LOLA MAY BABAENG PUTOL...\" ... \"BILIS OMAR, TAKBO!\"")]
    public Conversation planConversation;
    [Tooltip("Seconds after Omar gets back inside before the talk starts.")]
    public float planDelay = 1f;
    [Tooltip("The line that waits for the hand-off (Omar's \"HA!???\", right after Lola's \"Kunin mo itong asin at bawang\" line). It has Wait For Resume on: the pause happens before it starts.")]
    public int handoffLine = 2;
    public Transform saltShaker;
    public Transform garlic;
    public float itemFlyTime = 1.1f;
    [Tooltip("How far in front of Omar's eyes the items stop.")]
    public float itemHoldDistance = 0.55f;
    public float itemHoldTime = 1.2f;
    public CanvasGroup itemPopup;
    public TMPro.TMP_Text itemPopupText;
    public LocalizedText itemPopupMessage = new LocalizedText("Nakuha mo: Asin at Bawang", "You got: Salt and Garlic");
    public float itemPopupTime = 2.2f;
    [Tooltip("The salt + garlic icon on the HUD (top left), shown while Omar carries them.")]
    public GameObject hudIcon;
    public TMPro.TMP_Text hudLabel;
    public LocalizedText hudName = new LocalizedText("ASIN AT BAWANG", "SALT AND GARLIC");
    public LocalizedText goToOldHouseObjective = new LocalizedText(
        "Pumunta sa likod ng lumang bahay, gamitin ang payag para di makita ng manananggal",
        "Go behind the old house, use the waiting sheds so the manananggal can't see you");

    bool busy;
    AudioSource roofSource;
    Behaviour[] phoneFilters;
    Vector3 phoneHiddenPosition;

    void Awake()
    {
        if (phone != null)
        {
            phoneHiddenPosition = phoneHoldPosition + new Vector3(0f, -0.45f, 0f);
            phone.gameObject.SetActive(false);
        }
    }

    void Start()
    {
        // The phone sound = audio filters on the call's own GameObject (only on while Mama talks).
        // Done in Start so the Conversation has already added its AudioSource (filters need one).
        if (phoneCall != null) phoneFilters = MakePhoneFilters(phoneCall.gameObject);

        // Loaded a save made after the call but before the front door was opened: the noise goes on
        if (Day3Progress.CalledMama && !Day3Progress.Escaped && (frontDoor == null || !frontDoor.IsOpen)) StartRoofNoise();

        if (saltShaker != null) saltShaker.gameObject.SetActive(false);
        if (garlic != null) garlic.gameObject.SetActive(false);

        // HUD icon follows HasSaltGarlic (also right after a save is loaded)
        RefreshHud();
        Day3Progress.Changed += RefreshHud;
        GameLanguage.Changed += OnLanguageChanged;

        // Loaded a save: after Lola's plan the door is open to leave; between escape and plan, the talk plays again
        if (Day3Progress.HeardPlan && frontDoor != null) frontDoor.Unlock();
        else if (Day3Progress.Escaped) StartPlanTalk();
    }

    void OnDestroy()
    {
        Day3Progress.Changed -= RefreshHud;
        GameLanguage.Changed -= OnLanguageChanged;
    }

    void OnLanguageChanged(Language newLanguage)
    {
        RefreshHud();
    }

    void RefreshHud()
    {
        if (hudIcon != null) hudIcon.SetActive(Day3Progress.HasSaltGarlic);
        if (hudLabel != null) hudLabel.text = hudName.Get();
    }

    // Called by ManananggalSighting's On Escaped (Omar made it back inside)
    public void StartPlanTalk()
    {
        if (Day3Progress.HeardPlan || planConversation == null) return;
        StartCoroutine(PlanScene());
    }

    // Called by the wake-up's On Finished
    public void Begin()
    {
        if (busy || Day3Progress.CalledMama) return;
        StartCoroutine(PhoneCallScene());
    }

    void Update()
    {
        // Roof footsteps stop once the front door is opened
        if (roofSource != null && frontDoor != null && frontDoor.IsOpen) StartCoroutine(FadeOutRoofNoise());

        // Part 2: Omar walks up to Lola
        if (busy || player == null || !player.enabled || lola == null) return;
        if (!Day3Progress.CalledMama || Day3Progress.TalkedToLola) return;

        Vector3 offset = lola.position - player.transform.position;
        offset.y = 0f;
        if (offset.magnitude <= lolaTalkDistance) StartCoroutine(LolaScene());
    }

    // ---------- Part 1 ----------

    IEnumerator PhoneCallScene()
    {
        busy = true;
        player.enabled = false;
        UIFade.HideAll(hideDuringScene);

        // 1. "1AM na! bahala na, kailangan ko na tawagan si mama."
        yield return PlayAndWait(wakeLine);

        // 2. Phone comes up into his hand
        yield return MovePhone(true);

        // 3. The call (Mama's lines sound like they're through the phone)
        if (phoneCall != null)
        {
            phoneCall.Play();
            yield return null;
            while (phoneCall.IsRunning)
            {
                SetPhoneSound(IsPhoneSpeakerTalking());
                yield return null;
            }
            SetPhoneSound(false);
        }

        // 4. BANG on the roof: footsteps start, camera jolts up, phone drops out of view
        StartRoofNoise();
        StartCoroutine(MovePhone(false));
        yield return JoltUpToCeiling();

        // 5. "Lola! Ano yon!?"
        yield return PlayAndWait(whatWasThatLine);

        // 6. Look back down and give control back
        yield return LookBackDown();
        Day3Progress.CalledMama = true;
        player.enabled = true;
        UIFade.ShowAll(this, hideDuringScene);
        ObjectiveHUD.Show(talkToLolaObjective);
        busy = false;
    }

    IEnumerator PlayAndWait(VoicedDialogue dialogue)
    {
        if (dialogue == null) yield break;
        dialogue.Play();
        yield return null;
        while (dialogue.IsRunning)
        {
            player.enabled = false;
            yield return null;
        }
    }

    bool IsPhoneSpeakerTalking()
    {
        int line = phoneCall.CurrentLine;
        if (line < 0 || line >= phoneCall.lines.Count) return false;
        return string.Equals(phoneCall.lines[line].speaker, phoneSpeaker, System.StringComparison.OrdinalIgnoreCase);
    }

    // Brings the phone up into the lower right of the view, or back down out of sight
    IEnumerator MovePhone(bool up)
    {
        if (phone == null) yield break;
        phone.gameObject.SetActive(true);
        phone.localRotation = Quaternion.Euler(phoneHoldRotation);

        Vector3 from = up ? phoneHiddenPosition : phone.localPosition;
        Vector3 to = up ? phoneHoldPosition : phoneHiddenPosition;
        for (float t = 0f; t < phoneRaiseTime; t += Time.deltaTime)
        {
            phone.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / phoneRaiseTime));
            yield return null;
        }
        phone.localPosition = to;
        if (!up) phone.gameObject.SetActive(false);
    }

    IEnumerator JoltUpToCeiling()
    {
        Transform camT = player.cameraTransform;
        float startPitch = camT.localEulerAngles.x;
        if (startPitch > 180f) startPitch -= 360f;

        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / 0.5f, 3f); // fast at first, then slows
            float shake = (1f - t / 0.5f) * 2.5f;
            camT.localRotation = Quaternion.Euler(Mathf.Lerp(startPitch, lookUpAngle, k) + Random.Range(-shake, shake), Random.Range(-shake, shake), 0f);
            yield return null;
        }
        camT.localRotation = Quaternion.Euler(lookUpAngle, 0f, 0f);
    }

    IEnumerator LookBackDown()
    {
        Transform camT = player.cameraTransform;
        for (float t = 0f; t < 0.7f; t += Time.deltaTime)
        {
            camT.localRotation = Quaternion.Euler(Mathf.Lerp(lookUpAngle, 0f, Mathf.SmoothStep(0f, 1f, t / 0.7f)), 0f, 0f);
            yield return null;
        }
        player.SetLookAngles(player.transform.eulerAngles.y, 0f);
    }

    // ---------- Part 2 ----------

    IEnumerator LolaScene()
    {
        busy = true;
        player.enabled = false;
        UIFade.HideAll(hideDuringScene);
        var view = new CutsceneCamera(player);

        // "Tama nga sinabi ng mama mo, di ka ligtas dito sa probinsya ng tatay mo." / "……….".
        if (lolaConversation != null)
        {
            lolaConversation.Play();
            yield return null;
            while (lolaConversation.IsRunning)
            {
                TalkToLola.TurnToFace(lola, player.transform.position, lolaTurnSpeed);
                view.LookAt(CutsceneCamera.HeadOf(lola), talkFov, trackSharpness);
                yield return null;
            }
        }
        Day3Progress.TalkedToLola = true;
        if (frontDoor != null) frontDoor.Unlock();

        // Zoom back out and give control back
        float fromFov = view.cam.fieldOfView;
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            view.cam.fieldOfView = Mathf.Lerp(fromFov, view.startFov, Mathf.SmoothStep(0f, 1f, t / 0.8f));
            yield return null;
        }
        view.HandBack();
        player.enabled = true;
        UIFade.ShowAll(this, hideDuringScene);
        ObjectiveHUD.Show(checkRoofObjective);
        busy = false;
        if (onFinished != null) onFinished.Invoke();
    }

    // ---------- Part 3 ----------

    IEnumerator PlanScene()
    {
        while (busy) yield return null;
        busy = true;
        yield return new WaitForSeconds(planDelay);

        player.enabled = false;
        UIFade.HideAll(hideDuringScene);
        var view = new CutsceneCamera(player);

        // "LOLA MAY BABAENG PUTOL..." ... the salt and garlic ... "BILIS OMAR, TAKBO!"
        bool handedOver = false;
        planConversation.Play();
        yield return null;
        while (planConversation.IsRunning)
        {
            TalkToLola.TurnToFace(lola, player.transform.position, lolaTurnSpeed);
            view.LookAt(CutsceneCamera.HeadOf(lola), talkFov, trackSharpness);

            // Lola finished "...Kunin mo itong asin at bawang..." and the next line is waiting: hand them over, then carry on
            if (!handedOver && planConversation.IsWaiting && planConversation.CurrentLine == handoffLine)
            {
                handedOver = true;
                yield return HandOverItems(view.camT);
                planConversation.Resume();
            }
            yield return null;
        }
        if (!Day3Progress.HasSaltGarlic) GiveItems(); // talk was skipped before the hand-off

        Day3Progress.HeardPlan = true;
        if (frontDoor != null) frontDoor.Unlock();

        // Zoom back out and give control back
        float fromFov = view.cam.fieldOfView;
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            view.cam.fieldOfView = Mathf.Lerp(fromFov, view.startFov, Mathf.SmoothStep(0f, 1f, t / 0.8f));
            yield return null;
        }
        view.HandBack();
        player.enabled = true;
        UIFade.ShowAll(this, hideDuringScene);
        ObjectiveHUD.Show(goToOldHouseObjective);
        busy = false;
    }

    // The salt shaker and garlic float from Lola's hand up to Omar, hold, then get pocketed
    IEnumerator HandOverItems(Transform cam)
    {
        Transform[] items = { saltShaker, garlic };
        float[] side = { -0.09f, 0.09f };

        Animator lolaAnimator = lola.GetComponentInChildren<Animator>();
        Transform hand = lolaAnimator != null && lolaAnimator.isHuman ? lolaAnimator.GetBoneTransform(HumanBodyBones.RightHand) : null;
        Vector3 start = hand != null ? hand.position : lola.position + Vector3.up * 1.2f;

        Vector3[] sizes = new Vector3[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] == null) continue;
            sizes[i] = items[i].localScale;
            items[i].position = start;
            items[i].gameObject.SetActive(true);
        }

        // Fly in a small arc to in front of Omar's eyes
        for (float t = 0f; t < itemFlyTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / itemFlyTime);
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                Vector3 pos = Vector3.Lerp(start, ItemHoldPoint(cam, side[i]), k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.2f;
                items[i].position = pos;
                items[i].rotation = Quaternion.LookRotation(cam.position - pos) * Quaternion.Euler(0f, t * 90f, 0f);
            }
            yield return null;
        }

        // Hold them for a moment (slowly turning so you can see them)
        for (float t = 0f; t < itemHoldTime; t += Time.deltaTime)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                items[i].position = ItemHoldPoint(cam, side[i]) + Vector3.up * Mathf.Sin(t * 4f + i) * 0.008f;
                items[i].rotation = Quaternion.LookRotation(cam.position - items[i].position) * Quaternion.Euler(0f, (itemFlyTime + t) * 90f, 0f);
            }
            yield return null;
        }

        // Shrink and drop out of view = pocketed
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                items[i].localScale = sizes[i] * (1f - t / 0.25f);
                items[i].position = ItemHoldPoint(cam, side[i]) - cam.up * t;
            }
            yield return null;
        }
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] == null) continue;
            items[i].gameObject.SetActive(false);
            items[i].localScale = sizes[i];
        }
        GiveItems();
    }

    Vector3 ItemHoldPoint(Transform cam, float sideOffset)
    {
        return cam.position + cam.forward * itemHoldDistance - cam.up * 0.12f + cam.right * sideOffset;
    }

    void GiveItems()
    {
        Day3Progress.HasSaltGarlic = true;
        if (itemPopup != null) StartCoroutine(UIFade.ItemPopup(itemPopup, itemPopupText, itemPopupMessage.Get(), itemPopupTime));
    }

    // ---------- Sounds ----------

    void StartRoofNoise()
    {
        if (roofFootsteps == null || roofSource != null) return;
        var go = new GameObject("Roof Footsteps");
        roofSource = go.AddComponent<AudioSource>();
        roofSource.clip = roofFootsteps;
        roofSource.loop = true;
        roofSource.volume = roofVolume;
        roofSource.spatialBlend = 0f; // loud everywhere inside the house
        roofSource.Play();
    }

    IEnumerator FadeOutRoofNoise()
    {
        AudioSource source = roofSource;
        roofSource = null; // so this only runs once
        float startVolume = source.volume;
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            source.volume = Mathf.Lerp(startVolume, 0f, t / 0.6f);
            yield return null;
        }
        Destroy(source.gameObject);
    }

    // Thin, tinny, slightly crackly: like a voice coming out of a phone speaker
    static Behaviour[] MakePhoneFilters(GameObject go)
    {
        var highPass = go.AddComponent<AudioHighPassFilter>();
        highPass.cutoffFrequency = 600f;
        var lowPass = go.AddComponent<AudioLowPassFilter>();
        lowPass.cutoffFrequency = 3000f;
        var crackle = go.AddComponent<AudioDistortionFilter>();
        crackle.distortionLevel = 0.35f;

        Behaviour[] filters = { highPass, lowPass, crackle };
        foreach (var f in filters) f.enabled = false;
        return filters;
    }

    void SetPhoneSound(bool on)
    {
        if (phoneFilters == null) return;
        foreach (var f in phoneFilters)
            if (f != null) f.enabled = on;
    }
}
