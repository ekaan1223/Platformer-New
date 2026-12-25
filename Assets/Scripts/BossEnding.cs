using System.Collections;          // gives us IEnumerator, for coroutines (code that runs over several frames)
using UnityEngine;                 // gives us access to Unity classes (MonoBehaviour, CanvasGroup, etc.)
using UnityEngine.Events;          // gives us UnityEvent (the event lists you can fill in the Inspector)
using UnityEngine.SceneManagement; // gives us SceneManager, to load the next scene

// BOSS ENDING
// Shows the good or the bad ending after the boss is defeated, then loads the next scene.
// Hook "Play" into the On Defeated event of BossRoundFight (and leave its Next Scene Name empty).
//
// Good ending: the player collected every memory in the "Needed For Good Ending" list. One missing = bad ending.
// Afterwards the game goes back to the start screen (Fallback Scene).
// The two screens are normal UI objects with a CanvasGroup. Edit their texts on the text objects in the scene.

// The memories one level must give for the good ending (one element of the list in the Inspector).
[System.Serializable] // lets Unity show it in the Inspector
public class LevelMemories
{
    public string sceneName;         // the level: the exact name of its scene
    [Min(0)] public int smallMemories; // how many small memories the player needs there
    public bool mainMemory;          // on = the main memory is needed too

    public LevelMemories(string sceneName, int smallMemories, bool mainMemory)
    {
        this.sceneName = sceneName;
        this.smallMemories = smallMemories;
        this.mainMemory = mainMemory;
    }
}

public class BossEnding : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    [Header("Which ending")]
    [Tooltip("Every memory in this list is needed for the good ending. The Boss Level has 2 small memories and no main one.")]
    [SerializeField] private LevelMemories[] neededForGoodEnding =
    {
        new LevelMemories("Level01", 3, true),
        new LevelMemories("Level02", 3, true),
        new LevelMemories("Level03", 3, true),
        new LevelMemories("BossLevel", 2, false)
    };

    [Header("Screens")]
    [SerializeField] private CanvasGroup goodScreen;
    [SerializeField] private CanvasGroup badScreen;
    [Tooltip("The player. They can't move any more when the screen appears.")]
    [SerializeField] private PlayerController player;
    [Tooltip("Seconds before the screen appears (time for the boss's defeat animation).")]
    [SerializeField, Min(0f)] private float delaySeconds = 3.5f;
    [Tooltip("Seconds the screen takes to appear.")]
    [SerializeField, Min(0f)] private float fadeSeconds = 1.5f;
    [Tooltip("Seconds the screen stays before the next scene loads.")]
    [SerializeField, Min(0f)] private float showSeconds = 8f;

    [Header("Scenes afterwards")]
    [Tooltip("Optional. Scene after the good ending. Empty = the Fallback Scene.")]
    [SerializeField] private string goodScene = "";
    [Tooltip("Optional. Scene after the bad ending. Empty = the Fallback Scene.")]
    [SerializeField] private string badScene = "";
    [SerializeField] private string fallbackScene = "StartScreen";

    [Header("Events (music / sound for the endings)")]
    [SerializeField] private UnityEvent onGoodEnding;
    [SerializeField] private UnityEvent onBadEnding;

    private bool playing; // true once an ending has started

    // Awake runs once: hide both screens and report empty boxes.
    private void Awake()
    {
        if (goodScreen == null) Debug.LogWarning(name + ": Good Screen is empty, so the good ending shows nothing.", this);
        else goodScreen.gameObject.SetActive(false);

        if (badScreen == null) Debug.LogWarning(name + ": Bad Screen is empty, so the bad ending shows nothing.", this);
        else badScreen.gameObject.SetActive(false);

        if (player == null) Debug.LogWarning(name + ": Player is empty, so the player can still move during the ending.", this);
    }

    // Called by the On Defeated event of BossRoundFight.
    public void Play()
    {
        if (playing) return; // only once
        playing = true;
        StartCoroutine(PlayEnding());
    }

    // True if every memory in the list was collected.
    private bool HasEveryMemory()
    {
        bool complete = true;
        for (int i = 0; i < neededForGoodEnding.Length; i++)
        {
            LevelMemories level = neededForGoodEnding[i];
            int small = MemoryProgressStore.CountSmallCollected(level.sceneName);
            bool main = MemoryProgressStore.IsMainCollected(level.sceneName);

            if (Application.isEditor) Debug.Log("Ending: " + level.sceneName + " small " + small + "/" + level.smallMemories + ", main memory: " + main, this);

            if (small < level.smallMemories) complete = false;    // a small memory is missing
            if (level.mainMemory && !main) complete = false;      // the main memory is missing
        }
        return complete;
    }

    private IEnumerator PlayEnding()
    {
        bool good = HasEveryMemory();
        yield return new WaitForSeconds(delaySeconds);

        if (player != null) player.enabled = false; // no more moving

        CanvasGroup screen = badScreen;
        UnityEvent ending = onBadEnding;
        string sceneName = badScene;
        if (good)
        {
            screen = goodScreen;
            ending = onGoodEnding;
            sceneName = goodScene;
        }
        if (ending != null) ending.Invoke();

        // Fade the screen in.
        if (screen != null)
        {
            screen.alpha = 0f;
            screen.gameObject.SetActive(true);
            float elapsed = 0f;
            while (elapsed < fadeSeconds)
            {
                elapsed += Time.deltaTime;
                screen.alpha = Mathf.Clamp01(elapsed / fadeSeconds);
                yield return null; // wait one frame
            }
            screen.alpha = 1f;
        }
        yield return new WaitForSeconds(showSeconds);

        if (string.IsNullOrEmpty(sceneName)) sceneName = fallbackScene;
        if (!Application.CanStreamedLevelBeLoaded(sceneName)) // not in the Build Profiles scene list, or switched off there
        {
            Debug.LogError(name + ": the scene '" + sceneName + "' is not switched on in the Build Profiles scene list.", this);
            yield break;
        }
        GamePause.ResetAll(); // the next scene must not start frozen
        Cursor.lockState = CursorLockMode.None; // free the mouse, so the start screen's buttons can be clicked
        Cursor.visible = true;
        SceneManager.LoadScene(sceneName);
    }
}
