using System.Collections;
using System.IO;
using UnityEngine;

// A CI lens, gated on the intent extra "runcam".
//
// The owner asked for three consecutive frames of one running man, side on and close, a
// tenth of a second apart. An adb screencap costs about half a second on the emulator, so
// three of them are three different moments and the stride in them cannot be compared:
// the interval would be whatever the harness happened to spend. This takes the frames
// inside the frame loop at the rate the game is drawing, and prints the game time beside
// each one, so the interval in the log is measured rather than assumed.
//
// It moves a lens and presses the shutter. It changes no pose, no speed and no rule, and
// the shipped game never enters it because the extra is never set there.
public class RunCam : MonoBehaviour
{
    public Camera cam;
    PlayerController[] team;
    PlayerController target;
    MixamoPlayer man;
    string dir;
    Vector3 side = Vector3.forward;
    int shots;

    public bool Done { get; private set; }

    public static RunCam Attach(Camera c, PlayerController[] home)
    {
        if (c == null || home == null || home.Length == 0) return null;
        RunCam r = c.gameObject.GetComponent<RunCam>();
        if (r == null) r = c.gameObject.AddComponent<RunCam>();
        r.cam = c;
        r.team = home;
        return r;
    }

    void Start()
    {
        dir = Path.Combine(Application.persistentDataPath, "runframes");
        try { Directory.CreateDirectory(dir); }
        catch (System.Exception e) { Debug.Log("RUNCAM_DIR_FAILED " + e.GetType().Name); }
        Debug.Log("RUNCAM_START dir=" + dir + " men=" + (team != null ? team.Length : 0));
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        // Picked at speed, not by index. The widest stride belongs to whoever is actually
        // running, and a man walking back to his slot has no stride to judge.
        yield return new WaitForSeconds(0.8f);
        float best = 0f;
        for (int i = 0; i < team.Length; i++)
        {
            if (team[i] == null) continue;
            float v = Rb.GetVelocity(team[i].GetComponent<Rigidbody>()).magnitude;
            if (v > best) { best = v; target = team[i]; }
        }
        if (target == null) { Debug.Log("RUNCAM_NO_TARGET"); yield break; }
        man = target.GetComponent<MixamoPlayer>();
        Debug.Log("RUNCAM_TARGET name=" + target.name + " speed=" + best.ToString("F2") +
                  " man=" + (man != null));
        // Let the lens settle on him first: a camera that has just jumped across the pitch
        // frames the first capture with the man half out of shot.
        yield return new WaitForSeconds(0.7f);
        // Hold the burst until he is running, and throw the burst away if he stops in the
        // middle of it. The kickoff sends every man to a slot and stops him there, and one
        // run caught exactly that: one running frame and two of the same man standing
        // still, which cannot show a stride.
        for (int attempt = 0; attempt < 8; attempt++)
        {
            if (Rb.GetVelocity(target.GetComponent<Rigidbody>()).magnitude < 3f)
            {
                yield return new WaitForSeconds(0.25f);
                continue;
            }
            // Four frames, one at each quarter of the stride, locked to the phase.
            // The old burst took three frames a fixed tenth of a second apart, and
            // it always caught the same place in the cycle: the frames were about a
            // third of a second apart, the phase runs at roughly nine radians a
            // second, so consecutive frames landed about pi apart and every burst
            // started near a multiple of pi - the one moment in the stride where
            // this build's additive swing is zero and the picture is the raw clip.
            // Two runs of the old lens caught frames at phase 3.02 and 6.04, and at
            // 18.84 and 21.86, every one of them within a twentieth of a radian of
            // a half turn. Locking the capture to the phase is the only way the
            // picture can show the arms and the shoulders at all.
            float start = man != null ? man.Phase : 0f;
            int want = 0;
            int guard = 0;
            while (want < 4 && guard++ < 900)
            {
                if (Rb.GetVelocity(target.GetComponent<Rigidbody>()).magnitude < 3f) break;
                float p = Mathf.Repeat((man != null ? man.Phase : 0f) - start, Mathf.PI * 2f);
                if (p >= want * Mathf.PI * 0.5f)
                {
                    yield return new WaitForEndOfFrame();
                    Shoot(want);
                    want++;
                    continue;
                }
                yield return null;
            }
            float end = Rb.GetVelocity(target.GetComponent<Rigidbody>()).magnitude;
            if (end >= 3f && want >= 4)
            {
                Done = true;
                Debug.Log("RUNCAM_DONE frames=" + shots + " attempt=" + attempt + " dir=" + dir);
                yield break;
            }
            Debug.Log("RUNCAM_BURST_LOST speed_end=" + end.ToString("F2") + " want=" + want + " attempt=" + attempt);
            shots = 0;
        }
        Done = true;
        Debug.Log("RUNCAM_NO_BURST dir=" + dir);
    }

    void Shoot(int i)
    {
        Texture2D t = null;
        try { t = ScreenCapture.CaptureScreenshotAsTexture(); }
        catch (System.Exception e) { Debug.Log("RUNCAM_SHOT failed " + e.GetType().Name); return; }
        if (t == null) { Debug.Log("RUNCAM_SHOT null"); return; }
        string path = Path.Combine(dir, "run_" + i + ".png");
        int bytes = -1;
        try
        {
            byte[] png = t.EncodeToPNG();
            File.WriteAllBytes(path, png);
            bytes = png.Length;
            shots++;
        }
        catch (System.Exception e) { Debug.Log("RUNCAM_SHOT write_failed " + e.GetType().Name); }
        Vector3 v = target != null ? Rb.GetVelocity(target.GetComponent<Rigidbody>()) : Vector3.zero;
        Debug.Log("RUNCAM_FRAME idx=" + i + " t=" + Time.time.ToString("F3") +
                  " speed=" + v.magnitude.ToString("F2") +
                  " vel=" + v.x.ToString("F1") + "," + v.z.ToString("F1") +
                  " size=" + t.width + "x" + t.height + " bytes=" + bytes +
                  " path=" + path + " " + (man != null ? man.RunSample() : "no_man"));
        Destroy(t);
    }

    void LateUpdate()
    {
        if (Done || target == null || cam == null) return;
        Vector3 v = Rb.GetVelocity(target.GetComponent<Rigidbody>());
        Vector3 flat = new Vector3(v.x, 0f, v.z);
        if (flat.magnitude > 0.6f)
        {
            // Stand square to the direction he is going, on the broadcast side, so the
            // stride opens across the frame instead of coming at the lens.
            Vector3 perp = new Vector3(-flat.z, 0f, flat.x).normalized;
            if (perp.z < 0f) perp = -perp;
            side = Vector3.Lerp(side, perp, Mathf.Clamp01(Time.deltaTime * 3f)).normalized;
        }
        Vector3 root = target.transform.position;
        cam.transform.position = root + side * 4.2f + new Vector3(0f, 0.25f, 0f);
        cam.transform.LookAt(root + new Vector3(0f, 0.10f, 0f));
    }
}
