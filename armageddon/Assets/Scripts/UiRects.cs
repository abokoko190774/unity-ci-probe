using UnityEngine;

// Logs the on-screen centres of the touch plates in Android coordinates
// (origin top-left) so the emulator script taps what the HUD actually drew
// instead of coordinates guessed from the layout maths.
public class UiRects : MonoBehaviour
{
    int frames;

    void Update()
    {
        frames++;
        if (frames < 4) return;
        enabled = false;

        string play = Centre(MenuUI.playRect);
        string fire = Centre(TouchUI.fireRect);
        string jump = Centre(TouchUI.jumpRect);
        int sx = Mathf.RoundToInt(Screen.width * 0.14f);
        int sy = Mathf.RoundToInt(Screen.height * 0.78f);
        Debug.Log("UI_RECTS play=" + play + " fire=" + fire + " jump=" + jump +
                  " stick=" + sx + "," + sy + " screen=" + Screen.width + "x" + Screen.height);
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
