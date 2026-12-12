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
/// This script also owns the panels that open from here:
/// world map, settings and "who is playing?" (LoginPanel).
/// </summary>
public class TitleMenu : MonoBehaviour
{
    [Header("Scene references")]
    public CannonRig cannon;
    [Tooltip("The three button objects, top to bottom: Play, Settings, Quit.")]
    public Transform[] buttons;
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
    public float ballFlightTime = 0.34f;
    public int dotCount = 11;
    [Tooltip("How high the shot arc rises, relative to its length.")]
    public float arcHeight = 0.25f;
    [Tooltip("How far the camera drifts up or down with the selected button (parallax).")]
    public float cameraFollow = 0.25f;

    WorldMapPanel worldMap;
    SettingsPanel settings;
    LoginPanel login;
    Text playerLine;
    float playerLineTimer;   // the player line is checked 4 times a second, not every frame
    float classRefresh;    // seconds until the open walls are asked for again

    Transform[] dots;
    Vector3[] buttonRestScale;
    Vector2[] buttonHalfSize;
    Camera cam;
    int index;
    bool busy;      // true while a shot is on its way
    int blockedUntilFrame = -1;

    void Awake()
    {
        cam = Camera.main;
        Time.timeScale = 1f;

        worldMap = gameObject.AddComponent<WorldMapPanel>();
        settings = gameObject.AddComponent<SettingsPanel>();
        login = gameObject.AddComponent<LoginPanel>();

        buttonRestScale = new Vector3[buttons.Length];
        buttonHalfSize = new Vector2[buttons.Length];
        for (int i = 0; i < buttons.Length; i++)
        {
            buttonRestScale[i] = buttons[i].localScale;

            Renderer r = buttons[i].GetComponentInChildren<Renderer>();
            buttonHalfSize[i] = r != null ? (Vector2)r.bounds.extents : new Vector2(1.7f, 0.45f);
        }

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

        // Nobody logged in on this computer yet: ask who is playing.
        if (!PlayerProfile.HasName && !AutoTest.IsRunning)
            OpenLogin();
        else
            AskForClassIfGone();

        // Games that could not be sent last time (offline) go out now.
        CloudSync.RetryPending();

        // Which walls did the teacher open? (also every 20 s, see Update)
        RefreshClass();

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

        playerLine = UIKit.Label(root, "Player", "", 26, UIKit.Cream, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(30f, -24f), new Vector2(1000f, 70f));
    }

    bool PanelOpen
    {
        get { return worldMap.IsOpen || settings.IsOpen || login.IsOpen; }
    }

    void Update()
    {
        playerLineTimer -= Time.unscaledDeltaTime;
        if (playerLine != null && playerLineTimer <= 0f)
        {
            playerLineTimer = 0.25f;
            string line = PlayerProfile.Summary;
            if (line.Length > 0 && CloudSync.Status.Length > 0)
                line += "\n<size=20><color=#a59cc2>" + CloudSync.Status + "</color></size>";
            if (line != playerLine.text)
                playerLine.text = line;   // only when it changed: no new text mesh every frame
        }

        // The teacher may open a wall during the lesson: ask again now and then.
        classRefresh -= Time.unscaledDeltaTime;
        if (classRefresh <= 0f)
            RefreshClass();

        bool main = !PanelOpen;

        // The 3D menu rests while a panel is open,
        // and the dotted line steps aside while a shot is on its way.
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
        // It aims along the start of the arc (the control point), so barrel
        // and dotted line always agree.
        float target = AngleTo(ArcControl(index, cannon.MuzzlePosition));
        float t = 1f - Mathf.Exp(-aimSmoothing * Time.deltaTime);
        cannon.aimAngle = Mathf.LerpAngle(cannon.aimAngle, target, t);

        // ---- the camera drifts a little towards the selected button (parallax) ----
        CameraRig camRig = CameraRig.Instance;
        if (camRig != null)
            camRig.offset = new Vector2(0f, buttons[index].position.y * cameraFollow);

        PlaceDots();
    }

    // =====================================================================
    //  THE SHOT ARC
    //
    //  The old dotted line was a straight line from the muzzle to the CENTRE
    //  of the button. For PLAY that line ran right through the SETTINGS
    //  button below it, and it stopped 2 units early - so it looked as if
    //  the cannon aimed at SETTINGS. Now the shot is a cannon arc (quadratic
    //  Bezier curve) that rises over the lower buttons and comes down on the
    //  left part of the selected button. The dots end where the arc touches
    //  that button, and the cannonball flies along the very same curve.
    // =====================================================================

    /// <summary>Half the size of a button (x, y), measured once at the start.</summary>
    Vector2 ButtonHalfSize(int i)
    {
        return buttonHalfSize != null && i < buttonHalfSize.Length ? buttonHalfSize[i] : new Vector2(1.7f, 0.45f);
    }

