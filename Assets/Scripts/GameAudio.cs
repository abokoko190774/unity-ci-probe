using UnityEngine;

// Everything the game makes a sound with, built at boot from arrays of samples
// rather than shipped as audio files. Nothing here can be unlicensed, and the
// APK carries no audio it has to decode off disk.
//
// The split follows where the sound belongs: the match gets a crowd bed and
// short effects, the menu gets a music bed. Music under a match would fight the
// crowd, so the music source is only running on the menu and the results screen.
public class GameAudio : MonoBehaviour
{
    public static GameAudio I;

    const int Rate = 22050;
    const string VolumeKey = "settings.volume";

    AudioSource fx;
    AudioSource crowd;
    AudioSource music;

    AudioClip kickClip, postClip, netClip, whistleClip, goalClip, clickClip;
    AudioClip crowdClip, musicClip;

    // Effects and crowd are scaled by the volume setting; the crowd sits under
    // the effects so a kick is never drowned by the bed.
    const float CrowdShare = 0.42f;
    const float MusicShare = 0.55f;

    float volume = 0.8f;
    float crowdNow;
    float excite;
    bool crowdRunning;
    bool musicRunning;

    public static GameAudio Ensure()
    {
        if (I != null) return I;
        GameObject go = new GameObject("GameAudio");
        I = go.AddComponent<GameAudio>();
        DontDestroyOnLoad(go);
        return I;
    }

    void Awake()
    {
        I = this;
        volume = PlayerPrefs.GetFloat(VolumeKey, 0.8f);
        Build();
    }

    void Build()
    {
        kickClip = Clip("kick", 0.22f, KickFill);
        postClip = Clip("post", 0.60f, PostFill);
        netClip = Clip("net", 0.42f, NetFill);
        whistleClip = Clip("whistle", 0.55f, WhistleFill);
        goalClip = Clip("goal", 1.40f, GoalFill);
        clickClip = Clip("click", 0.07f, ClickFill);
        crowdClip = Clip("crowd", 8f, CrowdFill);
        musicClip = Clip("music", 9.6f, MusicFill);

        fx = NewSource("FX", false, 0f);
        crowd = NewSource("Crowd", true, 0f);
        music = NewSource("Music", true, 0f);
        crowd.clip = crowdClip;
        music.clip = musicClip;

        ApplyVolume();
        Debug.Log("AUDIO_BUILT clips=7 rate=" + Rate + " volume=" + volume.ToString("F2"));
    }

    AudioSource NewSource(string name, bool loop, float spatial)
    {
        GameObject go = new GameObject("Audio" + name);
        go.transform.SetParent(transform, false);
        AudioSource s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = spatial;
        s.volume = 0f;
        return s;
    }

    public float Volume { get { return volume; } }

    public void SetVolume(float v)
    {
        volume = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(VolumeKey, volume);
        PlayerPrefs.Save();
        ApplyVolume();
        // A slider you cannot hear change is a dead control, so the new level
        // is audible on the frame you move it.
        PlayClick();
        Debug.Log("AUDIO_VOLUME volume=" + volume.ToString("F2"));
    }

    void ApplyVolume()
    {
        if (fx != null) fx.volume = volume;
        if (music != null) music.volume = musicRunning ? volume * MusicShare : 0f;
        if (crowd != null) crowd.volume = crowdRunning ? crowdNow : 0f;
    }

    public void PlayKick() { One(kickClip, 1f); }
    public void PlayPost() { One(postClip, 0.9f); }
    public void PlayNet() { One(netClip, 0.8f); }
    public void PlayWhistle() { One(whistleClip, 0.9f); }
    public void PlayClick() { One(clickClip, 0.6f); }

    public void PlayGoal()
    {
        One(goalClip, 1f);
        Excite(1f);
    }

    void One(AudioClip c, float gain)
    {
        if (fx == null || c == null || volume <= 0.001f) return;
        fx.PlayOneShot(c, gain);
    }

    // The crowd belongs to the match: it starts at kickoff and stops when the
    // match does.
    public void Match(bool on)
    {
        crowdRunning = on;
        if (crowd != null)
        {
            if (on && !crowd.isPlaying) crowd.Play();
            if (!on) crowd.Stop();
            crowd.volume = on ? volume * CrowdShare * (0.55f + 0.45f * excite) : 0f;
        }
        if (on) Excite(0f);
        Debug.Log("AUDIO_CROWD on=" + on);
    }

