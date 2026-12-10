using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// OFFER AT ANTHILL (Day 1, the anthill / punso)
// Triggered by: the action button "Magbigay-galang sa mga Duwende / Pay respect to Duwendes"
//               at the anthill (only while Omar has the biscuit).
// Does: camera turns to the anthill -> the biscuit floats from Omar's hands onto the side of
//       the mound and stays there -> "Tabi Tabi po..." -> camera eases back -> "Kailangan ko na umuwi..."
// Triggers: Day1Progress.HasBiscuit = false, BiscuitOffered = true (Lola can be talked to), On Offered.
// Saved: where the biscuit was left (ISaveState), so it's still there after loading.
public class OfferAtAnthill : Interactable, ISaveState
{
    public LocalizedText label = new LocalizedText("Magbigay-galang sa mga Duwende", "Pay respect to Duwendes");

    [Header("Scene")]
    public Transform anthill;
    [Tooltip("Optional fixed spot for the biscuit. Leave empty to place it on the side of the anthill facing Omar.")]
    public Transform offerSpot;
    [Tooltip("How high up the side of the anthill the biscuit goes, in metres above the ground.")]
    public float sideHeight = 0.3f;
    [Tooltip("How far out from the anthill's surface the biscuit sits, so it doesn't sink in.")]
    public float leanOffset = 0.05f;
    [Tooltip("The biscuit pack object to place (a copy is made and left on the anthill).")]
    public Transform biscuitPack;
    public VoicedDialogue tabiTabiDialogue;
    [Tooltip("Plays after the camera eases back, before the controls return.")]
    public VoicedDialogue afterOfferDialogue;
    public GameObject[] hideDuringScene;

    [Header("Camera")]
    public float focusFov = 36f;
    public float placeTime = 1.2f;
    public float trackSharpness = 5f;

    public UnityEvent onOffered;

    bool busy;
    Transform offered; // the biscuit copy left on the anthill
    CutsceneCamera view;

    public override Vector3 Point
    {
        get
        {
            Renderer r = anthill != null ? anthill.GetComponentInChildren<Renderer>() : null;
            if (r != null) return r.bounds.center;
            return anthill != null ? anthill.position : transform.position;
        }
    }

    public override bool Available { get { return !busy && Day1Progress.HasBiscuit && !Day1Progress.BiscuitOffered; } }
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

        Vector3 spot;
        Quaternion spotRotation;
        FindBiscuitSpot(player, out spot, out spotRotation);

