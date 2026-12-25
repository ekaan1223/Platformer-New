using UnityEngine;             // gives us access to Unity classes (MonoBehaviour, Collider, AudioSource, etc.)
using UnityEngine.Events;      // gives us UnityEvent, for the Inspector event list
using UnityEngine.InputSystem; // gives us InputAction, for the interact button

// INTERACTABLE
// Put this on any object the player should be able to interact with (a sign, a radio, a statue...).
// Stand close to it and press the interact button (E / gamepad Y by default): its interaction plays.
// (Gamepad Y, not X: X swings the sword. Y is also the dialogue skip button, just like E is on the keyboard.)
// WHAT happens is not in this script: drag an InteractionData asset into "Interaction" (it holds the sound and the text).
// Careful: that asset is SHARED. Every object with the same asset in its slot plays the same sound and text.
// Memory balls leave the slot empty: each ball has its own text in Memory Small / Memory Main > Collect Dialogue.
// The texts are shown by the scene's DialoguePlayer, so the scene needs one (it already does if dialogue works there).
//
// "CLOSE" = the player's body touches the Zone collider. Any collider works (Box, Sphere, Capsule...).
// Easiest setup: add a Box Collider, tick "Is Trigger" (so the player can walk into it) and make it a bit
// bigger than the object. Leave "Is Trigger" off if the object's own solid collider should be the zone
// (then the player has to walk right up against it).

public class Interactable : MonoBehaviour // MonoBehaviour = a script Unity can put on an object and call every frame
{
    [Tooltip("Shared asset: every object that uses the same one plays the same sound and text. " +
             "Memory balls leave this empty, their text goes in Memory Small / Memory Main > Collect Dialogue.")]
    public InteractionData interaction;   // what happens when the player interacts (empty = only the events below run)
    public Collider zone;                 // how close the player must be. Empty = the first collider on this object
    public bool interactOnlyOnce = false; // ON = works the first time only. OFF = works every time the button is pressed

    [Header("Prompt (optional)")]
    public DialogueData prompt; // a conversation shown when the player comes close, e.g. "Press E to read". Empty = no prompt
    public bool promptShowsBorder = false; // OFF = the prompt is shown without the border. ON = with the border, like normal dialogue

    [Header("Screen hint (optional)")]
    public string screenHint = ""; // a small text at the bottom of the screen while the player is close, e.g. "E to collect". Empty = none

    [Header("Walking away")]
    public bool stopWhenPlayerLeaves = true; // ON = the text and the sound stop when the player walks away. OFF = they keep playing
    [Min(0f)]                                // the Inspector never lets this go below 0
    public float leaveDistance = 0.5f;       // how far OUTSIDE the zone the player must go before they stop (meters). 0 = right at the edge

    [Header("Input (empty = E / gamepad Y)")]
    public InputAction interactAction = new InputAction("Interact", InputActionType.Button); // press to interact

    [Header("Events (hook animations / VFX here)")]
    public UnityEvent onInteracted; // fires every time the player interacts. E.g. open a chest lid, turn on a light

    private CharacterController player; // the player's body (found in Start)
    private bool playerInRange;         // true while the player touches the zone
    private bool hasInteracted;         // true after the first interaction (used by "Interact Only Once")
    private bool wasFarAway;            // true if the player was already far away last frame, so StopInteraction runs once per leave
    private AudioSource speaker;        // plays the interaction's sound (made in Awake)
    private bool hintShown;             // true while our screen hint is on screen

    // Awake runs once, when the object is created.
    private void Awake()
    {
        if (zone == null) zone = GetComponent<Collider>(); // no zone dragged in: use the collider on this object
        if (zone == null) Debug.LogError(name + ": Interactable needs a collider (Box, Sphere...) to know how close the player is.", this);

        speaker = gameObject.AddComponent<AudioSource>(); // make a speaker on this object for the sound
        speaker.playOnAwake = false;        // silent until the player interacts
        speaker.ignoreListenerPause = true; // keep playing even when a conversation pauses the other sounds

        if (interactAction.bindings.Count == 0) // no keys set in the Inspector: give default ones
        {
            interactAction.AddBinding("<Keyboard>/e");         // E on the keyboard
            interactAction.AddBinding("<Gamepad>/buttonNorth"); // Y on an Xbox pad, Triangle on a PlayStation pad (X is the sword)
        }
    }

    // Start runs once, after every object's Awake, so the player surely exists by now.
    private void Start()
    {
        PlayerController playerController = PlayerController.Current; // the player of this scene
        if (playerController != null) player = playerController.GetComponent<CharacterController>(); // we need its body
        else Debug.LogWarning(name + ": there is no player in the scene, so it can't be interacted with.", this);
    }

    // OnEnable runs when the script is switched on: start listening to the interact button.
    private void OnEnable()
    {
        interactAction.Enable();
    }

    // OnDisable runs when the script is switched off (or destroyed): stop listening.
    private void OnDisable()
    {
        interactAction.Disable();
        SetHint(false); // switched off or removed (e.g. a collected memory): take our hint off the screen
    }

