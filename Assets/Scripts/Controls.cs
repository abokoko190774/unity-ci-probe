using UnityEngine;

// What the on-screen controls feed the player: a joystick direction plus four
// one-shot action buttons.
public static class Controls
{
    // WORLD space, not screen space: x is world x and y is world z. The screen stick is
    // converted at the edge in Hud.Update, where the touch and the camera meet, so this
    // channel carries one kind of vector. That is why Robot can write into it directly
    // and needs no change: it has always written world directions.
    public static Vector2 Joy;      // world (x, z), magnitude 0..1
    public static bool PassQueued;
    public static bool ShootQueued;
    public static bool SkillQueued;
    public static bool PressQueued;  // send the other outfield player at the ball
}
