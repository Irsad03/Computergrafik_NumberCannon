> **Note:** this page describes the original Breakout whitelabel template. Number Cannon replaced its scripts, prefabs and scene - see `NUMBER_CANNON.md` for the current project.

# Project Map — What Is What

This is the reference page: every folder, every object, every script, every setting. Keep it open while you work.

---

## 1. The big picture

The game is **one scene**. Everything in it belongs to one of three groups:

- **`Game`** — The logic and the actors — manager, level, paddle, ball, HUD.
- **`Play Area`** — The physical box the ball bounces inside — backdrop and three walls.
- **Root objects** — Presentation — camera, lights, post-processing.

The ball moves on a flat plane at **z = 0**. The camera sits at **z = -12** looking forward. The backdrop sits at **z = +2**, behind everything, and catches the shadows that give the scene depth. That is the whole "2.5D" trick.

---

## 2. Folder map

- **`Assets/_Project/Scenes/`** — `Breakout.unity` — the entire game — ✅ Yes
- **`Assets/_Project/Scripts/`** — 10 gameplay scripts, all commented — ✅ Yes
- **`Assets/_Project/Prefabs/`** — `Paddle`, `Ball`, `Brick`, `BrickBurst` — ✅ Yes
- **`Assets/_Project/Materials/`** — 12 URP materials — all colours live here — ✅ Yes
- **`Assets/_Project/Audio/`** — 4 generated sound effects — ✅ Yes
- **`Assets/_Project/Art/`** — **Empty on purpose** — put your Blender exports here — ✅ Yes
- **`Assets/_Project/Settings/`** — URP asset, post-processing profile, bouncy physics material — ⚠️ Careful
- **`Assets/_Project/Docs/`** — These documents
- **`Assets/_Project/Editor/`** — `BreakoutSetup.cs`, the project generator — ❌ No — students never edit this
- **`Packages/`** — Which Unity packages the project uses — ❌ No
- **`ProjectSettings/`** — Project-wide settings (resolution, colour space, pipeline) — ❌ No
- **`Library/`** — Unity's cache, regenerated automatically — ❌ Never
- **`Build/`** — The compiled Windows player — ❌ Output only

---

## 3. Scene hierarchy

This is exactly what you see in the Hierarchy window when you open `Breakout.unity`:

```
Breakout
├── Main Camera              Camera + AudioListener + CameraFit + CameraShake
├── Key Light                Directional light, warm, casts soft shadows
├── Fill Light               Directional light, cool blue, no shadows
├── Post FX                  Global Volume: Bloom + Vignette + Tonemapping
├── Play Area
│   ├── Backdrop             Big dark slab at z = +2, receives shadows
│   ├── Wall Left            Box collider at x = -8.25
│   ├── Wall Right           Box collider at x = +8.25
│   └── Wall Top             Box collider at y = +4.75
└── Game
    ├── Game Manager         GameManager + AudioManager + AudioSource
    ├── Level                LevelBuilder → spawns bricks into "Bricks"
    │   └── Bricks           Empty container, filled at runtime
    ├── Paddle               PaddleController + Rigidbody + BoxCollider
    │   └── Visual           The visible mesh (replace this)
    ├── Ball                 BallController + Rigidbody + SphereCollider + TrailRenderer
    │   └── Visual           The visible mesh (replace this)
    └── HUD                  Canvas + CanvasScaler + HUD script
        ├── Score            UI Text, top left
        ├── Lives            UI Text, top right
        ├── Title            UI Text, top centre ("BREAKOUT")
        └── Status           UI Text, bottom centre ("CLICK TO LAUNCH" …)
```

There is **no bottom wall**. That is deliberate: the ball has to be able to fall out, which is how you lose a life.

---

## 4. Object by object

### Main Camera
- Ships **orthographic** — no perspective, so a brick is the same size whether it is near or far. That is the classic Breakout look.
- Untick **Orthographic** on the Camera component for a perspective, 3D look. `CameraFit` re-frames automatically.
- `CameraFit` keeps the whole play field visible at any window size, any camera position, and any camera rotation.
- `CameraShake` provides the wiggle used on brick break and life lost.

### Key Light / Fill Light
- **Key Light** — warm directional light at 45°, casts soft shadows onto the backdrop. This is what gives bricks their 3D look.
- **Fill Light** — cool blue directional light, no shadows. It stops the shadowed sides from going pure black.
- To change the mood: select a light and change *Color* and *Intensity*. Lower the Key Light intensity for a darker, moodier game.

### Post FX
- A global **Volume** with a profile at `Settings/PostFX_Profile.asset`.
- **Bloom** makes emissive things glow (the ball, the trail, bright bricks).
- **Vignette** darkens the screen edges.
- **Tonemapping (ACES)** gives the colours a filmic, less "raw" look.
- Bloom only works on materials with **Emission** above 1.0.

