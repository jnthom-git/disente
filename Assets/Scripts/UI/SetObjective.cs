using UnityEngine;

// SET OBJECTIVE (objects under Events/Objectives, e.g. Obj_FindLola)
// Triggered by: a dialogue's "On Finished" event calling Apply() or ClearObjective().
// Triggers: shows this text in the OBJECTIVE box (top right), or hides the box.
public class SetObjective : MonoBehaviour
{
    public LocalizedText objective;

    public void Apply()
    {
        ObjectiveHUD.Show(objective);
    }

    public void ClearObjective()
    {
        ObjectiveHUD.Clear();
    }
}
