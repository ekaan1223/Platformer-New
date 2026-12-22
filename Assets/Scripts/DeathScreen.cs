using TMPro;                       // gives us TextMeshProUGUI and TMP_FontAsset, for the texts
using UnityEngine;                 // gives us access to Unity classes (MonoBehaviour, GameObject, Color, etc.)
using UnityEngine.Events;          // gives us UnityAction, the "function to call" a button gets
using UnityEngine.SceneManagement; // gives us SceneManager, to reload the level or load the saved one
using UnityEngine.UI;              // gives us Image, Button, Canvas pieces for the placeholder screen

// DEATH SCREEN ("YOU DIED")
// When the player dies, this waits a moment (so the death animation can play), freezes the game and shows
// "YOU DIED" with three buttons:
//   - Respawn       : starts this level again (in the boss fight you continue from the round you were in).
//   - Load Game     : loads the saved level (the same save as the pause menu's Save Game / Load Game).
//   - Save and Quit : saves the current level, then closes the game.
//
// It watches PlayerController.Current.IsDead by itself, so nothing has to be hooked up.
// Put it on the GameManager object (next to PauseMenu), so every level has it.
//
// PLACEHOLDER: if the "Death Panel" slot is EMPTY, this script builds a simple dark screen by itself (same look as
// the pause menu). When your real screen is ready, build it in the scene, drag it into the slot, and point its
// buttons (On Click) at the public functions below: Respawn, LoadGame, SaveAndQuit.

public class DeathScreen : MonoBehaviour // MonoBehaviour = a script Unity can put on an object and call every frame
{
    // True while the death screen is showing. PauseMenu reads it, so Esc can't open the pause menu on top of it.
    // "static" = one value for the whole game; it is set back to false whenever a level loads (Awake).
    public static bool IsOpen;

    [Header("Screen (empty = a simple placeholder is built)")]
    public GameObject deathPanel; // the "YOU DIED" UI. Hidden until the player dies

    [Header("Look of the placeholder screen")]
    [Tooltip("Font of the texts. Empty = the same font as the Pause Menu.")]
    public TMP_FontAsset font;
    [Min(1f)] public float buttonFontSize = 72f; // text size of the buttons
    public Color buttonBackground = new Color(0f, 0f, 0f, 0f); // colour behind each button (alpha 0 = see-through)

    [Header("Timing")]
    [Tooltip("Seconds between the player dying and the screen showing up (time for the death animation).")]
    [Min(0f)] public float showDelaySeconds = 2f;

    private bool isShowing;        // true once the screen is up
    private float deadTime;        // how long the player has been dead (counted in Update)
    private bool hadPlayer;        // true once a player was seen in this level
    private TextMeshProUGUI note;  // the small line under the buttons ("No saved game yet"), placeholder only
    private PauseMenu pauseMenu;   // the pause menu on this object (for its font, and to close it), found in Awake
    private CursorLocker cursorLocker; // frees the mouse for the buttons, found in Awake

    // Awake runs once, when the object is created (every time a level loads).
    private void Awake()
    {
        IsOpen = false; // a new level never starts with the death screen open

        pauseMenu = GetComponent<PauseMenu>();
        cursorLocker = GetComponent<CursorLocker>();
        if (cursorLocker == null) cursorLocker = FindFirstObjectByType<CursorLocker>(); // or anywhere in the scene

        if (font == null && pauseMenu != null) font = pauseMenu.font; // same font as the pause menu
        if (deathPanel == null) deathPanel = BuildPlaceholderScreen(); // no real screen yet: build the simple one
        deathPanel.SetActive(false); // hidden until the player dies
    }

    // OnDestroy runs when the level closes.
    private void OnDestroy()
    {
        IsOpen = false;
    }

    // Update runs every frame: wait for the player to die, then show the screen after the delay.
    private void Update()
    {
        if (isShowing) return; // already up: the buttons do the rest

        PlayerController player = PlayerController.Current;
        bool dead;
        if (player != null)
        {
            hadPlayer = true;
            dead = player.IsDead;
        }
        else dead = hadPlayer; // the player object was removed after dying (Damageable "destroy on death")

        if (!dead)
        {
            deadTime = 0f; // alive (or no player in this level): nothing to do
            return;
        }

        deadTime += Time.unscaledDeltaTime; // "unscaled" = still counts if something froze the game
        if (deadTime >= showDelaySeconds) Show();
    }

    // Shows the screen: closes the pause menu, freezes the game and frees the mouse.
    private void Show()
    {
        isShowing = true;
        IsOpen = true;

        if (pauseMenu != null && pauseMenu.IsPaused) pauseMenu.Continue(); // never two menus at once
        GamePause.SetMenuPause(true);                                      // freeze enemies, physics and sounds

        deathPanel.SetActive(true);
        if (note != null) note.text = "";
        if (cursorLocker != null) cursorLocker.UnlockForUI(); // free the mouse so the buttons can be clicked
    }

