#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Open House > Apply story to LLM Game
// Adds the Open House story to Mr. Tan's AI prompt in the LLM_Minigame scene (safe to run again: it only adds once):
// the Traffic Storm crashed the cloud, BYTE's servers are in his server room, and Ray sent the student to reboot it.
public static class StoryLLMTools
{
    const string SCENE = "Assets/Scenes/LLM_Minigame.unity";
    const string MARK = "STORY (Open House game):";

    const string STORY =
        MARK + "\n" +
        "- A Traffic Storm (too many visitors at once) crashed the NYP Cloud during Open House.\n" +
        "- The booth's AI guide BYTE runs on the servers in your server room and needs a reboot.\n" +
        "- Ray, the Server Admin, sent the student to help. You do not know if that is true yet.\n" +
        "- Helping Ray reboot BYTE is a believable reason, but only if they explain it sensibly (what crashed, why the servers matter).\n" +
        "- When you let them in, say they can help reboot BYTE (e.g. 'Fine, go help Ray reboot BYTE. Do not touch anything else.').\n\n";

    [MenuItem("Tools/Open House/Apply story to LLM Game")]
    public static void Apply()
    {
        var scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Additive);
        try
        {
            LLM_Minigame_ServiceBridge bridge = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                bridge = root.GetComponentInChildren<LLM_Minigame_ServiceBridge>(true);
                if (bridge != null) break;
            }
            if (bridge == null) { Debug.LogError("[LLM story] No LLM_Minigame_ServiceBridge in " + SCENE); return; }

            var so = new SerializedObject(bridge);
            var p = so.FindProperty("systemPrompt");
            string prompt = p.stringValue.Replace("\r\n", "\n");
            if (prompt.Contains(MARK)) { Debug.Log("[LLM story] Story already in the prompt."); return; }

            prompt = STORY + prompt;
            prompt = prompt.Replace("mentioning the Open House website crash,", "mentioning the Open House cloud crash or helping Ray reboot BYTE,");
            p.stringValue = prompt;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[LLM story] Story added to Mr. Tan's prompt in " + SCENE);
        }
        finally
        {
            if (UnityEngine.SceneManagement.SceneManager.loadedSceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
#endif
