using UnityEngine;

// M1 scene assembly. Builds the world at runtime so the repo stays small and
// the build script only has to create one empty scene with this component.
public class Bootstrap : MonoBehaviour
{
    public static Bootstrap I;
    public static AudioSource Music;   // the settings page owns its mute state

    void Awake()
    {
        I = this;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        Time.timeScale = 1f;
        ApplyShadowToggle();
        // The player's own choice from the settings page beats the default; a
        // launch extra (the shadow A/B) beats both, because it is the test.
        if (!shadowOff && PlayerPrefs.GetInt("opt_shadows", 1) == 0)
            QualitySettings.shadows = ShadowQuality.Disable;
        DeathScreen.ResetShown();
        GameState.Load();
        BuildEnvironment();
        Debug.Log("SHADOWS off=" + (shadowOff ? "True" : "False") + " mode=" + QualitySettings.shadows);
        Debug.Log("SHADOW_TIGHT on=" + (shadowTight ? "True" : "False") +
                  " dist=" + QualitySettings.shadowDistance.ToString("F0") +
                  " cascades=" + QualitySettings.shadowCascades +
                  " res=" + QualitySettings.shadowResolution);
        ArtPass.Apply(Camera.main);
        var player = BuildPlayer();
        CityScatter.Build();
        FindOpenSpawn(player.transform);
        EnemyAI.BodyOff = IntentFlag("nobody");
        EnemyAI.Frozen = IntentFlag("freeze");
        // A one-second emulator cannot photograph a half-second flash, so the
        // hit test holds it on. In play it stays 0.5 s.
        EnemyAI.HoldFlash = IntentFlag("holdflash");
        EnemyAI.HitProbeOn = IntentFlag("hitprobe");
        EnemyAI.SpawnWave(10, player.transform);
        // One soldier down the street he opens onto. The first frame of a game
        // should have an enemy in it, and a deterministic photo needs a soldier
        // with nothing between him and the camera.
        EnemyAI.PlaceFirst(player.transform.position + player.transform.forward * 14f);
        if (IntentFlag("spawnenemy"))
        {
            // Frozen means a photograph, and a photograph wants him close
            // enough to judge: the rifle in his hands is the thing in question.
            float photoDist = EnemyAI.Frozen ? 4.5f : 6f;
            EnemyAI.PlaceFirst(player.transform.position + player.transform.forward * photoDist);
            Debug.Log("SPAWN_ENEMY on=True dist=" + photoDist.ToString("F1") + " frozen=" + EnemyAI.Frozen);
        }
        Hud.Build();
        TouchUI.Build();
        MenuUI.Build();
        PauseUI.Build();

        // uGUI buttons need an EventSystem to receive clicks. Nothing in the
        // project created one, so the menu was unclickable and Time.time never
        // advanced past 0. Create it here so the scene always has one.
        if (Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            Debug.Log("EVENTSYSTEM_READY bootstrap");
        }

        // The log has said "enemies=10 alive" for many builds while the camera
        // never faced one, so the soldier model is the only thing in the game
        // nobody has actually looked at. This launches that photo.
        if (IntentFlag("faceenemy"))
        {
            int hold = IntentInt("facehold", 6);
            var shot = gameObject.AddComponent<EnemyShot>();
            shot.hold = hold;
            Debug.Log("FACE_ENEMY on=True hold=" + hold);
        }

        MenuUI.Show(true);
        BuildAudio();
        Debug.Log("GAME_BOOT unity-m1 build=" + Application.version);
        gameObject.AddComponent<UiRects>();
    }

    // Shadow A/B hooks. Two launch intent extras, both read-only unless set:
    //   noshadows   -> shadows fully off
    //   shadowtight -> shadows on, but half the distance and a finer map
    // Each logs exactly one line either way, so a picture can be told apart
    // from a toggle that was silently ignored. A normal launch changes nothing
    // beyond the mode below.
    bool shadowOff, shadowTight;

    void ApplyShadowToggle()
    {
        shadowOff = IntentFlag("noshadows");
        shadowTight = IntentFlag("shadowtight");
        // The device's default quality level was Medium, which resolves
        // QualitySettings.shadows to HardOnly: the shadow pass rendered with
        // no filtering at all, so the light's Soft mode and the whole
        // normalBias argument were inert and every edge parallel to the light
        // came out as a hard regular comb. Ask for filtering by name instead
        // of trusting whichever tier the device happens to land on.
        QualitySettings.shadows = shadowOff ? ShadowQuality.Disable : ShadowQuality.All;
    }