    public void Menu(bool on)
    {
        musicRunning = on;
        if (music != null)
        {
            if (on && !music.isPlaying) music.Play();
            if (!on) music.Stop();
            music.volume = on ? volume * MusicShare : 0f;
        }
        Debug.Log("AUDIO_MUSIC on=" + on);
    }

    // A crowd that lifts when the ball is near the box and settles when it is
    // not is what makes a match feel watched, and it costs a distance check.
    public void WatchBall(Vector3 ball)
    {
        float dx = Mathf.Abs(Mathf.Abs(ball.x) - 9f);
        float dz = Mathf.Abs(ball.z);
        float near = Mathf.Clamp01(1f - (dx + dz) / 9f);
        if (near > excite) excite = Mathf.Lerp(excite, near, 0.08f);
    }

    public void Excite(float amount)
    {
        excite = Mathf.Clamp01(Mathf.Max(excite, amount));
    }

    void Update()
    {
        // The swell decays on its own, so a goal lifts the crowd and the ground
        // comes back down without anything having to remember to lower it.
        excite = Mathf.Max(0f, excite - Time.deltaTime * 0.55f);
        if (crowd == null || !crowdRunning) return;
        float want = volume * CrowdShare * (0.55f + 0.45f * excite);
        crowdNow = Mathf.MoveTowards(crowdNow, want, Time.deltaTime * 0.9f);
        crowd.volume = crowdNow;
    }

    // ---------- synthesis ----------

    // A clip is filled in one pass, sample by sample, so a noise bed costs the
    // same as a tone. Every generator keeps its own filter state between
    // samples; computing each sample from t alone would re-run the whole
    // signal for every sample and take minutes at boot.
    delegate void Fill(float[] data, int count);

