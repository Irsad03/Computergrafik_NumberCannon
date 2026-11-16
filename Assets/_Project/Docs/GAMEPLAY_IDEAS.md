> **Note:** this page describes the original Breakout whitelabel template. Number Cannon replaced its scripts, prefabs and scene - see `NUMBER_CANNON.md` for the current project.

# What You Can Build

The whitelabel is a working game, not a finished one. This page is a menu of things you can add, ordered by how much work they need. Pick a **small set** and do them well.

---

## 1. How to choose

A group project fails in one of two ways: **too ambitious** (nothing works at the end) or **too shallow** (a reskin and nothing else).

A good target: **one visual identity + two gameplay mechanics + polish**.

- **Identity** — Art, colour, sound, UI, the theme of your game — Materials, `Visual` children, audio, HUD
- **Mechanics** — New rules that change how you play — New scripts, hooks in `Brick` / `GameManager`
- **Polish** — Feedback: shake, particles, sound, animation, timing — `CameraShake`, `Brick`, particles, Animator

---

## 2. Tier 0 — no code at all

Everything here is done through the Inspector or a material.

- **Recolour bricks, paddle, ball, background** — `Assets/_Project/Materials/`
- **Redesign the level layout** — `Game/Level` → `Rows`
- **Add hit-point bricks** — Put `2`–`9` in the level grid
- **Change ball speed, paddle responsiveness, bounce angle** — `Ball` / `Paddle` components
- **Change how many lives you get** — `Game/Game Manager` → `Starting Lives`
- **Replace the sounds** — `Game/Game Manager` → `AudioManager` slots
- **Swap in Blender models** — `Prefabs/*` → `Visual` child
- **Replace the brick burst effect** — `Brick` prefab → `Burst Prefab`
- **Change the HUD text, font, colour, position** — `Game/HUD` children
- **Adjust bloom / vignette** — `Settings/PostFX_Profile.asset`
- **Make the camera shake harder** — `Brick` prefab → `Shake Strength`

This alone can carry a good chunk of your grade if the art is genuinely yours and coherent.

---

## 3. Tier 1 — small scripts (a few lines each)

### 3.1 A power-up that drops from bricks

**New script** `PowerUp.cs`:

```csharp
using UnityEngine;

public class PowerUp : MonoBehaviour
{
    public float extraSpeed = 2f;   // how much faster the ball gets

    void OnTriggerEnter(Collider other)
    {
        BallController ball = other.GetComponent<BallController>();
        if (ball == null) return;

        ball.speed += extraSpeed;
        Destroy(gameObject);
    }
}
```

**Setup:**
1. Make a prefab with a `SphereCollider` and tick **Is Trigger**.
2. Add `PowerUp` and give it a visible mesh.
3. In `Brick.cs`, inside `Break()`, add:

```csharp
if (Random.value < 0.2f)   // 20% chance
    Instantiate(powerUpPrefab, transform.position, Quaternion.identity);
```

4. Add `public GameObject powerUpPrefab;` to `Brick` and assign it on the prefab.

**Watch out:** triggers need a Rigidbody in the collision — the ball has one, so this works.

---

### 3.2 Bricks that move

**New script** `BrickMover.cs`, added to the Brick prefab:

```csharp
using UnityEngine;

public class BrickMover : MonoBehaviour
{
    public float amplitude = 0.4f;   // how far it swings
    public float speed = 1.5f;       // how fast

    float baseY;
    float phase;

    void Start()
    {
        baseY = transform.position.y;
        phase = Random.value * Mathf.PI * 2f;   // so they do not move in sync
    }

    void Update()
    {
        transform.position = new Vector3(
            transform.position.x,
            baseY + Mathf.Sin(Time.time * speed + phase) * amplitude,
            transform.position.z);
    }
}
```

Because it is on the prefab, **every** brick moves. To make only some move, create a second brick prefab and spawn it from a different character in the level grid (see §4.3).

---

### 3.3 A score multiplier

In `Brick.Break()`, replace `GameManager.Instance.AddScore(points);` with:

```csharp
int multiplier = Mathf.Clamp(LevelBuilder.RemainingBricks / 10, 1, 5);
GameManager.Instance.AddScore(points * multiplier);
```

Fewer bricks left = more points per brick. Simple, and it changes how people play.

---

### 3.4 A timer / time limit

Add to `GameManager`:

```csharp
public float timeLimit = 120f;
float timeLeft;

void Start()
{
    timeLeft = timeLimit;
}

void Update()
{
    if (State == GameState.Playing)
    {
        timeLeft -= Time.deltaTime;
        if (timeLeft <= 0f) State = GameState.GameOver;
    }
}
```

Expose `timeLeft` for the HUD and add a `timeText` to `HUD.cs` the same way score is handled.

---

### 3.5 Paddle size change power-up

The paddle's collider is on the root, so scaling it is one line:

```csharp
// Make the paddle wider for 10 seconds.
PaddleController paddle = FindFirstObjectByType<PaddleController>();
Vector3 s = paddle.transform.localScale;
paddle.transform.localScale = new Vector3(s.x * 1.4f, s.y, s.z);
```