    static bool IntentFlag(string key)
    {
        bool v = false;
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
            {
                if (intent != null) v = intent.Call<bool>("getBooleanExtra", key, false);
            }
        }
        catch (System.Exception ex)
        {
            Debug.Log("SHADOWS intent read failed: " + key + " " + ex.Message);
            v = false;
        }
#endif
        return v;
    }

    static int IntentInt(string key, int fallback)
    {
        int v = fallback;
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
            {
                if (intent != null) v = intent.Call<int>("getIntExtra", key, fallback);
            }
        }
        catch (System.Exception ex)
        {
            Debug.Log("SHADOWS intent read failed: " + key + " " + ex.Message);
            v = fallback;
        }
#endif
        return v;
    }

    void BuildEnvironment()
    {
        var cam = new GameObject("MainCamera").AddComponent<Camera>();
        cam.tag = "MainCamera";
        // Nothing in the scene had an AudioListener, so every sound we load
        // would have been silent.
        if (Object.FindObjectOfType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.13f, 0.18f);
        cam.fieldOfView = 74f;
        cam.nearClipPlane = 0.04f;
        cam.farClipPlane = 900f;
        cam.transform.position = new Vector3(0f, 1.75f, 0f);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.0030f;
        RenderSettings.fogColor = new Color(0.22f, 0.26f, 0.33f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        // Three separated values: sky lightest, facades in the middle, ground
        // darkest. Ambient carries the floor, the moon carries the walls.
        RenderSettings.ambientSkyColor = new Color(0.40f, 0.46f, 0.57f);
        RenderSettings.ambientEquatorColor = new Color(0.28f, 0.31f, 0.36f);
        RenderSettings.ambientGroundColor = new Color(0.15f, 0.15f, 0.17f);
        RenderSettings.ambientIntensity = 1.35f;

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        // A low moon, strong enough that two faces of the same untextured box
        // are visibly different values. That contrast is the only thing that
        // makes a primitive read as a building without textures.
        sun.intensity = 2.60f;
        sun.color = new Color(0.75f, 0.84f, 1.0f);
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.85f;
        // Facade edges were showing black sawtooth: acne from a soft shadow map
        // at this scale. Bias up and pull the shadow distance in.
        sun.shadowBias = 0.06f;
        sun.shadowNormalBias = 0.45f;
        sun.shadowNearPlane = 0.35f;
        QualitySettings.shadowDistance = shadowTight ? 35f : 70f;
        QualitySettings.shadowCascades = 2;
        QualitySettings.shadowResolution = shadowTight ? ShadowResolution.VeryHigh : ShadowResolution.High;
        sun.transform.rotation = Quaternion.Euler(14f, -55f, 0f);

        // Cool moon key so unlit faces still read as surfaces at night.
        // Fill from the camera side: walls facing the player are never pure
        // black, so the facade colormaps read at 30 m.
        var fill = new GameObject("FacadeFill").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = 0.40f;
        fill.color = new Color(0.72f, 0.80f, 0.95f);
        fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.Euler(12f, 4f, 0f);

        // A weapon light. The whole complaint was that he cannot see what he is
        // shooting at or what is in his hands; a night street lit only by ambient
        // and a moon is a blackout on a phone screen. The light rides the camera
        // so what he looks at is lit, and the street stays a night street.
        var torch = new GameObject("WeaponLight").AddComponent<Light>();
        torch.transform.SetParent(cam.transform, false);
        torch.transform.localPosition = new Vector3(0.12f, -0.08f, 0.1f);
        torch.type = LightType.Spot;
        torch.range = 55f;
        torch.spotAngle = 62f;
        torch.intensity = 3.4f;
        torch.color = new Color(1f, 0.96f, 0.88f);
        torch.shadows = LightShadows.Soft;
        torch.shadowStrength = 0.55f;
        Debug.Log("WEAPON_LIGHT on=True range=" + torch.range + " angle=" + torch.spotAngle);

        var moon = new GameObject("Moon").AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.intensity = 0.35f;
        moon.color = new Color(0.55f, 0.68f, 0.95f);
        moon.shadows = LightShadows.None;
        moon.transform.rotation = Quaternion.Euler(26f, 152f, 0f);

        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(40f, 1f, 80f);
        var mat = new Material(Shader.Find("Standard"));
        var tex = Resources.Load<Texture2D>("tex/asphalt_diff");
        if (tex != null) { mat.mainTexture = tex; mat.mainTextureScale = new Vector2(40f, 80f); }
        mat.color = tex != null ? new Color(0.60f, 0.60f, 0.60f) : new Color(0.12f, 0.11f, 0.10f);
        var nrm = Resources.Load<Texture2D>("tex/asphalt_nor");
        if (nrm != null)
        {
            mat.SetTexture("_BumpMap", nrm);
            mat.SetTextureScale("_BumpMap", new Vector2(40f, 80f));
            mat.EnableKeyword("_NORMALMAP");
        }
        var ao = Resources.Load<Texture2D>("tex/asphalt_ao");
        if (ao != null) mat.SetTexture("_OcclusionMap", ao);
        mat.SetFloat("_Glossiness", 0.10f);
        ground.GetComponent<Renderer>().sharedMaterial = mat;
    }

    // The spawn point itself can be inside a building - the generator only
    // guarantees a gap to the footprints it placed, and a building can still
    // sit over the road. Inside one there is no sky, no horizon and no street:
    // the whole frame is one dark wall, which is exactly the frame that keeps
    // coming back. So search a grid around the intended spawn for a spot that
    // is clear at chest height AND has open sky above it, then face the longest
    // clear line from there.
    void FindOpenSpawn(Transform p)
    {
        Vector3 origin = p.position;
        Vector3 best = origin;
        float bestScore = -1f;
        for (int ix = -20; ix <= 20; ix++)
        {
            for (int iz = -20; iz <= 20; iz++)
            {
                Vector3 c = new Vector3(origin.x + ix * 2f, 0.05f, origin.z + iz * 2f);
                if (c.x < -CityScatter.HalfW + 12f || c.x > CityScatter.HalfW - 12f) continue;
                if (c.z < -CityScatter.HalfL + 12f || c.z > CityScatter.HalfL - 12f) continue;
                if (Physics.CheckSphere(c + Vector3.up * 1.0f, 0.8f)) continue;
                if (Physics.Raycast(c + Vector3.up * 1.6f, Vector3.up, 80f)) continue;
                float clear = ClearestLine(c);
                float score = clear - Vector3.Distance(c, origin) * 0.35f;
                if (score > bestScore) { bestScore = score; best = c; }
            }
        }
        p.position = best;
        FaceOpenStreet(p);
        Debug.Log("SPAWN_OPEN pos=" + best.x.ToString("F1") + "," + best.z.ToString("F1") +
                  " moved=" + Vector3.Distance(best, origin).ToString("F1") +
                  " sky=True");
    }

    float ClearestLine(Vector3 p)
    {
        float best = 0f;
        Vector3 eye = p + Vector3.up * 1.6f;
        Vector3 chest = p + Vector3.up * 1.0f;
        for (int i = 0; i < 16; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
            float clear = 200f;
            if (Physics.Raycast(eye, dir, out RaycastHit h, 200f)) clear = h.distance;
            if (Physics.Raycast(chest, dir, out RaycastHit h2, 200f)) clear = Mathf.Min(clear, h2.distance);
            if (clear > best) best = clear;
        }
        return best;
    }

    // He presses PLAY and the first thing he sees should be the street he is
    // standing in, not the nearest facade two metres away. Pick the clearest of
    // sixteen directions at eye and chest height and turn him to it, so the
    // first frame does not depend on where the generator happened to put a
    // building.
    void FaceOpenStreet(Transform p)
    {
        float best = -1f;
        float bestYaw = 0f;
        Vector3 eye = p.position + Vector3.up * 1.6f;
        Vector3 chest = p.position + Vector3.up * 1.0f;
        for (int i = 0; i < 16; i++)
        {
            float yaw = i * 22.5f;
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float clear = 200f;
            if (Physics.Raycast(eye, dir, out RaycastHit h, 200f)) clear = h.distance;
            if (Physics.Raycast(chest, dir, out RaycastHit h2, 200f)) clear = Mathf.Min(clear, h2.distance);
            if (clear > best) { best = clear; bestYaw = yaw; }
        }
        var tp = p.GetComponent<TouchPlayer>();
        if (tp != null) tp.FaceYaw(bestYaw);
        Debug.Log("SPAWN_FACE yaw=" + bestYaw.ToString("F0") + " clear=" + best.ToString("F1"));
    }

    void BuildAudio()
    {
        var wind = Resources.Load<AudioClip>("audio/wind");
        if (wind != null)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = wind;
            src.loop = true;
            src.volume = 0.18f;
            src.spatialBlend = 0f;
            src.Play();
            Debug.Log("AUDIO wind loop");
        }
        var music = Resources.Load<AudioClip>("audio/music");
        if (music != null)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = music;
            src.loop = true;
            src.volume = 0.12f;
            src.spatialBlend = 0f;
            src.mute = PlayerPrefs.GetInt("opt_music", 1) == 0;
            src.Play();
            Music = src;
            Debug.Log("AUDIO music loop");
        }
    }

    GameObject BuildPlayer()
    {
        var p = new GameObject("Player");
        p.transform.position = new Vector3(0f, 0.05f, -6f);
        var cc = p.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.34f; cc.center = new Vector3(0f, 0.9f, 0f);
        var pl = p.AddComponent<TouchPlayer>();
        var cam = Camera.main.transform;
        cam.SetParent(p.transform, false);
        cam.localPosition = new Vector3(0f, 1.60f, 0.05f);
        cam.localRotation = Quaternion.identity;
        pl.cam = Camera.main;
        var gun = Weapon.Build(p.transform, cam);
        pl.weapon = gun;
        // "I get stuck and cannot move" cannot be settled by a swipe the
        // emulator may never sample at one frame per second. This drives the
        // stick itself for three seconds and reports the distance covered.
        if (IntentFlag("walktest")) p.AddComponent<WalkTest>();
        return p;
    }
}

