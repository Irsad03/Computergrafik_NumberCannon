using UnityEngine;

// Fits the play field into the view (ortho: size, perspective: FOV) via the 4 field corners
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
        // Recalculate only on change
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

        // Field corners incl. margin (plane z = 0)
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
            // Ortho: size fits widest / tallest corner
            float neededSize = 0f;

            foreach (Vector3 corner in corners)
            {
                Vector3 local = transform.InverseTransformPoint(corner);

                // |x| <= size * aspect
                neededSize = Mathf.Max(neededSize,
                    Mathf.Abs(local.y),
                    Mathf.Abs(local.x) / aspect);
            }

            cam.orthographicSize = Mathf.Max(0.01f, neededSize);
            return;
        }

        // Perspective: tan(fov/2) >= |y|/z and |x|/(z * aspect)
        float neededTan = 0f;

        foreach (Vector3 corner in corners)
        {
            Vector3 local = transform.InverseTransformPoint(corner);

            // Corner behind camera: use widest view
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
