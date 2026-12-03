using TMPro;          // gives us TextMeshProUGUI, for the number in the box
using UnityEngine;    // gives us access to Unity classes (MonoBehaviour)
using UnityEngine.UI; // gives us Slider and Toggle

// SOUND TAB
// The volume slider (with its number box) and the mute tick box. It sits on the "Sound Controls" prefab, which is used
// by the start screen's Sound tab and by the pause menu's Options screen.
// The slider calls SetVolume and the tick box calls SetMuted (already set up in the prefab).
// The volume itself is changed and saved by AudioSettingsMenu.

public class SoundTab : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    public Slider volumeSlider;       // the volume slider (0 to 100)
    public TextMeshProUGUI valueText; // the number in the box next to the slider
    public Toggle muteToggle;         // the mute tick box

    // OnEnable runs every time the screen opens: show the settings as they are right now.
    private void OnEnable()
    {
        ShowSettings();
    }

    // OnDisable runs every time the screen closes: save the settings.
    private void OnDisable()
    {
        AudioSettingsMenu.Save();
    }

    // Called by the slider while it moves.
    public void SetVolume(float value)
    {
        AudioSettingsMenu.SetPercent(Mathf.RoundToInt(value)); // change the volume (this also turns mute off)
        ShowSettings();                                        // update the number and the tick
    }

    // Called by the tick box: ticked = muted.
    public void SetMuted(bool isMuted)
    {
        AudioSettingsMenu.SetMuted(isMuted); // mute or unmute
        ShowSettings();                      // update the screen
    }

    // Puts the slider, the number and the tick in line with the settings.
    // "WithoutNotify" = change it without calling SetVolume / SetMuted again.
    private void ShowSettings()
    {
        volumeSlider.SetValueWithoutNotify(AudioSettingsMenu.Percent); // move the slider
        valueText.text = AudioSettingsMenu.Percent.ToString();         // write the number
        muteToggle.SetIsOnWithoutNotify(AudioSettingsMenu.IsMuted);    // tick or untick the box
    }
}