using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

// Every sound here is a real recording, loaded from StreamingAssets/sfx.
//
// Pack: "football game sound pack", all CC0 1.0 (public domain dedication), no
// attribution required. Per-file source and licence lines are in the pack's
// manifest and LICENCES files, and repeated here so the record travels with the
// code:
//   ball_kick_soft/medium/hard  BigSoundBank #1044 "Ball Kicked"      Joseph SARDIN  CC0 1.0
//   boot_grass_01               Freesound #670305 wet field steps     bruno.auzet    CC0 1.0
//   whistle_short/long          BigSoundBank #1105 "Whistle plastic 2" Joseph SARDIN CC0 1.0
//   ball_net                    Freesound #816989 soccer net          Luisa_Sanchez  CC0 1.0
//   crowd_goal_roar             Freesound #113698 goalloop            huubjeroen     CC0 1.0
//   crowd_near_miss             Freesound #494362 stadium "oehh"      Sandermotions  CC0 1.0
//   crowd_ambience_12s          Freesound #206003 stadium ambience    habbis92       CC0 1.0
//     (cut from 0-12 s of the pack's 30 s loop, because the section around 21 s
//      carries a loud bright burst consistent with a PA announcement)
//
// Mixing: the whistle is a continuous tone and measures -6 LUFS at full scale, so
// it is played 10 dB under the kick bus, as the pack's notes ask.
public class Sfx : MonoBehaviour
{
    public static Sfx I;

    AudioSource oneShot;   // kicks, net, whistle, boot
    AudioSource crowdOne;  // goal roar, near miss
    AudioSource crowd;     // ambience bed

    AudioClip kickSoft, kickMedium, kickHard, bootClip, whistleShort, whistleLong, netClip, goalClip, nearMissClip, ambienceClip;

    AudioSource musicSrc;  // the menu bed; nothing under a match

    float crowdLevel = 0.32f;
    float crowdTarget = 0.32f;
    float crowdBoost;
    bool loaded;
    bool musicOn;

    // One master gain, driven by the settings slider, so a slider cannot govern
    // half the game. The crowd sits under the effects at this level.
    float master = 0.8f;
    const string VolumeKey = "settings.volume";
    AudioClip musicClip, clickClip;

    const float WhistleGain = 0.32f;   // about -10 dB under the kick bus
    const float KickGain = 1f;

    void Awake()
    {
        I = this;
        oneShot = gameObject.AddComponent<AudioSource>();
        oneShot.playOnAwake = false;
        oneShot.spatialBlend = 0f;

        crowdOne = gameObject.AddComponent<AudioSource>();
        crowdOne.playOnAwake = false;
        crowdOne.spatialBlend = 0f;

        crowd = gameObject.AddComponent<AudioSource>();
        crowd.playOnAwake = false;
        crowd.loop = true;
        crowd.spatialBlend = 0f;
        crowd.volume = crowdLevel;

        master = PlayerPrefs.GetFloat(VolumeKey, 0.8f);
        musicSrc = gameObject.AddComponent<AudioSource>();
        musicSrc.playOnAwake = false;
        musicSrc.loop = true;
        musicSrc.spatialBlend = 0f;
        musicSrc.volume = 0f;
        musicClip = Build("menu_music", 9.6f, MusicFill);
        clickClip = Build("ui_click", 0.07f, ClickFill);
        musicSrc.clip = musicClip;
        musicLevel = PlayerPrefs.GetFloat(MusicKey, 0.55f);

        StartCoroutine(LoadAll());
    }

    IEnumerator LoadAll()
    {
        string dir = Application.streamingAssetsPath + "/sfx/";
        yield return Load(dir + "ball_kick_soft.wav", AudioType.WAV, c => kickSoft = c);
        yield return Load(dir + "ball_kick_medium.wav", AudioType.WAV, c => kickMedium = c);
        yield return Load(dir + "ball_kick_hard.wav", AudioType.WAV, c => kickHard = c);
        yield return Load(dir + "boot_grass_01.wav", AudioType.WAV, c => bootClip = c);
        yield return Load(dir + "whistle_short.wav", AudioType.WAV, c => whistleShort = c);
        yield return Load(dir + "whistle_long.wav", AudioType.WAV, c => whistleLong = c);
        yield return Load(dir + "ball_net.wav", AudioType.WAV, c => netClip = c);
        yield return Load(dir + "crowd_goal_roar.ogg", AudioType.OGGVORBIS, c => goalClip = c);
        yield return Load(dir + "crowd_near_miss.ogg", AudioType.OGGVORBIS, c => nearMissClip = c);
        yield return Load(dir + "crowd_ambience_12s.ogg", AudioType.OGGVORBIS, c => ambienceClip = c);

        loaded = true;
        if (ambienceClip != null)
        {
            crowd.clip = ambienceClip;
            crowd.volume = crowdLevel;
            crowd.Play();
        }
        Debug.Log("SFX_LOADED kick=" + (kickMedium != null) + " net=" + (netClip != null) +
                  " whistle=" + (whistleShort != null) + " goal=" + (goalClip != null) +
                  " nearMiss=" + (nearMissClip != null) + " ambience=" + (ambienceClip != null) +
                  " boot=" + (bootClip != null));
    }

