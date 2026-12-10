using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// DUWENDE JUMPSCARE (Day 1 fail condition)
// Triggered by: Omar getting near Lola's house (Trigger Center) WITHOUT offering the biscuit first.
// Does: a duwende pops up right in his face (scream + laugh, camera shake, zoom), then cut to black.
// Triggers: Day1Progress.ResetDay() and Day 1 reloads from the start (with a fade-in).
public class DuwendeJumpscare : MonoBehaviour
{
    [Header("Player")]
    public OmarController player;
    [Tooltip("UI hidden during the scare (e.g. the mobile controls).")]
    public GameObject[] hideDuringScene;

    [Header("Trigger")]
    [Tooltip("Centre of the trigger area (e.g. Lola's front door).")]
    public Transform triggerCenter;
    [Tooltip("Omar within this many metres of the centre sets it off.")]
    public float triggerRadius = 10f;

    [Header("Duwende")]
    [Tooltip("The duwende model to pop up (a fresh copy is made).")]
    public GameObject duwendePrefab;
    [Tooltip("Animator controller for the copy. Use Duwende.controller.")]
    public RuntimeAnimatorController animatorController;
    public Vector3 duwendeScale = Vector3.one;
    [Tooltip("How far in front of the camera its face appears (metres).")]
    public float faceDistance = 0.8f;
    [Tooltip("The face is placed halfway between these two bones.")]
    public string faceBoneA = "Jaw";
    public string faceBoneB = "Head";
    [Tooltip("Animator state it plays while in Omar's face.")]
    public string animState = "Laugh";

