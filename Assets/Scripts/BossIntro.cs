using System.Collections;      // gives us IEnumerator, for coroutines (code that runs over several frames)
using UnityEngine;             // gives us access to Unity classes (MonoBehaviour, Animator, etc.)
using UnityEngine.Events;      // gives us UnityEvent (the event lists you can fill in the Inspector)
using UnityEngine.InputSystem; // gives us InputAction, for the skip key

// BOSS INTRO
// The short scene that plays when the boss level opens (right after Level 3), before the fight starts.
// BossRoundFight starts it and waits until it is finished.
//
// How it works:
//   - The player can't move during the intro (its PlayerController is switched off for a moment).
//   - It goes through the "Shots" one by one. A shot is a camera object that is switched ON for some seconds.
//     Use Cinemachine Cameras with a higher Priority than the player's camera: Cinemachine blends to them
//     smoothly while they are on, and back to the player's camera when they are switched off.
//   - Optional: the boss's Animator gets a trigger (e.g. a roar), and events fire at the start and end.
//   - The skip key (Enter / gamepad A by default) jumps to the end. A player who died and retries never sees
//     the intro again (BossRoundFight skips it).

public class BossIntro : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    // One camera shot of the intro. [System.Serializable] lets Unity show it as a foldout in the Inspector.
    [System.Serializable]
    public class Shot
    {
        [Tooltip("The camera object switched on during this shot (e.g. a Cinemachine Camera looking at the boss). " +
                 "Leave it OFF in the scene.")]
        public GameObject cameraObject;
        [Min(0f)] public float seconds = 2f; // how long this shot lasts
    }

    [Header("Shots (in order)")]
    [SerializeField] private Shot[] shots;

    [Header("Boss animation (optional)")]
    [SerializeField] private Animator bossAnimator;
    [Tooltip("The Animator trigger fired when the intro starts (e.g. Roar). Empty = none.")]
    [SerializeField] private string bossTrigger = "Roar";

    [Header("Skip")]
    [Tooltip("Edit the bindings in the Inspector. Empty = Enter / gamepad A.")]
    [SerializeField] private InputAction skipAction = new InputAction("Skip Intro", InputActionType.Button);

    [Header("Events (title text, music, sound here)")]
    [SerializeField] private UnityEvent onIntroStarted;
    [SerializeField] private UnityEvent onIntroFinished;

    private bool skipRequested; // true once the skip key was pressed during the intro

    // Awake runs once: give the skip key its default buttons if none were set, and make sure every shot camera starts OFF.
    private void Awake()
    {
        if (skipAction.bindings.Count == 0)
        {
            skipAction.AddBinding("<Keyboard>/enter");
            skipAction.AddBinding("<Gamepad>/buttonSouth");
        }

        SetAllShotsActive(false);
    }

    // OnDisable runs when the script is switched off (or destroyed): stop listening to the skip key.
    private void OnDisable()
    {
        skipAction.performed -= OnSkipPerformed;
        skipAction.Disable();
    }

    // The Input System calls this when the skip key is pressed.
    private void OnSkipPerformed(InputAction.CallbackContext context)
    {
        skipRequested = true;
    }

    // Plays the whole intro. BossRoundFight runs it with "yield return StartCoroutine(intro.Play(player))" and waits.
    public IEnumerator Play(PlayerController player)
    {
        skipRequested = false;
        skipAction.performed += OnSkipPerformed;
        skipAction.Enable();

        if (player != null) player.enabled = false; // the player waits (no moving or attacking)
        if (bossAnimator != null && !string.IsNullOrEmpty(bossTrigger)) bossAnimator.SetTrigger(bossTrigger);
        if (onIntroStarted != null) onIntroStarted.Invoke();

        if (shots != null)
        {
            for (int i = 0; i < shots.Length && !skipRequested; i++)
            {
                Shot shot = shots[i];
                if (shot.cameraObject != null) shot.cameraObject.SetActive(true);

                float elapsed = 0f;
                while (elapsed < shot.seconds && !skipRequested) // wait for the shot, unless skipped
                {
                    elapsed += Time.deltaTime;
                    yield return null; // wait one frame
                }

                if (shot.cameraObject != null) shot.cameraObject.SetActive(false); // Cinemachine blends back / to the next shot
            }
        }

        SetAllShotsActive(false); // in case it was skipped in the middle of a shot

        skipAction.performed -= OnSkipPerformed;
        skipAction.Disable();

        if (player != null) player.enabled = true; // the player can move again
        if (onIntroFinished != null) onIntroFinished.Invoke();
    }

    // Switches every shot camera on or off.
    private void SetAllShotsActive(bool active)
    {
        if (shots == null) return;

        for (int i = 0; i < shots.Length; i++)
        {
            if (shots[i] != null && shots[i].cameraObject != null) shots[i].cameraObject.SetActive(active);
        }
    }
}
