using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public enum DialogueDisplayMode
{
    Auto,
    Narrator,
    Character
}

public enum CutsceneEventType
{
    None,
    MoveNpc,
    FaceNpc,
    CameraPan,
    CameraReturnToPlayer,
    CameraZoom,
    CameraShake,
    Wait,
    LaunchMinigame,
    SetObjectActive
}

public enum CutsceneEventTiming
{
    BeforeLine,
    AfterLine
}

[System.Serializable]
public class DialogueCutsceneEvent
{
    public CutsceneEventType type = CutsceneEventType.None;
    public CutsceneEventTiming timing = CutsceneEventTiming.BeforeLine;
    public string targetName = "";
    public Vector2 targetPosition;
    public Vector2 lookDirection = Vector2.left;
    public float duration = 0.6f;
    public float value = 5f;
    public string stringArg = "";
    public bool boolValue = true;
    public bool waitForCompletion = true;
}

[System.Serializable]
public class DialogueChoiceOption
{
    public string choiceText = "Option";
    public int jumpToLineIndex = -1;
}

[System.Serializable]
public class DialogueLine
{
    public string speakerName = "Name";
    public Sprite speakerPortrait;
    public DialogueDisplayMode displayMode = DialogueDisplayMode.Auto;
    public string expression = "neutral";

    [TextArea(2, 5)]
    public string sentence = "";
    public float typingSpeed = 0.03f;

    public UnityEvent onLineEndEvent = new UnityEvent();
    public List<DialogueCutsceneEvent> cutsceneEvents = new List<DialogueCutsceneEvent>();

    // kept hidden so existing scene yaml stays valid while choices stay disabled
    [HideInInspector] public bool hasChoices = false;
    [HideInInspector] public List<DialogueChoiceOption> choices = new List<DialogueChoiceOption>();
}
