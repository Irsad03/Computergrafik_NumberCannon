> **Note:** this page describes the original Breakout whitelabel template. Number Cannon replaced its scripts, prefabs and scene - see `NUMBER_CANNON.md` for the current project.

# Code Tour

Eleven small scripts. None of them is clever — they are written to be read.

---

## 1. How to read a script

Open any script by double-clicking it in the Project window. It opens in your code editor (Visual Studio or Rider).

Every script in this project follows the same shape:

```csharp
using UnityEngine;                      // which Unity features it needs

/// <summary>
/// Plain-English explanation of what this script does.
/// </summary>

public class SomethingController : MonoBehaviour   // the name MUST match the file name
{
    [Header("Feel")]                    // draws a heading in the Inspector
    public float speed = 8f;            // "public" = visible and editable in the Inspector

    Rigidbody rb;                       // "private" = internal, not shown in the Inspector

    void Awake()  { /* runs once, before the game starts */ }
    void Start()  { /* runs once, on the first frame */ }
    void Update() { /* runs every frame — input, timers, visuals */ }
    void FixedUpdate() { /* runs 50× per second — physics */ }
}
```

**The rule that trips everyone up:** the class name must be identical to the file name. `BallController.cs` must contain `public class BallController`. Rename one without the other and Unity refuses to compile.

---

## 2. The scripts

- **`PlayArea.cs`** — — (static class) — Stores the size of the play field. One source of truth.
- **`InputCompat.cs`** — — (static class) — Wraps mouse / keyboard / touch input so the rest of the game stays readable.
- **`CameraFit.cs`** — Main Camera — Fits the whole field on screen at any window size.
- **`CameraShake.cs`** — Main Camera — Short wiggle effect.
- **`GameManager.cs`** — Game Manager — Score, lives, state machine, launch/restart input.
- **`PaddleController.cs`** — Paddle — Input → paddle position → bounce angle.
- **`BallController.cs`** — Ball — Launch, constant speed, fall-out detection.
- **`Brick.cs`** — Brick — Hit points, score, particles, break animation.
- **`BrickType.cs`** — — (serializable class) — One entry in the brick list: prefab + hit points + points.
- **`LevelBuilder.cs`** — Level — Text grid + brick list → bricks.
- **`HUD.cs`** — HUD — Reads the game state, updates the text.
- **`AudioManager.cs`** — Game Manager — Plays the sound effects.
- **`BreakoutSetup.cs`** — editor only — Regenerates the whole project. **Do not edit.**

---

## 3. How the pieces talk to each other

```
Ball falls out ──▶ GameManager.LoseLife() ──▶ lives-- ──▶ ball.ResetToPaddle()

Ball hits paddle ──▶ PaddleController measures WHERE ──▶ ball.BounceFromPaddle(offset)

Ball hits brick ──▶ Brick.TakeHit() ──▶ score ──▶ LevelBuilder.NotifyBrickDestroyed()
                                                  └─▶ no bricks left? GameManager.WinLevel()

HUD ──▶ reads GameManager.Instance every frame ──▶ score / lives / status text
```

Two shortcuts make this easy to extend:

- **`GameManager.Instance`** — a `static` field belongs to the class, not to one object, so any script can call `GameManager.Instance.AddScore(10)` without being wired up in the Inspector.
- **`LevelBuilder.RemainingBricks`** — a static counter. A brick can report its own death without knowing anything about the level object.

---

## 4. The state machine

`GameState` has four values, and everything else follows from them:

- **`Ready`** — Ball sits on the paddle. Click / tap / Space launches it.
- **`Playing`** — Ball flies. Bricks can break, lives can be lost.
- **`GameOver`** — Lives hit 0. Click or R restarts the scene.
- **`Victory`** — All bricks gone. Click or R restarts.

If you add a mechanic, ask: *in which states should this be allowed?* Then guard it:

```csharp
if (GameManager.Instance.State != GameState.Playing) return;
```

---

## 5. Where to hook your own gameplay

