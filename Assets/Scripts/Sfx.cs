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

    float crowdLevel = 0.16f;
    float crowdTarget = 0.16f;
    float crowdBoost;
    bool loaded;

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
        float target = Mathf.Clamp(crowdTarget + crowdBoost, 0.10f, 0.70f);
        crowdLevel = Mathf.MoveTowards(crowdLevel, target, Time.unscaledDeltaTime * 0.6f);
        if (crowd != null) crowd.volume = crowdLevel;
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
            crowdOne.PlayOneShot(goalClip, 0.95f);
        }
        crowdBoost = 0.40f;
    }

    public void NearMiss()
    {
        if (crowdOne != null && nearMissClip != null) crowdOne.PlayOneShot(nearMissClip, 0.55f);
    }

    public void SetCrowd(float level) { crowdTarget = Mathf.Clamp(level, 0.10f, 0.34f); }

    bool netSourceReady() { return oneShot != null && netClip != null; }

    void Play(AudioClip c, float volume)
    {
        if (oneShot == null || c == null) return;
        oneShot.pitch = Random.Range(0.97f, 1.04f);
        oneShot.PlayOneShot(c, volume);
    }
}