### Play Area
- **Backdrop** — a thin cube at z = +2, no collider. It receives the shadows cast by bricks, paddle and ball. Without it the scene would look flat.
- **Wall Left / Right / Top** — thin boxes with box colliders and the bouncy physics material. They are the physical limits of the field.
- Field size is defined in `Scripts/PlayArea.cs` (16 × 9 units). The walls were placed to match. If you change the size there, move the walls to match.

### Game Manager
Three components on one object:
- **GameManager** — score, lives, game state, launch/restart input.
- **AudioManager** — plays the four sound effects through one AudioSource.
- **AudioSource** — 2D, so sounds are equally loud everywhere.

### Level
- **LevelBuilder** reads the text grid and instantiates a `Brick` prefab for every `X` or digit.
- **Bricks** is an empty container that holds the spawned bricks, so the Hierarchy stays tidy at runtime.

### Paddle
- **BoxCollider** 2.2 × 0.45 × 0.6, bouncy physics material.
- **Rigidbody** — kinematic, so the script moves it; gravity off; Z and rotation frozen.
- **PaddleController** — follows the mouse / finger / arrow keys, and decides the ball's bounce angle from where it was hit.
- **`Visual`** — the cube you replace with your own model.

### Ball
- **SphereCollider** radius 0.18, bouncy physics material.
- **Rigidbody** — gravity off, Z and rotation frozen, continuous collision detection (so it cannot tunnel through walls).
- **BallController** — launch, constant speed, fall-out detection.
- **TrailRenderer** — the fading indigo streak behind the ball.
- **`Visual`** — the sphere you replace.

### HUD
- **Canvas** in Screen Space Overlay, scaled to a 1920 × 1080 reference so it looks the same on any screen.
- **HUD** script reads the GameManager every frame and updates the four texts.
- `Score` (top left), `Lives` (top right), `Title` (top centre), `Status` (bottom centre).

---

## 5. Prefabs

Open any prefab by double-clicking it in `Assets/_Project/Prefabs`. You enter **Prefab Mode** — a separate editing view. Changes there apply to every copy in the scene.

- **`Paddle`** — root: BoxCollider + Rigidbody + PaddleController → child `Visual` — Size is fixed by the collider, not the mesh.
- **`Ball`** — root: SphereCollider + Rigidbody + BallController + TrailRenderer → child `Visual` — Trail is on the root, so it follows automatically.
- **`Brick_1` … `Brick_5`** — root: BoxCollider + Brick → child `Visual` — Five brick types, one material each. Each is an entry in the LevelBuilder list.
- **`BrickBurst`** — ParticleSystem only — Spawned by `Brick` on break, destroyed after 2 s.

**The `Visual` rule:** the scripts look up the child by the exact name `Visual` (`Brick` uses it to tint its particle burst). If you rename it, the burst loses its colour. If you delete it, the object becomes invisible.

---

## 6. Scripts at a glance

All scripts live in `Assets/_Project/Scripts/`. Each one starts with a summary comment.

- **`PlayArea.cs`** — nothing (static class) — Stores the size of the play field. One source of truth.
- **`InputCompat.cs`** — nothing (static class) — Wraps mouse / keyboard / touch input, so every other script just asks simple questions.
- **`CameraFit.cs`** — Main Camera — Fits the whole field on screen at any window size.
- **`CameraShake.cs`** — Main Camera — Short wiggle effect.
- **`GameManager.cs`** — Game Manager — Score, lives, state machine, launch/restart input.
- **`PaddleController.cs`** — Paddle — Input → paddle position → bounce angle.
- **`BallController.cs`** — Ball — Launch, constant speed, fall-out detection.
- **`Brick.cs`** — Brick — Hit points, score, particles, break animation.
- **`BrickType.cs`** — nothing (serializable class) — One entry in the brick list: prefab + hit points + points.
- **`LevelBuilder.cs`** — Level — Text grid + brick list → bricks.
- **`HUD.cs`** — HUD — Reads the game state, updates the text.
- **`AudioManager.cs`** — Game Manager — Plays the sound effects.
- **`BreakoutSetup.cs`** — editor only — Regenerates the whole project. **Do not edit.**

### How they connect

```
Ball falls out ──▶ GameManager.LoseLife() ──▶ lives-- ──▶ ball.ResetToPaddle()

Ball hits paddle ──▶ PaddleController measures WHERE ──▶ ball.BounceFromPaddle(offset)

Ball hits brick ──▶ Brick.TakeHit() ──▶ score ──▶ LevelBuilder.NotifyBrickDestroyed()
                                                  └─▶ no bricks left? GameManager.WinLevel()

HUD ──▶ reads GameManager.Instance every frame ──▶ score / lives / status text
```

