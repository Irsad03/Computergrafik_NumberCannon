using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Title: cannon shoots stone buttons; owns map, settings, login panels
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
    float playerLineTimer;   // checked 4x per second
    float classRefresh;    // seconds to next wall refresh

    Transform[] dots;
    Vector3[] buttonRestScale;
    Vector2[] buttonHalfSize;
    Camera cam;
    int index;
    bool busy;      // shot in flight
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

        // Dotted line muzzle -> button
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

        // Back from a wall: world map
        if (GameSession.OpenWorldMap)
        {
            GameSession.OpenWorldMap = false;
            OpenWorldMap();
        }

        // Nobody logged in: ask
        if (!PlayerProfile.HasName && !AutoTest.IsRunning)
            OpenLogin();
        else
            AskForClassIfGone();

        // Send offline games
        CloudSync.RetryPending();

        // Teacher-opened walls (+ every 20 s)
        RefreshClass();

        SnapAim();
    }

    // Tagline + key hints overlay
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
                playerLine.text = line;   // only on change
        }

        // Refresh walls now and then
        classRefresh -= Time.unscaledDeltaTime;
        if (classRefresh <= 0f)
            RefreshClass();

        bool main = !PanelOpen;

        // Idle while panel open, dots hidden during shot
        foreach (Transform dot in dots)
            dot.gameObject.SetActive(main && !busy);

        if (!main)
            return;

        if (!busy)
            RestoreButtons();

        // Closing key must not fire
        if (!busy && Time.frameCount > blockedUntilFrame)
        {
            if (InputCompat.UpPressed()) Select(index - 1);
            if (InputCompat.DownPressed()) Select(index + 1);

            // Hover selects, click fires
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

        // --- Auto-aim at selected button (arc control point) ---
        float target = AngleTo(ArcControl(index, cannon.MuzzlePosition));
        float t = 1f - Mathf.Exp(-aimSmoothing * Time.deltaTime);
        cannon.aimAngle = Mathf.LerpAngle(cannon.aimAngle, target, t);

        // --- Camera drift to button (parallax) ---
        CameraRig camRig = CameraRig.Instance;
        if (camRig != null)
            camRig.offset = new Vector2(0f, buttons[index].position.y * cameraFollow);

        PlaceDots();
    }

    // --- Shot arc: Bezier over lower buttons onto the left part of the target ---

    // Half button size, measured once
    Vector2 ButtonHalfSize(int i)
    {
        return buttonHalfSize != null && i < buttonHalfSize.Length ? buttonHalfSize[i] : new Vector2(1.7f, 0.45f);
    }

    // Arc end: left part, slightly above centre
    Vector3 ArcTarget(int i)
    {
        Vector3 centre = buttons[i].position;
        Vector2 half = ButtonHalfSize(i);
        return new Vector3(centre.x - half.x * 0.55f, centre.y + half.y * 0.2f, centre.z);
    }

    // Arc control point above midpoint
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

    // Select button (0 Play, 1 Settings, 2 Quit)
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
        // Twice: muzzle moves with barrel
        cannon.aimAngle = AngleTo(ArcControl(index, cannon.MuzzlePosition));
        cannon.aimAngle = AngleTo(ArcControl(index, cannon.MuzzlePosition));
    }

    int ButtonUnderPointer()
    {
        if (cam == null || !InputCompat.TryGetPointer(out Vector2 screen))
            return -1;

        // Mouse ray to button plane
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

        // Dots end before the button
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

        // First dot past the muzzle
        float start = Mathf.Min(0.08f, end);

        for (int i = 0; i < dots.Length; i++)
        {
            float k = (i + 1f) / dots.Length;
            float t = Mathf.Lerp(start, end, k);
            dots[i].position = Bezier(from, control, to, t) + Vector3.back * 0.5f;
            dots[i].localScale = Vector3.one * Mathf.Lerp(0.07f, 0.17f, k);   // growing like a trail
        }
    }

    // --- Fire at a button ---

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

        // Ball follows the dotted arc
        Vector3 from = cannon.MuzzlePosition;
        Vector3 control = ArcControl(target, from);
        Vector3 to = ArcTarget(target);
        to.z = from.z;
        Vector3 forward = Vector3.back * 0.6f;   // slightly in front, like the dots

        GameObject ball = ballPrefab != null ? Instantiate(ballPrefab, from + forward, Quaternion.identity) : null;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / ballFlightTime;
            float k = Mathf.Clamp01(t);
            if (ball != null)
                ball.transform.position = Bezier(from, control, to, k) + forward;

            // Break on contact
            if (k > 0.5f && InsideButton(target, Bezier(from, control, to, k), 0f))
                break;
            yield return null;
        }

        if (ball != null)
            Destroy(ball);

        // Explode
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

        // Let chunks fly, then act
        yield return new WaitForSeconds(actionDelay);

        busy = false;
        Activate(target);
    }

    // Swap button for Blender burst in button stone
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

        // Keep big text unstretched
        if (burst.factLabel != null)
            burst.factLabel.transform.localScale = new Vector3(1f / burstScale.x, 1f / burstScale.y, 1f);
    }

    // Shot buttons return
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

            // Grow, overshoot, settle
            float s = k + Mathf.Sin(k * Mathf.PI) * 0.18f;
            button.localScale = rest * Mathf.Max(0.05f, s);
            yield return null;
        }

        button.localScale = rest;
    }

    // Fire at selected (demo mode)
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

    // --- Panels ---

    public void OpenWorldMap()
    {
        CloseAll();
        worldMap.Open(this);
        RefreshClass();
    }

    // Fetch open walls, rebuild map on change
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

    static bool askedForGoneClass;   // once per start, Esc not re-asked

    // Class code gone: ask once, Esc still plays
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

    // Login panel
    public void OpenLogin()
    {
        CloseAll();
        login.Open(this);
    }

    // Panel closed: ignore input this frame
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

    // Start wall (world, wall)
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
