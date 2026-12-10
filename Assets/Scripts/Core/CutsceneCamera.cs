using UnityEngine;

// CUTSCENE CAMERA (helper, not a component)
// Used by: every cutscene script that turns Omar's view toward something
//          (talks, the anthill offering, the well, Lola at the clothesline...).
// Does: remembers where Omar was looking, smoothly turns/zooms his camera to a point,
//       and hands the view back to the player afterwards.
public class CutsceneCamera
{
    public readonly OmarController player;
    public readonly Transform camT;
    public readonly Camera cam;
    public readonly float startFov;
    public float yaw;
    public float pitch;

    // Call this when the cutscene starts (Omar should already be disabled)
    public CutsceneCamera(OmarController player)
    {
        this.player = player;
        camT = player.cameraTransform;
        cam = camT.GetComponent<Camera>();
        startFov = cam.fieldOfView;
        yaw = player.transform.eulerAngles.y;
        pitch = camT.localEulerAngles.x;
        if (pitch > 180f) pitch -= 360f;
    }

    // Call every frame: eases the view toward "point" and the zoom toward "fov"
    public void LookAt(Vector3 point, float fov, float sharpness)
    {
        float k = 1f - Mathf.Exp(-sharpness * Time.deltaTime);
        Vector3 dir = point - camT.position;

        float wantYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        float wantPitch = -Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        wantPitch = Mathf.Clamp(wantPitch, player.minPitch, player.maxPitch);

        yaw = Mathf.LerpAngle(yaw, wantYaw, k);
        pitch = Mathf.Lerp(pitch, wantPitch, k);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, k);

        player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        camT.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    // Puts the zoom back to normal and tells Omar's controller where he is looking now
    public void HandBack()
    {
        cam.fieldOfView = startFov;
        player.SetLookAngles(yaw, pitch);
    }

    // Where a character's head is (humanoid head bone, or near the top of the model)
    public static Vector3 HeadOf(Transform who)
    {
        var anim = who.GetComponentInChildren<Animator>();
        if (anim != null && anim.isHuman)
        {
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null) return head.position;
        }
        var r = who.GetComponentInChildren<Renderer>();
        if (r == null) return who.position + Vector3.up * 1.5f;
        return r.bounds.center + Vector3.up * r.bounds.extents.y * 0.7f;
    }
}
