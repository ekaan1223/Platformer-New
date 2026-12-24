using UnityEngine; // gives us access to Unity classes (MonoBehaviour, Collider, BoxCollider, etc.)

// DIALOGUE TRIGGER
// An invisible box: when the player walks into it, a conversation plays.
// Put it on an empty object, drag a conversation asset (DialogueData) into "Dialogue", and size the Box Collider.
// The scene also needs ONE DialoguePlayer (the dialogue UI).

[RequireComponent(typeof(BoxCollider))] // Unity adds a Box Collider automatically if the object has none
public class DialogueTrigger : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    public DialogueData dialogue;   // the conversation to play
    public bool pauseGame = true;   // ON = the game freezes while the conversation plays. OFF = the player keeps playing
    public bool playOnlyOnce = true; // ON = plays the first time only. OFF = plays every time the player walks in

    private bool hasPlayed; // true after the conversation played once
    private bool isWaiting; // true while the player is in the box but another conversation is still on screen

    // Awake runs once, when the object is created.
    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true; // the box must never block the player, only notice them
    }

    // Unity calls this when something walks into the box.
    private void OnTriggerEnter(Collider other)
    {
        if (playOnlyOnce && hasPlayed) return;                          // already played once: do nothing
        if (!PlayerController.IsPlayer(other)) return;                  // not the player: ignore

        if (DialoguePlayer.Current == null) // no dialogue UI in the scene
        {
            Debug.LogWarning(name + ": there is no DialoguePlayer in the scene, so the conversation can't play.", this);
            return;
        }

        TryToPlay();
    }

    // Unity calls this again and again while something stays in the box.
    // Only used when another conversation (e.g. a memory's text) was on screen: ours starts as soon as that one ends.
    private void OnTriggerStay(Collider other)
    {
        if (!isWaiting) return;                                         // nothing is waiting: do nothing
        if (!PlayerController.IsPlayer(other)) return;                  // not the player: ignore
        if (DialoguePlayer.Current == null || DialoguePlayer.Current.IsPlaying) return; // still busy: keep waiting

        TryToPlay();
    }

    // Unity calls this when something walks out of the box.
    private void OnTriggerExit(Collider other)
    {
        if (PlayerController.IsPlayer(other)) isWaiting = false; // the player left: stop waiting
    }

    // Starts the conversation, or waits if another one is on screen.
    private void TryToPlay()
    {
        isWaiting = DialoguePlayer.Current.IsPlaying; // busy: OnTriggerStay tries again
        if (isWaiting) return;

        if (DialoguePlayer.Current.Play(dialogue, pauseGame)) hasPlayed = true; // started: remember it (false = the Dialogue slot is empty)
    }

    // Reset runs in the editor when the script is first added: make the box a trigger right away.
    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true; // so you can see in the Inspector that it is a trigger
    }
}
