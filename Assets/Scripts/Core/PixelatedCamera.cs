using UnityEngine;

// PIXELATED CAMERA (on Omar's camera)
// Triggered by: Unity when the camera turns on.
// Does: draws the 3D world at a lower resolution and stretches it to the screen
//       (retro look + faster on phones). The UI is drawn after, so it stays sharp.
[RequireComponent(typeof(Camera))]
public class PixelatedCamera : MonoBehaviour
{
    [Tooltip("Fraction of the screen resolution to render at. 0.5 = half.")]
    [Range(0.2f, 1f)] public float renderScale = 0.5f;

    [Tooltip("On: crisp square pixels. Off: soft, blurry upscale.")]
    public bool pointFilter = true;

    [Tooltip("Anti-aliasing on the small image. 1 = off.")]
    public int msaa = 2;

    [Tooltip("Render without HDR (cheaper).")]
    public bool disableHdr = true;

    Camera cam;
    Camera presenter;
    RenderTexture rt;
    int lastWidth;
    int lastHeight;

    // Other scripts (like the save screenshot) read the small image from here
    internal RenderTexture Output { get { return rt; } }

    void OnEnable()
    {
        cam = GetComponent<Camera>();
        if (disableHdr) cam.allowHDR = false;

        // A second camera that draws nothing itself, it only puts the small image on screen
        var go = new GameObject("PixelatedCamera Presenter");
        go.hideFlags = HideFlags.HideAndDontSave;
        presenter = go.AddComponent<Camera>();
        presenter.cullingMask = 0;
        presenter.clearFlags = CameraClearFlags.Nothing;
        presenter.depth = cam.depth + 1;
        presenter.allowHDR = false;
        presenter.allowMSAA = false;
        presenter.useOcclusionCulling = false;
        go.AddComponent<PixelatedCameraPresenter>().owner = this;

        MakeTexture();
    }

    void OnDisable()
    {
        if (cam != null) cam.targetTexture = null;
        if (presenter != null) Destroy(presenter.gameObject);
        FreeTexture();
    }

    void LateUpdate()
    {
        // Screen size changed (for example the phone rotated): make a new texture
        if (Screen.width != lastWidth || Screen.height != lastHeight) MakeTexture();

        if (rt != null) rt.filterMode = pointFilter ? FilterMode.Point : FilterMode.Bilinear;
    }

    void MakeTexture()
    {
        lastWidth = Screen.width;
        lastHeight = Screen.height;
        int w = Mathf.Max(1, Mathf.RoundToInt(lastWidth * renderScale));
        int h = Mathf.Max(1, Mathf.RoundToInt(lastHeight * renderScale));

        cam.targetTexture = null;
        FreeTexture();

        rt = new RenderTexture(w, h, 24, RenderTextureFormat.Default);
        rt.name = "PixelatedCamera RT";
        rt.antiAliasing = Mathf.ClosestPowerOfTwo(Mathf.Clamp(msaa, 1, 8));
        rt.filterMode = pointFilter ? FilterMode.Point : FilterMode.Bilinear;
        rt.useMipMap = false;
        rt.Create();

        cam.targetTexture = rt;
    }

    void FreeTexture()
    {
        if (rt == null) return;
        rt.Release();
        Destroy(rt);
        rt = null;
    }
}

// Lives on the hidden presenter camera: copies the small image onto the screen
public class PixelatedCameraPresenter : MonoBehaviour
{
    public PixelatedCamera owner;

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (owner != null && owner.Output != null) Graphics.Blit(owner.Output, dst);
        else Graphics.Blit(src, dst);
    }
}
