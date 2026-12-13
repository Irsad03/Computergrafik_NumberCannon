using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Game states
public enum GameState
{
    Ready,          // ball in cannon: aim + fire
    Playing,        // ball flying: catch it
    LevelComplete,  // wall cleared: stars + reflection
    GameOver        // no balls left
}

// Core loop: load, aim, fire, catch; score, lives, streak, rewards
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

    // --- State (read-only for others) ---
    public GameState State { get; private set; }
    public bool Paused { get; private set; }

    public int WorldIndex { get; private set; }
    public int LevelIndex { get; private set; }
    public MathWorld World { get; private set; }

    public int Score { get; private set; }
    public int Lives { get; private set; }
    public int Streak { get; private set; }
    public int BestStreak { get; private set; }

    // Number on loaded ball + next one
    public int CurrentNumber { get; private set; }
    public int NextNumber { get; private set; }

    // --- Wall statistics ---
    public int Shots { get; private set; }
    public int ShotsWithContact { get; private set; }
    public int FirstShotHits { get; private set; }
    public int WrongHits { get; private set; }
    public int TotalBricks { get; private set; }

    // Flights that solved 1+ bricks
    public int ShotsOnTarget { get; private set; }
    // Flights that touched bricks but solved none
    public int ShotsMissed { get; private set; }

    // --- Wall result (after LevelComplete) ---
    public int Stars { get; private set; }
    public bool NewBest { get; private set; }
    public bool UnlockedNextWorld { get; private set; }

    // --- Power-up ---
    public bool HasPowerUp { get; private set; }
    public PowerUpType ActivePowerUp { get; private set; }
    public int PowerUpShots { get; private set; }

    // --- HUD banner ---
    public string Banner { get; private set; }
    public Color BannerColor { get; private set; }
    public float BannerUntil { get; private set; }

    // Off in demo mode
    [HideInInspector] public bool inputEnabled = true;

    readonly List<BallController> extraBalls = new List<BallController>();
    readonly Dictionary<string, int> bounces = new Dictionary<string, int>();
    readonly List<string> wallTasks = new List<string>();
    readonly Queue<bool> recentShots = new Queue<bool>();

    float aimTime;
    float totalAimTime;
    float inputBlockedUntil;
    bool firstContactDone;
    bool shotTouched;       // flight touched a brick
    bool shotSolved;        // flight solved a brick
    ShotCinematics cinematics;
    MuzzleBlast blast;
    bool powerUpArmed;
    int livesLost;
    int powerUpCounter;

    // --- Stars (see WinLevel) ---
    int missesInARow;       // caught flights in a row without solve
    int lossesInARow;       // lost balls in a row

    // Stars lost on this wall
    public int StarPenalty { get; private set; }

    enum ShotEnd { Caught, Lost, Cleared }

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;

        // Balls (layer 2) ignore each other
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
            blast.smokeDepth = new Vector2(0.4f, 1.2f);   // behind the ball, still catchable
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

        // Class mode: refresh open walls every 20 s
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

        // Left mid-wall: save hits now
        TeacherLog.Save();

        // Upload too, only queued on quit
        if (TeacherLog.HasUnsent)
            CloudSync.RequestUpload(!quitting);
    }

    // --- Load + aim ---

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
        // Cannon heat + power-up attachment
        if (cannon != null && cannon.rig != null)
        {
            cannon.rig.SetHeat(Streak / 5f);
            cannon.rig.SetAttachment(HasPowerUp ? (int)ActivePowerUp : -1);
        }

        // Ice-blue number at streak 2+ or Hot Shot, ball glows with streak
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

        // Aim Line power-up: full trajectory
        int help = (HasPowerUp && ActivePowerUp == PowerUpType.AimLine) ? 0 : GameSession.EffectiveAimHelp;
        if (aimLine != null)
            aimLine.Show(cannon.BallRestPosition, cannon.AimDirection, help);

        bool fire = InputCompat.SpacePressed() || InputCompat.PointerPressed();
        if (inputEnabled && fire && Time.unscaledTime >= inputBlockedUntil)
            Fire();
    }

    // --- Fire ---

    // Fire loaded ball along barrel
    public void Fire()
    {
        if (State != GameState.Ready || Paused)
            return;

        Shots++;
        totalAimTime += aimTime;
        shotTouched = false;
        shotSolved = false;

        // Teacher log: first aim target + time
        if (aimLine != null && aimLine.Target != null)
            TeacherLog.RecordAim(aimLine.Target.Task, WorldIndex, aimTime);

        if (aimLine != null)
            aimLine.Hide();

        Vector3 direction = cannon.AimDirection;

        State = GameState.Playing;
        ball.Launch(direction);

        // Juice after the decision
        PlayShotJuice();

        if (HasPowerUp && ActivePowerUp == PowerUpType.ScatterShot)
        {
            SpawnExtraBall(Quaternion.Euler(0f, 0f, 16f) * direction);
            SpawnExtraBall(Quaternion.Euler(0f, 0f, -16f) * direction);
        }
    }

    // Shot blast, grows with streak / Hot Shot
    void PlayShotJuice()
    {
        int streak = Mathf.Clamp(Streak, 0, 5);
        float power = blastPower + blastPerStreak * streak + (ball.isHot ? hotShotBlast : 0f);

        cannon.PlayFire();                 // Blender fire anim, sparks, recoil
        if (blast != null)
            blast.Fire(power);             // fireball, smoke, dust, flash

        Juice.Freeze(0.06f);               // hit stop
        Juice.Shake(0.55f + 0.05f * streak, 0.5f);
        Juice.Flash(new Color(1f, 0.6f, 0.2f, 0.25f), 0.16f);
        CameraRig.Kick(1.8f);              // camera kick
        cinematics.Punch(0.7f + 0.06f * streak);   // colour fringes, lens warp, flash

        if (AudioManager.Instance != null)
        {
            // Shot + deep boom + whoosh
            AudioManager.Instance.Play("cannon_fire", 0.9f);
            AudioManager.Instance.Play("cannon_fire", 0.5f, 0f, 0.6f);
            AudioManager.Instance.Play("ball_whoosh", 0.45f, 0.08f);

            // Streak 3+ or Hot Shot: flame roar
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

    // --- Hit ---

    // Called by a brick on ball contact
    public void OnBrickHit(Brick brick, BallController hitBall)
    {
        // Scatter extras still solve after the catch
        bool extraAfterCatch = hitBall.isExtra && State == GameState.Ready;
        if (State != GameState.Playing && !extraAfterCatch)
            return;

        // Core rule: task result == ball number
        bool correct = brick.Task.result == hitBall.Number;

        // Stars: did this flight solve anything
        if (State == GameState.Playing)
        {
            shotTouched = true;
            if (correct)
                shotSolved = true;
        }

        // First brick the main ball touches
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

            // Score = bricks x streak, no speed bonus
            int multiplier = Mathf.Clamp(Streak, 1, 5);
            Score += pointsPerBrick * multiplier;

            // Bigger boom with streak
            float power = 1f + 0.16f * Mathf.Clamp(Streak, 0, 5) + (hitBall.isHot ? 0.5f : 0f);

            Vector3 position = brick.transform.position;
            level.Remove(brick);
            brick.Burst(power);

            // Harder hit stop with streak
            Juice.Freeze(0.05f + 0.015f * Mathf.Clamp(Streak, 0, 5));
            Juice.Shake(0.2f * power, 0.32f);
            Juice.Flash(new Color(1f, 0.6f, 0.15f, 0.18f + 0.04f * Mathf.Clamp(Streak, 0, 5)), 0.2f);

            if (hitBall.isHot)
            {
                hitBall.KeepFlyingStraight();

                // Hot Shot: reload NEXT number in flight
                if (!hitBall.isExtra && level.Remaining > 0)
                {
                    TakeNextNumber();
                    hitBall.SwitchNumber(CurrentNumber);
                }
            }
            else if (level.Remaining > 0)
            {
                // Last brick of a waiting number may be gone
                ValidateNumbers();
            }

            if (AudioManager.Instance != null)
            {
                // World sound, brighter with streak
                float pitch = 1f + 0.025f * Mathf.Clamp(Streak, 0, 5);
                AudioManager.Instance.PlayVariant("brick_burst_" + World.sound, 1, "brick_burst", 0.85f, 0.05f, pitch);

                if (first && Streak >= 2)
                    AudioManager.Instance.Play("streak_up", 0.5f, 0f, 1f + 0.06f * Mathf.Clamp(Streak - 2, 0, 4));

                // Streak 3: cannon on fire
                if (first && Streak == 3)
                    AudioManager.Instance.Play("streak_ignite", 0.7f, 0f);

                if (first && Streak > 0 && Streak % powerUpEvery == 0)
                    AudioManager.Instance.PlayVoice("voice_streak");
                else if (first && Random.value < 0.35f)
                    AudioManager.Instance.PlayVoiceRandom("voice_correct", 3);
            }

            // Power-up every 3 correct first shots
            if (first && Streak > 0 && Streak % powerUpEvery == 0 && level.Remaining > 0)
                SpawnPowerUp(position);

            if (level.Remaining == 0 && State != GameState.LevelComplete)
                StartCoroutine(WinLevel());
        }
        else
        {
            // Wrong: no punishment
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

    // --- Catch / miss ---

    // Called by a ball touching the cannon
    public void OnBallCaught(BallController caught)
    {
        if (caught.isExtra)
        {
            // Scatter Shot: first caught ball becomes main ball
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

        // Reload with NEXT number
        TakeNextNumber();

        EnterReady();
    }

    // Called by a ball behind the parapet
    public void OnBallLost(BallController lost)
    {
        if (lost.isExtra)
        {
            SpawnDust(lost.transform.position);
            RemoveExtra(lost);
            return;
        }

        // Ignore when not playing
        if (State != GameState.Playing)
            return;

        // Scatter Shot: other ball still flying, nothing lost yet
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
            // Same number, slower, if still on a brick
            ValidateNumbers();
            EnterReady();
        }
    }

    // Dust + stones on parapet (Blender clip "Dust")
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

    // Extra ball in the air, or null
    BallController FlyingExtra()
    {
        foreach (BallController extra in extraBalls)
            if (extra != null && extra.Launched && extra.transform.position.y >= PlayArea.KillY)
                return extra;

        return null;
    }

    // Swap main and extra ball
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

    // Flight over: stats + stars (2 misses or 2 losses in a row = -1 star)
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
                break;   // flight that solved the last brick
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

    // --- Numbers ---

    // Reload: NEXT onto ball, pick new NEXT
    void TakeNextNumber()
    {
        Dictionary<int, int> counts = ReachableCounts();
        CurrentNumber = counts.ContainsKey(NextNumber) ? NextNumber : PickNumber(CurrentNumber, counts);
        NextNumber = PickNumber(CurrentNumber, counts);
    }

    // Keep loaded + NEXT number hittable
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

    // Bricks left per result, only those hittable as first brick (SphereCast like aim line)
    Dictionary<int, int> ReachableCounts()
    {
        if (aimLine == null || cannon == null)
            return level.ResultCounts();

        // Sync physics before casting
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

        // Never without a number
        return counts.Count > 0 ? counts : level.ResultCounts();
    }

    // Pick ball number, prefer results on 2+ bricks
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
        // No repeat unless only one left
        if (pair.Key == exclude && different > 1)
            return 0f;

        return pair.Value >= 2 ? 4f : 1f;
    }

    // --- Adapting to the child ---

    // Slower rebound after a lost ball
    float SpeedFactor()
    {
        float factor = 1f - 0.1f * Mathf.Min(livesLost, 2);

        if (HasPowerUp && ActivePowerUp == PowerUpType.SlowRebound)
            factor *= 0.62f;

        return factor;
    }

    // Aim help fades: 5 of last 6 right = -1 step, 2 or fewer = back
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

    // --- Power-ups ---

    void SpawnPowerUp(Vector3 position)
    {
        if (powerUpPrefab == null)
            return;

        // Cycle the four types, random start
        if (powerUpCounter == 0)
            powerUpCounter = Random.Range(0, 4) + 4;

        PowerUpType type = (PowerUpType)(powerUpCounter++ % 4);

        GameObject go = Instantiate(powerUpPrefab, position + Vector3.back * 0.7f, Quaternion.identity);
        go.GetComponent<PowerUp>().Setup(type);

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play("powerup_drop", 0.7f);
    }

    // Called by a crate reaching the cannon
    public void CollectPowerUp(PowerUp crate)
    {
        if (State != GameState.Ready && State != GameState.Playing)
            return;

        HasPowerUp = true;
        ActivePowerUp = crate.type;
        PowerUpShots = crate.type == PowerUpType.ScatterShot || crate.type == PowerUpType.HotShot ? 2 : 3;

        // Caught mid-flight: that flight does not count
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

    // --- End of wall ---

    public float FirstShotAccuracy
    {
        get { return ShotsWithContact > 0 ? (float)FirstShotHits / ShotsWithContact : 0f; }
    }

    // Share of flights that solved a brick (stars)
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

        // Refresh open walls for "Next wall"
        CloudSync.RefreshClass();

        // Count final flight
        EndShot(ShotEnd.Cleared);

        // Stars: 3 minus penalties, min 1
        Stars = Mathf.Clamp(3 - StarPenalty, 1, 3);

        bool nextWasLocked = WorldIndex + 1 < GameSession.WorldCount && !GameSession.IsUnlocked(WorldIndex + 1);

        GameSession.SetStars(WorldIndex, LevelIndex, Stars);
        NewBest = GameSession.SubmitScore(WorldIndex, LevelIndex, Score);
        UnlockedNextWorld = nextWasLocked && GameSession.IsUnlocked(WorldIndex + 1);
        GameSession.Save();

        RecordRun(true);

        // Juice: shake + white flash
        Juice.Freeze(0.18f);
        Juice.Shake(0.7f, 0.8f);
        Juice.Flash(new Color(1f, 0.95f, 0.8f, 0.6f), 0.6f);

        // Let last burst play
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

    // Up to 3 tasks for "Which task was hard?"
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

    // --- Helpers ---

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

    // Restart = reload scene
    public void RestartGame()
    {
        Time.timeScale = 1f;

        // Wall locked by teacher: back to map
        if (!GameSession.IsWallOpen(WorldIndex, LevelIndex))
        {
            ToWorldMap();
            return;
        }

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // Next wall, or next world after wall 5
    public void NextLevel()
    {
        Time.timeScale = 1f;

        // Next playable wall (class: teacher-opened)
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
