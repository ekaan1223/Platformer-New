using UnityEngine; // gives us access to Unity classes (PlayerPrefs)

// LEVEL PROGRESS STORE
// Remembers which levels the player has reached, also after the game closes (PlayerPrefs).
// PauseMenu calls MarkReached when a level starts. The Level Progression screen (LevelProgressionMenu) reads it.
// "New Game" on the start screen deletes all PlayerPrefs, so it forgets this too.
//
// "static" = there is exactly one of it, it lives outside any scene and needs no object in the scene.

public static class LevelProgressStore
{
    private const string KeyStart = "LevelReached_"; // each level is saved as this + its scene name, e.g. "LevelReached_Level01"

    // Remembers that the player has been in this level.
    public static void MarkReached(string sceneName)
    {
        if (WasReached(sceneName)) return; // already saved: nothing to do

        PlayerPrefs.SetInt(KeyStart + sceneName, 1); // 1 = reached
        PlayerPrefs.Save();                          // write it to disk right away
    }

    // True if the player has been in this level.
    // The level saved with "Save Game" counts too, so saves made before this script existed still work.
    public static bool WasReached(string sceneName)
    {
        if (PlayerPrefs.GetInt(KeyStart + sceneName, 0) == 1) return true;
        return PlayerPrefs.GetString(PauseMenu.SavedLevelKey, "") == sceneName;
    }
}
