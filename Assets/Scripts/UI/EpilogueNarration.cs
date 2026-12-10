using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// EPILOGUE NARRATION (Epilogue scene, on the Narration object)
// Triggered by: the Epilogue scene starting (loaded after Day 3's black screen).
// Does: black screen, no sound. The paragraphs type out one after another (typewriter),
//       in the language picked in the menu (story text, like dialogue). When all text is shown it
//       holds for a few seconds, fades everything out, then loads the Main Menu.
public class EpilogueNarration : MonoBehaviour
{
    public TMP_Text text;
    [Tooltip("Each paragraph types out after the one before it; all stay on screen.")]
    public LocalizedText[] paragraphs =
    {
        new LocalizedText(
            "Bumalik si Omar sa bahay para sabihan niya ang lola nya na napatahimik na niya ang manananggal, pero di nya sinabi na si Josefina ang manananggal sa kadahilanan na baka magka problema pa lalo sa pamilya ng kanyang tatay.",
            "Omar went back home to tell his Lola that he had silenced the manananggal, but he didn't tell her that Josefina was the manananggal, because it might cause even more trouble for his father's family."),
        new LocalizedText(
            "Hinintay ni Omar mag umaga para sumakay sa bus pabalik sa Maynila.",
            "Omar waited for morning to catch the bus back to Manila.")
    };

    [Header("Timing")]
    public float startDelay = 1f;
    public float charsPerSecond = 30f;
    [Tooltip("Pause after each paragraph before the next one starts typing.")]
    public float paragraphPause = 1.2f;
    [Tooltip("Seconds the finished text stays on screen.")]
    public float holdTime = 5f;
    public float fadeTime = 3f;

    [Header("After")]
    public string nextScene = "Assets/Scenes/00 Main Menu/Main Menu.unity";

    void Start()
    {
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        // Build the whole text first (so lines don't jump while typing), then reveal it letter by letter
        Language lang = GameLanguage.Current;
        string full = "";
        int[] ends = new int[paragraphs.Length];
        for (int i = 0; i < paragraphs.Length; i++)
        {
            if (i > 0) full += "\n\n";
            full += paragraphs[i].Get(lang);
            ends[i] = full.Length;
        }
        text.text = full;
        text.maxVisibleCharacters = 0;
        text.alpha = 1f;

        yield return new WaitForSeconds(startDelay);

        float shown = 0f;
        for (int i = 0; i < paragraphs.Length; i++)
        {
            while (shown < ends[i])
            {
                shown = Mathf.Min(ends[i], shown + charsPerSecond * Time.deltaTime);
                text.maxVisibleCharacters = Mathf.FloorToInt(shown);
                yield return null;
            }
            if (i < paragraphs.Length - 1) yield return new WaitForSeconds(paragraphPause);
        }
        text.maxVisibleCharacters = full.Length;

        // Hold, fade out, Main Menu
        yield return new WaitForSeconds(holdTime);
        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            text.alpha = 1f - t / fadeTime;
            yield return null;
        }
        text.alpha = 0f;
        SceneManager.LoadScene(nextScene);
    }
}
