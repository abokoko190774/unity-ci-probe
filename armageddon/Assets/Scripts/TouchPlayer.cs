using UnityEngine;

public class TouchPlayer : MonoBehaviour
{
    public Camera cam;
    public Weapon weapon;

    public float speed = 5.4f;
    public float sprint = 8.2f;
    public float lookSpeed = 0.11f;
    public float gravity = -22f;
    public float jumpSpeed = 6.2f;

    CharacterController cc;
    Vector3 startPos;
    float moveLogT;
    float moveProbeT;
    float yaw, pitch, vy;
    bool firing;
    int lookFinger = -1;
    Vector2 lookStart;
    Vector2 moveInput;
    bool hasStickInput;
    public static int lastSteps;   // worst substep count this second, for the DIAG line
    public bool aimLocked;         // the photo pass owns the look while it shoots
    // A test input that TouchUI cannot overwrite. TouchUI calls SetMove every
    // frame - with zero when no finger is on the stick - so a test that sets the
    // stick itself is erased in the same frame. This is the value the movement
    // path reads, and the touch layer never touches it.
    public Vector2 forcedMove;

    void Start()
    {
        cc = GetComponent<CharacterController>();
        startPos = transform.position;
        yaw = transform.eulerAngles.y;
    }

    public float Yaw { get { return yaw; } }

