using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The Esc menu, built at runtime in every scene that has a Ball (the clubhouse and the courses):
///   RESUME, SETTINGS, QUIT TO CLUBHOUSE (only during a run; the gold so far is banked), QUIT GAME.
/// SETTINGS changes volume, screen shake, display mode, resolution and vsync (GameSettings).
/// Pauses with timeScale 0. Esc doesn't open it while aiming (there Esc cancels the shot), while
/// the ball is out of play (sinking, between holes) or while cards or a results panel are up.
/// </summary>
[DefaultExecutionOrder(-100)] // reads Esc before the Ball, which uses Esc to cancel an aim
public class PauseMenu : MonoBehaviour
{
    private static readonly Color Dim = new Color(0.07f, 0.05f, 0.09f, 0.78f);
    private static readonly Color Panel = new Color32(0x1c, 0x13, 0x1a, 0xf0);
    private static readonly Color Go = new Color32(0x37, 0x94, 0x6e, 0xff);
    private static readonly Color Neutral = new Color32(0x3f, 0x3f, 0x74, 0xff);
    private static readonly Color Danger = new Color32(0xac, 0x32, 0x32, 0xff);
    private static readonly Color ArrowColour = new Color32(0x45, 0x28, 0x3c, 0xff);
    private static readonly Color Ice = new Color32(0xcb, 0xdb, 0xfc, 0xff);
    private static readonly Color Gold = new Color32(0xfb, 0xf2, 0x36, 0xff);
    private static readonly Color Muted = new Color(1f, 1f, 1f, 0.55f);

    private const float FadeToClubhouse = 0.35f;

    private static PauseMenu instance;

    /// <summary>True while the menu is open; the Ball ignores input meanwhile.</summary>
    public static bool IsPaused { get; private set; }

    /// <summary>Nothing else is up and the ball is in play: the pause menu, or the inventory, may open.</summary>
    public static bool CanOpenMenu => instance != null && instance.CanPause();

    private TMP_FontAsset font;
    private Ball ball;
    private LevelUpUI levelUpUI;
    private GameObject root;
    private TextMeshProUGUI title;
    private RectTransform mainPage;
    private RectTransform settingsPage;
    private TextMeshProUGUI quitRunLabel;
    private TextMeshProUGUI quitRunNote;
    private bool confirmQuitRun;
    private bool leaving;

    // The display mode and resolution only change at the end of the frame (and never in the
    // editor), so the settings page shows what was picked rather than reading the screen back.
    private bool pickedFullscreen;
    private List<Vector2Int> resolutions;
    private int pickedResolution;

    private readonly List<Action> refreshers = new List<Action>();

