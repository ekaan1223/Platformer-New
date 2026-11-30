using System.Collections; // gives us IEnumerator, for coroutines (code that runs over several frames)
using UnityEngine;        // gives us access to Unity classes (MonoBehaviour, Color, etc.)
using UnityEngine.UI;     // gives us Canvas, CanvasScaler and Image for the black overlay

// SCREEN FADER
// A black picture over the whole screen that can slowly appear (fade out to black) and disappear (fade back in).
// It builds its own overlay in Awake, so you only need to add the script. BossRoundFight adds one by itself
// if none is dragged in, and uses it to hide the teleport when the player falls off the path.
// Other scripts use it like this:  yield return StartCoroutine(fader.FadeTo(1f, 0.5f));  (1 = black, 0 = clear)

public class ScreenFader : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    [Tooltip("The colour the screen fades to.")]
    [SerializeField] private Color fadeColor = Color.black;

    private Image overlay;  // the full-screen picture (built in Awake)
    private float amount;   // how dark it is now: 0 = clear, 1 = fully covered

    // Awake runs once: build the canvas and the full-screen picture, fully clear.
    private void Awake()
    {
        GameObject canvasObject = new GameObject("Screen Fader Canvas");
        canvasObject.transform.SetParent(transform, false); // keep it under this object, tidy in the Hierarchy
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90; // over the game and the HUD, but UNDER the pause menu (100) and death screen (110)
        canvasObject.AddComponent<CanvasScaler>();

        GameObject imageObject = new GameObject("Fade");
        imageObject.transform.SetParent(canvasObject.transform, false);
        overlay = imageObject.AddComponent<Image>();
        overlay.raycastTarget = false; // never blocks mouse clicks on buttons
        RectTransform rect = overlay.rectTransform;
        rect.anchorMin = Vector2.zero; // stretch over the whole screen
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        SetAmount(0f); // start clear
    }

    // Slowly changes the darkness to 'target' (0 = clear, 1 = covered) in 'seconds'. Run it as a coroutine.
    public IEnumerator FadeTo(float target, float seconds)
    {
        float start = amount;
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.deltaTime; // stops while the game is paused, so the fade waits too
            SetAmount(Mathf.Lerp(start, target, elapsed / seconds));
            yield return null; // wait one frame
        }
        SetAmount(target); // exactly the target at the end
    }

    // Sets the darkness right away (0 = clear, 1 = covered).
    public void SetAmount(float value)
    {
        amount = Mathf.Clamp01(value);
        Color color = fadeColor;
        color.a = amount * fadeColor.a;
        overlay.color = color;
        overlay.enabled = amount > 0f; // fully clear: don't draw it at all
    }
}
