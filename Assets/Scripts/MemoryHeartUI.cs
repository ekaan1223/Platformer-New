using UnityEngine;    // gives us access to Unity classes (MonoBehaviour, Sprite, Debug, etc.)
using UnityEngine.UI; // gives us Image

// MEMORY HEART UI
// The heart on the screen that fills up as small memories are collected, and glows once the main memory is
// collected. It is on the PF_UI_MemoryHeart prefab, inside PF_MemoryTracker.
// It only listens to the tracker: the tracker knows nothing about this script.
// It is hidden in a level that needs no small memories.
//
// CHANGING THE PICTURES: open PF_UI_MemoryHeart and drag new sprites into the slots below. Or replace the
// image files in Assets/UI/Hud, keeping their names.

public class MemoryHeartUI : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    [Tooltip("The tracker of this level.")]
    [SerializeField] private LevelMemoryTracker tracker;
    [Tooltip("The Image that shows the heart.")]
    [SerializeField] private Image heartImage;

    [Header("Pictures")]
    [Tooltip("One picture per step. Element 0 = no memory yet, the last one = all small memories collected.")]
    [SerializeField] private Sprite[] heartSprites;
    [Tooltip("Shown after the main memory is collected. Empty = the last picture stays.")]
    [SerializeField] private Sprite mainCollectedSprite;

    // Start runs once, after every Awake.
    private void Start()
    {
        if (tracker == null || heartImage == null || heartSprites == null || heartSprites.Length == 0)
        {
            Debug.LogWarning(name + ": Tracker, Heart Image or Heart Sprites is not assigned, so the memory heart can't work.", this);
            return;
        }

        if (tracker.SmallRequired <= 0) // nothing to count in this level
        {
            heartImage.enabled = false;
            return;
        }

        ShowCount(tracker.SmallCollected, tracker.SmallRequired);
        tracker.SmallCountChanged += ShowCount;     // "when the count changes, call ShowCount"
        tracker.MainCollected += ShowMainCollected; // "when the main memory is collected, call ShowMainCollected"
    }

    // OnDestroy runs when the level unloads: stop listening.
    private void OnDestroy()
    {
        if (tracker == null) return;

        tracker.SmallCountChanged -= ShowCount;
        tracker.MainCollected -= ShowMainCollected;
    }

    // Picks the picture for this count (with 4 pictures and 3 memories: 0, 1, 2, 3).
    private void ShowCount(int collected, int required)
    {
        int lastPicture = heartSprites.Length - 1;
        int picture = collected * lastPicture / required; // works with any number of memories and pictures
        heartImage.sprite = heartSprites[Mathf.Clamp(picture, 0, lastPicture)];
    }

    // The main memory is collected: show the glowing heart.
    private void ShowMainCollected()
    {
        if (mainCollectedSprite != null) heartImage.sprite = mainCollectedSprite;
    }
}
