using UnityEngine;
using UnityEngine.UI;

public class Hud : MonoBehaviour
{
    static Hud inst;
    static Text ammoText, stageText, scoreText, healthText;
    static Image healthFill, hitMarker, damageVignette, crosshair;
    static float hitT, dmgT, healthBarWidth;
    static Light sunLog;
    static Weapon cachedWeapon;

    public static void Build()
    {
        cachedWeapon = null;

        var go = new GameObject("HUD");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        inst = go.AddComponent<Hud>();

        var font = MenuUI.Font();

        crosshair = Img(go.transform, "Crosshair", new Color(1f, 1f, 1f, 0.85f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(4f, 18f), Vector2.zero);
        Img(go.transform, "CrosshairH", new Color(1f, 1f, 1f, 0.85f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(18f, 4f), Vector2.zero);

        hitMarker = Img(go.transform, "HitMarker", new Color(1f, 0.35f, 0.25f, 0f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(26f, 26f), Vector2.zero);

        damageVignette = Img(go.transform, "Damage", new Color(0.6f, 0.05f, 0.03f, 0f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        var barBg = Img(go.transform, "HealthBg", new Color(0.05f, 0.06f, 0.07f, 0.75f),
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(360f, 26f), new Vector2(46f, 54f));
        healthFill = Img(barBg.transform, "HealthFill", new Color(0.78f, 0.16f, 0.12f, 1f),
            Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        var hrt = healthFill.rectTransform;
        hrt.anchorMin = new Vector2(0f, 0f);
        hrt.anchorMax = new Vector2(1f, 1f);
        hrt.pivot = new Vector2(0f, 0.5f);
        hrt.offsetMin = new Vector2(3f, 3f);
        hrt.offsetMax = new Vector2(-3f, -3f);
        healthBarWidth = 354f;

        ammoText = Txt(go.transform, "Ammo", "30 / 210", 34, TextAnchor.LowerRight,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(420f, 60f), new Vector2(-46f, 44f));
        stageText = Txt(go.transform, "Stage", "STAGE 1", 26, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(320f, 40f), new Vector2(46f, -34f));
        scoreText = Txt(go.transform, "Score", "000000", 26, TextAnchor.UpperRight,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(320f, 40f), new Vector2(-46f, -34f));
        healthText = Txt(go.transform, "Health", "100", 20, TextAnchor.LowerLeft,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(120f, 30f), new Vector2(46f, 84f));
    }

    float diagT, fpsAcc;
    int fpsFrames;
    int totalFrames;      // since boot, so "the loop ran" can be counted not assumed
    float worstGap;       // longest single frame in the last DIAG window

    void Update()
    {
        fpsAcc += Time.unscaledDeltaTime;
        fpsFrames++;
        totalFrames++;
        if (Time.unscaledDeltaTime > worstGap) worstGap = Time.unscaledDeltaTime;
        diagT += Time.unscaledDeltaTime;
        if (diagT >= 2f)
        {
            float fps = fpsFrames / Mathf.Max(0.001f, fpsAcc);
            var wq = FindWeapon();
            // The emulator runs at 1-2 fps, so "the frame loop ran" was true at
            // one frame a second and could never fail. Count the frames and the
            // real seconds, so a harness can require progress rather than a tick.
            float sincePlay = GameState.playStart > 0f ? Time.time - GameState.playStart : 0f;
            Debug.Log("FRAMES frames=" + totalFrames +
                      " secs=" + sincePlay.ToString("F1") +
                      " worstGap=" + worstGap.ToString("F2") +
                      " fps=" + fps.ToString("F0"));
            worstGap = 0f;
            Debug.Log("DIAG t=" + Time.time.ToString("F1") + " fps=" + fps.ToString("F0") +
                      " hp=" + GameState.health.ToString("F0") +
                      " enemies=" + Object.FindObjectsOfType<EnemyAI>().Length +
                      " score=" + GameState.score +
                      " ammo=" + (wq != null ? wq.mag : -1) +
                      " playing=" + (!MenuUI.IsOpen) +
                      " substeps=" + TouchPlayer.lastSteps +
                      " x=" + PlayerX().ToString("F1") +
                      " z=" + PlayerZ().ToString("F1"));
            TouchPlayer.lastSteps = 0;

            // What the device actually has, not what Bootstrap asked for.
            if (sunLog == null)
            {
                foreach (var lg in Object.FindObjectsOfType<Light>())
                    if (lg.type == LightType.Directional && lg.shadows != LightShadows.None) { sunLog = lg; break; }
            }
            if (sunLog != null)
            {
                Debug.Log("SHADOWS bias=" + sunLog.shadowBias.ToString("F3") +
                          " normalBias=" + sunLog.shadowNormalBias.ToString("F3") +
                          " near=" + sunLog.shadowNearPlane.ToString("F2") +
                          " strength=" + sunLog.shadowStrength.ToString("F2") +
                          " type=" + sunLog.shadows +
                          " dist=" + QualitySettings.shadowDistance.ToString("F0") +
                          " cascades=" + QualitySettings.shadowCascades +
                          " res=" + QualitySettings.shadowResolution +
                          " enabled=" + QualitySettings.shadows +
                          " qlevel=" + QualitySettings.GetQualityLevel() +
                          " qname=" + QualitySettings.names[QualitySettings.GetQualityLevel()] +
                          " qcount=" + QualitySettings.names.Length);
            }
            else
            {
                Debug.Log("SHADOWS no shadow-casting directional light found");
            }
            diagT = 0f; fpsAcc = 0f; fpsFrames = 0;
        }
        if (ammoText != null)
        {
            var w = FindWeapon();
            if (w != null) ammoText.text = w.mag + " / " + w.reserve;
        }
        if (healthFill != null)
        {
            var hrt = healthFill.rectTransform;
            hrt.anchorMax = new Vector2(Mathf.Clamp01(GameState.health / GameState.maxHealth), 1f);
        }
        if (healthText != null) healthText.text = Mathf.CeilToInt(GameState.health).ToString();
        if (GameState.health <= 0f) DeathScreen.Show();
        if (stageText != null) stageText.text = "STAGE " + GameState.stage;
        if (scoreText != null) scoreText.text = GameState.score.ToString("000000");

        hitT = Mathf.Max(0f, hitT - Time.deltaTime * 3f);
        dmgT = Mathf.Max(0f, dmgT - Time.deltaTime * 1.6f);
        if (hitMarker != null) hitMarker.color = new Color(1f, 0.35f, 0.25f, hitT);
        if (damageVignette != null) damageVignette.color = new Color(0.6f, 0.05f, 0.03f, dmgT * 0.45f);
    }

    // The HUD's own transform is a canvas at screen centre, which is why the
    // first version of this logged x=640 z=0 forever. Read the object the
    // camera follows.
    static Transform playerT;
    static Transform PlayerT()
    {
        if (playerT != null) return playerT;
        var go = GameObject.Find("Player");
        if (go != null) playerT = go.transform;
        return playerT;
    }
    static float PlayerX() { var t = PlayerT(); return t != null ? t.position.x : -999f; }
    static float PlayerZ() { var t = PlayerT(); return t != null ? t.position.z : -999f; }

    static Weapon FindWeapon()
    {
        if (cachedWeapon != null) return cachedWeapon;
        var p = GameObject.Find("Player");
        if (p != null) cachedWeapon = p.GetComponentInChildren<Weapon>();
        return cachedWeapon;
    }

    public static void HitMarker() { hitT = 1f; }
    public static void DamageFlash() { dmgT = 1f; }
    public static void PopDamage(Vector3 world, int amount) { }

    public static Image Img(Transform parent, string name, Color col, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 size, Vector2 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = col;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
        rt.sizeDelta = size; rt.anchoredPosition = pos;
        return img;
    }

    public static Text Txt(Transform parent, string name, string text, int size, TextAnchor anchor,
        Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 box, Vector2 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = MenuUI.Font();
        t.text = text;
        t.fontSize = size;
        t.alignment = anchor;
        t.color = new Color(0.96f, 0.97f, 0.98f);
        t.raycastTarget = false;
        var rt = t.rectTransform;
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
        rt.sizeDelta = box; rt.anchoredPosition = pos;
        return t;
    }
}
