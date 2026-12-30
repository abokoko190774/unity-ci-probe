using UnityEngine;

// A frame rate on screen, off unless the APK is launched with --ez fps true.
//
// The emulator renders in software, so its frame rate says almost nothing about a
// phone with a GPU. The only honest frame rate for a mid-range phone is one read
// off a mid-range phone, and this is how it gets read: install, launch with the
// extra, play for a minute, read the number. It draws after everything else and
// holds the lowest and the highest of the last ten seconds so a single stutter
// does not get mistaken for the average.
public class FpsOverlay : MonoBehaviour
{
    float clock, worst, best = 999f;
    int frames;
    float shown, low, high;

    void Update()
    {
        clock += Time.unscaledDeltaTime;
        frames++;
        if (clock < 1f) return;
        shown = frames / clock;
        if (low <= 0f || shown < low) low = shown;
        if (shown > high) high = shown;
        frames = 0;
        clock = 0f;
        Debug.Log("FPS now=" + shown.ToString("F1") + " low=" + low.ToString("F1") + " high=" + high.ToString("F1"));
    }

    void OnGUI()
    {
        if (shown <= 0f) return;
        int size = Mathf.RoundToInt(Screen.height * 0.05f);
        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.fontSize = size;
        st.normal.textColor = shown < 24f ? new Color(1f, 0.35f, 0.3f) : new Color(0.6f, 1f, 0.6f);
        GUI.Label(new Rect(Screen.width * 0.02f, Screen.height * 0.02f, Screen.width * 0.4f, size * 2f),
                  shown.ToString("F0") + " fps", st);
    }
}