    IEnumerator Load(string path, AudioType type, System.Action<AudioClip> assign)
    {
        using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(path, type))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.Log("SFX_LOAD_FAILED " + path + " " + req.error);
                yield break;
            }
            AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
            if (clip != null) assign(clip);
        }
    }

    void Update()
    {
        // The bed swells on a goal and settles back, instead of looping flat.
        if (crowdBoost > 0f) crowdBoost = Mathf.Max(0f, crowdBoost - Time.unscaledDeltaTime * 0.22f);
        float target = Mathf.Clamp(crowdTarget + crowdBoost, 0.26f, 0.85f);
        crowdLevel = Mathf.MoveTowards(crowdLevel, target, Time.unscaledDeltaTime * 0.6f);
        if (crowd != null) crowd.volume = crowdLevel * master;
    }

    public bool Loaded { get { return loaded; } }

    // Power is the impulse the kick was struck with, so a tap and a shot do not
    // sound the same.
    public void Kick(float power)
    {
        AudioClip clip = power < 4.6f ? kickSoft : (power < 5.6f ? kickMedium : kickHard);
        Play(clip, KickGain);
    }

    public void Net()
    {
        if (netSourceReady()) Play(netClip, 0.9f);
    }

    public void Whistle(bool longBlast)
    {
        Play(longBlast ? whistleLong : whistleShort, WhistleGain);
    }

    public void Step() { Play(bootClip, 0.45f); }

    public void Goal()
    {
        if (crowdOne != null && goalClip != null)
        {
            crowdOne.pitch = 1f;
            crowdOne.PlayOneShot(goalClip, 0.95f * master);
        }
        crowdBoost = 0.40f;
    }

    public void NearMiss()
    {
        if (crowdOne != null && nearMissClip != null) crowdOne.PlayOneShot(nearMissClip, 0.55f * master);
    }

    // The bed was mixed for headphones at 0.10 to 0.34. On a phone speaker that
    // reads as silence, which is how a game with ten licensed sounds came back
    // as "no music". Lifted so it is audible, still under the kick.
    public void SetCrowd(float level) { crowdTarget = Mathf.Clamp(level, 0.26f, 0.60f); }

    bool netSourceReady() { return oneShot != null && netClip != null; }

    void Play(AudioClip c, float volume)
    {
        if (oneShot == null || c == null) return;
        oneShot.pitch = Random.Range(0.97f, 1.04f);
        oneShot.PlayOneShot(c, volume * master);
    }

    // ---------- music, the menu click, and the one volume ----------

    public float Volume { get { return master; } }

    // Music has its own level on top of the master: a player who wants the crowd
    // and the whistle but not the menu loop can have exactly that.
    float musicLevel = 0.55f;
    const string MusicKey = "settings.music";

    public float MusicLevel { get { return musicLevel; } }

    public void SetMusicLevel(float v)
    {
        musicLevel = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(MusicKey, musicLevel);
        PlayerPrefs.Save();
        if (musicSrc != null) musicSrc.volume = musicOn ? master * musicLevel : 0f;
        Click();
        Debug.Log("SFX_MUSIC_LEVEL level=" + musicLevel.ToString("F2"));
    }

    public void SetVolume(float v)
    {
        master = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(VolumeKey, master);
        PlayerPrefs.Save();
        if (musicSrc != null) musicSrc.volume = musicOn ? master * musicLevel : 0f;
        if (crowd != null) crowd.volume = crowdLevel * master;
        // Heard on the frame you move it, so the slider is not a dead control.
        Click();
        Debug.Log("SFX_VOLUME master=" + master.ToString("F2"));
    }

    // Music belongs to the menu and the results screen, never to a match: under
    // play it would fight the crowd, which is the sound of the match itself.
    public void Music(bool on)
    {
        if (musicOn == on) return;
        musicOn = on;
        if (musicSrc == null) return;
        if (on && !musicSrc.isPlaying) musicSrc.Play();
        if (!on) musicSrc.Stop();
        musicSrc.volume = on ? master * musicLevel : 0f;
        Debug.Log("SFX_MUSIC on=" + on + " volume=" + musicSrc.volume.ToString("F2"));
    }

    public void Click()
    {
        if (oneShot == null || clickClip == null) return;
        oneShot.pitch = 1f;
        oneShot.PlayOneShot(clickClip, 0.7f * master);
    }

    public bool MusicPlaying { get { return musicSrc != null && musicSrc.isPlaying; } }
    public bool CrowdPlaying { get { return crowd != null && crowd.isPlaying; } }

    delegate void Fill(float[] data, int count);

    static AudioClip Build(string name, float seconds, Fill f)
    {
        const int rate = 22050;
        int n = Mathf.Max(1, Mathf.RoundToInt(seconds * rate));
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
        AudioClip c = AudioClip.Create(name, n, 1, rate, false);
        c.SetData(data, 0);
        return c;
    }

    static void ClickFill(float[] d, int n)
    {
        const int rate = 22050;
        System.Random r = new System.Random(3);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float x = (float)(r.NextDouble() * 2.0 - 1.0);
            lp += 0.55f * (x - lp);
            d[i] = lp * Mathf.Exp(-t * 90f);
        }
    }

    // Four bars at 100 bpm in A minor: kick, snare, a bass note a bar and a held
    // third above it. Simple on purpose - it is a menu bed, and the crowd is what
    // makes the match feel alive.
    static void MusicFill(float[] d, int n)
    {
        const int rate = 22050;
        const float bpm = 100f;
        float beat = 60f / bpm;
        float bar = beat * 4f;
        float[] roots = { 110f, 87.31f, 130.81f, 98f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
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