    // Update runs every frame.
    private void Update()
    {
        if (zone == null || player == null) return; // no zone or no player (e.g. it died): nothing to do
        if (GamePause.IsMenuOpen) return;           // the pause menu is open: the button belongs to the menu

        Bounds zoneBox = zone.bounds;        // the zone's box, read once per frame instead of twice
        Bounds body = player.bounds;         // the box around the player's body
        body.Expand(player.skinWidth * 4f);  // a little bigger: the player always stops a hair away from solid colliders (its "skin")
        bool inRangeNow = zoneBox.Intersects(body); // does the player's body touch the zone this frame?
        if (inRangeNow && !playerInRange) PlayerCameClose();     // just walked in
        if (!inRangeNow && playerInRange) PlayerWentAway();      // just walked out
        playerInRange = inRangeNow;                              // remember it for the next frame

        body.Expand(leaveDistance * 2f); // grow the body box by Leave Distance on every side (Expand takes the total, so x2)
        bool farAway = !zoneBox.Intersects(body);                // even the bigger box misses the zone: the player is far away
        if (farAway && !wasFarAway && stopWhenPlayerLeaves) StopInteraction(); // stop the text and sound ONCE, on the frame the player goes far (not every frame after)
        wasFarAway = farAway;                                    // remember it for the next frame

        // The screen hint: on while the player is close, can still use it, and no other text is on screen.
        SetHint(playerInRange && !IsUsedUp() && !OtherTextIsShowing());

        if (!playerInRange) return;                        // the player is not close: the button does nothing
        if (!interactAction.WasPressedThisFrame()) return; // the button was not pressed this frame: nothing to do
        if (IsUsedUp()) return;                            // one-time interaction that was already used: do nothing
        if (OtherTextIsShowing()) return;                  // the real text is on screen: that press is for skipping it

        Interact(); // all checks passed: do the interaction
    }

    // Plays the interaction: the sound, the text and the event. Public so a UnityEvent (a button, a lever) can call it too.
    public void Interact()
    {
        bool hasEvents = onInteracted != null && onInteracted.GetPersistentEventCount() > 0; // is anything hooked up in the Inspector?
        if (interaction == null && !hasEvents) // no asset and no events: this object can't do anything
        {
            Debug.LogWarning(name + ": there is no Interaction asset and no event, so nothing happens.", this);
            return; // stop here
        }

        hasInteracted = true; // remember that it was used (for "Interact Only Once")
        wasFarAway = false;   // started from afar (a UnityEvent)? then the next far-away frame still stops it, like before

        if (PromptIsShowing()) DialoguePlayer.Current.Stop(); // close the "Press E" prompt to make room for the real text

        if (interaction != null && interaction.sound != null) speaker.PlayOneShot(interaction.sound, interaction.volume); // play the sound if there is one

        if (interaction != null && interaction.dialogue != null) // there is text to show
        {
            if (DialoguePlayer.Current != null) DialoguePlayer.Current.Play(interaction.dialogue, interaction.pauseGame); // show it
            else Debug.LogWarning(name + ": there is no DialoguePlayer in the scene, so the text can't show.", this); // no dialogue UI
        }

        if (onInteracted != null) onInteracted.Invoke(); // tell anything hooked up in the Inspector
    }

    // Shows or hides our screen hint. Only talks to InteractHint when the answer changes, not every frame.
    private void SetHint(bool show)
    {
        if (string.IsNullOrEmpty(screenHint)) return; // this object has no screen hint
        if (show == hintShown) return;  // already in that state: nothing to do
        hintShown = show;               // remember the new state
        if (show) InteractHint.Show(this, screenHint); // put "E to collect" on screen
        else InteractHint.Hide(this);                  // take it off (only if it is still ours)
    }

    // The player just came close: show the prompt (if there is one and it can still be used).
    private void PlayerCameClose()
    {
        if (prompt == null || IsUsedUp()) return;             // no prompt, or nothing left to interact with
        if (DialoguePlayer.Current == null) return;           // no dialogue UI in the scene: nowhere to show it
        DialoguePlayer.Current.Play(prompt, false, promptShowsBorder, true); // show it (false = never freeze the game for a prompt, true = it is a prompt: attacking stays allowed)
    }

    // Stops this object's sound and closes its text, if they are still going. Used when the player walks away.
    private void StopInteraction()
    {
        if (speaker.isPlaying) speaker.Stop(); // cut the interaction's sound

        if (interaction == null || interaction.dialogue == null) return; // this object has no text: nothing more to stop
        if (DialoguePlayer.Current == null) return;                       // no dialogue UI in the scene: nothing on screen
        if (DialoguePlayer.Current.CurrentDialogue == interaction.dialogue) DialoguePlayer.Current.Stop(); // only OUR text is closed
    }

    // The player just went away: close the prompt if it is still on screen.
    private void PlayerWentAway()
    {
        if (PromptIsShowing()) DialoguePlayer.Current.Stop(); // only OUR prompt is closed, never another conversation
    }

    // True if this was a one-time interaction and it was already used.
    private bool IsUsedUp()
    {
        return interactOnlyOnce && hasInteracted;
    }

    // True if OUR prompt is the conversation on screen right now.
    private bool PromptIsShowing()
    {
        return prompt != null && DialoguePlayer.Current != null && DialoguePlayer.Current.CurrentDialogue == prompt;
    }

    // True if some OTHER conversation (not our prompt) is on screen right now.
    private bool OtherTextIsShowing()
    {
        return DialoguePlayer.Current != null && DialoguePlayer.Current.IsPlaying && !PromptIsShowing();
    }
}
