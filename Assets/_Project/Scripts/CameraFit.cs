using UnityEngine;

/// <summary>
/// Keeps the whole play field visible - in ORTHOGRAPHIC and in PERSPECTIVE.
///
/// Switch modes on the Camera component: tick or untick "Orthographic".
/// This script notices the change and re-frames the view automatically.
///
/// How it works: it takes the four corners of the play field, converts them
/// into camera space, and then works out the smallest view that still
/// contains all four. That is why it also keeps working if you move or tilt
/// the camera.
///
///     Orthographic:  size = the biggest |x| or |y| of the corners
///     Perspective:   field of view = the smallest angle that fits them
///
/// Practical tips:
///  - Move the camera CLOSER (raise z toward 0) for a stronger 3D look.
///    The field of view widens to compensate, so the field stays framed.
///  - Move it FURTHER away (more negative z) for a flatter, calmer look.
///  - Tilt the camera for a dramatic angle; the fit still keeps the field
///    inside the view.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraFit : MonoBehaviour
{
    [Header("Framing")]
    [Tooltip("Extra empty space around the play field, in units. 0 = exactly the field.")]
    public float margin = 0.7f;

    [Header("Perspective limits")]
    [Tooltip("The field of view never goes below this, so a very distant camera stays readable.")]
    public float minFieldOfView = 20f;

    [Tooltip("The field of view never goes above this, so a very close camera does not distort.")]
    public float maxFieldOfView = 100f;

    Camera cam;

    int lastWidth;
    int lastHeight;
    bool lastOrthographic;
    Vector3 lastPosition;
    Quaternion lastRotation;
    float lastMargin;

    void Awake()
    {
        cam = GetComponent<Camera>();
        Fit();
    }

    void Update()
    {
        // Only recalculate when something that affects framing changed.
        if (Screen.width != lastWidth
            || Screen.height != lastHeight
            || cam.orthographic != lastOrthographic
            || transform.position != lastPosition
            || transform.rotation != lastRotation
            || !Mathf.Approximately(margin, lastMargin))
        {
            Fit();
        }
    }

    void Fit()
    {
        lastWidth = Screen.width;
        lastHeight = Screen.height;
        lastOrthographic = cam.orthographic;
        lastPosition = transform.position;
        lastRotation = transform.rotation;
        lastMargin = margin;

        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);

        // The four corners of the play field, including the margin.
        // The play field lives on the plane z = 0.
        float halfWidth = PlayArea.HalfWidth + margin;
        float halfHeight = PlayArea.HalfHeight + margin;

        Vector3[] corners =
        {
            new Vector3(-halfWidth, -halfHeight, 0f),
            new Vector3( halfWidth, -halfHeight, 0f),
            new Vector3(-halfWidth,  halfHeight, 0f),
            new Vector3( halfWidth,  halfHeight, 0f)
        };

        if (cam.orthographic)
        {
            // Orthographic has no perspective: a point at camera-space (x, y)
            // lands at the same place no matter how deep it is. So the view
            // must be big enough for the widest and tallest corner.
            float neededSize = 0f;

            foreach (Vector3 corner in corners)
            {
                Vector3 local = transform.InverseTransformPoint(corner);

                // Half the visible width is "size * aspect", so a corner needs
                // |x| <= size * aspect  ->  size >= |x| / aspect.
                neededSize = Mathf.Max(neededSize,
                    Mathf.Abs(local.y),
                    Mathf.Abs(local.x) / aspect);
            }

            cam.orthographicSize = Mathf.Max(0.01f, neededSize);
            return;
        }

        // Perspective: a corner is visible when
        //     |y| <= z * tan(fov / 2)
        //     |x| <= z * tan(fov / 2) * aspect
        // so we need tan(fov/2) big enough for every corner.
        float neededTan = 0f;

        foreach (Vector3 corner in corners)
        {
            Vector3 local = transform.InverseTransformPoint(corner);

            // A corner behind the camera can never be seen. Fall back to the
            // widest allowed view instead of producing nonsense numbers.
            if (local.z <= 0.01f)
            {
                neededTan = Mathf.Tan(maxFieldOfView * 0.5f * Mathf.Deg2Rad);
                break;
            }

            neededTan = Mathf.Max(neededTan,
                Mathf.Abs(local.y) / local.z,
                Mathf.Abs(local.x) / (local.z * aspect));
        }

        float fov = 2f * Mathf.Atan(neededTan) * Mathf.Rad2Deg;
        cam.fieldOfView = Mathf.Clamp(fov, minFieldOfView, maxFieldOfView);
    }
}
