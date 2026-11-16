using UnityEngine;

/// <summary>
/// Keeps the background picture (a Blender render on a flat quad) filling
/// the whole camera view - at any window size and shape.
///
/// It works like "cover" for a desktop wallpaper: the picture keeps its
/// proportions and is made just big enough that no edge shows.
/// </summary>
public class BackdropFit : MonoBehaviour
{
    [Tooltip("Width divided by height of the picture. 16:9 = 1.778.")]
    public float pictureAspect = 16f / 9f;

    [Tooltip("A little extra size, so the camera shake never shows an edge.")]
    public float overscan = 1.04f;

    Camera cam;

    void Awake()
    {
        cam = Camera.main;
        Fit();
    }

    void LateUpdate()
    {
        Fit();
    }

    void Fit()
    {
        if (cam == null || !cam.orthographic)
            return;

        float viewHeight = cam.orthographicSize * 2f;
        float viewWidth = viewHeight * cam.aspect;

        // Big enough for both the width and the height of the view.
        float height = Mathf.Max(viewHeight, viewWidth / pictureAspect) * overscan;
        transform.localScale = new Vector3(height * pictureAspect, height, 1f);
    }
}
