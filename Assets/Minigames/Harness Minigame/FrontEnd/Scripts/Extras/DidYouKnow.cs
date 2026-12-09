using System;
using System.Collections.Generic;
using UnityEngine;

// "Did you know?" card shown at the end of every minigame (QuestNavigator.FinishQuest calls it).
// Facts come from OHContent.Facts; each fact shows once before any repeats.
public static class DidYouKnow
{
    static readonly List<int> bag = new List<int>();

    public static string NextFact()
    {
        var facts = OHContent.Facts;
        if (facts == null || facts.Length == 0) return "";
        if (bag.Count == 0) for (int i = 0; i < facts.Length; i++) bag.Add(i);
        int pick = UnityEngine.Random.Range(0, bag.Count);
        int idx = bag[pick]; bag.RemoveAt(pick);
        return facts[idx];
    }

    // shows a fact, then runs 'then' (e.g. go back to the map)
    public static void ShowThen(Action then, float lockSeconds = 2f)
    {
        var fact = NextFact();
        if (string.IsNullOrEmpty(fact)) { then?.Invoke(); return; }
        OHPopup.Show("DID YOU KNOW?", fact, null, lockSeconds, 0f, "Continue", then, new Color32(61, 220, 151, 255));
    }
}
