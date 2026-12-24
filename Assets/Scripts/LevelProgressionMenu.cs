using UnityEngine;                 // gives us access to Unity classes (MonoBehaviour, Debug)
using UnityEngine.SceneManagement; // gives us SceneManager, to load the chosen level
using UnityEngine.UI;              // gives us Button

// LEVEL PROGRESSION MENU
// The Level Progression tab of the settings screen: one button per level. Levels the player has reached can be clicked
// and load that level. Later levels are dim and can't be clicked.
// Setup: fill "Scene Names" and "Buttons" in the same order (element 0 of one belongs to element 0 of the other), and make
// each button's On Click call LoadLevel with its number (0 = the first level).

public class LevelProgressionMenu : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    [Header("Levels, in the order they are played")]
    public string[] sceneNames; // the scenes (each must be in File > Build Profiles)
    public Button[] buttons;    // the button of each scene, in the same order

    // OnEnable runs every time the tab opens: show which levels are open right now.
    private void OnEnable()
    {
        if (buttons.Length != sceneNames.Length)
        {
            Debug.LogWarning("Level Progression: Scene Names and Buttons must have the same number of elements.", this);
            return;
        }

        bool isOpen = false; // becomes true at the last level the player reached

        // Go from the last level to the first: reaching a level also opens every level before it.
        for (int i = sceneNames.Length - 1; i >= 0; i--)
        {
            if (LevelProgressStore.WasReached(sceneNames[i])) isOpen = true;
            if (i == 0) isOpen = true; // the first level is always open

            if (buttons[i] == null) Debug.LogWarning("Level Progression: button " + i + " is not assigned.", this);
            else buttons[i].interactable = isOpen;
        }
    }

    // Called by the level buttons: loads that level from its start.
    public void LoadLevel(int number)
    {
        if (number < 0 || number >= sceneNames.Length) // the number on the button is wrong
        {
            Debug.LogWarning("Level Progression: there is no level number " + number + ".", this);
            return;
        }

        GamePause.ResetAll();                       // the loaded level must not start frozen or silent
        SceneManager.LoadScene(sceneNames[number]); // load the chosen level
    }
}
