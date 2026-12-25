using UnityEngine;

// Photographs a soldier. Every build has logged "enemies=10 alive" while the
// camera never faced one, so the enemy model is the only thing in the game
// nobody has actually looked at. Launch with the intent extra "faceenemy" and
// this walks the player's view onto a visible enemy, holds it, and logs what
// it was looking at so the frame can be trusted. A normal launch never adds
// this component, so gameplay is untouched.
public class EnemyShot : MonoBehaviour
{
    public float hold = 6f;      // seconds the camera stays on the soldier

    float t;
    float lockAt;
    Transform target;
    TouchPlayer tp;
    bool reported;

    void Start()
    {
        lockAt = 2.5f;           // let the wave finish spawning first
    }

    void Update()
    {
        if (MenuUI.IsOpen) return;
        t += Time.deltaTime;

        if (target == null)
        {
            if (t < lockAt) return;
            Pick();
            if (target == null)
            {
                if (t > 14f)
                {
                    Debug.Log("FACE_ENEMY none name=none dist=-1 onscreen=False");
                    enabled = false;
                }
                return;
            }
            tp = Object.FindObjectOfType<TouchPlayer>();
            if (tp != null) tp.aimLocked = true;
        }

        // He is walking while we hold on him, so track him every frame, and
        // keep the player standing long enough to take the picture.
        GameState.health = GameState.maxHealth;
        if (tp != null) tp.AimAt(target.position + Vector3.up * 1.35f);

        if (!reported && t > lockAt + 0.6f)
        {
            Report("FACE_ENEMY");
            reported = true;
        }
        if (t > lockAt + hold + 1f)
        {
            Report("FACE_ENEMY_DONE");
            if (tp != null) tp.aimLocked = false;
            enabled = false;
        }
    }

    // Nearest living enemy the camera can actually see: in range, and not
    // behind a wall, because a photo of a wall proves nothing.
    void Pick()
    {
        var cam = Camera.main;
        if (cam == null) return;
        var all = Object.FindObjectsOfType<EnemyAI>();
        Vector3 eye = cam.transform.position;
        float best = 999f;
        foreach (var e in all)
        {
            if (e == null || e.health <= 0f) continue;
            Vector3 chest = e.transform.position + Vector3.up * 1.35f;
            float d = Vector3.Distance(eye, chest);
            if (d < 4f || d > 40f) continue;
            RaycastHit hit;
            if (Physics.Linecast(eye, chest, out hit))
            {
                bool self = hit.transform == e.transform || hit.transform.IsChildOf(e.transform);
                if (!self) continue;
            }
            // Photograph the soldier the player can already see. Picking the
            // nearest one turned the camera up to 100 degrees into an alley
            // wall, and the frame then shows a wall with the enemy behind it -
            // which is what every FACE_ENEMY run so far has produced. Prefer
            // the smallest turn, then the shorter distance.
            float ang = Vector3.Angle(cam.transform.forward, (chest - eye).normalized);
            float score = ang + d * 0.15f;
            if (score < best) { best = score; target = e.transform; }
        }
    }

    void Report(string tag)
    {
        var cam = Camera.main;
        if (cam == null || target == null)
        {
            Debug.Log(tag + " name=none dist=-1 onscreen=False");
            return;
        }
        Vector3 chest = target.position + Vector3.up * 1.35f;
        Vector3 sp = cam.WorldToScreenPoint(chest);
        bool on = sp.z > 0f && sp.x > 0f && sp.x < Screen.width && sp.y > 0f && sp.y < Screen.height;
        float d = Vector3.Distance(cam.transform.position, chest);
        // What the aim actually meets on the way: a wall in front of the
        // soldier explains a frame with no soldier in it, and physics and
        // pixels disagreeing is the thing worth knowing.
        string wall = "none";
        if (Physics.Raycast(cam.transform.position, (chest - cam.transform.position).normalized, out RaycastHit wh, 200f))
        {
            bool self = wh.transform == target || wh.transform.IsChildOf(target);
            if (!self) wall = wh.distance.ToString("F1") + ":" + wh.collider.name;
        }
        float sx = sp.x;
        float sy = sp.y;
        Debug.Log(tag +
                  " name=" + target.name +
                  " dist=" + d.ToString("F1") +
                  " onscreen=" + (on ? "True" : "False") +
                  " screen=" + sx.ToString("F0") + "," + sy.ToString("F0") +
                  " pos=" + target.position.x.ToString("F1") + "," +
                            target.position.y.ToString("F1") + "," +
                            target.position.z.ToString("F1") +
                  " held=" + (t - lockAt).ToString("F1") +
                  " wall=" + wall);
    }
}