    [Header("Scare")]
    public AudioClip scareSound;
    public AudioClip laughSound;
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("Seconds the face stays on screen before the cut to black.")]
    public float scareTime = 1.5f;
    [Tooltip("Degrees of camera shake.")]
    public float shake = 3.5f;
    [Tooltip("Field of view during the scare (lower = zoomed in).")]
    public float scareFov = 40f;
    [Tooltip("Dim light under its face so it can be seen at night.")]
    public float faceLightIntensity = 2.5f;
    public Color faceLightColor = new Color(0.75f, 0.9f, 0.7f);

    [Header("Day reset")]
    [Tooltip("Seconds of black before Day 1 starts over.")]
    public float blackHold = 1.5f;
    [Tooltip("Seconds the restarted day takes to fade in.")]
    public float reloadFadeIn = 3f;

    bool fired;

    void Update()
    {
        if (fired || player == null || !player.enabled || triggerCenter == null) return;
        if (Day1Progress.BiscuitOffered) return; // Omar respected the duwendes: safe

        Vector3 offset = player.transform.position - triggerCenter.position;
        offset.y = 0f;
        if (offset.magnitude <= triggerRadius) StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        fired = true;
        player.enabled = false;
        UIFade.HideAll(hideDuringScene);

        Transform camT = player.cameraTransform;
        Camera cam = camT.GetComponent<Camera>();
        float startFov = cam.fieldOfView;
        Quaternion bodyRotation = player.transform.rotation;
        Quaternion camRotation = camT.localRotation;
        Vector3 camPos = camT.position;
        Vector3 forward = camT.forward;

        // 1. Make the duwende and a small light under its face
        GameObject duwende = null;
        Light faceLight = null;
        Vector3 faceOffset = Vector3.zero;
        if (duwendePrefab != null)
        {
            duwende = SpawnDuwende(camPos, forward);
            faceOffset = FacePosition(duwende.transform) - duwende.transform.position;
            faceLight = MakeFaceLight();
        }

        PlayClip(scareSound);
        PlayClip(laughSound);

        // 2. Face in Omar's face, with shake and zoom
        for (float t = 0f; t < scareTime; t += Time.deltaTime)
        {
            // Pops in from a bit further away, then creeps closer
            float distance;
            if (t < 0.12f) distance = Mathf.Lerp(faceDistance * 1.6f, faceDistance, t / 0.12f);
            else distance = Mathf.Lerp(faceDistance, faceDistance * 0.8f, (t - 0.12f) / Mathf.Max(0.01f, scareTime - 0.12f));

            if (duwende != null)
            {
                Vector3 face = camPos + forward * distance;
                duwende.transform.position = face - faceOffset;
                faceLight.transform.position = face - forward * (distance * 0.55f) + Vector3.down * 0.2f; // lights it from under the chin
            }

            // Hard shake that eases off a little, plus a zoom punch
            float strength = shake * Mathf.Lerp(1f, 0.5f, t / scareTime);
            player.transform.rotation = bodyRotation * Quaternion.Euler(0f, Random.Range(-strength, strength), 0f);
            camT.localRotation = camRotation * Quaternion.Euler(Random.Range(-strength, strength), 0f, Random.Range(-strength, strength) * 0.5f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, scareFov, 1f - Mathf.Exp(-20f * Time.deltaTime));
            yield return null;
        }

        // 3. Cut to black and clean up
        GameObject black = BuildBlackScreen();
        if (duwende != null) Destroy(duwende);
        if (faceLight != null) Destroy(faceLight.gameObject);
        camT.localRotation = camRotation;
        player.transform.rotation = bodyRotation;
        cam.fieldOfView = startFov;
        yield return new WaitForSecondsRealtime(blackHold);

        // 4. The day starts over
        Day1Progress.ResetDay();
        SceneFader.LoadSceneWithFadeIn(SceneManager.GetActiveScene().name, reloadFadeIn);
        Destroy(black, 1f); // the fader's own black screen takes over
    }

    GameObject SpawnDuwende(Vector3 camPos, Vector3 forward)
    {
        // Facing back toward Omar
        Vector3 back = -forward;
        back.y = 0f;
        Quaternion rotation = Quaternion.LookRotation(back.sqrMagnitude > 0.0001f ? back : -player.transform.forward);

        GameObject duwende = Instantiate(duwendePrefab, camPos + forward * 3f, rotation);
        duwende.name = "Duwende (Jumpscare)";
        duwende.transform.localScale = duwendeScale;

        Animator anim = duwende.GetComponentInChildren<Animator>();
        if (anim == null && animatorController != null) anim = duwende.AddComponent<Animator>();
        if (anim != null)
        {
            if (animatorController != null) anim.runtimeAnimatorController = animatorController;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (anim.isActiveAndEnabled && anim.runtimeAnimatorController != null) anim.Play(animState, 0, 0f);
        }

        foreach (var smr in duwende.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;
        if (anim != null) anim.Update(0f); // pose the bones before measuring where the face is
        return duwende;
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
        light.renderMode = LightRenderMode.ForcePixel; // always a real light, even on phones
        return light;
    }

    void PlayClip(AudioClip clip)
    {
        if (clip == null) return;
        var go = new GameObject("Jumpscare Sound");
        DontDestroyOnLoad(go); // the scream keeps going into the black screen
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = volume;
        src.spatialBlend = 0f;
        src.Play();
        Destroy(go, clip.length + 0.1f);
    }

    static GameObject BuildBlackScreen()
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

        var image = imageGo.AddComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;
        return go;
    }

    // The face: between the jaw and head bones, nudged a little forward
    Vector3 FacePosition(Transform root)
    {
        Transform boneA = null;
        Transform boneB = null;
        foreach (var t in root.GetComponentsInChildren<Transform>())
        {
            if (boneA == null && t.name == faceBoneA) boneA = t;
            if (boneB == null && t.name == faceBoneB) boneB = t;
        }

        if (boneA != null && boneB != null)
            return Vector3.Lerp(boneA.position, boneB.position, 0.5f) + root.forward * 0.04f * root.lossyScale.z;
        if (boneA != null) return boneA.position;
        if (boneB != null) return boneB.position;

        // No bones found: upper part of the model
        Renderer r = root.GetComponentInChildren<Renderer>();
        if (r == null) return root.position + Vector3.up;
        return r.bounds.center + Vector3.up * r.bounds.extents.y * 0.5f;
    }

    // Red circle in the Scene view showing the trigger range
    void OnDrawGizmos()
    {
        if (triggerCenter == null) return;
        Gizmos.color = new Color(0.8f, 0.1f, 0.1f, 0.9f);
        Vector3 center = triggerCenter.position;
        const int segments = 48;
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * Mathf.PI * 2f / segments;
            float a1 = (i + 1) * Mathf.PI * 2f / segments;
            Gizmos.DrawLine(center + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * triggerRadius,
                            center + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * triggerRadius);
        }
    }
}