    // Turn the player without a drag, for the spawn framing.
    public void FaceYaw(float deg)
    {
        yaw = deg;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    public void SetMove(Vector2 v) { moveInput = v; hasStickInput = true; }
    public void SetFiring(bool f) { firing = f; }
    public void Jump() { if (cc.isGrounded) vy = jumpSpeed; }

    // Point the player at a world position, for the photo pass. Angles only:
    // the eye stays where the player stands, so the shot is the real view a
    // player would get, not a detached camera.
    public void AimAt(Vector3 worldPoint)
    {
        Vector3 eye = transform.position + Vector3.up * 1.6f;
        Vector3 to = worldPoint - eye;
        if (to.sqrMagnitude < 0.0001f) return;
        yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        pitch = Mathf.Clamp(pitch, -70f, 70f);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (cam != null) cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void Update()
    {
        if (MenuUI.IsOpen) return;

        float dt = Mathf.Min(Time.deltaTime, 0.1f);   // a long frame must not become a long step
        bool moved = false;
        // hasStickInput is NOT cleared here any more. TouchUI sets the stick at
        // the end of its own Update, and which of the two scripts runs first is
        // not something the game controls: clearing the flag at the top of this
        // one threw the stick away on every frame where TouchUI ran first, and
        // the player could not move at all. It is consumed at the bottom of this
        // Update instead, so a value set before or after is honoured once.

        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            bool right = t.position.x > Screen.width * 0.45f;
            if (t.phase == TouchPhase.Began && right && lookFinger < 0)
            {
                lookFinger = t.fingerId;
                lookStart = t.position;
            }
            else if (lookFinger == t.fingerId)
            {
                if (!aimLocked && (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary))
                {
                    yaw += t.deltaPosition.x * lookSpeed;
                    pitch -= t.deltaPosition.y * lookSpeed;
                    pitch = Mathf.Clamp(pitch, -70f, 70f);
                }
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                    lookFinger = -1;
            }
        }

#if UNITY_EDITOR
        if (!aimLocked && Input.GetMouseButton(1))
        {
            yaw += Input.GetAxis("Mouse X") * 3.2f;
            pitch -= Input.GetAxis("Mouse Y") * 3.2f;
            pitch = Mathf.Clamp(pitch, -70f, 70f);
        }
#endif
        if (Input.GetKey(KeyCode.W)) { moveInput.y = 1f; moved = true; }
        if (Input.GetKey(KeyCode.S)) { moveInput.y = -1f; moved = true; }
        if (Input.GetKey(KeyCode.A)) { moveInput.x = -1f; moved = true; }
        if (Input.GetKey(KeyCode.D)) { moveInput.x = 1f; moved = true; }
        // Only decay when the keyboard was the source. The touch stick is set
        // every frame by TouchUI and must not be bled away here.
        if (!moved && !hasStickInput && Input.GetKey(KeyCode.W) == false && Input.GetKey(KeyCode.S) == false &&
            Input.GetKey(KeyCode.A) == false && Input.GetKey(KeyCode.D) == false)
        {
            // Lerp with a factor of deltaTime * 6 clamps to one at one frame per
            // second, which wipes the stick in a single frame. MoveTowards cannot.
            moveInput = Vector2.MoveTowards(moveInput, Vector2.zero, 6f * dt);
        }
        if (Input.GetKeyDown(KeyCode.Space)) Jump();

        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (cam != null) cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

        // The player being unable to move is a report I cannot reproduce from a
        // screenshot, so the position and the distance walked go in the log.
        moveLogT += dt;
        if (moveLogT > 2f)
        {
            moveLogT = 0f;
            Debug.Log("PLAYER_MOVE pos=" + transform.position.x.ToString("F1") + "," +
                      transform.position.z.ToString("F1") +
                      " walked=" + Vector3.Distance(transform.position, startPos).ToString("F1"));
        }

        Vector2 input = forcedMove.sqrMagnitude > 0.01f ? forcedMove : moveInput;
        Vector3 dir = transform.forward * input.y + transform.right * input.x;
        if (dir.sqrMagnitude > 1f) dir.Normalize();
        float sp = Mathf.Clamp01(input.magnitude) * speed;
        if (Input.GetKey(KeyCode.LeftShift)) sp = sprint;

        vy += gravity * dt;
        if (cc.isGrounded && vy < 0f) vy = -2f;

        // Substep the sweep. At 1 fps a single Move can be metres long and a
        // CharacterController sweep can tunnel through a wall; 20 cm steps stop
        // that without changing the feel at 30-60 fps.
        Vector3 motion = (dir * sp + Vector3.up * vy) * dt;
        moveProbeT += dt;
        if (moveProbeT > 1f && (hasStickInput || moveInput.sqrMagnitude > 0.01f))
        {
            moveProbeT = 0f;
            if (Input.touchCount > 0 && moveInput.sqrMagnitude > 0.01f)
                Debug.Log("TOUCH_STICK in=" + moveInput.x.ToString("F2") + "," + moveInput.y.ToString("F2") +
                          " touches=" + Input.touchCount);
            Debug.Log("MOVE_PROBE in=" + input.x.ToString("F2") + "," + input.y.ToString("F2") +
                      " stick=" + moveInput.x.ToString("F2") + "," + moveInput.y.ToString("F2") +
                      " touches=" + Input.touchCount +
                      " has=" + hasStickInput + " sp=" + sp.ToString("F1") +
                      " grounded=" + cc.isGrounded + " motion=" + motion.magnitude.ToString("F2") +
                      " pos=" + transform.position.x.ToString("F2") + "," + transform.position.z.ToString("F2"));
        }
        int steps = Mathf.Clamp(Mathf.CeilToInt(motion.magnitude / 0.2f), 1, 6);
        for (int s = 0; s < steps; s++) cc.Move(motion / steps);
        if (steps > lastSteps) lastSteps = steps;

        // Fire comes from the FIRE plate only. Input.GetMouseButton(0) is true
        // for ANY touch on Android, so using it here made the weapon fire itself
        // during the walk swipe. Mouse fire is editor-only now.
        bool wantsFire = firing;
#if UNITY_EDITOR
        wantsFire = wantsFire || Input.GetMouseButton(0);
#endif
        if (wantsFire && weapon != null) weapon.TryFire();

        // The stick was consumed this frame; whoever sets it next frame sets it
        // again. This is what makes the input work in either script order.
        hasStickInput = false;
    }
}
