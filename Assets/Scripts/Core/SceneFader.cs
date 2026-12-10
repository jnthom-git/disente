using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// SCENE FADER (created by code, no scene setup)
// Called by: VideoSceneLoader (cutscene -> Day 1), SaveSystem.LoadSlot (loading a save).
// Does: puts a black screen over everything, loads the scene, then fades the black away
//       and deletes itself.
public class SceneFader : MonoBehaviour
{
    float fadeInDuration;
    Image overlay;

    public static void LoadSceneWithFadeIn(string sceneName, float fadeInDuration)
    {
        // A canvas that survives the scene change
        var go = new GameObject("SceneFader");
        DontDestroyOnLoad(go);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000; // above every other UI

        // Full-screen black image
        var imageGo = new GameObject("Black", typeof(RectTransform));
        imageGo.transform.SetParent(go.transform, false);
        var rt = (RectTransform)imageGo.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var fader = go.AddComponent<SceneFader>();
        fader.overlay = imageGo.AddComponent<Image>();
        fader.overlay.color = Color.black;
        fader.overlay.raycastTarget = false; // never blocks touches
        fader.fadeInDuration = fadeInDuration;
        fader.StartCoroutine(fader.LoadAndFade(sceneName));
    }

    IEnumerator LoadAndFade(string sceneName)
    {
        yield return SceneManager.LoadSceneAsync(sceneName);

        // Skip the first frame of the new scene, it often stutters
        yield return null;

        for (float t = 0f; t < fadeInDuration; t += Time.unscaledDeltaTime)
        {
            float a = 1f - Mathf.Clamp01(t / fadeInDuration);
            float smooth = a * a * (3f - 2f * a);
            overlay.color = new Color(0f, 0f, 0f, smooth);
            yield return null;
        }

        Destroy(gameObject);
    }
}
