using UnityEngine; // gives us access to Unity classes (MonoBehaviour, AudioLowPassFilter, etc.)

// DIALOGUE MUFFLE
// Makes the music and the other sounds a little muffled while a conversation has frozen the game, and clear again after it.
// Put it on the main camera (the object with the Audio Listener), add an Audio Low Pass Filter to the same object
// and drag that filter into "Filter". The voice lines of the conversation are not muffled.

public class DialogueMuffle : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    [Tooltip("The Audio Low Pass Filter on this camera.")]
    public AudioLowPassFilter filter;
    [Tooltip("How muffled the sound gets. Lower = more muffled. 22000 = not muffled at all.")]
    [Range(200f, 22000f)]
    public float muffledFrequency = 1200f;
    [Tooltip("How long the change takes, in seconds. 0 = at once.")]
    [Min(0f)]
    public float fadeSeconds = 0.4f;

    private const float ClearFrequency = 22000f; // the highest value of the filter: nothing is muffled
    private float amount; // 0 = clear, 1 = fully muffled

    // Awake runs once, when the object is created.
    private void Awake()
    {
        if (filter == null)
        {
            Debug.LogWarning(name + ": Dialogue Muffle has no Filter assigned, so the music is not muffled during conversations.", this);
            enabled = false; // nothing to do without a filter
            return;
        }

        filter.enabled = false; // the game starts with clear sound
    }

    // Update runs every frame, also while a conversation has frozen the game.
    private void Update()
    {
        float target = 0f;
        if (GamePause.IsDialogueFreezing) target = 1f;
        if (amount == target) return; // nothing changes: nothing to do

        // "unscaled" time keeps counting while the game is frozen.
        if (fadeSeconds <= 0f) amount = target;
        else amount = Mathf.MoveTowards(amount, target, Time.unscaledDeltaTime / fadeSeconds);

        filter.enabled = amount > 0f; // switched off while the sound is clear
        // The ear hears frequency in steps of "twice as high", so blend the logarithm. That sounds like an even change.
        filter.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(ClearFrequency), Mathf.Log(muffledFrequency), amount));
    }
}
