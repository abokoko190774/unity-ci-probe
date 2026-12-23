using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

// Every sound in the trial is a real recording loaded from StreamingAssets/sfx,
// all released CC0. The clips are trimmed so the transient lands at the start,
// which is what makes a kick sound like it belongs to the shot.
//
// Source and licence for each file (all CC0 1.0, public domain):
//   kick.ogg     "Ball Kicked"            Joseph SARDIN  https://bigsoundbank.com/ball-kicked-s1044.html
//   bounce.ogg   "Ball Rebounds"          Joseph SARDIN  https://bigsoundbank.com/ball-rebounds-s1045.html
//   net.ogg      "Ball Rebounds" (low-passed) Joseph SARDIN https://bigsoundbank.com/ball-rebounds-s1045.html
//   whistle.ogg  "Plastic Whistle"        Joseph SARDIN  https://bigsoundbank.com/plastic-whistle-s1017.html
//   cheer.ogg    "Applause 600 People"    Joseph SARDIN  https://bigsoundbank.com/applause-600-people-s0021.html
//   crowd.ogg    "School Playground Football" Francois TJP https://bigsoundbank.com/school-playground-football-s1072.html
public class Sfx : MonoBehaviour
{
    public static Sfx I;

    AudioSource oneShot;
    AudioSource crowd;
    AudioSource netSource;
    AudioClip kickClip, bounceClip, netClip, whistleClip, cheerClip, crowdClip;
    float crowdLevel = 0.10f;
    float crowdTarget = 0.10f;
    float crowdBoost;
    bool loaded;

    void Awake()
    {
        I = this;
        oneShot = gameObject.AddComponent<AudioSource>();
        oneShot.playOnAwake = false;
        oneShot.spatialBlend = 0f;

        netSource = gameObject.AddComponent<AudioSource>();
        netSource.playOnAwake = false;
        netSource.spatialBlend = 0f;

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
        yield return Load(dir + "kick.ogg", c => kickClip = c);
        yield return Load(dir + "bounce.ogg", c => bounceClip = c);
        yield return Load(dir + "net.ogg", c => netClip = c);
        yield return Load(dir + "whistle.ogg", c => whistleClip = c);
        yield return Load(dir + "cheer.ogg", c => cheerClip = c);
        yield return Load(dir + "crowd.ogg", c => crowdClip = c);
        loaded = true;
        if (crowdClip != null)
        {
            crowd.clip = crowdClip;
            crowd.volume = crowdLevel;
            crowd.Play();
        }
        Debug.Log("SFX_LOADED kick=" + (kickClip != null) + " bounce=" + (bounceClip != null) +
                  " net=" + (netClip != null) + " whistle=" + (whistleClip != null) +
                  " cheer=" + (cheerClip != null) + " crowd=" + (crowdClip != null));
    }

    IEnumerator Load(string path, System.Action<AudioClip> assign)
    {
        using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(path, AudioType.OGGVORBIS))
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
        // A goal makes the crowd swell and then settle, instead of the bed just
        // looping at one level through the whole match.
        if (crowdBoost > 0f) crowdBoost = Mathf.Max(0f, crowdBoost - Time.unscaledDeltaTime * 0.22f);
        float target = Mathf.Clamp(crowdTarget + crowdBoost, 0.06f, 0.75f);
        crowdLevel = Mathf.MoveTowards(crowdLevel, target, Time.unscaledDeltaTime * 0.6f);
        if (crowd != null) crowd.volume = crowdLevel;
    }

    public bool Loaded { get { return loaded; } }

    public void Kick() { Play(kickClip, 0.85f); }
    public void Bounce() { Play(bounceClip, 0.35f); }
    public void Whistle() { Play(whistleClip, 0.55f); }

    // A step-over is a light touch on the ball, so it is the same recording at a
    // higher pitch and a lower level rather than a new synthesised sound.
    public void Skill()
    {
        if (oneShot == null || kickClip == null) return;
        oneShot.pitch = 1.22f;
        oneShot.PlayOneShot(kickClip, 0.32f);
        oneShot.pitch = 1f;
    }

    public void Net()
    {
        if (netSource == null || netClip == null) return;
        netSource.pitch = Random.Range(0.94f, 1.06f);
        netSource.PlayOneShot(netClip, 0.8f);
    }

    public void Goal()
    {
        Play(cheerClip, 0.95f);
        crowdBoost = 0.45f;
    }

    public void SetCrowd(float level) { crowdTarget = Mathf.Clamp(level, 0.06f, 0.40f); }

    void Play(AudioClip c, float volume)
    {
        if (oneShot == null || c == null) return;
        oneShot.pitch = Random.Range(0.95f, 1.05f);
        oneShot.PlayOneShot(c, volume);
    }
}
