using System.Collections.Generic; // gives us List
using UnityEngine;                // gives us RuntimeInitializeOnLoadMethod

// MEMORY PROGRESS STORE
// Remembers every memory the player has collected in the whole game: the small ones and the main one of each level.
// "static" means there is exactly one of it, living outside any scene, so it survives LoadScene
// (a normal MonoBehaviour is destroyed with its scene). BossEnding reads it to choose the good or the bad ending.
// It is also saved with PlayerPrefs, so it is still there after the game closes. "New Game" clears it (ResetAll).
//
// A small memory is remembered as its level + the name of its object, e.g. "BossLevel/MemoryBall_02". So collecting the
// same one again (after dying) does not count twice, and the small memories of one level need different names.

public static class MemoryProgressStore
{
    private const string SaveKey = "MainMemoriesCollected"; // the name the list is saved under (the level ids with "|" between them)
    private const string SmallSaveKey = "SmallMemoriesCollected"; // the same for the small memories

    private static List<string> collectedMainLevels = new List<string>(); // the Level Ids whose main memory was collected

    private static List<string> collectedSmall = new List<string>(); // the small memories that were collected ("level/object name")

    // LevelMemoryTracker calls this when a small memory is collected.
    public static void MarkSmallCollected(string levelId, string memoryName)
    {
        string id = levelId + "/" + memoryName;
        if (collectedSmall.Contains(id)) return; // each memory only once

        collectedSmall.Add(id);                                               // remember it
        PlayerPrefs.SetString(SmallSaveKey, string.Join("|", collectedSmall)); // save the whole list as one text
        PlayerPrefs.Save();                                                   // write it to disk right away
    }

    // How many different small memories of this level were collected.
    public static int CountSmallCollected(string levelId)
    {
        int count = 0;
        for (int i = 0; i < collectedSmall.Count; i++)
        {
            if (collectedSmall[i].StartsWith(levelId + "/")) count++; // this one belongs to the level
        }
        return count;
    }

    // LevelMemoryTracker calls this when a main memory is collected.
    public static void MarkMainCollected(string levelId)
    {
        if (string.IsNullOrEmpty(levelId)) return;                         // no name: nothing to remember
        if (collectedMainLevels.Contains(levelId)) return; // each level only once

        collectedMainLevels.Add(levelId);                                      // remember it
        PlayerPrefs.SetString(SaveKey, string.Join("|", collectedMainLevels)); // save the whole list as one text
        PlayerPrefs.Save();                                                    // write it to disk right away
    }

    // True if this level's main memory was collected.
    public static bool IsMainCollected(string levelId)
    {
        return collectedMainLevels.Contains(levelId);
    }

    // True only if EVERY level id in the list has its main memory collected.
    public static bool AreAllCollected(string[] levelIds)
    {
        for (int i = 0; i < levelIds.Length; i++)
        {
            if (!collectedMainLevels.Contains(levelIds[i])) return false; // one is missing
        }
        return true;
    }

    // Forget everything (the "New Game" button).
    public static void ResetAll()
    {
        collectedMainLevels.Clear();
        collectedSmall.Clear();
        PlayerPrefs.DeleteKey(SaveKey);      // forget the saved lists too
        PlayerPrefs.DeleteKey(SmallSaveKey);
        PlayerPrefs.Save();                  // write it to disk right away
    }

    // Runs once when the game starts (or Play is pressed): reads the saved lists.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void LoadOnStart()
    {
        collectedMainLevels.Clear(); // start empty, also when Unity kept the old lists from the last Play session
        collectedSmall.Clear();

        string savedMain = PlayerPrefs.GetString(SaveKey, "");       // nothing saved = an empty text
        string savedSmall = PlayerPrefs.GetString(SmallSaveKey, "");

        if (savedMain != "") collectedMainLevels.AddRange(savedMain.Split('|')); // cut the text at every "|" and fill the list
        if (savedSmall != "") collectedSmall.AddRange(savedSmall.Split('|'));
    }
}