    // ------------------------------------------------------------------ bootstrap

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        IsPaused = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        // Every scene load: runs start, and end, by reloading the scene.
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        Spawn();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Spawn();
    }

    private static void Spawn()
    {
        if (instance == null && FindObjectOfType<Ball>() != null)
        {
            new GameObject("Pause Menu").AddComponent<PauseMenu>();
        }
    }

    private void Awake()
    {
        instance = this;
        ball = FindObjectOfType<Ball>();
        levelUpUI = FindObjectOfType<LevelUpUI>();
        CardStyle style = CardStyle.Default;
        font = style != null ? style.font : null;
        Build();
        root.SetActive(false);
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
            IsPaused = false;
        }
    }

    // ------------------------------------------------------------------ open / close

    private void Update()
    {
        if (leaving || !Input.GetKeyDown(KeyCode.Escape))
        {
            return;
        }

        if (IsPaused)
        {
            if (settingsPage.gameObject.activeSelf)
            {
                ShowMainPage();
            }
            else
            {
                Resume();
            }
        }
        else if (CanPause())
        {
            Pause();
        }
    }

    private bool CanPause()
    {
        if (ball == null || ball.IsAiming || ball.IsFrozen)
        {
            return false;
        }

        if (ChoiceScreen.AnyOpen || ShopScreen.IsOpen || (levelUpUI != null && levelUpUI.IsOpen))
        {
            return false;
        }

        return Time.timeScale > 0f;
    }

    public void Pause()
    {
        IsPaused = true;
        Time.timeScale = 0f;
        ShowMainPage();
        root.SetActive(true);
    }

    public void Resume()
    {
        IsPaused = false;
        // Not back to a hit-stop that was running: it can't restore the speed while paused.
        Time.timeScale = GameFeel.NormalScale;
        root.SetActive(false);
    }

    private void ShowMainPage()
    {
        confirmQuitRun = false;
        RefreshQuitRun();
        title.text = "PAUSED";
        mainPage.gameObject.SetActive(true);
        settingsPage.gameObject.SetActive(false);
    }

    private void ShowSettingsPage()
    {
        pickedFullscreen = GameSettings.Fullscreen;
        resolutions = GameSettings.Resolutions();
        pickedResolution = Mathf.Max(0, resolutions.IndexOf(GameSettings.CurrentResolution));
        Refresh();

        title.text = "SETTINGS";
        mainPage.gameObject.SetActive(false);
        settingsPage.gameObject.SetActive(true);
    }

    // ------------------------------------------------------------------ actions

    private void QuitRunPressed()
    {
        if (!confirmQuitRun)
        {
            confirmQuitRun = true; // ask once: this ends the run
            RefreshQuitRun();
            return;
        }

        leaving = true;
        StartCoroutine(GameSession.QuitToClubhouse(FadeToClubhouse));
    }

    private void RefreshQuitRun()
    {
        if (quitRunLabel == null)
        {
            return;
        }

        quitRunLabel.text = confirmQuitRun ? "END RUN?  CLICK AGAIN" : "QUIT TO CLUBHOUSE";
        quitRunNote.text = confirmQuitRun ? $"YOU KEEP THE {RunState.Gold} GOLD EARNED SO FAR" : "";
    }

    private static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void Refresh()
    {
        foreach (Action refresh in refreshers)
        {
            refresh();
        }
    }

    // ------------------------------------------------------------------ building

    private void Build()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300; // over the HUD (50) and choice screens (200), under the fader (500)
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        RectTransform rootRect = NewRect("Root", transform);
        Stretch(rootRect);
        root = rootRect.gameObject;
        root.AddComponent<Image>().color = Dim; // also swallows clicks meant for the course

        title = Text(rootRect, 96f, Color.white, TextAlignmentOptions.Center);
        RectTransform titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 0.8f);
        titleRect.anchorMax = new Vector2(1f, 0.92f);
        titleRect.offsetMin = titleRect.offsetMax = Vector2.zero;

        BuildMainPage(rootRect);
        BuildSettingsPage(rootRect);
    }

    private void BuildMainPage(RectTransform parent)
    {
        mainPage = Page(parent, "Main", 720f);
        Button(mainPage, "RESUME", Go, Resume);
        Button(mainPage, "SETTINGS", Neutral, ShowSettingsPage);

        if (GameSession.InRun)
        {
            quitRunLabel = Button(mainPage, "QUIT TO CLUBHOUSE", Danger, QuitRunPressed);
            quitRunNote = Text(mainPage, 32f, Gold, TextAlignmentOptions.Center);
            Layout(quitRunNote.gameObject, 0f, 40f);
        }

        Button(mainPage, "QUIT GAME", Neutral, QuitGame);
    }

    private void BuildSettingsPage(RectTransform parent)
    {
        settingsPage = Page(parent, "Settings", 980f);

        Setting(settingsPage, "VOLUME",
                () => $"{Mathf.RoundToInt(GameSettings.Volume * 100f)}%",
                step => GameSettings.SetVolume(GameSettings.Volume + step * 0.1f));

        Setting(settingsPage, "SCREEN SHAKE",
                () => GameSettings.ShakeNames[GameSettings.ShakeLevel],
                step => GameSettings.SetShakeLevel(Wrap(GameSettings.ShakeLevel + step, GameSettings.ShakeNames.Length)));

        Setting(settingsPage, "DISPLAY",
                () => pickedFullscreen ? "FULLSCREEN" : "WINDOWED",
                step =>
                {
                    pickedFullscreen = !pickedFullscreen;
                    GameSettings.SetFullscreen(pickedFullscreen);
                });

        Setting(settingsPage, "RESOLUTION",
                () => resolutions != null && resolutions.Count > 0
                    ? $"{resolutions[pickedResolution].x} x {resolutions[pickedResolution].y}"
                    : "-",
                step =>
                {
                    if (resolutions == null || resolutions.Count == 0)
                    {
                        return;
                    }

                    pickedResolution = Wrap(pickedResolution + step, resolutions.Count);
                    GameSettings.SetResolution(resolutions[pickedResolution]);
                });

        Setting(settingsPage, "VSYNC",
                () => GameSettings.VSync ? "ON" : "OFF",
                step => GameSettings.SetVSync(!GameSettings.VSync));

        if (Application.isEditor)
        {
            TextMeshProUGUI note = Text(settingsPage, 30f, Muted, TextAlignmentOptions.Center);
            note.text = "DISPLAY AND RESOLUTION APPLY IN A BUILD";
            Layout(note.gameObject, 0f, 40f);
        }

        RectTransform spacer = NewRect("Spacer", settingsPage);
        Layout(spacer.gameObject, 0f, 8f);
        Button(settingsPage, "BACK", Go, ShowMainPage);
    }

    private static int Wrap(int value, int count)
    {
        return ((value % count) + count) % count;
    }

    /// <summary>A centred column panel that sizes itself to its contents.</summary>
    private static RectTransform Page(RectTransform parent, string name, float width)
    {
        RectTransform page = NewRect(name, parent);
        page.anchorMin = page.anchorMax = page.pivot = new Vector2(0.5f, 0.44f);
        page.sizeDelta = new Vector2(width, 0f);
        page.gameObject.AddComponent<Image>().color = Panel;
        VerticalLayoutGroup column = page.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(48, 48, 40, 40);
        column.spacing = 18f;
        column.childAlignment = TextAnchor.UpperCenter;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        ContentSizeFitter fitter = page.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return page;
    }

    /// <summary>A full-width button; returns its label.</summary>
    private TextMeshProUGUI Button(RectTransform parent, string label, Color colour, Action onClick)
    {
        RectTransform rect = NewRect(label, parent);
        Layout(rect.gameObject, 0f, 88f);
        TextMeshProUGUI text = MakeButton(rect, colour, onClick, 48f);
        text.text = label;
        return text;
    }

    /// <summary>A settings row: the label, then its value between two arrow buttons.</summary>
    private void Setting(RectTransform parent, string label, Func<string> value, Action<int> change)
    {
        RectTransform row = NewRect(label, parent);
        Layout(row.gameObject, 0f, 72f);
        HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        TextMeshProUGUI name = Text(row, 40f, Ice, TextAlignmentOptions.MidlineLeft);
        name.text = label;
        LayoutElement nameLayout = Layout(name.gameObject, 0f, 72f);
        nameLayout.flexibleWidth = 1f;

        TextMeshProUGUI valueText = null;
        Arrow(row, "<", () =>
        {
            change(-1);
            Refresh();
        });

        valueText = Text(row, 40f, Color.white, TextAlignmentOptions.Center);
        Layout(valueText.gameObject, 330f, 72f);

        Arrow(row, ">", () =>
        {
            change(1);
            Refresh();
        });

        refreshers.Add(() => valueText.text = value());
    }

    private void Arrow(RectTransform row, string glyph, Action onClick)
    {
        RectTransform rect = NewRect(glyph, row);
        Layout(rect.gameObject, 72f, 64f);
        MakeButton(rect, ArrowColour, onClick, 44f).text = glyph;
    }

    private TextMeshProUGUI MakeButton(RectTransform rect, Color colour, Action onClick, float textSize)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = colour;
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colours = button.colors;
        colours.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colours.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colours.selectedColor = Color.white;
        colours.colorMultiplier = 1.2f;
        button.colors = colours;
        button.onClick.AddListener(() =>
        {
            if (!leaving)
            {
                onClick();
            }
        });

        TextMeshProUGUI text = Text(rect, textSize, Color.white, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        return text;
    }

    private static LayoutElement Layout(GameObject go, float width, float height)
    {
        LayoutElement element = go.AddComponent<LayoutElement>();
        if (width > 0f)
        {
            element.preferredWidth = width;
        }

        element.preferredHeight = height;
        return element;
    }

    private TextMeshProUGUI Text(Transform parent, float size, Color colour, TextAlignmentOptions alignment)
    {
        RectTransform rect = NewRect("Text", parent);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null)
        {
            text.font = font;
        }

        text.fontSize = size;
        text.color = colour;
        text.alignment = alignment;
        text.enableWordWrapping = false;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }
}