        // 1. Look at the spot
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            view.LookAt(spot, focusFov, trackSharpness);
            yield return null;
        }

        // 2. The biscuit goes from Omar's hands to the side of the anthill and stays there
        if (biscuitPack != null) yield return PlaceBiscuit(spot, spotRotation);
        Day1Progress.HasBiscuit = false; // not carried any more (HUD icon goes away)

        // 3. "Tabi Tabi po, Pasensya na po sa gulo."
        if (tabiTabiDialogue != null)
        {
            tabiTabiDialogue.Play();
            yield return null;
            while (tabiTabiDialogue.IsRunning)
            {
                view.LookAt(spot, focusFov, trackSharpness);
                yield return null;
            }
        }
        Day1Progress.BiscuitOffered = true;

        // 4. Ease the zoom back
        float fromFov = view.cam.fieldOfView;
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            view.LookAt(spot, Mathf.Lerp(fromFov, view.startFov, t / 0.8f), trackSharpness);
            yield return null;
        }
        view.HandBack();

        // 5. "Kailangan ko na talaga umuwi, ayoko na magtagal dito sa labas."
        if (afterOfferDialogue != null)
        {
            afterOfferDialogue.Play();
            yield return null;
            while (afterOfferDialogue.IsRunning) yield return null;
        }

        player.enabled = true;
        UIFade.ShowAll(this, hideDuringScene);
        busy = false;
        if (onOffered != null) onOffered.Invoke();
    }

    IEnumerator PlaceBiscuit(Vector3 spot, Quaternion spotRotation)
    {
        GameObject copy = Instantiate(biscuitPack.gameObject, biscuitPack.parent);
        copy.name = "OfferedBiscuit";
        copy.SetActive(true);
        offered = copy.transform;

        Transform camT = view.camT;
        Vector3 start = camT.position + camT.forward * 1.0f - camT.up * 0.3f; // in Omar's hands
        for (float t = 0f; t < placeTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / placeTime);
            offered.position = Vector3.Lerp(start, spot, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.25f;
            offered.rotation = Quaternion.Slerp(Quaternion.LookRotation(camT.position - start), spotRotation, k);
            view.LookAt(spot, focusFov, trackSharpness);
            yield return null;
        }
        offered.SetPositionAndRotation(spot, spotRotation);
    }

    // Where the biscuit rests: low on the side of the mound facing Omar, leaning on the slope.
    // Found by casting a ray from Omar's side at the anthill's collider.
    void FindBiscuitSpot(OmarController player, out Vector3 pos, out Quaternion rot)
    {
        if (offerSpot != null)
        {
            pos = offerSpot.position;
            rot = offerSpot.rotation;
            return;
        }

        Bounds bounds = anthill.GetComponentInChildren<Renderer>().bounds;
        Vector3 center = bounds.center;
        Vector3 toPlayer = player.transform.position - center;
        toPlayer.y = 0f;
        toPlayer = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : Vector3.forward;

        // Ground height at the edge of the anthill
        float groundY = bounds.min.y;
        Terrain terrain = Terrain.activeTerrain;
        Vector3 edge = center + toPlayer * bounds.extents.magnitude;
        if (terrain != null) groundY = terrain.SampleHeight(edge) + terrain.transform.position.y;

        // Ray from outside the anthill, on Omar's side, straight in toward its centre
        Vector3 rayStart = new Vector3(center.x, groundY + sideHeight, center.z) + toPlayer * (bounds.extents.magnitude + 1f);
        Ray ray = new Ray(rayStart, -toPlayer);
        foreach (var col in anthill.GetComponentsInChildren<Collider>())
        {
            if (!col.enabled || col.isTrigger) continue;
            RaycastHit hit;
            if (col.Raycast(ray, out hit, bounds.extents.magnitude * 2f + 2f))
            {
                pos = hit.point + hit.normal * leanOffset;
                // Front of the pack faces out from the slope, top pointing up the slope
                Vector3 up = Vector3.ProjectOnPlane(Vector3.up, hit.normal);
                rot = Quaternion.LookRotation(hit.normal, up.sqrMagnitude > 0.0001f ? up : Vector3.up);
                return;
            }
        }

        // No collider hit: at the foot of the mound on Omar's side, standing up facing him
        pos = new Vector3(center.x, groundY + sideHeight, center.z) + toPlayer * Mathf.Min(bounds.extents.x, bounds.extents.z);
        rot = Quaternion.LookRotation(toPlayer, Vector3.up);
    }

    // ---------- Save / load (ISaveState) ----------

    // Saves the biscuit's position and rotation as "x,y,z,qx,qy,qz,qw"
    public string CaptureState()
    {
        if (offered == null) return "";
        var c = System.Globalization.CultureInfo.InvariantCulture;
        Vector3 p = offered.position;
        Quaternion q = offered.rotation;
        float[] values = { p.x, p.y, p.z, q.x, q.y, q.z, q.w };

        string[] parts = new string[values.Length];
        for (int i = 0; i < values.Length; i++) parts[i] = values[i].ToString("R", c);
        return string.Join(",", parts);
    }

    // Puts a biscuit copy back where it was saved
    public void RestoreState(string state)
    {
        if (string.IsNullOrEmpty(state) || biscuitPack == null || offered != null) return;

        var c = System.Globalization.CultureInfo.InvariantCulture;
        string[] parts = state.Split(',');
        if (parts.Length < 7) return;
        float[] v = new float[7];
        for (int i = 0; i < 7; i++) v[i] = float.Parse(parts[i], c);

        GameObject copy = Instantiate(biscuitPack.gameObject, biscuitPack.parent);
        copy.name = "OfferedBiscuit";
        copy.SetActive(true);
        copy.transform.SetPositionAndRotation(new Vector3(v[0], v[1], v[2]), new Quaternion(v[3], v[4], v[5], v[6]));
        offered = copy.transform;
    }
}