    static AudioClip Clip(string name, float seconds, Fill f)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(seconds * Rate));
        float[] data = new float[n];
        f(data, n);
        float peak = 0.0001f;
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Abs(data[i]);
            if (a > peak) peak = a;
        }
        float g = 0.85f / peak;
        for (int i = 0; i < n; i++) data[i] *= g;

        AudioClip c = AudioClip.Create(name, n, 1, Rate, false);
        c.SetData(data, 0);
        return c;
    }

    // One-pole low pass, used to shape noise into a thud, a net or a crowd.
    static float Lp(ref float state, float input, float a)
    {
        state += a * (input - state);
        return state;
    }

    static float Noise(System.Random r)
    {
        return (float)(r.NextDouble() * 2.0 - 1.0);
    }

    static void KickFill(float[] d, int n)
    {
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float thump = Mathf.Sin(2f * Mathf.PI * 58f * t) * Mathf.Exp(-t * 16f);
            float body = Mathf.Sin(2f * Mathf.PI * 130f * t) * Mathf.Exp(-t * 42f) * 0.35f;
            d[i] = thump + body;
        }
    }

    static void PostFill(float[] d, int n)
    {
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float a = Mathf.Sin(2f * Mathf.PI * 523f * t);
            float b = Mathf.Sin(2f * Mathf.PI * 791f * t) * 0.55f;
            float c = Mathf.Sin(2f * Mathf.PI * 1187f * t) * 0.25f;
            d[i] = (a + b + c) * Mathf.Exp(-t * 6.5f);
        }
    }

    static void NetFill(float[] d, int n)
    {
        System.Random r = new System.Random(7);
        float lp1 = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float x = Noise(r);
            float a = Lp(ref lp1, x, 0.35f);
            float b = Lp(ref lp2, x, 0.06f);
            d[i] = (a - b) * Mathf.Exp(-t * 7f);
        }
    }

    static void WhistleFill(float[] d, int n)
    {
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float vib = 40f * Mathf.Sin(2f * Mathf.PI * 6.5f * t);
            float a = Mathf.Sin(2f * Mathf.PI * (2080f + vib) * t);
            float b = Mathf.Sin(2f * Mathf.PI * (2210f + vib) * t) * 0.5f;
            float attack = Mathf.Clamp01(t / 0.02f);
            d[i] = (a + b) * attack * Mathf.Exp(-t * 2.2f);
        }
    }

    static void GoalFill(float[] d, int n)
    {
        System.Random r = new System.Random(11);
        float lp1 = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float horn = Mathf.Sin(2f * Mathf.PI * 146f * t) * Mathf.Exp(-t * 2.2f) * 0.5f;
            float swell = Mathf.Clamp01((t - 0.12f) / 0.5f) * Mathf.Exp(-Mathf.Max(0f, t - 0.62f) * 1.1f);
            float x = Noise(r);
            float a = Lp(ref lp1, x, 0.30f);
            float b = Lp(ref lp2, x, 0.03f);
            d[i] = horn + (a - b) * swell * 0.9f;
        }
    }

    static void ClickFill(float[] d, int n)
    {
        System.Random r = new System.Random(3);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float x = Noise(r);
            d[i] = Lp(ref lp, x, 0.55f) * Mathf.Exp(-t * 90f);
        }
    }

    // Three bands of noise with slow independent swells. The head of the clip is
    // crossfaded with the continuation of the tail, so the loop has no seam.
    static void CrowdFill(float[] d, int n)
    {
        int fade = Mathf.RoundToInt(0.25f * Rate);
        int total = n + fade;
        float[] raw = new float[total];
        System.Random r = new System.Random(29);
        float lo1 = 0f, lo2 = 0f, mid1 = 0f, mid2 = 0f, hi = 0f;
        for (int i = 0; i < total; i++)
        {
            float t = i / (float)Rate;
            float x = Noise(r);
            float a = Lp(ref lo1, x, 0.05f);
            float b = Lp(ref lo2, x, 0.015f);
            float lowBand = a - b;
            float c = Lp(ref mid1, x, 0.20f);
            float e2 = Lp(ref mid2, x, 0.05f);
            float midBand = c - e2;
            float e = Lp(ref hi, x, 0.65f);
            float hiBand = e - c;
            float s1 = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 0.11f * t);
            float s2 = 0.70f + 0.30f * Mathf.Sin(2f * Mathf.PI * 0.07f * t + 1.7f);
            float s3 = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 0.17f * t + 0.4f);
            raw[i] = lowBand * 2.6f * s1 + midBand * 1.5f * s2 + hiBand * 0.7f * s3;
        }
        for (int i = 0; i < n; i++)
        {
            if (i < fade)
            {
                float k = i / (float)fade;
                d[i] = raw[i] * k + raw[n + i] * (1f - k);
            }
            else d[i] = raw[i];
        }
    }

    // A short loop for the menu: kick, snare and a bass line in A minor, four
    // bars at 100 beats per minute. Simple on purpose. The crowd is what makes
    // the match feel alive; this only has to stop the first screen being silent.
    static void MusicFill(float[] d, int n)
    {
        const float bpm = 100f;
        float beat = 60f / bpm;
        float bar = beat * 4f;
        float[] roots = { 110f, 87.31f, 130.81f, 98f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float inBar = t - Mathf.Floor(t / bar) * bar;
            int barIndex = Mathf.FloorToInt(t / bar) % 4;

            float v = 0f;
            float k1 = inBar;
            float k2 = inBar - beat * 2f;
            if (k1 >= 0f && k1 < 0.25f) v += Mathf.Sin(2f * Mathf.PI * 60f * k1) * Mathf.Exp(-k1 * 22f) * 0.9f;
            if (k2 >= 0f && k2 < 0.25f) v += Mathf.Sin(2f * Mathf.PI * 60f * k2) * Mathf.Exp(-k2 * 22f) * 0.9f;

            float s1 = inBar - beat;
            float s2 = inBar - beat * 3f;
            if (s1 >= 0f && s1 < 0.12f) v += Mathf.Sin(2f * Mathf.PI * 190f * s1) * Mathf.Exp(-s1 * 45f) * 0.35f;
            if (s2 >= 0f && s2 < 0.12f) v += Mathf.Sin(2f * Mathf.PI * 190f * s2) * Mathf.Exp(-s2 * 45f) * 0.35f;

            float f = roots[Mathf.Clamp(barIndex, 0, 3)];
            float env = 0.5f + 0.5f * Mathf.Exp(-inBar * 1.2f);
            v += Mathf.Sin(2f * Mathf.PI * f * t) * 0.30f * env;
            v += Mathf.Sin(2f * Mathf.PI * f * 1.26f * t) * 0.12f * env;
            d[i] = v;
        }
    }
}
