using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The situations the game can be in.
/// </summary>
public enum GameState
{
    Ready,          // the ball sits in the cannon: read the tasks, aim, fire
    Playing,        // the ball is flying: catch it with the cannon
    LevelComplete,  // the wall is cleared: stars and reflection questions
    GameOver        // no cannonballs left
}

/// <summary>
/// The "brain" of Number Cannon. It keeps score, lives and the streak and
/// runs the core loop:
///
///     LOAD   the next cannonball shows its number, e.g. 56
///     AIM    find a brick whose task makes that number (7 × 8)
///     FIRE   right brick -> it bursts.  Wrong brick -> the ball bounces off,
///            the brick shows its real result. No life is lost.
///     CATCH  catch the rebound with the cannon to reload. Missing the ball
///            is the only way to lose a life.
///
/// On top of that it hands out the rewards, which are all tied to the math:
/// streak multiplier, power-ups after three correct first shots in a row,
/// stars at the end of the wall.
///
/// Other scripts talk to it through the shared Instance, for example:
///     GameManager.Instance.OnBrickHit(brick, ball);
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [Header("Rules")]
    [Tooltip("How many cannonballs the player may lose before the wall has to be restarted.")]
    public int startingLives = 3;

    [Tooltip("Points for a solved brick, multiplied by the streak (x1 .. x5).")]
    public int pointsPerBrick = 10;

    [Tooltip("A power-up drops after this many correct first shots in a row.")]
    public int powerUpEvery = 3;

    [Header("Scene references")]
    public BallController ball;
    public CannonController cannon;
    public LevelBuilder level;
    public AimLine aimLine;

    [Header("Prefabs")]
    [Tooltip("Used for the two extra balls of the Scatter Shot.")]
    public GameObject ballPrefab;
    public GameObject powerUpPrefab;

    [Tooltip("Blender dust and debris (Dust.prefab) where a cannonball hits the parapet.")]
    public GameObject dustPrefab;

    [Header("Shot juice")]
    [Tooltip("Size of the blast (smoke, fireball, sparks, light) of a normal shot.")]
    public float blastPower = 1.3f;
    [Tooltip("Extra blast per streak step (x1 .. x5): a good run makes every shot bigger.")]
    public float blastPerStreak = 0.15f;
    [Tooltip("Extra blast for a Hot Shot.")]
    public float hotShotBlast = 0.4f;

    // ---- state other scripts may read (only this script changes it) ------
    public GameState State { get; private set; }
    public bool Paused { get; private set; }

    public int WorldIndex { get; private set; }
    public int LevelIndex { get; private set; }
    public MathWorld World { get; private set; }

    public int Score { get; private set; }
    public int Lives { get; private set; }
    public int Streak { get; private set; }
    public int BestStreak { get; private set; }

    /// <summary>The number on the loaded cannonball, and the one after it.</summary>
    public int CurrentNumber { get; private set; }
    public int NextNumber { get; private set; }

    // ---- statistics of this wall -----------------------------------------
    public int Shots { get; private set; }
    public int ShotsWithContact { get; private set; }
    public int FirstShotHits { get; private set; }
    public int WrongHits { get; private set; }
    public int TotalBricks { get; private set; }

    /// <summary>Flights that solved at least one brick, no matter how often the ball bounced before.</summary>
    public int ShotsOnTarget { get; private set; }
    /// <summary>Flights that touched bricks but did not solve a single one.</summary>
    public int ShotsMissed { get; private set; }

    // ---- result of this wall (valid after LevelComplete) ------------------
    public int Stars { get; private set; }
    public bool NewBest { get; private set; }
    public bool UnlockedNextWorld { get; private set; }

    // ---- power-up ----------------------------------------------------------
    public bool HasPowerUp { get; private set; }
    public PowerUpType ActivePowerUp { get; private set; }
    public int PowerUpShots { get; private set; }

    // ---- short message for the HUD ----------------------------------------
    public string Banner { get; private set; }
    public Color BannerColor { get; private set; }
    public float BannerUntil { get; private set; }

    /// <summary>Switched off by the demo mode, so a click does not fire.</summary>
    [HideInInspector] public bool inputEnabled = true;

    readonly List<BallController> extraBalls = new List<BallController>();
    readonly Dictionary<string, int> bounces = new Dictionary<string, int>();
    readonly List<string> wallTasks = new List<string>();
    readonly Queue<bool> recentShots = new Queue<bool>();

    float aimTime;
    float totalAimTime;
    float inputBlockedUntil;
    bool firstContactDone;
    bool shotTouched;       // this flight touched a brick
    bool shotSolved;        // this flight solved a brick
    ShotCinematics cinematics;
    MuzzleBlast blast;
    bool powerUpArmed;
    int livesLost;
    int powerUpCounter;

    // ---- stars (see WinLevel) ----------------------------------------------
    int missesInARow;       // caught flights in a row that solved nothing
    int lossesInARow;       // cannonballs lost in a row (no catch in between)

    /// <summary>Stars lost in this wall so far (two misses in a row, two lost balls in a row).</summary>
    public int StarPenalty { get; private set; }

    enum ShotEnd { Caught, Lost, Cleared }

    void Awake()
    {
        // Remember this object so the rest of the game can find it.
        Instance = this;
        Time.timeScale = 1f;

        // Cannonballs (layer 2) never bump into each other.
        Physics.IgnoreLayerCollision(2, 2, true);

        WorldIndex = Mathf.Clamp(GameSession.World, 0, MathWorld.All.Length - 1);
        LevelIndex = Mathf.Clamp(GameSession.Level, 0, GameSession.LevelsPerWorld - 1);
        World = MathWorld.All[WorldIndex];

        Score = 0;
        Lives = startingLives;
        State = GameState.Ready;

        cinematics = gameObject.AddComponent<ShotCinematics>();
    }

    void Start()
    {
        if (cannon.rig != null)
        {
            blast = MuzzleBlast.On(cannon.rig);
            blast.smokeDepth = new Vector2(0.4f, 1.2f);   // behind the ball, so it can still be caught
            if (aimLine != null)
                blast.fireMaterial = aimLine.dotMaterial;
        }

        level.Build(World, LevelIndex);
        TotalBricks = level.Remaining;

        foreach (Brick brick in level.Bricks)
            wallTasks.Add(brick.Task.text);

        Dictionary<int, int> counts = ReachableCounts();
        CurrentNumber = PickNumber(-1, counts);
        NextNumber = PickNumber(CurrentNumber, counts);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayMusic("music_game", 0.3f);
            if (LevelIndex == 0)
                AudioManager.Instance.PlayVoice("voice_ready");
        }

        EnterReady();

        // In a class the teacher may open or lock walls during the lesson:
        // ask again every 20 s here too, so "Next wall" and "Play again" use
        // the current list (the title screen does the same).
        if (PlayerProfile.InClass)
            StartCoroutine(RefreshClassLoop());
    }

    IEnumerator RefreshClassLoop()
    {
        while (true)
        {
            CloudSync.RefreshClass();
            yield return new WaitForSecondsRealtime(20f);
        }
    }

    static bool quitting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void WatchQuit()
    {
        quitting = false;
        Application.quitting -= OnQuitting;
        Application.quitting += OnQuitting;
    }

    static void OnQuitting()
    {
        quitting = true;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        Time.timeScale = 1f;

        // Leaving a wall in the middle (pause menu, restart): the hits recorded
        // so far are only written at the end of a wall, so save them now.
        TeacherLog.Save();

        // ... and send them to the teacher too. When the game is closing, they
        // are only queued and go out at the next start.
        if (TeacherLog.HasUnsent)
            CloudSync.RequestUpload(!quitting);
    }

    // =====================================================================
    //  LOAD + AIM
    // =====================================================================

    void EnterReady()
    {
        State = GameState.Ready;
        aimTime = 0f;
        firstContactDone = false;
        inputBlockedUntil = Time.unscaledTime + 0.15f;

        ball.speedFactor = SpeedFactor();
        ball.SetNumber(CurrentNumber);
        ball.SetHot(HasPowerUp && ActivePowerUp == PowerUpType.HotShot);
        ball.ResetToCannon();
    }

    void Update()
    {
        // The cannon glows hotter with the streak (rings, runes, barrel, flames)
        // and wears the attachment of the active power-up.
        if (cannon != null && cannon.rig != null)
        {
            cannon.rig.SetHeat(Streak / 5f);
            cannon.rig.SetAttachment(HasPowerUp ? (int)ActivePowerUp : -1);
        }

        // Readable number: ice blue while the cannon glows (streak 2+) or the ball is a Hot Shot.
        // The cannonball glows with the streak too.
        if (ball != null)
        {
            ball.SetIceNumber(Streak >= 2 || ball.isHot);
            ball.SetStreakGlow(Streak);
        }
        foreach (BallController extra in extraBalls)
        {
            if (extra != null)
            {
                extra.SetIceNumber(Streak >= 2);
                extra.SetStreakGlow(Streak);
            }
        }

        if (State != GameState.Ready || Paused)
        {
            if (aimLine != null)
                aimLine.Hide();
            return;
        }

        aimTime += Time.deltaTime;

        // Aim help: the Aim Line power-up always shows the full trajectory.
        int help = (HasPowerUp && ActivePowerUp == PowerUpType.AimLine) ? 0 : GameSession.EffectiveAimHelp;
        if (aimLine != null)
            aimLine.Show(cannon.BallRestPosition, cannon.AimDirection, help);

        // All input goes through InputCompat. See InputCompat.cs.
        bool fire = InputCompat.SpacePressed() || InputCompat.PointerPressed();
        if (inputEnabled && fire && Time.unscaledTime >= inputBlockedUntil)
            Fire();
    }

    // =====================================================================
    //  FIRE
    // =====================================================================

    /// <summary>Fires the loaded cannonball in the direction of the barrel.</summary>
    public void Fire()
    {
        if (State != GameState.Ready || Paused)
            return;

        Shots++;
        totalAimTime += aimTime;
        shotTouched = false;
        shotSolved = false;

        // Teacher log: which brick was aimed at first, and for how long.
        if (aimLine != null && aimLine.Target != null)
            TeacherLog.RecordAim(aimLine.Target.Task, WorldIndex, aimTime);

        if (aimLine != null)
            aimLine.Hide();

        Vector3 direction = cannon.AimDirection;

        State = GameState.Playing;
        ball.Launch(direction);

        // Recoil, muzzle flash and smoke come AFTER the decision.
        PlayShotJuice();

        if (HasPowerUp && ActivePowerUp == PowerUpType.ScatterShot)
        {
            SpawnExtraBall(Quaternion.Euler(0f, 0f, 16f) * direction);
            SpawnExtraBall(Quaternion.Euler(0f, 0f, -16f) * direction);
        }
    }

    /// <summary>
    /// The blast of a shot. It grows with the streak and with a Hot Shot, so
    /// a good run of correct answers is something the player can feel.
    /// </summary>
    void PlayShotJuice()
    {
        int streak = Mathf.Clamp(Streak, 0, 5);
        float power = blastPower + blastPerStreak * streak + (ball.isHot ? hotShotBlast : 0f);

        cannon.PlayFire();                 // Blender fire animation, sparks, recoil
        if (blast != null)
            blast.Fire(power);             // fireball, smoke cloud, ground dust, flash light

        Juice.Freeze(0.06f);               // hit stop: the shot "lands"
        Juice.Shake(0.55f + 0.05f * streak, 0.5f);
        Juice.Flash(new Color(1f, 0.6f, 0.2f, 0.25f), 0.16f);
        CameraRig.Kick(1.8f);              // the camera is pushed back hard by the shot
        cinematics.Punch(0.7f + 0.06f * streak);   // colour fringes, lens warp, exposure flash

        if (AudioManager.Instance != null)
        {
            // Three layers: the shot, a deep boom under it and the ball rushing off.
            AudioManager.Instance.Play("cannon_fire", 0.9f);
            AudioManager.Instance.Play("cannon_fire", 0.5f, 0f, 0.6f);
            AudioManager.Instance.Play("ball_whoosh", 0.45f, 0.08f);

            // A hot cannon (streak 3+) or a Hot Shot fires with a roar of flames.
            if (streak >= 3 || ball.isHot)
                AudioManager.Instance.Play("hot_fire", 0.55f, 0.05f);
        }
    }

    void SpawnExtraBall(Vector3 direction)
    {
        if (ballPrefab == null)
            return;

        GameObject go = Instantiate(ballPrefab, ball.transform.position, Quaternion.identity);
        BallController extra = go.GetComponent<BallController>();
        extra.isExtra = true;
        extra.speedFactor = ball.speedFactor;
        extra.SetNumber(CurrentNumber);
        extra.SetHot(false);
        extra.Launch(direction);
        extraBalls.Add(extra);
    }

    // =====================================================================
    //  HIT
    // =====================================================================

    /// <summary>Called by a brick when a cannonball touches it.</summary>
    public void OnBrickHit(Brick brick, BallController hitBall)
    {
        // Extra balls of the Scatter Shot may still be flying after the main
        // ball was caught (state Ready). They still solve bricks then.
        bool extraAfterCatch = hitBall.isExtra && State == GameState.Ready;
        if (State != GameState.Playing && !extraAfterCatch)
            return;

        // THE rule of the game: the task must make the number on the ball.
        bool correct = brick.Task.result == hitBall.Number;

        // For the stars: did this flight solve a brick at all? Bounces off
        // wrong bricks on the way do not matter.
        if (State == GameState.Playing)
        {
            shotTouched = true;
            if (correct)
                shotSolved = true;
        }

        // "First shot": the first brick the main ball touches after firing.
        bool first = !hitBall.isExtra && !firstContactDone;
        if (!hitBall.isExtra)
            firstContactDone = true;
        if (first)
            ShotsWithContact++;

        TeacherLog.RecordHit(brick.Task, WorldIndex, correct, first);

        if (correct)
        {
            if (first)
            {
                FirstShotHits++;
                Streak++;
                BestStreak = Mathf.Max(BestStreak, Streak);
                RememberShot(true);
            }

            // Score = bricks x first-shot streak. Speed is never scored.
            int multiplier = Mathf.Clamp(Streak, 1, 5);
            Score += pointsPerBrick * multiplier;

            // Streaks make the boom bigger.
            float power = 1f + 0.16f * Mathf.Clamp(Streak, 0, 5) + (hitBall.isHot ? 0.5f : 0f);

            Vector3 position = brick.transform.position;
            level.Remove(brick);
            brick.Burst(power);

            // Juice: the bigger the streak, the harder the hit lands.
            Juice.Freeze(0.05f + 0.015f * Mathf.Clamp(Streak, 0, 5));
            Juice.Shake(0.2f * power, 0.32f);
            Juice.Flash(new Color(1f, 0.6f, 0.15f, 0.18f + 0.04f * Mathf.Clamp(Streak, 0, 5)), 0.2f);

            if (hitBall.isHot)
            {
                hitBall.KeepFlyingStraight();

                // Hot Shot: the ball reloads in flight. The number announced as
                // NEXT goes onto the ball at once, so it can solve the next brick
                // on its way - otherwise flying through would be of little use.
                if (!hitBall.isExtra && level.Remaining > 0)
                {
                    TakeNextNumber();
                    hitBall.SwitchNumber(CurrentNumber);
                }
            }
            else if (level.Remaining > 0)
            {
                // The burst may have taken the last brick of a number that is
                // waiting in the cannon or announced as NEXT.
                ValidateNumbers();
            }

            if (AudioManager.Instance != null)
            {
                // Every world has its own material sound; it gets a little
                // brighter with the streak.
                float pitch = 1f + 0.025f * Mathf.Clamp(Streak, 0, 5);
                AudioManager.Instance.PlayVariant("brick_burst_" + World.sound, 1, "brick_burst", 0.85f, 0.05f, pitch);

                if (first && Streak >= 2)
                    AudioManager.Instance.Play("streak_up", 0.5f, 0f, 1f + 0.06f * Mathf.Clamp(Streak - 2, 0, 4));

                // Streak 3: the cannon catches fire.
                if (first && Streak == 3)
                    AudioManager.Instance.Play("streak_ignite", 0.7f, 0f);

                if (first && Streak > 0 && Streak % powerUpEvery == 0)
                    AudioManager.Instance.PlayVoice("voice_streak");
                else if (first && Random.value < 0.35f)
                    AudioManager.Instance.PlayVoiceRandom("voice_correct", 3);
            }

            // A power-up drops after three correct first shots in a row.
            if (first && Streak > 0 && Streak % powerUpEvery == 0 && level.Remaining > 0)
                SpawnPowerUp(position);

            if (level.Remaining == 0 && State != GameState.LevelComplete)
                StartCoroutine(WinLevel());
        }
        else
        {
            // Wrong: soft and informative, never a punishment.
            brick.WrongHit();

            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayVariant("brick_wrong_" + World.sound, 1, "brick_wrong", 0.6f, 0.05f);

            if (!hitBall.isExtra)
            {
                WrongHits++;
                bounces.TryGetValue(brick.Task.text, out int n);
                bounces[brick.Task.text] = n + 1;

                if (first)
                {
                    Streak = 0;
                    RememberShot(false);

                    if (AudioManager.Instance != null && Random.value < 0.4f)
                        AudioManager.Instance.PlayVoiceRandom("voice_wrong", 2);
                }
            }
        }
    }

    // =====================================================================
    //  CATCH  /  MISS
    // =====================================================================

    /// <summary>Called by a ball that touched the cannon.</summary>
    public void OnBallCaught(BallController caught)
    {
        if (caught.isExtra)
        {
            // Scatter Shot: whichever ball is caught first counts as THE catch.
            // It takes over the role of the main ball, the old main ball flies
            // on as an extra ball.
            if (State != GameState.Playing)
            {
                RemoveExtra(caught);
                return;
            }

            PromoteToMain(caught);
        }

        if (State != GameState.Playing)
            return;

        cannon.PlayCatch();
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play("ball_catch", 0.7f);

        EndShot(ShotEnd.Caught);
        UsePowerUpShot();

        // Reload: the number that was announced as NEXT becomes the ball.
        TakeNextNumber();

        EnterReady();
    }

    /// <summary>Called by a ball that fell behind the parapet.</summary>
    public void OnBallLost(BallController lost)
    {
        if (lost.isExtra)
        {
            SpawnDust(lost.transform.position);
            RemoveExtra(lost);
            return;
        }

        // Ignore if the ball falls while the game is not actually running.
        if (State != GameState.Playing)
            return;

        // Scatter Shot: while another ball is still flying, nothing is lost
        // yet. That ball becomes the main ball and can still be caught.
        BallController flying = FlyingExtra();
        if (flying != null)
        {
            SpawnDust(lost.transform.position);
            PromoteToMain(flying);
            RemoveExtra(lost);
            return;
        }

        SpawnDust(lost.transform.position);
        EndShot(ShotEnd.Lost);
        Lives--;
        livesLost++;
        Streak = 0;
        UsePowerUpShot();

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play("ball_lost", 0.8f);

        Juice.Freeze(0.1f);
        Juice.Shake(0.55f, 0.5f);
        Juice.Flash(new Color(0.55f, 0.1f, 0.25f, 0.28f), 0.35f);

        if (Lives <= 0)
        {
            StartCoroutine(LoseLevel());
        }
        else
        {
            // Same number again, a little slower - unless the lost ball had
            // already solved the last brick with that number.
            ValidateNumbers();
            EnterReady();
        }
    }

    /// <summary>Dust cloud and a few stones on the parapet (Blender clip "Dust").</summary>
    void SpawnDust(Vector3 position)
    {
        JuiceEffect.Spawn(dustPrefab, new Vector3(position.x, PlayArea.FloorY, -0.25f), Quaternion.identity, 1f);
    }

    void RemoveExtra(BallController extra)
    {
        extraBalls.Remove(extra);
        if (extra != null)
            Destroy(extra.gameObject);
    }

    /// <summary>An extra ball that is still in the air, or null.</summary>
    BallController FlyingExtra()
    {
        foreach (BallController extra in extraBalls)
            if (extra != null && extra.Launched && extra.transform.position.y >= PlayArea.KillY)
                return extra;

        return null;
    }

    /// <summary>The extra ball becomes the main ball, the main ball becomes an extra one.</summary>
    void PromoteToMain(BallController extra)
    {
        BallController old = ball;

        extraBalls.Remove(extra);
        extra.isExtra = false;
        ball = extra;

        if (old != null && old != extra)
        {
            old.isExtra = true;
            extraBalls.Add(old);
        }
    }

    /// <summary>
    /// The flight is over. Counts it for the statistics (if it touched a brick)
    /// and for the stars:
    ///   - two CAUGHT flights in a row that solved nothing ... one star less
    ///   - two cannonballs LOST in a row ..................... one star less
    /// A single lost ball costs no star, and a lost ball does not count as a
    /// miss (it neither adds to the misses in a row nor resets them).
    /// </summary>
    void EndShot(ShotEnd end)
    {
        if (shotTouched)
        {
            if (shotSolved)
                ShotsOnTarget++;
            else
                ShotsMissed++;
        }

        switch (end)
        {
            case ShotEnd.Caught:
                lossesInARow = 0;
                if (shotSolved)
                {
                    missesInARow = 0;
                }
                else if (++missesInARow >= 2)
                {
                    StarPenalty++;
                    missesInARow = 0;
                }
                break;

            case ShotEnd.Lost:
                if (shotSolved)
                    missesInARow = 0;
                if (++lossesInARow >= 2)
                {
                    StarPenalty++;
                    lossesInARow = 0;
                }
                break;

            case ShotEnd.Cleared:
                break;   // the flight that solved the last brick
        }

        shotTouched = false;
        shotSolved = false;
    }

    void ClearExtras()
    {
        foreach (BallController extra in extraBalls)
            if (extra != null)
                Destroy(extra.gameObject);
        extraBalls.Clear();

        foreach (PowerUp crate in Object.FindObjectsByType<PowerUp>(FindObjectsSortMode.None))
            Destroy(crate.gameObject);
    }

    // =====================================================================
    //  NUMBERS
    // =====================================================================

    /// <summary>Reload: the number announced as NEXT goes onto the ball, and a new NEXT is chosen.</summary>
    void TakeNextNumber()
    {
        Dictionary<int, int> counts = ReachableCounts();
        CurrentNumber = counts.ContainsKey(NextNumber) ? NextNumber : PickNumber(CurrentNumber, counts);
        NextNumber = PickNumber(CurrentNumber, counts);
    }

    /// <summary>
    /// Makes sure the loaded number and the NEXT number still belong to a
    /// brick the cannon can hit. A ball waiting in the cannon gets the new
    /// number at once.
    /// </summary>
    void ValidateNumbers()
    {
        Dictionary<int, int> counts = ReachableCounts();
        if (counts.Count == 0)
            return;

        if (!counts.ContainsKey(CurrentNumber))
        {
            CurrentNumber = PickNumber(-1, counts);
            if (State == GameState.Ready && ball != null)
                ball.SwitchNumber(CurrentNumber);
        }

        if (!counts.ContainsKey(NextNumber) || (NextNumber == CurrentNumber && counts.Count > 1))
            NextNumber = PickNumber(CurrentNumber, counts);
    }

    /// <summary>
    /// How many bricks are left for every result - counting only bricks the
    /// cannon can hit as the FIRST brick of a shot (straight or off a side
    /// wall). A brick walled in by others is left out until it is free.
    ///
    /// It tries every cannon position and barrel angle with the same
    /// SphereCast the aim line uses.
    /// </summary>
    Dictionary<int, int> ReachableCounts()
    {
        if (aimLine == null || cannon == null)
            return level.ResultCounts();

        // Bricks that were just built or destroyed must be known to the
        // physics engine before casting.
        Physics.SyncTransforms();

        HashSet<Brick> reachable = new HashSet<Brick>();
        float limit = cannon.MoveLimit;

        for (float x = -limit; x <= limit + 0.001f; x += 0.5f)
        {
            for (float angle = -cannon.maxAimAngle; angle <= cannon.maxAimAngle + 0.001f; angle += 1.5f)
            {
                cannon.ShotFrom(x, angle, out Vector3 origin, out Vector3 direction);
                Brick hit = aimLine.FirstBrick(origin, direction);
                if (hit != null)
                    reachable.Add(hit);
            }
        }

        Dictionary<int, int> counts = new Dictionary<int, int>();
        foreach (Brick brick in level.Bricks)
        {
            if (brick == null || !reachable.Contains(brick))
                continue;

            counts.TryGetValue(brick.Task.result, out int n);
            counts[brick.Task.result] = n + 1;
        }

        // Never leave the child without a number.
        return counts.Count > 0 ? counts : level.ResultCounts();
    }

    /// <summary>
    /// Chooses the number for a cannonball. Only numbers that still fit a
    /// brick are possible, and numbers that fit two or more bricks are much
    /// more likely - so the child can usually choose its shot.
    /// </summary>
    int PickNumber(int exclude, Dictionary<int, int> counts)
    {
        if (counts.Count == 0)
            return CurrentNumber;

        float total = 0f;
        foreach (KeyValuePair<int, int> pair in counts)
            total += NumberWeight(pair, exclude, counts.Count);

        float roll = Random.value * total;
        int last = exclude;

        foreach (KeyValuePair<int, int> pair in counts)
        {
            float weight = NumberWeight(pair, exclude, counts.Count);
            if (weight <= 0f)
                continue;

            last = pair.Key;
            roll -= weight;
            if (roll <= 0f)
                return pair.Key;
        }

        return last;
    }

    static float NumberWeight(KeyValuePair<int, int> pair, int exclude, int different)
    {
        // Do not announce the same number twice in a row, unless it is the
        // only one left.
        if (pair.Key == exclude && different > 1)
            return 0f;

        return pair.Value >= 2 ? 4f : 1f;
    }

    // =====================================================================
    //  ADAPTING TO THE CHILD
    // =====================================================================

    /// <summary>Children who lost a ball on this wall get a slower rebound.</summary>
    float SpeedFactor()
    {
        float factor = 1f - 0.1f * Mathf.Min(livesLost, 2);

        if (HasPowerUp && ActivePowerUp == PowerUpType.SlowRebound)
            factor *= 0.62f;

        return factor;
    }

    /// <summary>
    /// The aim help fades as the child gets better: after 5 of the last 6
    /// first shots were right it is reduced by one step, after 2 or fewer it
    /// comes back.
    /// </summary>
    void RememberShot(bool hit)
    {
        recentShots.Enqueue(hit);
        if (recentShots.Count < 6)
            return;

        int hits = 0;
        foreach (bool h in recentShots)
            if (h) hits++;

        if (GameSession.AimHelpMode == 0)
        {
            if (hits >= 5 && GameSession.AimHelpLevel < 2)
            {
                GameSession.AimHelpLevel++;
                ShowBanner(GameSession.AimHelpLevel == 2 ? "No aim help needed - sharp shooter!" : "Shorter aim line - you are getting good!", UIKit.Green);
            }
            else if (hits <= 2 && GameSession.AimHelpLevel > 0)
            {
                GameSession.AimHelpLevel--;
                ShowBanner("Aim help is back to support you", UIKit.Blue);
            }
        }

        recentShots.Clear();
    }

    // =====================================================================
    //  POWER-UPS
    // =====================================================================

    void SpawnPowerUp(Vector3 position)
    {
        if (powerUpPrefab == null)
            return;

        // Go through the four types in turn, starting somewhere random.
        if (powerUpCounter == 0)
            powerUpCounter = Random.Range(0, 4) + 4;

        PowerUpType type = (PowerUpType)(powerUpCounter++ % 4);

        GameObject go = Instantiate(powerUpPrefab, position + Vector3.back * 0.7f, Quaternion.identity);
        go.GetComponent<PowerUp>().Setup(type);

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play("powerup_drop", 0.7f);
    }

    /// <summary>Called by a crate that reached the cannon.</summary>
    public void CollectPowerUp(PowerUp crate)
    {
        if (State != GameState.Ready && State != GameState.Playing)
            return;

        HasPowerUp = true;
        ActivePowerUp = crate.type;
        PowerUpShots = crate.type == PowerUpType.ScatterShot || crate.type == PowerUpType.HotShot ? 2 : 3;

        // Caught while a ball is still flying: that flight does not count.
        powerUpArmed = State == GameState.Ready;

        ShowBanner(PowerUp.Title(crate.type) + "!", PowerUp.Tint(crate.type));

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.Play("crate_open", 0.7f);
            AudioManager.Instance.Play("powerup_collect", 0.8f);
            AudioManager.Instance.PlayVoice(PowerUp.VoiceId(crate.type));
        }

        ball.speedFactor = SpeedFactor();
        if (State == GameState.Ready)
            ball.SetHot(ActivePowerUp == PowerUpType.HotShot);
    }

    void UsePowerUpShot()
    {
        if (!HasPowerUp)
            return;

        if (!powerUpArmed)
        {
            powerUpArmed = true;
            return;
        }

        PowerUpShots--;
        if (PowerUpShots <= 0)
            HasPowerUp = false;
    }

    // =====================================================================
    //  END OF THE WALL
    // =====================================================================

    public float FirstShotAccuracy
    {
        get { return ShotsWithContact > 0 ? (float)FirstShotHits / ShotsWithContact : 0f; }
    }

    /// <summary>Share of the flights that solved a brick (used for the stars).</summary>
    public float ShotAccuracy
    {
        get
        {
            int total = ShotsOnTarget + ShotsMissed;
            return total > 0 ? (float)ShotsOnTarget / total : 1f;
        }
    }

    IEnumerator WinLevel()
    {
        State = GameState.LevelComplete;
        if (aimLine != null)
            aimLine.Hide();

        // Fresh list of open walls for the results screen ("Next wall").
        CloudSync.RefreshClass();

        // The flight that solved the last brick counts too.
        EndShot(ShotEnd.Cleared);

        // Stars: mastery, not minutes. Every wall starts with 3 stars; one is
        // taken away every time
        //   - two caught shots in a row solved nothing (the task was not found
        //     by the second shot), or
        //   - two cannonballs were lost in a row.
        // A single lost ball costs nothing. A cleared wall keeps at least 1 star.
        // Bouncing off a wrong brick before solving one counts as solved.
        Stars = Mathf.Clamp(3 - StarPenalty, 1, 3);

        bool nextWasLocked = WorldIndex + 1 < GameSession.WorldCount && !GameSession.IsUnlocked(WorldIndex + 1);

        GameSession.SetStars(WorldIndex, LevelIndex, Stars);
        NewBest = GameSession.SubmitScore(WorldIndex, LevelIndex, Score);
        UnlockedNextWorld = nextWasLocked && GameSession.IsUnlocked(WorldIndex + 1);
        GameSession.Save();

        RecordRun(true);

        // Juice: the whole fortress shakes, the screen flashes white.
        Juice.Freeze(0.18f);
        Juice.Shake(0.7f, 0.8f);
        Juice.Flash(new Color(1f, 0.95f, 0.8f, 0.6f), 0.6f);

        // Let the last burst play before anything else happens.
        yield return new WaitForSeconds(0.35f);
        ClearExtras();
        ball.ResetToCannon();
        ball.gameObject.SetActive(false);

        yield return new WaitForSeconds(1.1f);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.Play("level_complete", 0.8f, 0f);
            AudioManager.Instance.PlayVoice(Stars == 3 ? "voice_three_stars" : "voice_level_complete");
        }

        if (ResultsScreen.Instance != null)
            ResultsScreen.Instance.Show(true);
    }

    IEnumerator LoseLevel()
    {
        State = GameState.GameOver;
        if (aimLine != null)
            aimLine.Hide();

        ClearExtras();
        ball.ResetToCannon();
        ball.gameObject.SetActive(false);
        RecordRun(false);

        yield return new WaitForSeconds(0.9f);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.Play("game_over", 0.8f, 0f);
            AudioManager.Instance.PlayVoice("voice_game_over");
        }

        if (ResultsScreen.Instance != null)
            ResultsScreen.Instance.Show(false);
    }

    void RecordRun(bool cleared)
    {
        TeacherLog.RecordRun(new TeacherLog.LevelRun
        {
            world = WorldIndex,
            level = LevelIndex,
            score = Score,
            stars = cleared ? Stars : 0,
            shots = Shots,
            firstShotHits = FirstShotHits,
            wrongHits = WrongHits,
            averageAimTime = Shots > 0 ? totalAimTime / Shots : 0f,
            cleared = cleared
        });
    }

    /// <summary>
    /// Up to three tasks for the question "Which task was hard?":
    /// the ones balls bounced off most, filled up with others from the wall.
    /// </summary>
    public List<string> HardTaskCandidates()
    {
        List<string> list = new List<string>(bounces.Keys);
        list.Sort((a, b) => bounces[b].CompareTo(bounces[a]));

        List<string> others = new List<string>(wallTasks);
        TaskGenerator.Shuffle(others);
        foreach (string task in others)
        {
            if (list.Count >= 3)
                break;
            if (!list.Contains(task))
                list.Add(task);
        }

        if (list.Count > 3)
            list.RemoveRange(3, list.Count - 3);

        return list;
    }

    // =====================================================================
    //  SMALL HELPERS
    // =====================================================================

    public void ShowBanner(string text, Color color)
    {
        Banner = text;
        BannerColor = color;
        BannerUntil = Time.time + 2.4f;
    }

    public void SetPaused(bool paused)
    {
        Paused = paused;
        Time.timeScale = paused ? 0f : 1f;
        inputBlockedUntil = Time.unscaledTime + 0.2f;
    }

    /// <summary>Loads the scene again from scratch - the simplest restart.</summary>
    public void RestartGame()
    {
        Time.timeScale = 1f;

        // The teacher locked this wall meanwhile: back to the world map.
        if (!GameSession.IsWallOpen(WorldIndex, LevelIndex))
        {
            ToWorldMap();
            return;
        }

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>Goes on to the next wall, or to the next world after wall 5.</summary>
    public void NextLevel()
    {
        Time.timeScale = 1f;

        // the next wall that may be played (in a class: that the teacher opened)
        if (GameSession.NextOpenWall(WorldIndex, LevelIndex, out int nextWorld, out int nextLevel))
        {
            GameSession.World = nextWorld;
            GameSession.Level = nextLevel;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            return;
        }

        ToWorldMap();
    }

    public void ToWorldMap()
    {
        Time.timeScale = 1f;
        GameSession.OpenWorldMap = true;
        SceneManager.LoadScene("Title");
    }
}
