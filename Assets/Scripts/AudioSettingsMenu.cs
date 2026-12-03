using UnityEngine; // gives us access to Unity classes (AudioListener, PlayerPrefs, Mathf, RuntimeInitializeOnLoadMethod)

// AUDIO SETTINGS
// The ONE place that changes the volume of the whole game (AudioListener.volume).
// The volume slider and the mute tick box (SoundTab) call SetPercent and SetMuted.
// The volume and mute are saved with PlayerPrefs and applied when the game starts, before the first scene loads.
//
// "static" = there is exactly one of it, it lives outside any scene and needs no object in the scene.

public static class AudioSettingsMenu
{
    private const string VolumeKey = "MasterVolumePercent"; // the name the volume is saved under
    private const string MuteKey = "MasterMuted";           // the name mute is saved under

    private static int percent = 100; // the volume in percent (0 = silent, 100 = full)
    private static bool muted;        // true while the game is muted

    // The chosen volume in percent (0 to 100). Muting does not change it, so it comes back after unmuting.
    public static int Percent
    {
        get { return percent; }
    }

    // True while the game is muted.
    public static bool IsMuted
    {
        get { return muted; }
    }

    // Runs once when the game starts: reads the saved settings and applies them.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LoadOnStart()
    {
        percent = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, 100), 0, 100); // nothing saved = full volume
        muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;                       // nothing saved = not muted
        Apply();                                                           // set the real volume
    }

    // Sets the volume in percent. Changing the volume also turns mute off.
    public static void SetPercent(int newPercent)
    {
        percent = Mathf.Clamp(newPercent, 0, 100); // never below 0 or above 100
        muted = false;                             // so the change can be heard
        Apply();                                   // set the real volume
    }

    // Turns mute on or off.
    public static void SetMuted(bool newMuted)
    {
        muted = newMuted; // remember it (percent is not touched, so the old volume comes back)
        Apply();          // set the real volume
    }

    // Saves the volume and mute to disk. Called when the sound settings close, not on every little slider move.
    public static void Save()
    {
        int mutedNumber = 0;        // PlayerPrefs can't save a bool, so 0 = not muted...
        if (muted) mutedNumber = 1; // ...and 1 = muted

        PlayerPrefs.SetInt(VolumeKey, percent);   // store the volume
        PlayerPrefs.SetInt(MuteKey, mutedNumber); // store mute
        PlayerPrefs.Save();                       // write it to disk right away
    }

    // Sets the real volume of the game (0 to 1).
    private static void Apply()
    {
        if (muted) AudioListener.volume = 0f;       // muted: nothing can be heard
        else AudioListener.volume = percent / 100f; // not muted: the chosen volume
    }
}