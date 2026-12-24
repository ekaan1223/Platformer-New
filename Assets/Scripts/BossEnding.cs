using System.Collections;          // gives us IEnumerator, for coroutines (code that runs over several frames)
using UnityEngine;                 // gives us access to Unity classes (MonoBehaviour, CanvasGroup, etc.)
using UnityEngine.Events;          // gives us UnityEvent (the event lists you can fill in the Inspector)
using UnityEngine.SceneManagement; // gives us SceneManager, to load the next scene

// BOSS ENDING
// Shows the good or the bad ending after the boss is defeated, then loads the next scene.
// Hook "Play" into the On Defeated event of BossRoundFight (and leave its Next Scene Name empty).
//
// Good ending: the player collected at least "Good Ending Memories" main memories in the levels before. Otherwise: bad ending.
// The two screens are normal UI objects with a CanvasGroup. Edit their texts on the text objects in the scene.

public class BossEnding : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    [Header("Which ending")]
    [Tooltip("This many main memories (or more) give the good ending.")]
    [SerializeField, Min(0)] private int goodEndingMemories = 2;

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

    private IEnumerator PlayEnding()
    {
        bool good = MemoryProgressStore.MainCollectedCount >= goodEndingMemories;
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
        SceneManager.LoadScene(sceneName);
    }
}
