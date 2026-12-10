using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// TIYANAK JUMPSCARE (Day 2, wrong-path boxes)
// Triggered by: Omar stepping into any of the "TiyanakJumpScare" zone boxes (the rocky path).
// Does: a tiyanak pops up in his face (screech, shake, zoom) -> cut to black ->
//       Omar is moved to the Respawn point -> the screen fades back in.
// Does NOT reset the day: progress is kept, and every zone can scare again.
public class TiyanakJumpscare : MonoBehaviour
{
    [Header("Player")]
    public OmarController player;
    [Tooltip("UI hidden during the scare (e.g. the mobile controls). Restored afterwards.")]
    public GameObject[] hideDuringScene;

    [Header("Zones")]
    [Tooltip("Boxes on the wrong paths. Omar stepping inside any of them sets off the scare.")]
    public Collider[] zones;
    [Tooltip("Where Omar comes back after the scare (blue arrow = the way he faces).")]
    public Transform respawnPoint;

    [Header("Tiyanak")]
    [Tooltip("The tiyanak model to pop up (a fresh copy is made).")]
    public GameObject tiyanakPrefab;
    [Tooltip("Animator controller for the copy. Use Tiyanak.controller.")]
    public RuntimeAnimatorController animatorController;
    public Vector3 tiyanakScale = new Vector3(1.5f, 1.5f, 1.5f);
    [Tooltip("How far in front of the camera its face appears (metres).")]
    public float faceDistance = 0.45f;
    public string faceBoneA = "Jaw";
    public string faceBoneB = "Head";
    [Tooltip("Moves the aim point up the face (metres), so the eyes and mouth both fit on screen.")]
    public float faceRaise = 0.07f;
    [Tooltip("Animator state it plays while in Omar's face.")]
    public string animState = "Screech";

