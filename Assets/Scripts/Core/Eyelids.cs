using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// EYELIDS (helper, not a component)
// Used by: WakeUpSequence (eyes opening at the start of a day) and RestInBed (eyes closing at night).
// Does: two black bars over the screen, top and bottom, that close (1) or open (0).
public class Eyelids
{
    readonly GameObject canvasObject;
    readonly Image top;
    readonly Image bottom;

    public Eyelids()
    {
        canvasObject = new GameObject("Eyelids");
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32400; // above the game UI, below the day-title screen
        top = MakeBar("TopLid");
        bottom = MakeBar("BottomLid");
    }

    // 1 = fully closed, 0 = fully open
    public void Set(float closed)
    {
        float half = Mathf.Clamp01(closed) * 0.5f;
        top.rectTransform.anchorMin = new Vector2(0f, 1f - half - 0.02f);
        top.rectTransform.anchorMax = Vector2.one;
        bottom.rectTransform.anchorMin = Vector2.zero;
        bottom.rectTransform.anchorMax = new Vector2(1f, half + 0.02f);
    }

    // Smoothly opens/closes from one amount to another
    public IEnumerator Move(float from, float to, float time)
    {
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            Set(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / time)));
            yield return null;
        }
        Set(to);
    }

    public void Remove()
    {
        Object.Destroy(canvasObject);
    }

    Image MakeBar(string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(canvasObject.transform, false);
        var rt = (RectTransform)go.transform;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = false;
        return img;
    }
}
