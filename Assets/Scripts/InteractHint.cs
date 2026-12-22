using TMPro;          // gives us TextMeshPro (TMP_Text, TextMeshProUGUI)
using UnityEngine;    // gives us access to Unity classes (MonoBehaviour, GameObject, Canvas, etc.)
using UnityEngine.UI; // gives us CanvasScaler

// INTERACT HINT
// The small "E to collect" text at the bottom of the screen.
// Nothing to set up in the scene: the first time an Interactable asks for it, it builds its own Canvas.
// Only one hint is on screen at a time. Each Interactable shows it when the player comes close and hides it
// when the player walks away, presses E, or the object disappears.
// "owner" = the object that showed the hint, so one object can never hide another object's hint.

public class InteractHint : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    private const int CanvasSortingOrder = 6;                              // drawn above the game and the memory counter, below the pause menu
    private static Vector2 ReferenceResolution = new Vector2(1920f, 1080f); // the UI is laid out as if the screen were this size
    private const float FontSize = 80f;                                    // text size, in pixels at 1920 x 1080
    private const float MarginFromBottom = 140f;                           // distance from the bottom of the screen, in pixels at 1920 x 1080

    private static InteractHint instance; // the one hint of this scene (built on first use, gone when the scene unloads)

    private GameObject canvasObject; // the canvas we built (switched on and off to show / hide the hint)
    private TMP_Text text;           // the text on it
    private Object owner;            // the object whose hint is on screen right now (null = nothing shown)

    // Shows 'message' on screen for 'who'. Called by an Interactable when the player comes close.
    public static void Show(Object who, string message)
    {
        if (instance == null) Build();          // first use in this scene: build the canvas
        instance.owner = who;                   // remember who showed it
        instance.text.text = message;           // write the message
        instance.canvasObject.SetActive(true);  // and show it
    }

    // Hides the hint, but only if 'who' is the one that showed it.
    public static void Hide(Object who)
    {
        if (instance == null) return;          // never built (or the scene is unloading): nothing to hide
        if (instance.owner != who) return;     // someone else's hint is on screen: leave it
        instance.owner = null;                 // nobody owns it now
        instance.canvasObject.SetActive(false); // hide it
    }

    // Builds the hint object, its canvas and its text. Runs once per scene.
    private static void Build()
    {
        GameObject root = new GameObject("InteractHint"); // an empty object in the scene to hold everything
        instance = root.AddComponent<InteractHint>();     // this script on it

        instance.canvasObject = new GameObject("InteractHintCanvas");
        instance.canvasObject.transform.SetParent(root.transform, false);

        Canvas canvas = instance.canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; // drawn on top of the game, on the screen
        canvas.sortingOrder = CanvasSortingOrder;

        CanvasScaler scaler = instance.canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; // the same size on every screen
        scaler.referenceResolution = ReferenceResolution;

        GameObject textObject = new GameObject("InteractHintText");
        textObject.transform.SetParent(instance.canvasObject.transform, false);

        TextMeshProUGUI label = textObject.AddComponent<TextMeshProUGUI>();
        label.fontSize = FontSize;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.Center; // centered under the player
        label.raycastTarget = false;                   // the mouse goes through it (never blocks a button)
        label.outlineWidth = 0.1f;                     // a dark edge so it reads on bright backgrounds too
        label.outlineColor = new Color32(0, 0, 0, 200);
        instance.text = label;

        RectTransform rect = label.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0f); // pinned to the bottom middle of the screen
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, MarginFromBottom);
        rect.sizeDelta = new Vector2(800f, 80f); // wide enough for a short sentence

        instance.canvasObject.SetActive(false); // hidden until Show sets the message
    }
}
