using UnityEngine;

// Sits inside the goal mouth as a trigger volume whose front face is one ball
// radius behind the goal line, so a goal is only registered once the whole ball
// has crossed the line.
public class GoalTrigger : MonoBehaviour
{
    public bool scorerIsPlayer;

    void OnTriggerEnter(Collider other)
    {
        GameBootstrap g = GameBootstrap.I;
        if (g == null || g.ball == null) return;
        if (other.attachedRigidbody != g.ball) return;
        g.OnGoal(scorerIsPlayer);
    }
}