Note: `PaddleController` measures its width in `Awake`, so after scaling you must also update its `halfWidth` — or simply re-measure it in the power-up script. A cleaner approach is to change the collider's `size` and let the visual follow.

---

## 4. Tier 2 — bigger systems

### 4.1 Multiple balls

`BallController` is self-contained, so a second ball is just another instantiation of the Ball prefab. Two things need care:

1. **The clone starts kinematic** (waiting on the paddle). Give it a velocity immediately after instantiating:
   ```csharp
   GameObject clone = Instantiate(ballPrefab, transform.position, Quaternion.identity);
   BallController extra = clone.GetComponent<BallController>();
   extra.Launch();   // sends it off at a random angle
   ```
2. **Lives.** `GameManager.ball` points at one ball. With several, you only lose a life when the **last** one falls out. That means tracking a list of balls in `GameManager` instead of a single reference.

This is the classic "multi-ball" power-up and a very visible mechanic.

### 4.2 A boss brick

- Create a brick prefab with `hitPoints = 30` and a much bigger collider.
- Give it its own script that changes colour or cracks as health drops (swap materials at thresholds).
- Spawn it separately from the grid — e.g. in `LevelBuilder.Build()`, after the loop.

### 4.3 Special bricks from the level grid

The grid picks a brick **type** by number: `1`–`9` index the Brick Types list, so a new kind of brick is just a new prefab added to that list. For behaviour rather than looks — a brick that moves, or drops a power-up — add a script to that type's prefab, or extend the character check in `LevelBuilder.Build()` with a letter:

```csharp
if (cell == 'M')   // moving brick
{
    brick.AddComponent<BrickMover>();
}
else if (cell == 'P')   // spawns a power-up when broken
{
    brick.GetComponent<Brick>().powerUpPrefab = powerUpPrefab;
}
```

Now the level design itself becomes a gameplay tool.

### 4.4 A maths question between levels

This is the natural fit for a maths-learning game.

1. `GameManager.WinLevel()` is the hook. Instead of switching straight to `Victory`, set a new state `Question`.
2. Show a UI panel with a question and three buttons.
3. On the correct answer, call `WinLevel()` for real (or load the next level).

You need a Canvas panel with buttons — that requires adding an `EventSystem` object to the scene (GameObject → UI → Event System). Without it, buttons do not receive clicks.

### 4.5 Multiple levels

The simplest version: put several `string[]` grids in a `LevelBuilder` and advance an index each time the level is cleared. Restart the scene with `SceneManager.LoadScene` after storing the index in a `static` variable (it survives scene reloads).

A cleaner version: store each level as a separate ScriptableObject asset.

---

## 5. Polish checklist — the "juice"

These are small and make an enormous difference. Most are already half-done in the project.

- **Camera shake** — `CameraShake`, triggered by `Brick` — Raise `Shake Strength`; add a stronger shake on life lost
- **Particle burst** — `BrickBurst` prefab — Replace with your own effect, or a Blender explosion mesh
- **Sound** — `AudioManager`, four clips — Add a pitch variation per hit (`source.pitch = Random.Range(0.9f, 1.1f)`)
- **Trail** — `TrailRenderer` on the Ball — Change width, colour, lifetime
- **Squash & stretch** — `Brick.PopAndDestroy` — Add a paddle squash animation when it hits the ball
- **Hit flash** — `Brick.Flash` — Add a bright emission flash on the brick material
- **Timing** — — — Small delays (0.05–0.15 s) before an object disappears feel much better than instant
- **UI feedback** — `HUD` — Make the score number pulse when it changes
- **Screen edge** — `Vignette` — Increase intensity for tension

**Rule of thumb:** every action the player takes should produce *at least two* of: sound, movement, light, particle, number change.

---

## 6. Ideas that fit a maths-learning game

The course brief is a Breakout-style **mathematics-learning** game. Mechanics that carry maths naturally:

- **Bricks labelled with numbers; you must hit them in ascending order** — Ordering, sequences
- **A brick only breaks if the ball hits it the correct number of times** — Counting, factors
- **A question appears when a brick breaks; correct answer = bonus points** — Arithmetic, fractions
- **The paddle widens/shrinks by a fraction after each hit** — Fractions
- **Angles: the paddle bounce angle is shown on screen** — Geometry, angles
- **A "target sum" bar: destroyed brick values must add up to the target** — Addition, strategy
- **Speed increases per level; time-per-brick is displayed** — Rates, averages

The cleanest hook is always `GameManager` or `Brick.Break()` — one place, easy to explain in your presentation.

---

## 7. Scope guidance

For a group of 3–4 students over a few weeks:

- **2–3 mechanics, fully working** — 8 mechanics, half-broken
- **One coherent art style across paddle, ball, bricks** — A mix of unrelated models
- **Polish the existing effects** — Rebuild the whole game from scratch
- **Test with someone who has never played it** — Assume it is obvious how to play
- **Keep the Console clean** — Ignore red errors

### Definition of done
- The game starts, plays, can be won and can be lost.
- All art is your own (Blender), consistently styled.
- At least one mechanic that is not in the whitelabel.
- Sound on every important event.
- No red errors in the Console.
- A Windows build that runs on another machine.
- You can explain which script does what — see `CODE_TOUR.md`.
