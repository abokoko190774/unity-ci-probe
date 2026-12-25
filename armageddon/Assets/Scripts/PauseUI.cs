using UnityEngine;
using UnityEngine.UI;

// Pause, and the settings page the C menu's SETTINGS button opens.
//
// Pause stops the clock instead of unloading anything, so resuming puts the
// player back exactly where he stood. Both pages live on their own canvas
// above the HUD (sorting 30) so a paused frame still shows the game behind a
// scrim rather than an empty screen.
public class PauseUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }        // the PAUSED page is up

    static Canvas canvas;
    static GameObject pausePage, settingsPage;
    static Text shadowsVal, musicVal;
    static bool clockStopped;   // we stopped the clock, so only we restart it

    static readonly Color Dim = new Color(0.055f, 0.078f, 0.10f, 0.94f);
    static readonly Color Primary = new Color(0.66f, 0.10f, 0.07f, 0.97f);

    public static void Build()
    {
        var go = new GameObject("PauseUI");
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        var sc = go.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1600f, 720f);
        sc.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        go.AddComponent<PauseUI>();

        pausePage = Page(go.transform, "PausePage", "PAUSED", "T A C T I C A L   A S S A U L T");
        Btn(pausePage.transform, "RESUME", 0.28f, Primary, Resume);
        Btn(pausePage.transform, "SETTINGS", 0.41f, Dim, OpenSettings);
        Btn(pausePage.transform, "EXIT", 0.54f, Dim, ExitToMenu);

        settingsPage = Page(go.transform, "SettingsPage", "SETTINGS", "G R A P H I C S    A N D    A U D I O");
        shadowsVal = Row(settingsPage.transform, "SHADOWS", 0.34f, ToggleShadows);
        musicVal = Row(settingsPage.transform, "MUSIC", 0.47f, ToggleMusic);
        Btn(settingsPage.transform, "BACK", 0.64f, Dim, Back);

        pausePage.SetActive(false);
        settingsPage.SetActive(false);
        canvas.enabled = false;
    }

    public static void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        clockStopped = Time.timeScale > 0f;
        Time.timeScale = 0f;
        pausePage.SetActive(true);
        settingsPage.SetActive(false);
        canvas.enabled = true;
        Refresh();
        Debug.Log("PAUSE_OPEN clock_stopped=" + clockStopped);
    }

    public static void Resume()
    {
        if (!IsOpen) return;
        IsOpen = false;
        pausePage.SetActive(false);
        settingsPage.SetActive(false);
        canvas.enabled = false;
        if (clockStopped) { Time.timeScale = 1f; clockStopped = false; }
        Debug.Log("PAUSE_RESUME");
    }

    public static void OpenSettings()
    {
        settingsPage.SetActive(true);
        pausePage.SetActive(false);
        canvas.enabled = true;
        Refresh();
        Debug.Log("SETTINGS_OPEN from=" + (IsOpen ? "pause" : "menu"));
    }

    // From the pause page BACK returns to PAUSED and keeps the clock stopped.
    // From the title screen the menu is still drawn underneath, so BACK only
    // has to take this page away.
    public static void Back()
    {
        settingsPage.SetActive(false);
        if (IsOpen) pausePage.SetActive(true);
        else canvas.enabled = false;
        Debug.Log("SETTINGS_BACK to=" + (IsOpen ? "pause" : "menu"));
    }

    static void ExitToMenu()
    {
        IsOpen = false;
        clockStopped = false;
        pausePage.SetActive(false);
        settingsPage.SetActive(false);
        canvas.enabled = false;
        GameState.Save();
        MenuUI.Show(true);
        Debug.Log("PAUSE_EXIT_TO_MENU");
    }

    static void ToggleShadows()
    {
        bool on = QualitySettings.shadows != ShadowQuality.Disable;
        QualitySettings.shadows = on ? ShadowQuality.Disable : ShadowQuality.All;
        PlayerPrefs.SetInt("opt_shadows", on ? 0 : 1);
        PlayerPrefs.Save();
        Refresh();
        Debug.Log("SET_SHADOWS on=" + (!on));
    }

    static void ToggleMusic()
    {
        bool on = PlayerPrefs.GetInt("opt_music", 1) != 0;
        PlayerPrefs.SetInt("opt_music", on ? 0 : 1);
        PlayerPrefs.Save();
        ApplyMusic(!on);
        Refresh();
        Debug.Log("SET_MUSIC on=" + (!on));
    }

    public static void ApplyMusic(bool on)
    {
        if (Bootstrap.Music != null) Bootstrap.Music.mute = !on;
    }

    static void Refresh()
    {
        if (shadowsVal != null)
            shadowsVal.text = QualitySettings.shadows == ShadowQuality.Disable ? "OFF" : "ON";
        if (musicVal != null)
            musicVal.text = PlayerPrefs.GetInt("opt_music", 1) != 0 ? "ON" : "OFF";
    }

    static GameObject Page(Transform parent, string name, string title, string sub)
    {
        var page = new GameObject(name);
        page.transform.SetParent(parent, false);
        var rt = page.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

        // Swallows taps meant for the game underneath. Without a raycast
        // target the scrim is invisible to the EventSystem and the FIRE plate
        // keeps firing through the pause screen.
        var scrim = Hud.Img(page.transform, "Scrim", new Color(0.02f, 0.03f, 0.04f, 0.82f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        scrim.raycastTarget = true;

        Hud.Txt(page.transform, "Title", title, 72, TextAnchor.MiddleCenter,
            new Vector2(0.15f, 0.72f), new Vector2(0.85f, 0.90f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Hud.Img(page.transform, "Rule", new Color(0.77f, 0.13f, 0.09f),
            new Vector2(0.34f, 0.706f), new Vector2(0.66f, 0.714f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Hud.Txt(page.transform, "Sub", sub, 20, TextAnchor.MiddleCenter,
            new Vector2(0.20f, 0.655f), new Vector2(0.80f, 0.695f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero)
            .color = new Color(0.66f, 0.73f, 0.80f);
        return page;
    }

    static void Btn(Transform parent, string label, float yMin, Color fill, UnityEngine.Events.UnityAction action)
    {
        var img = Hud.Img(parent, label + "Btn", fill,
            new Vector2(0.33f, yMin), new Vector2(0.67f, yMin + 0.10f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        img.raycastTarget = true;
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(() =>
        {
            Debug.Log("PAUSE_CLICK " + label);
            action();
        });
        Hud.Txt(img.transform, "Label", label, 30, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
    }

    // A settings row is a button with the name on the left and its state on
    // the right: one tap changes it, and the row itself says what it is now.
    static Text Row(Transform parent, string label, float yMin, UnityEngine.Events.UnityAction action)
    {
        var img = Hud.Img(parent, label + "Row", Dim,
            new Vector2(0.30f, yMin), new Vector2(0.70f, yMin + 0.10f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        img.raycastTarget = true;
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(() =>
        {
            Debug.Log("PAUSE_CLICK " + label);
            action();
        });
        Hud.Txt(img.transform, "Label", label, 26, TextAnchor.MiddleLeft,
            new Vector2(0.04f, 0f), new Vector2(0.60f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        return Hud.Txt(img.transform, "Value", "ON", 26, TextAnchor.MiddleRight,
            new Vector2(0.40f, 0f), new Vector2(0.96f, 1f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
    }
}
