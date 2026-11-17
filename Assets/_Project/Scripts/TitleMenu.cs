using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The title screen: PLAY, SETTINGS and QUIT as stone plates, and a cannon
/// that does the choosing.
///
///   Up / Down (or the mouse) ... select a button - the cannon automatically
///                                swings its barrel towards it
///   Enter / Space / Click ...... the cannon fires a cannonball at the
///                                selected button, the stone plate EXPLODES
///                                (the brick destruction from Blender) and
///                                then the button "happens"
///
/// The background (fortress, torches, the golden title) is a still render
/// from Blender. The buttons, the cannon and the cannonball are real 3D
/// objects in front of it.
///
/// This script also owns the three panels that open from here:
/// world map, settings and teacher report.
/// </summary>
public class TitleMenu : MonoBehaviour
{
    [Header("Scene references")]
    public CannonRig cannon;
    [Tooltip("The three button objects, top to bottom: Play, Settings, Quit.")]
    public Transform[] buttons;
    public Transform selectorLeft;
    public Transform selectorRight;
    [Tooltip("A cannonball without physics (only the look).")]
    public GameObject ballPrefab;
    public Material dotMaterial;

    [Header("Button explosion")]
    [Tooltip("The brick destruction from Blender (17 fragments, shockwave, flash).")]
    public GameObject burstPrefab;
    [Tooltip("Texture of the flying chunks: the stone of the buttons.")]
    public Material buttonMaterial;
    [Tooltip("Stretches the brick burst to the size of a button.")]
    public Vector3 burstScale = new Vector3(1.85f, 1.03f, 0.5f);
    [Tooltip("Seconds between the explosion and the action of the button.")]
    public float actionDelay = 0.55f;

    [Header("Feel")]
    [Tooltip("How quickly the barrel swings to the selected button.")]
    public float aimSmoothing = 9f;
    public float ballFlightTime = 0.28f;
    public int dotCount = 9;

    WorldMapPanel worldMap;
    SettingsPanel settings;
    TeacherPanel teacher;

    Transform[] dots;
    Vector3[] buttonRestScale;
    Camera cam;
    int index;
    bool busy;      // true while a shot is on its way
    float bob;
    int blockedUntilFrame = -1;

    void Awake()
    {
        cam = Camera.main;
        Time.timeScale = 1f;

        worldMap = gameObject.AddComponent<WorldMapPanel>();
        settings = gameObject.AddComponent<SettingsPanel>();
        teacher = gameObject.AddComponent<TeacherPanel>();

        buttonRestScale = new Vector3[buttons.Length];
        for (int i = 0; i < buttons.Length; i++)
            buttonRestScale[i] = buttons[i].localScale;

        // the dotted line from the muzzle to the selected button
        dots = new Transform[dotCount];
        for (int i = 0; i < dotCount; i++)
        {
            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = "Aim Dot";
            Destroy(dot.GetComponent<Collider>());
            dot.transform.SetParent(transform, false);
            Renderer r = dot.GetComponent<Renderer>();
            r.sharedMaterial = dotMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dots[i] = dot.transform;
        }

        BuildOverlay();
    }

    void Start()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayMusic("music_menu", 0.3f);

