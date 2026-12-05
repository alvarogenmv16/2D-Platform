using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Main menu "New Game": instead of starting straight away it opens a small
// window over the menu to pick how to play:
//   Story Mode - the whole game from the tutorial (the usual New Game).
//   New Game+  - locked until the story has been finished once.
//   Level 1/2/3 - just that level, from its start (SaveSystem.RunKind.LevelSelect).
//   Back       - closes the window (Esc / gamepad B too).
//
// Built from code when first opened, on its own overlay canvas; it copies
// the look (sprite, font, colours) of the main menu's New Game button, so
// it stays in step with the menu. Lives on MenuManager; New Game's OnClick
// calls Open().
public class NewGameMenu : MonoBehaviour
{
    [SerializeField] private Button styleSource;          // the main menu's New Game button
    [SerializeField] private MenuNavigator mainNavigator; // main menu's ButtonPanel: paused while this is open
    [SerializeField] private AudioClip moveSound;
    [SerializeField, Range(0f, 1f)] private float moveVolume = 0.5f;

    [Header("Scenes")]
    [SerializeField] private string storyScene = "TutorialScene";
    [SerializeField] private string level1Scene = "SampleScene";
    [SerializeField] private string level2Scene = "Level2";
    [SerializeField] private string level3Scene = "Level3";

    [Header("Look")]
    [SerializeField] private string title = "New Game";
    [SerializeField] private Color overlayColor = new Color(0f, 0f, 0f, 0.7f);
    [SerializeField] private Color panelColor = new Color(0.05f, 0.06f, 0.1f, 0.95f);
    [SerializeField] private Vector2 buttonSize = new Vector2(440f, 116f);
    [SerializeField] private float buttonGap = 14f;
    [SerializeField] private float fontSize = 36f;

    private GameObject root;
    private Button storyButton;
    private Button newGamePlusButton;
    private bool starting;

    // =========================
    // OPEN / CLOSE
    // =========================

    public void Open()
    {
        if (starting) return;
        if (root == null) BuildUI();

        // Locked until the story has been finished once.
        newGamePlusButton.interactable = Achievements.IsUnlocked(AchievementTracker.ThankYouForPlaying);

        if (mainNavigator != null) mainNavigator.enabled = false;
        root.SetActive(true);
        Select(storyButton);
    }

    public void Close()
    {
        if (root == null || starting) return;
        root.SetActive(false);

        if (mainNavigator != null) mainNavigator.enabled = true;
        if (styleSource != null) Select(styleSource);
    }

    private static void Select(Selectable selectable)
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(selectable.gameObject);
    }

    // =========================
    // OPTIONS
    // =========================

    private void Begin(string scene, SaveSystem.RunKind kind)
    {
        if (starting) return;
        starting = true;
        SaveSystem.NewGame(scene, kind);
    }

    private void StartStory() => Begin(storyScene, SaveSystem.RunKind.Story);
    private void StartNewGamePlus() => Begin(storyScene, SaveSystem.RunKind.NewGamePlus);
    private void StartLevel1() => Begin(level1Scene, SaveSystem.RunKind.LevelSelect);
    private void StartLevel2() => Begin(level2Scene, SaveSystem.RunKind.LevelSelect);
    private void StartLevel3() => Begin(level3Scene, SaveSystem.RunKind.LevelSelect);

    // =========================
    // UI
    // =========================

    private void BuildUI()
    {
        root = new GameObject("NewGameMenu", typeof(RectTransform));

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100; // over the main menu

        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();

        // Dims the menu and blocks clicks on it.
        Image overlay = CreateChild("Overlay", root.transform).AddComponent<Image>();
        Stretch(overlay.rectTransform);
        overlay.color = overlayColor;

        string[] labels = { "Story Mode", "New Game+", "Level 1", "Level 2", "Level 3", "Back" };
        UnityEngine.Events.UnityAction[] actions = { StartStory, StartNewGamePlus, StartLevel1, StartLevel2, StartLevel3, Close };

        const float titleHeight = 110f;
        const float padding = 40f;
        float listHeight = labels.Length * buttonSize.y + (labels.Length - 1) * buttonGap;
        Vector2 panelSize = new Vector2(buttonSize.x + padding * 2f, titleHeight + listHeight + padding * 2f);

        Image panel = CreateChild("Panel", root.transform).AddComponent<Image>();
        panel.color = panelColor;
        Place(panel.rectTransform, Vector2.zero, panelSize);
        Outline outline = panel.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, 0.25f);
        outline.effectDistance = new Vector2(3f, -3f);

        TextMeshProUGUI titleText = CreateText("Title", panel.transform, title, fontSize * 1.5f);
        titleText.fontStyle = FontStyles.Bold;
        Place(titleText.rectTransform, new Vector2(0f, panelSize.y * 0.5f - padding - titleHeight * 0.5f), new Vector2(buttonSize.x, titleHeight));

        float y = panelSize.y * 0.5f - padding - titleHeight - buttonSize.y * 0.5f;
        Button[] buttons = new Button[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            buttons[i] = CreateButton(labels[i], panel.transform, new Vector2(0f, y), actions[i]);
            y -= buttonSize.y + buttonGap;
        }
        storyButton = buttons[0];
        newGamePlusButton = buttons[1];
        buttons[labels.Length - 1].gameObject.AddComponent<MenuBackButton>();

        root.AddComponent<MenuNavigator>().Setup(new Selectable[] { storyButton }, moveSound, moveVolume);
        root.SetActive(false);
    }

    private Button CreateButton(string label, Transform parent, Vector2 position, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = CreateChild(label, parent);
        Image image = go.AddComponent<Image>();
        Image sourceImage = styleSource != null ? styleSource.image : null;
        image.sprite = sourceImage != null ? sourceImage.sprite : null;
        image.color = image.sprite != null ? Color.white : new Color(1f, 1f, 1f, 0.15f);
        Place(image.rectTransform, position, buttonSize);

        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;
        if (styleSource != null) button.colors = styleSource.colors;
        button.onClick.AddListener(onClick);

        TextMeshProUGUI text = CreateText("Label", go.transform, label, fontSize);
        Stretch(text.rectTransform);
        return button;
    }

    private TextMeshProUGUI CreateText(string name, Transform parent, string content, float size)
    {
        TextMeshProUGUI text = CreateChild(name, parent).AddComponent<TextMeshProUGUI>();
        TMP_Text sourceText = styleSource != null ? styleSource.GetComponentInChildren<TMP_Text>(true) : null;
        if (sourceText != null)
        {
            text.font = sourceText.font;
            text.color = sourceText.color;
        }
        text.text = content;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private static GameObject CreateChild(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
