using UnityEngine;

/// <summary>
/// The background in DEPTH LAYERS: sky, far towers, near town wall (and on
/// the title screen the fortress frame and the golden logo). Each layer is a
/// Blender render with a transparent background on a flat quad.
///
/// Every layer hangs at its own distance from the camera and is made exactly
/// big enough to fill the view from there. Seen from the home position the
/// layers add up to the original Blender picture. When the camera drifts a
/// little (CameraRig), near layers slide more than far ones: parallax, the
/// background gets depth.
///
/// The quads are placed once (and again when the window size changes), then
/// they stay where they are in the world.
/// </summary>
public class BackdropLayers : MonoBehaviour
{
    [System.Serializable]
    public class Layer
    {
        public Transform quad;
        [Tooltip("Distance from the camera along its view direction, in units.")]
        public float distance = 30f;
        [Tooltip("Extra size so the edges never show while the camera drifts or shakes.")]
        public float overscan = 1.15f;
    }

    [Tooltip("Width divided by height of the pictures. 16:9 = 1.778.")]
    public float pictureAspect = 16f / 9f;
    public Layer[] layers;

    Camera cam;
    CameraRig rig;
    int placedWidth = -1;
    int placedHeight = -1;
    float placedFov = -1f;

    void Start()
    {
        cam = Camera.main;
        rig = cam != null ? cam.GetComponentInParent<CameraRig>() : null;
        Place();
    }

    void LateUpdate()
    {
        if (cam == null)
            return;

        // Placed again only when the framing really changed (window resized).
        if (Screen.width != placedWidth || Screen.height != placedHeight
            || Mathf.Abs(cam.fieldOfView - placedFov) > 0.5f)
            Place();
    }

    void Place()
    {
        if (cam == null || layers == null)
            return;

        placedWidth = Screen.width;
        placedHeight = Screen.height;
        placedFov = cam.fieldOfView;

        Vector3 origin = rig != null ? rig.HomePosition : cam.transform.position;
        Quaternion rotation = rig != null ? rig.HomeRotation : cam.transform.rotation;
        Vector3 forward = rotation * Vector3.forward;

        float tanHalf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);

        foreach (Layer layer in layers)
        {
            if (layer.quad == null)
                continue;

            // Size of the view at this distance ...
            float viewHeight = 2f * layer.distance * tanHalf;
            float viewWidth = viewHeight * aspect;

            // ... and the picture made just big enough to cover it ("cover" fit).
            float height = Mathf.Max(viewHeight, viewWidth / pictureAspect) * layer.overscan;

            layer.quad.SetPositionAndRotation(origin + forward * layer.distance, rotation);
            layer.quad.localScale = new Vector3(height * pictureAspect, height, 1f);
        }
    }
}
