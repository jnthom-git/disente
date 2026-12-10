using UnityEngine;
using UnityEngine.SceneManagement;

// MAIN MENU (on MenuManager in the Main Menu scene)
// Triggered by: the PLAY button (On Click -> PlayGame).
// Triggers: loads the intro video scene, which then loads Day 1.
// (LOAD and OPTIONS just switch their panels on through the buttons' On Click lists.)
public class MainMenu : MonoBehaviour
{
    public string cutsceneSceneName = "VideoCutscene";

    public void PlayGame()
    {
        SceneManager.LoadScene(cutsceneSceneName);
    }
}
