using UnityEngine;

public class LabNoteProp : MonoBehaviour
{
    public string noteId = "wire";

    public void ReadNote()
    {
        if (DialogueManager.Instance == null || DialogueManager.Instance.IsDialogueRunning) return;
        DialogueManager.Instance.StartDialogue(CampusStoryDirector.GetLabNoteLines(noteId));
    }
}
