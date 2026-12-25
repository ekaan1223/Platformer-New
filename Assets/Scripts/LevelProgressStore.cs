using UnityEngine; // gives us access to Unity classes (PlayerPrefs)

// LEVEL PROGRESS STORE
// Remembers which levels the player has reached by playing, also after the game closes (PlayerPrefs).
// LevelPortal calls MarkReached when the player walks into the next level. Opening a scene directly in Unity does not
// count, so testing a level never unlocks it. The Level Progression screen (LevelProgressionMenu) reads it.
// "New Game" on the start screen deletes all PlayerPrefs, so it forgets this too.
//
// "static" = there is exactly one of it, it lives outside any scene and needs no object in the scene.

public static class LevelProgressStore
{
    private const string KeyStart = "LevelUnlocked_"; // each level is saved as this + its scene name, e.g. "LevelUnlocked_Level02"

    // Remembers that the player has reached this level.
    public static void MarkReached(string sceneName)
    {
        if (WasReached(sceneName)) return; // already saved: nothing to do

        PlayerPrefs.SetInt(KeyStart + sceneName, 1); // 1 = reached
        PlayerPrefs.Save();                          // write it to disk right away
    }

    // True if the player has reached this level.
    public static bool WasReached(string sceneName)
    {
        return PlayerPrefs.GetInt(KeyStart + sceneName, 0) == 1;
    }
}
