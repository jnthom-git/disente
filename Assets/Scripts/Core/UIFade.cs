using System.Collections;
using UnityEngine;

// UI FADE (helper, not a component)
// Used by: cutscene scripts that hide the HUD (joystick, buttons) and bring it back after.
// Does: switches a UI object on and fades it in with a CanvasGroup.
public static class UIFade
{
    // Use with StartCoroutine(UIFade.In(hud))
    public static IEnumerator In(GameObject go, float time = 0.35f)
    {
        go.SetActive(true);
        var group = go.GetComponent<CanvasGroup>();
        if (group == null) group = go.AddComponent<CanvasGroup>();

        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / time;
            yield return null;
        }
        group.alpha = 1f;
    }

    // "You got: ..." item pop-up: fades in, stays, fades out (works while paused)
    public static IEnumerator ItemPopup(CanvasGroup popup, TMPro.TMP_Text text, string message, float showTime)
    {
        if (text != null) text.text = message;
        popup.gameObject.SetActive(true);

        for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime)
        {
            popup.alpha = t / 0.2f;
            yield return null;
        }
        popup.alpha = 1f;

        yield return new WaitForSecondsRealtime(showTime);

        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            popup.alpha = 1f - t / 0.4f;
            yield return null;
        }
        popup.alpha = 0f;
        popup.gameObject.SetActive(false);
    }

    // Hides every object in the list (null entries are skipped)
    public static void HideAll(GameObject[] list)
    {
        if (list == null) return;
        foreach (var go in list)
            if (go != null) go.SetActive(false);
    }

    // Fades every object in the list back in
    public static void ShowAll(MonoBehaviour owner, GameObject[] list)
    {
        if (list == null) return;
        foreach (var go in list)
            if (go != null) owner.StartCoroutine(In(go));
    }
}