Two shortcuts make this easy to extend:

- `GameManager.Instance` — the one GameManager in the scene, reachable from any script.
- `LevelBuilder.RemainingBricks` — a static counter, so a brick can report its own death.

---

## 7. Inspector field reference

### GameManager (on `Game/Game Manager`)
- **`Starting Lives`** — 3 — Balls you may lose before game over.
- **`Ball`** — the Ball in the scene — Reference used to reset and launch the ball.

### PaddleController (on `Paddle`)
- **`Follow Speed`** — 20 — How quickly the paddle catches up to the pointer. Higher = snappier.
- **`Keyboard Speed`** — 16 — Units per second when using arrow keys / A-D.

### BallController (on `Ball`)
- **`Speed`** — 8 — Constant speed, units per second.
- **`Min Vertical Share`** — 0.3 — Stops the ball from bouncing forever sideways.
- **`Max Bounce Angle`** — 60 — Steepest angle off the paddle edge, in degrees.

### Brick (on `Brick` prefab)
- **`Hit Points`** — 1 — Hits before it breaks. Set per brick by the level grid.
- **`Points`** — 10 — Score awarded. Set per brick by the level grid (hits × 10).
- **`Burst Prefab`** — `BrickBurst` — Spawned at the brick's position when it breaks.
- **`Shake Strength`** — 0.045 — Camera shake on break.

### LevelBuilder (on `Game/Level`)
- **`Brick Types`** — 5 entries — One entry per kind of brick: prefab, label, hit points, points.
- **`Brick Parent`** — `Bricks` — Container for the spawned bricks.
- **`Rows`** — 5 strings — The level itself. `1`–`9` pick a brick type, `X` = type 1, `.` = gap. See `CUSTOMIZE.md` §7.
- **`Gap X` / `Gap Y`** — 0.1 / 0.1 — Space between bricks, in units.
- **`Top Y`** — 3.1 — Height of the first row.

### HUD (on `Game/HUD`)
- **`Score Text`, `Lives Text`, `Status Text`** — The UI Text objects it updates.
- **`Ready Color`, `Game Over Color`, `Victory Color`** — Colour of the status message per state.

### AudioManager (on `Game/Game Manager`)
- **`Paddle Hit`, `Brick Break`, `Wall Hit`, `Life Lost`** — The four AudioClips. Drag your own files here.

### CameraFit (on `Main Camera`)
- **`Margin`** — 0.7 — Empty space kept around the play field.
- **`Min Field Of View`** — 20 — Perspective only: the flattest view allowed.
- **`Max Field Of View`** — 100 — Perspective only: the widest view allowed. Raise it if the camera is very close.

---

## 8. Materials and settings

### Materials (`Assets/_Project/Materials/`)
- **`M_Backdrop`** — the back wall — `#0B0E17` near-black navy
- **`M_Wall`** — the three walls — `#1A2033` dark slate
- **`M_Paddle`** — paddle — `#6366F1` indigo
- **`M_Ball`** — ball — `#F8FAFF` white, slight emission
- **`M_Brick_1` … `M_Brick_5`** — brick rows — indigo → violet → cyan ramp
- **`M_Trail`** — ball trail — transparent indigo
- **`M_Burst`** — particle burst — transparent white

All are **URP/Lit** materials except `M_Trail` and `M_Burst`, which use the URP particle shader.

### Settings (`Assets/_Project/Settings/`)
- **`URP_Asset.asset`** — Render pipeline: HDR, MSAA 4×, shadow distance 30.
- **`URP_Renderer.asset`** — The renderer used by the pipeline asset.
- **`PostFX_Profile.asset`** — Bloom intensity, vignette, tonemapping.
- **`PM_Bouncy.asset`** — Physics material: bounciness 1, friction 0. Used by ball, paddle, walls.

---

## 9. What not to touch

- **`Assets/_Project/Editor/BreakoutSetup.cs`** — It regenerates the project. Editing it can break the rebuild menu.
- **`ProjectSettings/`** — Changing the render pipeline or input handler will break the game.
- **`Packages/manifest.json`** — Removing URP turns every material pink.
- **`Library/`** — Unity's cache. Deleting it only costs you a long reimport.
- **The root objects `Paddle` and `Ball`** — Deleting or renaming them breaks every reference in the scene.
- **The `Visual` child name** — The level builder and the brick colouring depend on it.

---

## 10. Where to go next

- **Get around Unity** → `UNITY_BASICS.md`
- **Bring in your models** → `BLENDER_TO_UNITY.md`
- **Change the look** → `CUSTOMIZE.md`
- **Add mechanics** → `GAMEPLAY_IDEAS.md`
- **Understand the code** → `CODE_TOUR.md`
- **Something is broken** → `TROUBLESHOOTING.md`
