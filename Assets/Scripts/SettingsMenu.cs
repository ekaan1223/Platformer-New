using UnityEngine;        // gives us access to Unity classes (MonoBehaviour, GameObject)
using UnityEngine.Events; // gives us UnityEvent, to tell others that the screen was closed

// SETTINGS MENU
// Sits on the settings screen prefab (PF_UI_SettingsScreen). The start screen and the pause menu of every level use the
// same prefab, so a change to the prefab shows up everywhere.
// The buttons on the screen call the public functions below (On Click). They are already set up in the prefab.

public class SettingsMenu : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    [Header("Tabs (only one is open at a time)")]
    public GameObject progressionTab; // the level progression tab
    public GameObject soundTab;       // the sound tab
    public GameObject creditsTab;     // the credits tab

    [Header("Events")]
    public UnityEvent onClosed; // fires when Exit is clicked (the pause menu uses it to come back)

    // OnEnable runs every time the screen opens: start without an open tab.
    private void OnEnable()
    {
        ShowTab(null);
    }

    // The "Level Progression" button.
    public void OpenProgression()
    {
        ShowTab(progressionTab);
    }

    // The "Sound" button.
    public void OpenSound()
    {
        ShowTab(soundTab);
    }

    // The "Credits" button.
    public void OpenCredits()
    {
        ShowTab(creditsTab);
    }

    // The "Exit" button: hides the settings screen.
    public void Close()
    {
        gameObject.SetActive(false);
        if (onClosed != null) onClosed.Invoke();
    }

    // Shows one tab and hides the others (null = hide all of them).
    private void ShowTab(GameObject tab)
    {
        SetTabOpen(progressionTab, tab);
        SetTabOpen(soundTab, tab);
        SetTabOpen(creditsTab, tab);
    }

    // Switches one tab on if it is the wanted one, off if it is not.
    private void SetTabOpen(GameObject tab, GameObject wantedTab)
    {
        if (tab == null)
        {
            Debug.LogWarning("Settings Menu: a tab is not assigned.", this);
            return;
        }

        tab.SetActive(tab == wantedTab);
    }
}
