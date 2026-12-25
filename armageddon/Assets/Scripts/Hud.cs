using System.Collections.Generic;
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

    // Damage numbers. A hit that only blinks the crosshair tells the player
    // nothing about whether the shot was worth taking, so every hit prints the
    // number it took off. Pooled, because a 620 rpm rifle puts four numbers on
    // screen inside a second and allocating a Text per hit is how a phone
    // starts stuttering.
    class DmgNum { public Text text; public Vector3 world; public float t, life; }
    static readonly List<DmgNum> dmgPool = new List<DmgNum>();
    static Transform dmgRoot;
    static int dmgLogged;

    // Pause is the one control that has to be reachable while playing, so it
    // lives on the HUD, clear of the FIRE/JUMP cluster and of the top band the
    // harness drags across.
    static RectTransform pauseRect;
    public static RectTransform PauseRect { get { return pauseRect; } }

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

        // Above the FIRE plate, not on it. The ammo used to be drawn at the same
        // spot as the button and was unreadable in every frame: the world was
        // right and the screen was wrong.
        ammoText = Txt(go.transform, "Ammo", "30 / 210", 34, TextAnchor.LowerRight,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(420f, 52f), new Vector2(-46f, 208f));
        stageText = Txt(go.transform, "Stage", "STAGE 1", 26, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(320f, 40f), new Vector2(46f, -34f));
        scoreText = Txt(go.transform, "Score", "000000", 26, TextAnchor.UpperRight,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(320f, 40f), new Vector2(-46f, -34f));
        healthText = Txt(go.transform, "Health", "100", 20, TextAnchor.LowerLeft,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(120f, 30f), new Vector2(46f, 84f));

        var pauseBtn = Img(go.transform, "Pause", new Color(0.06f, 0.08f, 0.10f, 0.55f),
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(64f, 64f), new Vector2(-30f, -96f));
        pauseBtn.raycastTarget = true;
        pauseRect = pauseBtn.rectTransform;
        var pauseHit = pauseBtn.gameObject.AddComponent<Button>();
        pauseHit.targetGraphic = pauseBtn;
        pauseHit.onClick.AddListener(() => { if (!MenuUI.IsOpen) PauseUI.Open(); });
        Img(pauseBtn.transform, "BarA", new Color(0.93f, 0.94f, 0.95f, 0.95f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(7f, 26f), new Vector2(-8f, 0f));
        Img(pauseBtn.transform, "BarB", new Color(0.93f, 0.94f, 0.95f, 0.95f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(7f, 26f), new Vector2(8f, 0f));

        var dmgGo = new GameObject("DamageNumbers");
        var dmgCanvas = dmgGo.AddComponent<Canvas>();
        dmgCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        dmgCanvas.sortingOrder = 11;
        var dsc = dmgGo.AddComponent<CanvasScaler>();
        dsc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        dsc.referenceResolution = new Vector2(1600f, 720f);
        dsc.matchWidthOrHeight = 0.5f;
        dmgRoot = dmgGo.transform;
        for (int i = 0; i < 16; i++)
        {
            var dt = Txt(dmgRoot, "Dmg" + i, "", 30, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(140f, 44f), Vector2.zero);
            dt.gameObject.SetActive(false);
            dmgPool.Add(new DmgNum { text = dt });
        }
    }

    float diagT, fpsAcc;
    int fpsFrames;
    int totalFrames;      // since boot, so "the loop ran" can be counted not assumed
    float worstGap;       // longest single frame in the last DIAG window

    void Update()
    {
        UpdateDamageNumbers();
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
                      " playing=" + (!MenuUI.IsOpen && !PauseUI.IsOpen) +
                      " paused=" + PauseUI.IsOpen +
                      " substeps=" + TouchPlayer.lastSteps +
                      " yaw=" + PlayerYaw().ToString("F1") +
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
    static float PlayerYaw()
    {
        var t = PlayerT();
        if (t == null) return -999f;
        var tp = t.GetComponent<TouchPlayer>();
        return tp != null ? tp.Yaw : -999f;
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
    public static void PopDamage(Vector3 world, int amount) { PopDamage(world, amount, false); }

    public static void PopDamage(Vector3 world, int amount, bool kill)
    {
        if (amount <= 0 || dmgPool.Count == 0) return;
        DmgNum slot = null;
        for (int i = 0; i < dmgPool.Count; i++)
        {
            if (dmgPool[i].t <= 0f) { slot = dmgPool[i]; break; }
        }
        // All sixteen busy is not a state a rifle can produce; if it happens,
        // the oldest number gives up its slot rather than the hit going unseen.
        if (slot == null)
        {
            slot = dmgPool[0];
            for (int i = 1; i < dmgPool.Count; i++) if (dmgPool[i].t < slot.t) slot = dmgPool[i];
        }
        slot.world = world + new Vector3(Random.Range(-0.16f, 0.16f), Random.Range(0f, 0.18f), Random.Range(-0.16f, 0.16f));
        slot.life = kill ? 1.15f : 0.8f;
        slot.t = slot.life;
        slot.text.text = kill ? "+" + amount : amount.ToString();
        slot.text.fontSize = kill ? 40 : 30;
        slot.text.color = kill ? new Color(1f, 0.80f, 0.30f, 1f) : new Color(1f, 0.96f, 0.92f, 1f);
        slot.text.gameObject.SetActive(true);
        if (dmgLogged < 40)
        {
            dmgLogged++;
            Debug.Log("DAMAGE_NUM n=" + amount + " kill=" + kill);
        }
    }

    void UpdateDamageNumbers()
    {
        var cam = Camera.main;
        if (cam == null || dmgRoot == null) return;
        for (int i = 0; i < dmgPool.Count; i++)
        {
            var d = dmgPool[i];
            if (d.t <= 0f) continue;
            d.t -= Time.deltaTime;
            if (d.t <= 0f) { d.text.gameObject.SetActive(false); continue; }
            float k = 1f - d.t / d.life;                       // 0 at the hit, 1 when it is gone
            Vector3 sp = cam.WorldToScreenPoint(d.world + Vector3.up * (0.30f + k * 0.55f));
            if (sp.z <= 0f) { d.text.gameObject.SetActive(false); d.t = 0f; continue; }
            d.text.rectTransform.position = sp;
            var c = d.text.color;
            c.a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;       // hold, then fade
            d.text.color = c;
        }
    }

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