    /// <summary>Where the arc ends: on the left part of the button, slightly above its middle.</summary>
    Vector3 ArcTarget(int i)
    {
        Vector3 centre = buttons[i].position;
        Vector2 half = ButtonHalfSize(i);
        return new Vector3(centre.x - half.x * 0.55f, centre.y + half.y * 0.2f, centre.z);
    }

    /// <summary>The control point of the arc: above the middle between muzzle and target.</summary>
    Vector3 ArcControl(int i, Vector3 from)
    {
        Vector3 to = ArcTarget(i);
        to.z = from.z;
        float distance = Vector3.Distance(from, to);
        return (from + to) * 0.5f + Vector3.up * (distance * arcHeight + 0.4f);
    }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }

    bool InsideButton(int i, Vector3 point, float margin)
    {
        Vector3 centre = buttons[i].position;
        Vector2 half = ButtonHalfSize(i);
        return Mathf.Abs(point.x - centre.x) < half.x + margin
               && Mathf.Abs(point.y - centre.y) < half.y + margin;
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
        // twice: the muzzle moves when the barrel turns
        cannon.aimAngle = AngleTo(ArcControl(index, cannon.MuzzlePosition));
        cannon.aimAngle = AngleTo(ArcControl(index, cannon.MuzzlePosition));
    }

    int ButtonUnderPointer()
    {
        if (cam == null || !InputCompat.TryGetPointer(out Vector2 screen))
            return -1;

        // Perspective camera: follow the ray through the mouse pixel to the button plane.
        Plane plane = new Plane(Vector3.back, new Vector3(0f, 0f, buttons[0].position.z));
        Ray ray = cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
        if (!plane.Raycast(ray, out float enter))
            return -1;

        Vector3 world = ray.GetPoint(enter);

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

    void PlaceDots()
    {
        Vector3 from = cannon.MuzzlePosition;
        Vector3 control = ArcControl(index, from);
        Vector3 to = ArcTarget(index);
        to.z = from.z;

        // Where does the arc reach the selected button? The dots end just before.
        float end = 1f;
        const int steps = 60;
        for (int s = 1; s <= steps; s++)
        {
            float k = s / (float)steps;
            if (InsideButton(index, Bezier(from, control, to, k), 0.12f))
            {
                end = (s - 1) / (float)steps;
                break;
            }
        }

        // The first dot sits a bit in front of the muzzle.
        float start = Mathf.Min(0.08f, end);

        for (int i = 0; i < dots.Length; i++)
        {
            float k = (i + 1f) / dots.Length;
            float t = Mathf.Lerp(start, end, k);
            dots[i].position = Bezier(from, control, to, t) + Vector3.back * 0.5f;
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
            shake.Shake(0.22f, 0.25f);
        CameraRig.Kick(0.7f);

        // The cannonball flies from the muzzle to the button, along the dotted arc.
        Vector3 from = cannon.MuzzlePosition;
        Vector3 control = ArcControl(target, from);
        Vector3 to = ArcTarget(target);
        to.z = from.z;
        Vector3 forward = Vector3.back * 0.6f;   // a little in front of the stone, like the dots

        GameObject ball = ballPrefab != null ? Instantiate(ballPrefab, from + forward, Quaternion.identity) : null;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / ballFlightTime;
            float k = Mathf.Clamp01(t);
            if (ball != null)
                ball.transform.position = Bezier(from, control, to, k) + forward;

            // The stone plate breaks as soon as the ball touches it.
            if (k > 0.5f && InsideButton(target, Bezier(from, control, to, k), 0f))
                break;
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
            shake.Shake(0.5f, 0.45f);
        Juice.Freeze(0.1f);
        Juice.Flash(new Color(1f, 0.7f, 0.3f, 0.45f), 0.35f);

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
        RefreshClass();
    }

    /// <summary>Asks the server which walls are open; rebuilds the world map when that changed.</summary>
    void RefreshClass()
    {
        classRefresh = 20f;
        CloudSync.RefreshClass(changed =>
        {
            if (this == null)
                return;
            if (changed && worldMap != null && worldMap.IsOpen)
            {
                worldMap.Close();
                worldMap.Open(this);
            }
            AskForClassIfGone();
        });
    }

    static bool askedForGoneClass;   // once per start of the game, so Esc is not answered with the panel again and again

    /// <summary>The class code does not exist (any more): ask for it once, the child can still press Esc and play.</summary>
    void AskForClassIfGone()
    {
        if (!PlayerProfile.ClassGone || askedForGoneClass || AutoTest.IsRunning || busy || login.IsOpen)
            return;
        askedForGoneClass = true;
        CloseAll();
        login.Open(this, null, "The class code " + PlayerProfile.ClassCode + " does not exist any more. Ask your teacher.");
    }

    public void OpenSettings()
    {
        CloseAll();
        settings.Open(this);
    }

    /// <summary>"Who is playing?" - name and class code.</summary>
    public void OpenLogin()
    {
        CloseAll();
        login.Open(this);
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
        login.Close();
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
