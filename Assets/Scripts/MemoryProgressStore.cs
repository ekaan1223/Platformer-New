using System.Collections.Generic; // gives us List
using UnityEngine;                // gives us RuntimeInitializeOnLoadMethod

// MEMORY PROGRESS STORE
// Remembers which levels' MAIN memories the player has collected, across scene loads.
// "static" means there is exactly one of it, living outside any scene, so it survives LoadScene
// (a normal MonoBehaviour is destroyed with its scene). The boss level reads it (MemoryVariantSwitch) to decide
// which version of its memory to show.
// The list is also saved with PlayerPrefs, so it is still there after the game closes. "New Game" clears it (ResetAll).

public static class MemoryProgressStore
{
    private const string SaveKey = "MainMemoriesCollected"; // the name the list is saved under (the level ids with "|" between them)

    private static List<string> collectedMainLevels = new List<string>(); // the Level Ids whose main memory was collected

    // How many main memories were collected.
    public static int MainCollectedCount
    {
        get { return collectedMainLevels.Count; }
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
        PlayerPrefs.DeleteKey(SaveKey); // forget the saved list too
        PlayerPrefs.Save();             // write it to disk right away
    }

    // Runs once when the game starts (or Play is pressed): reads the saved list.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void LoadOnStart()
    {
        collectedMainLevels.Clear(); // start empty, also when Unity kept the old list from the last Play session

        string saved = PlayerPrefs.GetString(SaveKey, ""); // nothing saved = an empty text
        if (saved == "") return;                           // nothing to load

        collectedMainLevels.AddRange(saved.Split('|')); // cut the text at every "|" and fill the list
    }
}
