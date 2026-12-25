using UnityEngine;

// Logs the on-screen centres of the touch plates in Android coordinates
// (origin top-left) so the emulator script taps what the HUD actually drew
// instead of coordinates guessed from the layout maths.
public class UiRects : MonoBehaviour
{
    int frames;
    bool done;

    void Update()
    {
        if (done) return;
        frames++;

        // Wait for the plates to exist, not for a fixed number of frames: a
        // null RectTransform would log 0,0 and turn the test into taps on the
        // top-left corner. The frame cap only exists so a broken layout still
        // produces one honest line instead of silence.
        bool ready = MenuUI.playRect != null && TouchUI.fireRect != null && Screen.width > 0;
        if (!ready && frames < 900) return;

        done = true;
        string play = ready ? Centre(MenuUI.playRect) : "0,0";
        string fire = ready ? Centre(TouchUI.fireRect) : "0,0";
        string jump = ready ? Centre(TouchUI.jumpRect) : "0,0";
        string pause = Hud.PauseRect != null ? Centre(Hud.PauseRect) : "0,0";
        int sx = Mathf.RoundToInt(Screen.width * 0.14f);
        int sy = Mathf.RoundToInt(Screen.height * 0.78f);
        Debug.Log("UI_RECTS play=" + play + " fire=" + fire + " jump=" + jump + " pause=" + pause +
                  " stick=" + sx + "," + sy + " screen=" + Screen.width + "x" + Screen.height +
                  " ready=" + ready + " frames=" + frames);
        enabled = false;
    }

    static string Centre(RectTransform rt)
    {
        if (rt == null) return "0,0";
        Vector3 world = rt.TransformPoint(rt.rect.center);
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, world);
        int x = Mathf.RoundToInt(screen.x);
        int y = Mathf.RoundToInt(Screen.height - screen.y);
        return x + "," + y;
    }
}