// Drives the player forward for three seconds with no touch input at all, then
// says how far he went. If this reports zero, the player cannot move and that is
// a code fault, not a slow emulator.
public class WalkTest : MonoBehaviour
{
    TouchPlayer tp;
    Vector3 startPos;
    float t0;
    bool started;
    bool done;
    float tickT;

    void Start()
    {
        Debug.Log("WALKTEST_ADDED on=" + name);
    }

    void Update()
    {
        if (tp == null)
        {
            tp = Object.FindObjectOfType<TouchPlayer>();
            return;
        }
        if (done) return;
        if (!started)
        {
            // Not before the menu closes: GameState.playStart is zero until PLAY,
            // so the first version of this test drove the stick while the menu
            // was still up, TouchPlayer ignored it, and the test reported zero
            // metres for a player who was never being asked to walk.
            if (MenuUI.IsOpen) return;
            if (Time.time < GameState.playStart + 0.5f) return;
            started = true;
            startPos = tp.transform.position;
            t0 = Time.time;
        }
        if (Time.time - t0 < 2.5f)
        {
            tp.forcedMove = new Vector2(0f, 1f);
            // One line a second while it drives: if the player still does not
            // move, the difference between "the stick never arrived" and "the
            // stick arrived and the controller refused" is in this line.
            tickT += Time.deltaTime;
            if (tickT > 1f)
            {
                tickT = 0f;
                Debug.Log("WALKTEST t=" + (Time.time - t0).ToString("F1") +
                          " pos=" + tp.transform.position.x.ToString("F2") + "," + tp.transform.position.z.ToString("F2") +
                          " walked=" + Vector3.Distance(tp.transform.position, startPos).ToString("F2"));
            }
            return;
        }
        done = true;
        tp.forcedMove = Vector2.zero;
        Debug.Log("PLAYER_WALKTEST walked=" + Vector3.Distance(tp.transform.position, startPos).ToString("F1") +
                  " from=" + startPos.x.ToString("F1") + "," + startPos.z.ToString("F1") +
                  " to=" + tp.transform.position.x.ToString("F1") + "," + tp.transform.position.z.ToString("F1"));
    }
}