            if (!GameSession.OpenWorldMap)
                AudioManager.Instance.PlayVoice("voice_title");
        }

        // Coming back from a wall: go straight to the world map.
        if (GameSession.OpenWorldMap)
        {
            GameSession.OpenWorldMap = false;
            OpenWorldMap();
        }

        SnapAim();
    }

    /// <summary>Tagline and key hints, drawn over the 3D scene.</summary>
    void BuildOverlay()
    {
        Canvas canvas = UIKit.CreateCanvas("Title Canvas", 5, transform);
        Transform root = canvas.transform;

        UIKit.Label(root, "Tagline", "Load the answer.  Find the task.", 38, UIKit.Cream, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0f, -358f), new Vector2(1200f, 50f));

        UIKit.Label(root, "Hint", "UP / DOWN   SELECT          ENTER   FIRE", 24, UIKit.Dim, TextAnchor.LowerCenter,
            new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(1200f, 34f));

        UIKit.Label(root, "Credits", "Team GraphiX  ·  Esma Canbaz  ·  Irsad Celik  ·  Ali Kilci", 20, UIKit.Dim, TextAnchor.LowerRight,
            new Vector2(1f, 0f), new Vector2(-30f, 22f), new Vector2(800f, 30f));
    }

    bool PanelOpen
    {
        get { return worldMap.IsOpen || settings.IsOpen || teacher.IsOpen; }
    }

    void Update()
    {
        bool main = !PanelOpen;

        // The 3D menu rests while a panel is open.
        // ... and the arrows step aside while a shot is on its way.
        selectorLeft.gameObject.SetActive(main && !busy);
        selectorRight.gameObject.SetActive(main && !busy);
        foreach (Transform dot in dots)
            dot.gameObject.SetActive(main && !busy);

        if (!main)
            return;

        if (!busy)
            RestoreButtons();

        // The key press that closed a panel must not fire the cannon as well.
        if (!busy && Time.frameCount > blockedUntilFrame)
        {
            if (InputCompat.UpPressed()) Select(index - 1);
            if (InputCompat.DownPressed()) Select(index + 1);

            // Mouse: hovering selects, clicking fires.
            bool clicked = InputCompat.PointerPressed();
            if (clicked || InputCompat.PointerMovement() > 0.5f)
            {
                int hovered = ButtonUnderPointer();
                if (hovered >= 0)
                {
                    if (hovered != index)
                        Select(hovered);

                    if (clicked)
                        StartCoroutine(FireAt(index));
                }
            }

            if (!busy && InputCompat.SubmitPressed())
                StartCoroutine(FireAt(index));
        }

        // ---- the cannon aims at the selected button, all by itself -----------
        float target = AngleTo(buttons[index].position);
        float t = 1f - Mathf.Exp(-aimSmoothing * Time.deltaTime);
        cannon.aimAngle = Mathf.LerpAngle(cannon.aimAngle, target, t);

        PlaceSelectors();
        PlaceDots();
    }

    /// <summary>Selects a button (0 = Play, 1 = Settings, 2 = Quit).</summary>
    public void Select(int newIndex)
    {
        newIndex = (newIndex + buttons.Length) % buttons.Length;
        if (newIndex == index)
            return;

        index = newIndex;

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play("menu_move", 0.5f);
    }

    float AngleTo(Vector3 point)
    {
        Vector3 to = point - cannon.PivotPosition;
        return Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg;
    }

    void SnapAim()
    {
        cannon.aimAngle = AngleTo(buttons[index].position);
    }

    int ButtonUnderPointer()
    {
        if (cam == null || !InputCompat.TryGetPointer(out Vector2 screen))
            return -1;

        Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f));

        for (int i = 0; i < buttons.Length; i++)
        {
            Renderer r = buttons[i].GetComponentInChildren<Renderer>();
            if (r == null)
                continue;

            Bounds b = r.bounds;
            if (world.x > b.min.x && world.x < b.max.x && world.y > b.min.y && world.y < b.max.y)
                return i;
        }

        return -1;
    }

    void PlaceSelectors()
    {
        bob += Time.deltaTime;
        float offset = 2.2f + Mathf.Sin(bob * 3f) * 0.06f;
        Vector3 centre = buttons[index].position;

        selectorLeft.position = new Vector3(centre.x - offset, centre.y, centre.z - 0.2f);
        selectorRight.position = new Vector3(centre.x + offset, centre.y, centre.z - 0.2f);
    }

    void PlaceDots()
    {
        Vector3 from = cannon.MuzzlePosition + cannon.AimDirection * 0.35f;
        Vector3 to = buttons[index].position;
        to.z = from.z;

        // Stop a little before the button, so the dots do not cover its text.
        float length = Mathf.Max(0f, Vector3.Distance(from, to) - 2.0f);
        Vector3 direction = (to - from).normalized;

        for (int i = 0; i < dots.Length; i++)
        {
            float k = (i + 1f) / dots.Length;
            dots[i].position = from + direction * length * k + Vector3.back * 0.5f;
            dots[i].localScale = Vector3.one * Mathf.Lerp(0.07f, 0.17f, k);   // growing, like a trail
        }
    }

    // =====================================================================
    //  FIRE AT A BUTTON
    // =====================================================================

    IEnumerator FireAt(int target)
    {
        busy = true;
        SnapAim();

        cannon.PlayFire();
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play("cannon_fire", 0.9f);

        CameraShake shake = cam != null ? cam.GetComponent<CameraShake>() : null;
        if (shake != null)
            shake.Shake(0.06f, 0.14f);

        // The cannonball flies from the muzzle to the button.
        Vector3 from = cannon.MuzzlePosition;
        Vector3 to = buttons[target].position + Vector3.back * 0.6f;
        from.z = to.z;

        GameObject ball = ballPrefab != null ? Instantiate(ballPrefab, from, Quaternion.identity) : null;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / ballFlightTime;
            if (ball != null)
                ball.transform.position = Vector3.Lerp(from, to, Mathf.Clamp01(t));
            yield return null;
        }

        if (ball != null)
            Destroy(ball);

        // The stone plate explodes.
        Explode(target);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.Play("brick_burst", 0.9f);
            AudioManager.Instance.Play("menu_select", 0.6f);
        }
        if (shake != null)
            shake.Shake(0.13f, 0.22f);

        // Let the chunks fly for a moment, then do what the button stands for.
        yield return new WaitForSeconds(actionDelay);

        busy = false;
        Activate(target);
    }

    /// <summary>Replaces a button by the Blender brick destruction, in the stone of the button.</summary>
    void Explode(int target)
    {
        Transform button = buttons[target];

        TextMesh text = button.GetComponentInChildren<TextMesh>(true);
        string caption = text != null ? text.text + "!" : "";

        button.gameObject.SetActive(false);

        if (burstPrefab == null)
            return;

        GameObject go = Instantiate(burstPrefab, button.position, Quaternion.identity);
        go.transform.localScale = burstScale;

        BrickBurst burst = go.GetComponent<BrickBurst>();
        if (burst == null)
            return;

        burst.PlayPlain(caption, buttonMaterial, 1.5f);

        // The burst is stretched to the shape of a button - the big text must not be.
        if (burst.factLabel != null)
            burst.factLabel.transform.localScale = new Vector3(1f / burstScale.x, 1f / burstScale.y, 1f);
    }

    /// <summary>Buttons that were shot come back when the menu is visible again.</summary>
    void RestoreButtons()
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i].gameObject.activeSelf)
                continue;

            buttons[i].gameObject.SetActive(true);
            StartCoroutine(PopIn(buttons[i], buttonRestScale[i]));
        }
    }

    IEnumerator PopIn(Transform button, Vector3 rest)
    {
        float time = 0f;
        const float duration = 0.28f;

        while (time < duration)
        {
            time += Time.deltaTime;
            float k = Mathf.Clamp01(time / duration);

            // grow from small, overshoot a little, settle
            float s = k + Mathf.Sin(k * Mathf.PI) * 0.18f;
            button.localScale = rest * Mathf.Max(0.05f, s);
            yield return null;
        }

        button.localScale = rest;
    }

    /// <summary>Fires at the selected button (same as pressing Enter). Used by the demo mode.</summary>
    public void FireSelected()
    {
        if (!busy && !PanelOpen)
            StartCoroutine(FireAt(index));
    }

    void Activate(int target)
    {
        if (target == 0) OpenWorldMap();
        else if (target == 1) OpenSettings();
        else Quit();
    }

    // =====================================================================
    //  PANELS
    // =====================================================================

    public void OpenWorldMap()
    {
        CloseAll();
        worldMap.Open(this);
    }

    public void OpenSettings()
    {
        CloseAll();
        settings.Open(this);
    }

    public void OpenTeacher()
    {
        CloseAll();
        teacher.Open(this);
    }

    /// <summary>Called by a panel when it closes: ignore input for the rest of this frame.</summary>
    public void BlockInput()
    {
        blockedUntilFrame = Time.frameCount + 1;
    }

    public void CloseAll()
    {
        worldMap.Close();
        settings.Close();
        teacher.Close();
    }

    /// <summary>Starts a wall: world 0 - 4, wall 0 - 4.</summary>
    public void StartLevel(int world, int level)
    {
        GameSession.World = world;
        GameSession.Level = level;
        SceneManager.LoadScene("Breakout");
    }

    void Quit()
    {
        GameSession.Save();
        TeacherLog.Save();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
