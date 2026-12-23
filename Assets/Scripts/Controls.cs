using UnityEngine;

// What the on-screen controls feed the player: a joystick direction plus four
// one-shot action buttons.
public static class Controls
{
    public static Vector2 Joy;      // x right, y forward, magnitude 0..1
    public static bool PassQueued;
    public static bool ShootQueued;
    public static bool SkillQueued;
    public static bool PressQueued;  // send the other outfield player at the ball
}
