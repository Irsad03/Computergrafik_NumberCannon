using UnityEngine;

/// <summary>
/// Moves the paddle to follow the mouse, a finger, or the arrow keys / A-D.
///
/// How it works:
///  - Every frame we work out where the paddle SHOULD be (targetX).
///  - In FixedUpdate we move the physics body towards that spot.
///
/// FixedUpdate runs at a fixed rate (50 times per second by default), which is
/// exactly what physics bodies want, so the paddle never jitters.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class PaddleController : MonoBehaviour
{
    [Header("Feel")]
    [Tooltip("How quickly the paddle catches up with the mouse. Higher = snappier.")]
    public float followSpeed = 20f;

    [Tooltip("How fast the paddle moves when using the keyboard.")]
    public float keyboardSpeed = 16f;

    Camera cam;
    Rigidbody rb;
    float halfWidth;      // half the width of the paddle, used for clamping
    float targetX;        // where the paddle wants to be on the x axis
    float cameraDistance; // how far the camera is in front of the play field

    void Awake()
    {
        cam = Camera.main;

        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;   // the paddle is moved by code, not by gravity
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;

        Collider col = GetComponent<Collider>();
        halfWidth = col != null ? col.bounds.extents.x : 1.1f;

        targetX = transform.position.x;

        if (cam != null)
            cameraDistance = Mathf.Abs(cam.transform.position.z - transform.position.z);
    }

    void Update()
    {
        // The paddle may not leave the play field. The extra 0.15 keeps a tiny
        // gap between the paddle and the wall.
        float limit = PlayArea.HalfWidth - halfWidth - 0.15f;

        float keyboard = InputCompat.HorizontalAxis();

        if (Mathf.Abs(keyboard) > 0.01f)
        {
            // Keyboard takes over when a key is pressed.
            targetX += keyboard * keyboardSpeed * Time.deltaTime;
        }
        else if (cam != null && InputCompat.TryGetPointer(out Vector2 screenPoint))
        {
            // Otherwise follow the pointer: mouse on a PC, finger on a touch screen.
            // Convert a point on the screen into a point in the game world.
            // The "cameraDistance" tells Unity which depth plane we mean.
            Vector3 worldPoint = cam.ScreenToWorldPoint(
                new Vector3(screenPoint.x, screenPoint.y, cameraDistance));

            targetX = worldPoint.x;
        }

        // Never let the target leave the field.
        targetX = Mathf.Clamp(targetX, -limit, limit);
    }

    void FixedUpdate()
    {
        Vector3 goal = new Vector3(targetX, PlayArea.PaddleY, transform.position.z);

        // This is a smooth, frame-rate independent way of moving towards a
        // target. "1 - e^(-speed * dt)" is just a mathematically tidy Lerp.
        float t = 1f - Mathf.Exp(-followSpeed * Time.fixedDeltaTime);
        rb.MovePosition(Vector3.Lerp(rb.position, goal, t));
    }

    void OnCollisionEnter(Collision collision)
    {
        BallController ball = collision.collider.GetComponent<BallController>();
        if (ball == null)
            return;

        // Work out WHERE on the paddle the ball landed.
        // -1 = far left edge, 0 = middle, +1 = far right edge.
        float localX = transform.InverseTransformPoint(collision.GetContact(0).point).x;
        float offset = Mathf.Clamp(localX / Mathf.Max(0.01f, halfWidth), -1f, 1f);

        // The ball decides its new direction from that offset.
        ball.BounceFromPaddle(offset);

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayPaddleHit();
    }
}
