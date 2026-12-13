using UnityEngine;

// Background depth layers (Blender renders), fill view, parallax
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

        // Re-place only on resize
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

            // View size at this distance ...
            float viewHeight = 2f * layer.distance * tanHalf;
            float viewWidth = viewHeight * aspect;

            // ... cover fit
            float height = Mathf.Max(viewHeight, viewWidth / pictureAspect) * layer.overscan;

            layer.quad.SetPositionAndRotation(origin + forward * layer.distance, rotation);
            layer.quad.localScale = new Vector3(height * pictureAspect, height, 1f);
        }
    }
}
