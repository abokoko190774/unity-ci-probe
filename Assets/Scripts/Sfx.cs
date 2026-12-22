using UnityEngine;

// Every sound in the trial is generated in code, so the build ships no audio
// files: a kick thump, a whistle, a crowd bed that rises near a goal and a cheer.
public class Sfx : MonoBehaviour
{
    public static Sfx I;

    AudioSource oneShot;
    AudioSource crowd;
    AudioClip kickClip, whistleClip, cheerClip, bounceClip, skillClip;
    float crowdLevel = 0.10f;
    float crowdTarget = 0.10f;

    void Awake()
    {
        I = this;
        oneShot = gameObject.AddComponent<AudioSource>();
        oneShot.playOnAwake = false;
        oneShot.spatialBlend = 0f;

        crowd = gameObject.AddComponent<AudioSource>();
        crowd.playOnAwake = false;
        crowd.loop = true;
        crowd.spatialBlend = 0f;
        crowd.volume = crowdLevel;

        kickClip = MakeKick();
        whistleClip = MakeWhistle();
        cheerClip = MakeCheer();
        bounceClip = MakeBounce();
        skillClip = MakeWhoosh();
        crowd.clip = MakeCrowd();
        crowd.Play();
    }

    void Update()
    {
        crowdLevel = Mathf.MoveTowards(crowdLevel, crowdTarget, Time.unscaledDeltaTime * 0.6f);
        if (crowd != null) crowd.volume = crowdLevel;
    }

    public void Kick() { Play(kickClip, 0.55f); }
    public void Whistle() { Play(whistleClip, 0.35f); }
    public void Goal() { Play(cheerClip, 0.8f); }
    public void Bounce() { Play(bounceClip, 0.25f); }
    public void Skill() { Play(skillClip, 0.45f); }

    public void SetCrowd(float level) { crowdTarget = Mathf.Clamp(level, 0.06f, 0.5f); }

    void Play(AudioClip c, float volume)
    {
        if (oneShot == null || c == null) return;
        oneShot.PlayOneShot(c, volume);
    }

    // ---------- generators ----------

    const int Rate = 44100;

    static AudioClip Build(string name, float seconds, System.Func<float, int, float> sample)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(seconds * Rate));
        float[] data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)Rate;
            data[i] = Mathf.Clamp(sample(t, i), -1f, 1f);
        }
        AudioClip clip = AudioClip.Create(name, count, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeKick()
    {
        System.Random rng = new System.Random(7);
        float[] noise = new float[2048];
        for (int i = 0; i < noise.Length; i++) noise[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
        return Build("kick", 0.16f, (t, i) =>
        {
            float env = Mathf.Exp(-t * 42f);
            float thump = Mathf.Sin(2f * Mathf.PI * 95f * t) * Mathf.Exp(-t * 26f);
            float n = noise[i % noise.Length] * env;
            return thump * 0.65f + n * 0.45f;
        });
    }

    static AudioClip MakeBounce()
    {
        System.Random rng = new System.Random(11);
        float[] noise = new float[1024];
        for (int i = 0; i < noise.Length; i++) noise[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
        return Build("bounce", 0.09f, (t, i) =>
        {
            float env = Mathf.Exp(-t * 70f);
            return (noise[i % noise.Length] * 0.5f + Mathf.Sin(2f * Mathf.PI * 160f * t) * 0.5f) * env;
        });
    }

    // A short rising whoosh for the skill burst.
    static AudioClip MakeWhoosh()
    {
        System.Random rng = new System.Random(41);
        float[] noise = new float[2048];
        for (int i = 0; i < noise.Length; i++) noise[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
        float lp = 0f;
        return Build("whoosh", 0.30f, (t, i) =>
        {
            float env = Mathf.Sin(Mathf.Clamp01(t / 0.30f) * Mathf.PI);
            float n = noise[i % noise.Length];
            lp += (n - lp) * 0.22f;
            float air = lp * 0.8f + Mathf.Sin(2f * Mathf.PI * (420f + 900f * t) * t) * 0.15f;
            return air * env * 0.7f;
        });
    }

    static AudioClip MakeWhistle()
    {
        return Build("whistle", 0.42f, (t, i) =>
        {
            float env = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 5.5f);
            float vibrato = Mathf.Sin(2f * Mathf.PI * 26f * t) * 70f;
            float tone = Mathf.Sin(2f * Mathf.PI * (2150f + vibrato) * t);
            float air = Mathf.Sin(2f * Mathf.PI * (3200f + vibrato) * t) * 0.25f;
            return (tone + air) * env * 0.6f;
        });
    }

    static AudioClip MakeCheer()
    {
        System.Random rng = new System.Random(23);
        float[] noise = new float[8192];
        for (int i = 0; i < noise.Length; i++) noise[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
        float lp = 0f;
        return Build("cheer", 1.7f, (t, i) =>
        {
            float rise = Mathf.Clamp01(t / 0.18f);
            float fall = Mathf.Exp(-Mathf.Max(0f, t - 0.5f) * 2.2f);
            float env = rise * fall;
            float n = noise[i % noise.Length];
            lp += (n - lp) * 0.18f;
            float voice = Mathf.Sin(2f * Mathf.PI * 320f * t) * 0.10f + Mathf.Sin(2f * Mathf.PI * 480f * t) * 0.08f;
            return (lp * 0.9f + voice) * env;
        });
    }

    static AudioClip MakeCrowd()
    {
        System.Random rng = new System.Random(31);
        int count = Rate * 4;
        float[] data = new float[count];
        float lp = 0f;
        for (int i = 0; i < count; i++)
        {
            float n = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (n - lp) * 0.045f;
            float t = i / (float)Rate;
            float swell = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 0.18f * t);
            data[i] = lp * 0.85f * swell;
        }
        // Fade the seam so the loop does not click.
        int fade = Rate / 4;
        for (int i = 0; i < fade; i++)
        {
            float k = i / (float)fade;
            data[i] *= k;
            data[count - 1 - i] *= k;
        }
        AudioClip clip = AudioClip.Create("crowd", count, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
