using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class HotelLevelMenu : MonoBehaviour
{
    private const string HotelScene = "Assets/Scenes/Level 2.unity";
    private PauseMenu pauseMenu;
    private bool loading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= Install;
        SceneManager.sceneLoaded += Install;
        Install(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void Install(Scene scene, LoadSceneMode mode)
    {
        if (scene.path != HotelScene || FindFirstObjectByType<HotelLevelMenu>() != null ||
            FindFirstObjectByType<PauseMenu>() != null)
            return;

        var root = new GameObject("Hotel ESC Menu");
        root.SetActive(false);
        SceneManager.MoveGameObjectToScene(root, scene);
        var controller = root.AddComponent<HotelLevelMenu>();
        controller.BuildCanvas(scene);
        root.SetActive(true);
    }

    private void BuildCanvas(Scene scene)
    {
        var panel = new GameObject("Hotel Pause Canvas", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image));
        panel.transform.SetParent(transform, false);
        var canvas = panel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = panel.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        panel.GetComponent<Image>().color = new Color(0.04f, 0.025f, 0.03f, 0.85f);

        int nextIndex = scene.buildIndex + 1;
        Button next = AddButton(panel.transform, "Next Level", 42, () => Load(nextIndex));
        next.interactable = scene.buildIndex >= 0 && nextIndex < SceneManager.sceneCountInBuildSettings;
        AddButton(panel.transform, "Restart", -42, () => Load(scene.buildIndex));

        var unusedOptions = new GameObject("Options Placeholder");
        unusedOptions.transform.SetParent(transform, false);

        pauseMenu = gameObject.AddComponent<PauseMenu>();
        pauseMenu.pausePanel = panel;
        pauseMenu.optionsPanel = unusedOptions;
    }

    private static Button AddButton(Transform parent, string label, float y, UnityAction action)
    {
        var buttonObject = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(360, 64);
        rect.anchoredPosition = new Vector2(0, y);

        var image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.30f, 0.12f, 0.14f);
        var button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);

        var textObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        var text = textObject.GetComponent<TextMeshProUGUI>();
        var textRect = text.rectTransform;
        textRect.SetParent(rect, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        text.text = label;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 30;
        text.color = new Color(1f, 0.94f, 0.85f);
        text.raycastTarget = false;
        return button;
    }

    private void Load(int index)
    {
        if (loading || !pauseMenu.IsPaused || index < 0 || index >= SceneManager.sceneCountInBuildSettings)
            return;

        loading = true;
        pauseMenu.Continue();
        GamePause.ResetAll();
        SceneManager.LoadScene(index);
    }
}