    // ---------- The buttons (public, so your real screen's buttons can call them from On Click) ----------

    // "Respawn": starts this level again.
    public void Respawn()
    {
        GamePause.ResetAll(); // the reloaded level must not start frozen or silent
        IsOpen = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // "Load Game": loads the saved level (saved by the pause menu's Save Game or by Save and Quit).
    public void LoadGame()
    {
        if (!PlayerPrefs.HasKey(PauseMenu.SavedLevelKey)) // nothing was ever saved
        {
            if (note != null) note.text = "No saved game yet";
            return; // stay on the death screen
        }

        GamePause.ResetAll(); // the loaded level must not start frozen or silent
        IsOpen = false;
        SceneManager.LoadScene(PlayerPrefs.GetString(PauseMenu.SavedLevelKey));
    }

    // "Save and Quit": remembers the current level, then closes the game.
    public void SaveAndQuit()
    {
        PlayerPrefs.SetString(PauseMenu.SavedLevelKey, SceneManager.GetActiveScene().name); // same save as the pause menu
        PlayerPrefs.Save(); // write it to disk right away

#if UNITY_EDITOR // this part only exists inside the Unity Editor
        UnityEditor.EditorApplication.isPlaying = false; // stop Play mode (Application.Quit does nothing in the Editor)
#else            // this part only exists in the built game
        Application.Quit(); // close the game
#endif
    }

    // ---------- Placeholder screen (only built when the slot is empty) ----------

    // Builds the simple death screen: a dark background, "YOU DIED", three buttons and a note line.
    private GameObject BuildPlaceholderScreen()
    {
        // The canvas: drawn on top of everything, scaled like a 1920 x 1080 screen.
        GameObject canvasObject = new GameObject("Placeholder Death Canvas");
        canvasObject.transform.SetParent(transform, false); // keep it under this object, tidy in the Hierarchy
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110; // above the pause menu (100)
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        canvasObject.AddComponent<GraphicRaycaster>(); // lets the mouse click the buttons

        // The full-screen dark background.
        GameObject screen = new GameObject("Placeholder Death Screen");
        screen.transform.SetParent(canvasObject.transform, false);
        Image background = screen.AddComponent<Image>();
        background.color = new Color(0f, 0f, 0f, 0.8f); // darker than the pause menu
        RectTransform rect = screen.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero; // stretch over the whole screen
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        TextMeshProUGUI title = MakeText(screen.transform, "YOU DIED", 96, 200);
        title.color = new Color(0.75f, 0.1f, 0.1f); // dark red

        MakeButton(screen.transform, "Respawn", 40, Respawn);
        MakeButton(screen.transform, "Load Game", -30, LoadGame);
        MakeButton(screen.transform, "Save and Quit", -100, SaveAndQuit);

        note = MakeText(screen.transform, "", 26, -170); // empty until Load Game finds no save

        return canvasObject; // the whole canvas is switched on and off
    }

    // Makes a centred line of text at height y (pixels from the middle of the screen).
    private TextMeshProUGUI MakeText(Transform parent, string words, float size, float y)
    {
        string objectName = words;
        if (objectName == "") objectName = "Note"; // the empty note line still needs a name in the Hierarchy
        GameObject textObject = new GameObject(objectName);
        textObject.transform.SetParent(parent, false);
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font; // Victorian Supremacy (or whatever is set)
        text.text = words;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(900f, 120f);
        rect.anchoredPosition = new Vector2(0f, y);
        return text;
    }

    // Makes a button with a label at height y that calls "onClick" when clicked.
    private void MakeButton(Transform parent, string label, float y, UnityAction onClick)
    {
        GameObject buttonObject = new GameObject(label + " Button");
        buttonObject.transform.SetParent(parent, false);
        Image image = buttonObject.AddComponent<Image>();
        image.color = buttonBackground; // see-through unless changed in the Inspector, like the pause menu
        Button button = buttonObject.AddComponent<Button>();
        button.onClick.AddListener(onClick);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(360f, 56f);
        rect.anchoredPosition = new Vector2(0f, y);

        TextMeshProUGUI text = MakeText(buttonObject.transform, label, buttonFontSize, 0f);
        text.rectTransform.sizeDelta = rect.sizeDelta; // as big as the button

        button.targetGraphic = text; // the background is see-through, so the text reacts to the mouse instead
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.6f); // text fades a little under the mouse, like on the start screen
        button.colors = colors;
    }
}
