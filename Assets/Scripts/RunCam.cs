using System.Collections;
using System.Collections.Generic;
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
    bool portrait;
    bool lineup;
    string portraitName = "";

    public bool Done { get; private set; }

    // Set while the portrait lens is framing a man, so the match camera's follow leaves
    // the camera alone. It is off in the shipped game because the extra is never set.
    public static bool PortraitActive { get; private set; }

    public static RunCam Attach(Camera c, PlayerController[] home)
    {
        if (c == null || home == null || home.Length == 0) return null;
        RunCam r = c.gameObject.GetComponent<RunCam>();
        if (r == null) r = c.gameObject.AddComponent<RunCam>();
        r.cam = c;
        r.team = home;
        return r;
    }

    // The kit's lens: one man, side on, the whole of him in frame, from a distance the log
    // prints so the picture cannot be argued about. Two frames - a match-distance man for
    // scale and a close one for the kit - and the man's height in pixels measured off the
    // camera rather than guessed from the picture.
    // The six men in a row, photographed side on to the lens: the proof that they are six
    // different men and not one man drawn six times.
    public static RunCam AttachLineup(Camera c, PlayerController[] home)
    {
        RunCam r = Attach(c, home);
        if (r == null) return null;
        r.lineup = true;
        return r;
    }

    public static RunCam AttachPortrait(Camera c, PlayerController[] home)
    {
        RunCam r = Attach(c, home);
        if (r == null) return null;
        r.portrait = true;
        return r;
    }

    void Start()
    {
        dir = Path.Combine(Application.persistentDataPath, "runframes");
        try { Directory.CreateDirectory(dir); }
        catch (System.Exception e) { Debug.Log("RUNCAM_DIR_FAILED " + e.GetType().Name); }
        Debug.Log("RUNCAM_START dir=" + dir + " men=" + (team != null ? team.Length : 0) +
                  " portrait=" + portrait);
        if (lineup) StartCoroutine(Lineup());
        else if (portrait) StartCoroutine(Portrait());
        else StartCoroutine(Run());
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

    // ---------- lineup ----------
    // The six roster men in a row, photographed square on, so their size and build can be
    // compared in one picture instead of six. The first attempt photographed them already
    // back in the kickoff formation: the match's own steering had walked them off their
    // marks in the half second between the row being set and the shutter. So the row is
    // held - the six are put back on their marks every frame, and their controllers are off
    // while it is up so nothing they do can move them - and the rest of the squad is put
    // behind the far goal where it cannot walk through the frame.
    IEnumerator Lineup()
    {
        yield return new WaitForSeconds(1.2f);
        PortraitActive = true;
        // One man per roster entry. A squad is larger than the six names - the roster
        // repeats round the slots - so taking every man whose entry is one of the six put
        // ten of them in the row and the same man in it twice.
        var men = new List<PlayerController>();
        var taken = new bool[Roster.Count];
        for (int i = 0; i < team.Length; i++)
        {
            if (team[i] == null) continue;
            MixamoPlayer mp = team[i].GetComponent<MixamoPlayer>();
            int ri = mp != null ? mp.RosterIndex : -1;
            if (ri >= 0 && ri < Roster.Count && !taken[ri])
            {
                taken[ri] = true;
                men.Add(team[i]);
            }
        }
        // Everything else on the pitch, both teams and both keepers: the first attempt only
        // cleared this squad and the other side walked through the shot.
        var aside = new List<PlayerController>();
        PlayerController[] all = Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null || men.Contains(all[i])) continue;
            aside.Add(all[i]);
        }
        men.Sort((a, b) => a.GetComponent<MixamoPlayer>().RosterIndex
                            .CompareTo(b.GetComponent<MixamoPlayer>().RosterIndex));
        // Well out of shot and below the pitch: a man left standing a few metres away, or
        // held in the air by a jump clip he cannot finish, ends up in the frame.
        for (int i = 0; i < aside.Count; i++)
        {
            aside[i].enabled = false;
            aside[i].ResetTo(new Vector3(300f, -60f, 300f + i * 2f));
        }
        // A clean plate: the HUD covers the ends of a row this wide, and a size comparison
        // with a scoreboard across it is a worse comparison. The plates come back after the
        // shutter, and nothing about the men changes.
        Canvas[] plates = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        bool[] plateWas = new bool[plates.Length];
        for (int i = 0; i < plates.Length; i++)
        {
            plateWas[i] = plates[i].enabled;
            plates[i].enabled = false;
        }
        // The HUD is drawn with OnGUI, not on a canvas, so it needs its own switch.
        Hud plateHud = Object.FindFirstObjectByType<Hud>();
        bool hudWas = plateHud != null && plateHud.enabled;
        if (plateHud != null) plateHud.enabled = false;
        const float spacing = 1.10f;
        const float rowX = -12f;
        float[] markY = new float[men.Count];
        for (int i = 0; i < men.Count; i++) markY[i] = men[i].transform.position.y;
        for (int i = 0; i < men.Count; i++)
        {
            men[i].enabled = false;
            men[i].ResetTo(new Vector3(rowX, markY[i], (i - (men.Count - 1) * 0.5f) * spacing));
        }
        // Held for half a second so what is photographed is the man's idle, not a man who
        // has just been teleported.
        for (int k = 0; k < 30; k++)
        {
            for (int i = 0; i < men.Count; i++)
                men[i].ResetTo(new Vector3(rowX, markY[i], (i - (men.Count - 1) * 0.5f) * spacing));
            yield return null;
        }
        // Square on and far enough back that the men at the ends of the row are within three
        // per cent of the same distance as the one in the middle, so a difference in pixels
        // is a difference in the man and not in where he stood. A narrow lens keeps the row
        // filling the frame at that distance.
        cam.transform.position = new Vector3(rowX - 10f, 1.30f, 0f);
        cam.fieldOfView = 30f;
        cam.transform.LookAt(new Vector3(rowX, 1.20f, 0f));
        yield return new WaitForEndOfFrame();
        yield return new WaitForEndOfFrame();
        Debug.Log("LINEUP n=" + men.Count + " spacing=" + spacing.ToString("F2") +
                  " cam=" + cam.transform.position + " fov=" + cam.fieldOfView.ToString("F0"));
        for (int i = 0; i < men.Count; i++)
        {
            MixamoPlayer mp = men[i].GetComponent<MixamoPlayer>();
            int ri = mp != null ? mp.RosterIndex : -1;
            Debug.Log("LINEUP idx=" + ri + " who=" + (ri >= 0 ? Roster.For(ri).Name : men[i].name) +
                      " h=" + (ri >= 0 ? Roster.For(ri).Height.ToString("F2") : "na") +
                      " build=" + (ri >= 0 ? Roster.For(ri).Build.ToString("F2") : "na") +
                      " px=" + (mp != null ? ManPx(cam, mp).ToString() : "na") +
                      " pos=" + men[i].transform.position);
        }
        Shot("lineup");
        Debug.Log("LINEUP_DONE dir=" + dir);
        for (int i = 0; i < plates.Length; i++) plates[i].enabled = plateWas[i];
        if (plateHud != null) plateHud.enabled = hudWas;
        for (int i = 0; i < men.Count; i++) men[i].enabled = true;
        for (int i = 0; i < aside.Count; i++) aside[i].enabled = true;
        PortraitActive = false;
        Done = true;
    }

    // ---------- portrait ----------
    // The controlled man, standing where the kickoff put him, photographed from two
    // distances. Nothing is posed: the frame is whatever the game is doing.
    IEnumerator Portrait()
    {
        yield return new WaitForSeconds(1.0f);
        // Home 0 is the man the player controls; the DIAG line has called him player=
        // since the first build, and he is the one whose kit the owner is judging.
        if (team.Length > 0) target = team[0];
        if (target == null) { Debug.Log("PORTRAIT_NO_TARGET"); PortraitActive = false; Done = true; yield break; }
        man = target.GetComponent<MixamoPlayer>();
        portraitName = target.name;
        PortraitActive = true;

        // The match lens, before this one takes the camera over: how tall the man is on
        // the screen the owner actually plays on.
        Debug.Log("PORTRAIT_MATCHPX who=" + portraitName + " px=" + ManPx(cam) +
                  " cam=" + cam.transform.position + " fov=" + cam.fieldOfView.ToString("F1"));

        yield return new WaitForSeconds(0.4f);
        // Framed on the middle of the man, not on his head: a lens level with the chest
        // puts his feet off the bottom of the frame and the kit is judged on the whole of
        // him. 3.0 m is about the closest a whole man fits at this field of view.
        // The man's root is the middle of his collider, so a lens lifted half a metre
        // above it is level with his chest and looks down the middle of him: the whole of
        // him fits at 3.2 m, and 1.9 m is the close one on his upper body and kit.
        yield return ShootPortrait("portrait_wide", 7.0f, 0.55f, 0.05f);
        yield return ShootPortrait("portrait_mid", 3.2f, 0.55f, 0.05f);
        yield return ShootPortrait("portrait_close", 1.9f, 0.60f, 0.35f);
        Debug.Log("PORTRAIT_DONE dir=" + dir);
        PortraitActive = false;
        Done = true;
    }

    IEnumerator ShootPortrait(string name, float dist, float height, float lookLift)
    {
        Vector3 root = target.transform.position;
        Vector3 fwd = target.transform.forward;
        Vector3 perp = new Vector3(-fwd.z, 0f, fwd.x).normalized;
        if (perp.z < 0f) perp = -perp;
        cam.transform.position = root + perp * dist + new Vector3(0f, height, 0f);
        cam.transform.LookAt(root + new Vector3(0f, height + lookLift, 0f));
        cam.transform.rotation = Quaternion.LookRotation(
            (root + new Vector3(0f, height + lookLift, 0f)) - cam.transform.position, Vector3.up);
        yield return new WaitForEndOfFrame();
        yield return new WaitForEndOfFrame();
        Debug.Log("PORTRAIT_SHOT name=" + name + " who=" + portraitName +
                  " dist=" + dist.ToString("F2") + " cam=" + cam.transform.position +
                  " px=" + ManPx(cam));
        Shot(name);
    }

    // The man's height on the screen in pixels, from the head bone to the lowest toe, off
    // the camera that is drawing him. A number, not an impression of a frame.
    int ManPx(Camera c) { return ManPx(c, man); }

    int ManPx(Camera c, MixamoPlayer who)
    {
        if (c == null || who == null) return -1;
        Transform head = who.HeadBone;
        Transform toe = who.ToeBone;
        if (head == null || toe == null) return -1;
        Vector3 a = c.WorldToScreenPoint(head.position);
        Vector3 b = c.WorldToScreenPoint(toe.position);
        if (a.z <= 0f || b.z <= 0f) return -1;
        return Mathf.RoundToInt(Mathf.Abs(a.y - b.y));
    }

    void Shot(string name)
    {
        Texture2D t = null;
        try { t = ScreenCapture.CaptureScreenshotAsTexture(); }
        catch (System.Exception e) { Debug.Log("PORTRAIT_SHOT failed " + e.GetType().Name); return; }
        if (t == null) { Debug.Log("PORTRAIT_SHOT null"); return; }
        string path = Path.Combine(dir, name + ".png");
        try
        {
            byte[] png = t.EncodeToPNG();
            File.WriteAllBytes(path, png);
            shots++;
            Debug.Log("PORTRAIT_FRAME name=" + name + " bytes=" + png.Length + " path=" + path);
        }
        catch (System.Exception e) { Debug.Log("PORTRAIT_SHOT write_failed " + e.GetType().Name); }
        Destroy(t);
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
        if (Done || target == null || cam == null || portrait || lineup) return;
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
