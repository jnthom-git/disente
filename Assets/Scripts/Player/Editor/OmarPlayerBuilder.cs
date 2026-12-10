using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// OMAR PLAYER BUILDER (editor tool, not in the game)
// Triggered by: the menu Tools > Omar > Create Player.
// Does: makes a new Omar in the open scene: capsule + CharacterController + OmarController,
//       a first-person camera, and the mobile UI with the joystick.
public static class OmarPlayerBuilder
{
    const string UiFolder = "Assets/Project/Textures/UI";
    const string CirclePath = UiFolder + "/OmarCircle.png";

    [MenuItem("Tools/Omar/Create Player")]
    public static void CreatePlayer()
    {
        // Replace an existing Omar if the user agrees
        GameObject existing = GameObject.Find("Omar");
        if (existing != null)
        {
            bool replace = EditorUtility.DisplayDialog("Omar already exists",
                "An object named 'Omar' is already in this scene. Replace it with a fresh one?", "Replace", "Cancel");
            if (!replace) return;
            Undo.DestroyObjectImmediate(existing);
        }

        GameObject oldUi = GameObject.Find("OmarMobileUI");
        if (oldUi != null) Undo.DestroyObjectImmediate(oldUi);

        Sprite circle = GetCircleSprite();

        // The player body
        GameObject omar = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        omar.name = "Omar";
        omar.tag = "Player";
        omar.transform.position = Vector3.zero;
        omar.transform.localScale = new Vector3(2f, 2f, 2f);
        Object.DestroyImmediate(omar.GetComponent<CapsuleCollider>());
        omar.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        CharacterController cc = omar.AddComponent<CharacterController>();
        cc.height = 2f;
        cc.radius = 0.5f;
        cc.center = Vector3.zero;
        cc.slopeLimit = 45f;
        cc.stepOffset = 0.3f;
        cc.skinWidth = 0.05f;

        OmarController controller = omar.AddComponent<OmarController>();
        Undo.RegisterCreatedObjectUndo(omar, "Create Omar");

        // Warn about other main cameras
        foreach (Camera other in Object.FindObjectsByType<Camera>())
        {
            if (other.CompareTag("MainCamera"))
                Debug.LogWarning("Another camera tagged MainCamera exists: '" + other.name + "'. Disable or delete it.", other);
        }

        // First-person camera
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(omar.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 0.8f, 0.1f);
        Camera cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.fieldOfView = 70f;
        camGo.AddComponent<AudioListener>();

        // Mobile UI canvas
        GameObject canvasGo = new GameObject("OmarMobileUI", typeof(RectTransform));
        canvasGo.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        Undo.RegisterCreatedObjectUndo(canvasGo, "Create Omar UI");

        // Joystick area = left half of the screen
        RectTransform zone = NewRect("JoystickZone", canvasGo.transform);
        zone.anchorMin = Vector2.zero;
        zone.anchorMax = new Vector2(0.5f, 1f);
        zone.offsetMin = Vector2.zero;
        zone.offsetMax = Vector2.zero;
        zone.pivot = new Vector2(0.5f, 0.5f);
        VirtualJoystick joystick = zone.gameObject.AddComponent<VirtualJoystick>();

        RectTransform background = NewCircle("Background", zone, circle, 260f, new Color(1f, 1f, 1f, 0.2f));
        background.anchoredPosition = new Vector2(-220f, -240f);
        RectTransform handle = NewCircle("Handle", background, circle, 110f, new Color(1f, 1f, 1f, 0.6f));

        joystick.background = background;
        joystick.handle = handle;
        joystick.radius = 105f;

        controller.cameraTransform = camGo.transform;
        controller.joystick = joystick;

        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(omar.scene);
        Selection.activeGameObject = omar;
        Debug.Log("Omar created at (0,0,0) with first-person camera and mobile UI. Save the scene.");
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    static RectTransform NewCircle(string name, Transform parent, Sprite circle, float size, Color color)
    {
        RectTransform rt = NewRect(name, parent);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = Vector2.zero;

        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = circle;
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    // Makes the round joystick picture the first time, then reuses it
    static Sprite GetCircleSprite()
    {
        if (!AssetDatabase.IsValidFolder(UiFolder)) AssetDatabase.CreateFolder("Assets/Project/Textures", "UI");

        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), CirclePath);
        if (!File.Exists(fullPath))
        {
            WriteCirclePng(fullPath);
            AssetDatabase.ImportAsset(CirclePath);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(CirclePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(CirclePath);
    }

    static void WriteCirclePng(string fullPath)
    {
        const int size = 256;
        Color32[] pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;
        float radius = size * 0.5f - 2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                byte alpha = (byte)(Mathf.Clamp01(radius - distance + 0.5f) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels32(pixels);
        tex.Apply();
        File.WriteAllBytes(fullPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }
}