    [Header("Scare")]
    public AudioClip scareSound;
    [Tooltip("Optional second sound (e.g. a baby cry).")]
    public AudioClip extraSound;
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("Seconds the face stays on screen before the cut to black.")]
    public float scareTime = 1.5f;
    [Tooltip("Degrees of camera shake.")]
    public float shake = 3.5f;
    [Tooltip("Field of view during the scare (lower = zoomed in).")]
    public float scareFov = 40f;
    public float faceLightIntensity = 2.5f;
    public Color faceLightColor = new Color(0.9f, 0.75f, 0.7f);

    [Header("Respawn")]
    [Tooltip("Seconds of black before Omar is back on his feet.")]
    public float blackHold = 1.5f;
    [Tooltip("Seconds the screen takes to fade back in.")]
    public float fadeIn = 1.5f;

    bool running;

    void Update()
    {
        if (running || player == null || !player.enabled || zones == null) return;

        // Is Omar inside one of the zones?
        Vector3 pos = player.transform.position;
        foreach (var zone in zones)
        {
            if (zone == null || !zone.enabled) continue;
            bool inside = (zone.ClosestPoint(pos) - pos).sqrMagnitude < 0.0001f;
            if (inside)
            {
                StartCoroutine(Run());
                return;
            }
        }
    }

    // Starts the scare right now (can also be called from an event)
    public void Trigger()
    {
        if (!running && player != null) StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        running = true;
        player.enabled = false;

        // Hide the HUD, but remember what was showing
        bool[] wasShowing = new bool[hideDuringScene.Length];
        for (int i = 0; i < hideDuringScene.Length; i++)
        {
            if (hideDuringScene[i] == null) continue;
            wasShowing[i] = hideDuringScene[i].activeSelf;
            hideDuringScene[i].SetActive(false);
        }

        Transform camT = player.cameraTransform;
        Camera cam = camT.GetComponent<Camera>();
        float startFov = cam.fieldOfView;
        Quaternion bodyRotation = player.transform.rotation;
        Quaternion camRotation = camT.localRotation;
        Vector3 camPos = camT.position;
        Vector3 forward = camT.forward;

        // 1. Make the tiyanak and a light under its face
        GameObject tiyanak = null;
        Light faceLight = null;
        Vector3 faceOffset = Vector3.zero;
        if (tiyanakPrefab != null)
        {
            tiyanak = SpawnTiyanak(camPos, forward);
            faceOffset = FacePosition(tiyanak.transform) - tiyanak.transform.position;
            faceLight = MakeFaceLight();
        }

        PlayClip(scareSound);
        PlayClip(extraSound);

        // 2. Face in Omar's face, with shake and zoom
        for (float t = 0f; t < scareTime; t += Time.deltaTime)
        {
            // Pops in from a bit further away, then creeps closer
            float distance;
            if (t < 0.12f) distance = Mathf.Lerp(faceDistance * 1.6f, faceDistance, t / 0.12f);
            else distance = Mathf.Lerp(faceDistance, faceDistance * 0.8f, (t - 0.12f) / Mathf.Max(0.01f, scareTime - 0.12f));

            if (tiyanak != null)
            {
                Vector3 face = camPos + forward * distance;
                tiyanak.transform.position = face - faceOffset;
                faceLight.transform.position = face - forward * (distance * 0.55f) + Vector3.down * 0.15f;
            }

            float strength = shake * Mathf.Lerp(1f, 0.5f, t / scareTime);
            player.transform.rotation = bodyRotation * Quaternion.Euler(0f, Random.Range(-strength, strength), 0f);
            camT.localRotation = camRotation * Quaternion.Euler(Random.Range(-strength, strength), 0f, Random.Range(-strength, strength) * 0.5f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, scareFov, 1f - Mathf.Exp(-20f * Time.deltaTime));
            yield return null;
        }

        // 3. Cut to black and clean up
        Image blackImage;
        GameObject black = BuildBlackScreen(out blackImage);
        if (tiyanak != null) Destroy(tiyanak);
        if (faceLight != null) Destroy(faceLight.gameObject);
        cam.fieldOfView = startFov;
        player.transform.rotation = bodyRotation;
        camT.localRotation = camRotation;

        // 4. Back at the respawn point
        MoveToRespawn();
        yield return new WaitForSecondsRealtime(blackHold);

        player.enabled = true;
        for (int i = 0; i < hideDuringScene.Length; i++)
            if (hideDuringScene[i] != null && wasShowing[i]) hideDuringScene[i].SetActive(true);

        // 5. Fade back in
        for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
        {
            blackImage.color = new Color(0f, 0f, 0f, 1f - t / fadeIn);
            yield return null;
        }
        Destroy(black);
        running = false;
    }

    GameObject SpawnTiyanak(Vector3 camPos, Vector3 forward)
    {
        // Facing back toward Omar
        Vector3 back = -forward;
        back.y = 0f;
        Quaternion rotation = Quaternion.LookRotation(back.sqrMagnitude > 0.0001f ? back : -player.transform.forward);

        GameObject tiyanak = Instantiate(tiyanakPrefab, camPos + forward * 3f, rotation);
        tiyanak.name = "Tiyanak (Jumpscare)";
        tiyanak.SetActive(true);
        tiyanak.transform.localScale = tiyanakScale;

        Animator anim = tiyanak.GetComponentInChildren<Animator>();
        if (anim == null && animatorController != null) anim = tiyanak.AddComponent<Animator>();
        if (anim != null)
        {
            if (animatorController != null) anim.runtimeAnimatorController = animatorController;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (anim.isActiveAndEnabled && anim.runtimeAnimatorController != null) anim.Play(animState, 0, 0f);
            anim.Update(0f); // pose the bones before measuring the face
        }

        foreach (var smr in tiyanak.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;
        return tiyanak;
    }

    Light MakeFaceLight()
    {
        var go = new GameObject("Jumpscare Face Light");
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 1.5f;
        light.intensity = faceLightIntensity;
        light.color = faceLightColor;
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.ForcePixel;
        return light;
    }

    // Puts Omar on the ground at the respawn point, facing its blue arrow
    void MoveToRespawn()
    {
        if (respawnPoint == null) return;

        var cc = player.GetComponent<CharacterController>();
        Vector3 pos = respawnPoint.position;

        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null) pos.y = Mathf.Max(pos.y, terrain.SampleHeight(pos) + terrain.transform.position.y);

        if (cc != null)
        {
            // Lift him so the bottom of his capsule sits on the ground
            float bottomOfCapsule = (cc.center.y - cc.height * 0.5f) * player.transform.lossyScale.y;
            pos.y += -bottomOfCapsule + cc.skinWidth + 0.02f;
            cc.enabled = false;
        }

        float yaw = respawnPoint.eulerAngles.y;
        player.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        Physics.SyncTransforms();
        if (cc != null) cc.enabled = true;
        player.SetLookAngles(yaw, 0f);
    }

    void PlayClip(AudioClip clip)
    {
        if (clip == null) return;
        var go = new GameObject("Jumpscare Sound");
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = volume;
        src.spatialBlend = 0f;
        src.Play();
        Destroy(go, clip.length + 0.1f);
    }

    static GameObject BuildBlackScreen(out Image image)
    {
        var go = new GameObject("Jumpscare Black");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32600;

        var imageGo = new GameObject("Black", typeof(RectTransform));
        imageGo.transform.SetParent(go.transform, false);
        var rt = (RectTransform)imageGo.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        image = imageGo.AddComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;
        return go;
    }

    // The face: between the jaw and head bones, nudged forward and raised a little
    Vector3 FacePosition(Transform root)
    {
        Transform boneA = null;
        Transform boneB = null;
        foreach (var t in root.GetComponentsInChildren<Transform>())
        {
            if (boneA == null && t.name == faceBoneA) boneA = t;
            if (boneB == null && t.name == faceBoneB) boneB = t;
        }

        Vector3 raise = root.up * faceRaise;
        if (boneA != null && boneB != null)
            return Vector3.Lerp(boneA.position, boneB.position, 0.5f) + root.forward * 0.04f * root.lossyScale.z + raise;
        if (boneA != null) return boneA.position + raise;
        if (boneB != null) return boneB.position + raise;

        Renderer r = root.GetComponentInChildren<Renderer>();
        if (r != null) return r.bounds.center + Vector3.up * r.bounds.extents.y * 0.5f;
        return root.position + Vector3.up * 0.5f;
    }

    // Scene view: the zones (red) and the respawn point (green)
    void OnDrawGizmos()
    {
        if (zones != null)
        {
            Gizmos.color = new Color(0.9f, 0.1f, 0.1f, 0.25f);
            foreach (var zone in zones)
            {
                if (zone == null) continue;
                Bounds b = zone.bounds;
                if (b.size == Vector3.zero) continue;
                Gizmos.DrawCube(b.center, b.size);
            }
        }
        if (respawnPoint != null)
        {
            Gizmos.color = new Color(0.4f, 1f, 0.5f, 0.9f);
            Gizmos.DrawWireSphere(respawnPoint.position, 0.4f);
            Gizmos.DrawLine(respawnPoint.position, respawnPoint.position + respawnPoint.forward * 1.5f);
        }
    }
}