- **Spawn something when a brick breaks** — `Brick.Break()`
- **Award bonus points / combos** — `Brick.Break()`
- **Change what happens after a life is lost** — `GameManager.LoseLife()`
- **Change what happens when the level is cleared** — `GameManager.WinLevel()`
- **Add a new HUD number** — `HUD.Update()`
- **Change how the ball bounces off the paddle** — `BallController.BounceFromPaddle()`
- **Add a new brick type** — `LevelBuilder.Build()` + a new script
- **React to a paddle hit** — `PaddleController.OnCollisionEnter()`
- **React to a wall hit** — `BallController.OnCollisionEnter()`

Full recipes for power-ups, moving bricks, multi-ball and maths questions are in **`GAMEPLAY_IDEAS.md`**.

---

## 6. Adding your own script — step by step

Example: a script that makes the paddle glow when the ball is close.

1. In the Project window, right-click `Assets/_Project/Scripts` → **Create → C# Script**.
2. Name it `PaddleGlow`. The file becomes `PaddleGlow.cs`.
3. Open it and replace the contents:

```csharp
using UnityEngine;

public class PaddleGlow : MonoBehaviour
{
    public Transform ball;
    public float distance = 1.5f;
    public Color glowColor = Color.cyan;

    Renderer visual;

    void Start()
    {
        visual = transform.Find("Visual").GetComponent<Renderer>();
    }

    void Update()
    {
        if (ball == null || visual == null) return;

        bool close = Vector3.Distance(ball.position, transform.position) < distance;
        visual.material.SetColor("_EmissionColor", close ? glowColor : Color.black);
    }
}
```

4. Select `Game/Paddle` in the Hierarchy → **Add Component** → `Paddle Glow`.
5. Drag `Game/Ball` into the `Ball` slot.
6. Press Play.

Note: `visual.material` creates a copy of the material at runtime. That is fine for a single object, but if you use it on bricks (many copies) use `sharedMaterial` instead, or you will create dozens of material instances.

---

## 7. Editing safely

- **Keep the file name and the class name identical** — Unity cannot attach a script whose class does not match its file
- **Do not rename or move scripts that are already attached** — Every reference in the scene breaks
- **Save in the code editor, then wait for Unity to recompile** — The status spinner at the bottom right means it is compiling
- **Read the **first** red Console error** — Later errors are usually consequences of the first
- **Test after every small change** — A big change with no test is very hard to debug

### What a compile error looks like

```
Assets/_Project/Scripts/BallController.cs(42,17): error CS1002: ; expected
```

Read it as: **file**, **line 42**, **column 17**, **what is wrong**. Double-click the error in the Console — it jumps to the line.

### Debugging with `Debug.Log`

```csharp
Debug.Log("Ball speed is " + speed);
Debug.LogWarning("No brick prefab assigned!");
Debug.LogError("GameManager.Instance is null");
```

Messages appear in the Console while playing. This is the fastest way to find out whether a piece of code actually runs.

---

## 8. Reading order

If you want to understand the whole game, read in this order:

1. `PlayArea.cs` — the rules of the world (30 seconds).
2. `GameManager.cs` — the state machine (2 minutes).
3. `BallController.cs` — movement and speed (3 minutes).
4. `PaddleController.cs` — input and bounce angle (3 minutes).
5. `Brick.cs` + `LevelBuilder.cs` — the level (3 minutes).
6. `HUD.cs` + `AudioManager.cs` — presentation (2 minutes).

---

## 9. Things that will break the game

- **Delete or rename the `Visual` child** — `LevelBuilder` colours bricks by finding a child named `Visual`
- **Move the collider onto the `Visual` child** — The root's `Rigidbody` needs the collider on the same object
- **Animate the root of the paddle or ball** — You fight the physics engine; animate the `Visual` child
- **Change `Time.fixedDeltaTime`** — The ball's speed enforcement assumes the default 0.02 s step
- **Set the ball's Rigidbody to *Is Kinematic* permanently** — The script sets it while waiting and clears it on launch
- **Turn on `Use Gravity` for the ball** — It falls out immediately
- **Use `visual.material` on every brick** — Creates one material copy per brick; use `sharedMaterial`
- **Change `PlayArea` constants without moving the walls** — The ball bounces off walls that no longer match the field

---

## 10. See also

- What each object is → `PROJECT_MAP.md`
- Mechanics to add → `GAMEPLAY_IDEAS.md`
- Models and animation → `BLENDER_TO_UNITY.md`
- Errors → `TROUBLESHOOTING.md`
