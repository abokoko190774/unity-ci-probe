using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

// Shown when health reaches zero: score, best, and a tap to restart. Without
// this the game kept running at 0 hp and read as unfinished.
public class DeathScreen : MonoBehaviour
{
    static bool shown;

    // Statics survive a scene reload, so the flag has to be cleared explicitly
    // or the death screen only ever appears once per app launch.
    public static void ResetShown() { shown = false; }

    public static void Show()
    {
        if (shown) return;
        shown = true;
        GameState.Save();
        Time.timeScale = 0f;

        var go = new GameObject("DeathScreen");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        go.AddComponent<DeathScreen>();

        var bg = Hud.Img(go.transform, "Shade", new Color(0.02f, 0.02f, 0.03f, 0.72f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        bg.raycastTarget = true;

        var title = Hud.Txt(go.transform, "Dead", "YOU DIED", 92, TextAnchor.MiddleCenter,
            new Vector2(0.15f, 0.55f), new Vector2(0.85f, 0.75f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        title.color = new Color(0.86f, 0.18f, 0.14f);

        Hud.Txt(go.transform, "Stats", "SCORE " + GameState.score.ToString("000000") +
            "     BEST " + Mathf.Max(GameState.bestScore, GameState.score).ToString("000000"), 30,
            TextAnchor.MiddleCenter, new Vector2(0.15f, 0.44f), new Vector2(0.85f, 0.53f),
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        Hud.Txt(go.transform, "Hint", "TAP TO RESTART", 26, TextAnchor.MiddleCenter,
            new Vector2(0.15f, 0.28f), new Vector2(0.85f, 0.36f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero)
            .color = new Color(0.66f, 0.73f, 0.80f);

        Debug.Log("DEATH_SCREEN score=" + GameState.score);
    }

    void Update()
    {
        bool tap = Input.GetMouseButtonDown(0) ||
                   (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began);
        if (!tap) return;
        Time.timeScale = 1f;
        GameState.ResetRun();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
