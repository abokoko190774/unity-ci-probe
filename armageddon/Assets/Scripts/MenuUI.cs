using UnityEngine;
using UnityEngine.UI;

// Design C, the menu he picked: night plate, centred title with a red rule,
// BEST STAGE / BEST SCORE top-left, PLAY / SETTINGS / EXIT in one bottom row.
public class MenuUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    static MenuUI inst;
    static Canvas canvas;
    static Font font;
    public static RectTransform playRect;
    static readonly System.Collections.Generic.List<RectTransform> plateRects = new System.Collections.Generic.List<RectTransform>();
    static readonly System.Collections.Generic.List<UnityEngine.Events.UnityAction> plateActions = new System.Collections.Generic.List<UnityEngine.Events.UnityAction>();

    public static Font Font()
    {
        if (font == null)
        {
            font = Resources.Load<Font>("fonts/Rajdhani-Bold");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        return font;
    }

    public static void Build()
    {
        plateRects.Clear();
        plateActions.Clear();
        playRect = null;

        var go = new GameObject("Menu");
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        inst = go.AddComponent<MenuUI>();

        var bgGo = new GameObject("Plate");
        bgGo.transform.SetParent(go.transform, false);
        var bg = bgGo.AddComponent<RawImage>();
        bg.raycastTarget = false;
        bg.texture = Resources.Load<Texture2D>("tex/menu_bg");
        bg.color = bg.texture != null ? Color.white : new Color(0.05f, 0.07f, 0.10f);
        var bgrt = bg.rectTransform;
        bgrt.anchorMin = Vector2.zero; bgrt.anchorMax = Vector2.one;
        bgrt.offsetMin = Vector2.zero; bgrt.offsetMax = Vector2.zero;

        var title = Hud.Txt(go.transform, "Title", "ARMAGEDDON", 96, TextAnchor.MiddleCenter,
            new Vector2(0.14f, 0.70f), new Vector2(0.86f, 0.90f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        title.color = new Color(0.97f, 0.97f, 0.95f);

        Hud.Img(go.transform, "Rule", new Color(0.77f, 0.13f, 0.09f),
            new Vector2(0.30f, 0.678f), new Vector2(0.70f, 0.687f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        var sub = Hud.Txt(go.transform, "Sub", "T A C T I C A L   A S S A U L T", 22, TextAnchor.MiddleCenter,
            new Vector2(0.25f, 0.61f), new Vector2(0.75f, 0.66f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        sub.color = new Color(0.66f, 0.73f, 0.80f);

        Hud.Txt(go.transform, "BestStageLabel", "BEST STAGE", 18, TextAnchor.UpperLeft,
            new Vector2(0.04f, 0.90f), new Vector2(0.30f, 0.95f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero)
            .color = new Color(0.60f, 0.68f, 0.76f);
        Hud.Txt(go.transform, "BestStageValue", GameState.HasRealBest ? GameState.bestStage.ToString() : "-", 30, TextAnchor.UpperLeft,
            new Vector2(0.04f, 0.85f), new Vector2(0.30f, 0.90f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
        Hud.Txt(go.transform, "BestScoreLabel", "BEST SCORE", 18, TextAnchor.UpperLeft,
            new Vector2(0.04f, 0.80f), new Vector2(0.30f, 0.85f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero)
            .color = new Color(0.60f, 0.68f, 0.76f);
        Hud.Txt(go.transform, "BestScoreValue", GameState.HasRealBest ? GameState.bestScore.ToString("0000") : "-", 30, TextAnchor.UpperLeft,
            new Vector2(0.04f, 0.75f), new Vector2(0.30f, 0.80f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);

        Btn(go.transform, "PLAY", new Color(0.66f, 0.10f, 0.07f, 0.97f), new Color(0.96f, 0.38f, 0.30f), 0.160f, OnPlay);
        Btn(go.transform, "SETTINGS", new Color(0.055f, 0.078f, 0.10f, 0.94f), new Color(0.38f, 0.49f, 0.57f), 0.392f, OnSettings);
        Btn(go.transform, "EXIT", new Color(0.055f, 0.078f, 0.10f, 0.94f), new Color(0.38f, 0.49f, 0.57f), 0.624f, OnExit);
    }

    static void Btn(Transform parent, string label, Color fill, Color edge, float xMin, UnityEngine.Events.UnityAction action)
    {
        var img = Hud.Img(parent, label + "Btn", fill,
            new Vector2(xMin, 0.12f), new Vector2(xMin + 0.205f, 0.25f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        img.raycastTarget = true;
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        int idx = plateRects.Count;
        b.onClick.AddListener(() =>
        {
            pendingPlate = -1;                 // the real button path won
            Debug.Log("MENU_CLICK_BUTTON " + idx);
            action();
        });

        var border = Hud.Img(img.transform, "Edge", edge,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        border.sprite = null;
        border.color = new Color(edge.r, edge.g, edge.b, 0.9f);
        var brt = border.rectTransform;
        brt.offsetMin = new Vector2(-2f, -2f);
        brt.offsetMax = new Vector2(2f, 2f);
        border.transform.SetAsFirstSibling();

        var inner = Hud.Img(img.transform, "Inner", fill,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        inner.rectTransform.offsetMin = new Vector2(1f, 1f);
        inner.rectTransform.offsetMax = new Vector2(-1f, -1f);

        if (label == "PLAY") playRect = img.rectTransform;
        plateRects.Add(img.rectTransform);
        plateActions.Add(action);

        var t = Hud.Txt(img.transform, "Label", label, 30, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
    }

    static void OnPlay()
    {
        GameState.ResetRun();
        Time.timeScale = 1f;
        Show(false);
        Debug.Log("PLAY_STARTED stage=" + GameState.stage);
    }

    static int pendingPlate = -1;
    static float pendingAt;

    // The real uGUI button path is the one that should win. This is the safety
    // net: if a tap lands on a plate and no button click arrives within 350 ms,
    // the plate's action fires anyway, so a broken EventSystem can never leave
    // the menu as a picture. The log says which path fired.
    void Update()
    {
        if (!IsOpen) { pendingPlate = -1; return; }

        if (Input.touchCount > 0)
        {
            var t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Began) Arm(t.position);
        }
        else if (Input.GetMouseButtonDown(0))
        {
            Arm((Vector2)Input.mousePosition);
        }

        if (pendingPlate >= 0 && (Time.unscaledTime - pendingAt) > 0.35f)
        {
            int i = pendingPlate;
            pendingPlate = -1;
            Debug.Log("MENU_TAP_FALLBACK " + i);
            plateActions[i].Invoke();
        }
    }

    void Arm(Vector2 pos)
    {
        for (int i = 0; i < plateRects.Count; i++)
        {
            if (plateRects[i] == null) continue;
            if (RectTransformUtility.RectangleContainsScreenPoint(plateRects[i], pos, null))
            {
                pendingPlate = i;
                pendingAt = Time.unscaledTime;
                return;
            }
        }
    }
    // SETTINGS used to be a dead button: a plate that logged a click and did
    // nothing. It opens the same settings page the pause menu uses.
    static void OnSettings() { PauseUI.OpenSettings(); }
    static void OnExit() { GameState.Save(); Application.Quit(); }

    public static void Show(bool open)
    {
        IsOpen = open;
        if (canvas != null) canvas.enabled = open;
        Debug.Log("MENU_SHOWN open=" + open);
        Time.timeScale = open ? 0f : 1f;
    }
}
