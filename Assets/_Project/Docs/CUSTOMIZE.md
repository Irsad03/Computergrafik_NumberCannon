> **Note:** this page describes the original Breakout whitelabel template. Number Cannon replaced its scripts, prefabs and scene - see `NUMBER_CANNON.md` for the current project.

# Customizing the Look and Feel

This is the **reskin** guide: colours, UI, sound, effects, levels and game feel.

Bringing in Blender models and animations is covered in detail in **`BLENDER_TO_UNITY.md`**. This document assumes your art is already in the project.

---

## 1. Where each thing lives

- **Colours of bricks, paddle, ball, background** — `Assets/_Project/Materials/`
- **Glow / bloom strength** — `Assets/_Project/Settings/PostFX_Profile.asset`
- **Lighting mood** — `Key Light` and `Fill Light` in the Hierarchy
- **On-screen text** — `Game/HUD` in the Hierarchy
- **Sounds** — `Game/Game Manager` → AudioManager
- **Brick break effect** — `Prefabs/Brick` → Burst Prefab slot
- **Ball trail** — `Prefabs/Ball` → TrailRenderer
- **Level layout** — `Game/Level` → LevelBuilder → Rows
- **Ball speed, paddle feel** — `Game/Ball`, `Game/Paddle`
- **Camera framing** — `Main Camera` → CameraFit → Margin

---

## 2. Colours

Every colour in the game is a **material** in `Assets/_Project/Materials/`.

- **`M_Backdrop`** — the back wall — `#0B0E17` near-black navy
- **`M_Wall`** — the three walls — `#1A2033` dark slate
- **`M_Paddle`** — paddle — `#6366F1` indigo
- **`M_Ball`** — ball — `#F8FAFF` white
- **`M_Brick_1` … `M_Brick_5`** — brick rows, top to bottom — indigo → violet → cyan
- **`M_Trail`** — ball trail — transparent indigo
- **`M_Burst`** — particle burst — transparent white

### How to change one
1. Click the material in the Project window.
2. In the Inspector, set **Base Color**.
3. Press Play.

### How to make it look designed, not random
- Pick **three** colours: a dark background, one main colour, one accent. Everything else is a shade of those.
- Keep the background the darkest thing on screen. Bricks should be the brightest.
- The paddle and the ball should be readable at a glance — do not make them the same colour as the bricks.
- Change all five brick materials as a **ramp**, not five random colours. A gradient reads as intentional.

### Emission
Any material with **Emission** above 1.0 glows, because the scene has bloom.

1. Tick **Emission** on the material.
2. Set **Emission Color** to a bright version of the base colour.
3. Raise the colour's intensity (click the swatch, push the value above 1).

Use emission sparingly: the ball, the trail, and one accent row of bricks. Everything glowing looks like soup.

---

## 3. Lighting mood

Select `Key Light` and `Fill Light` in the Hierarchy.

- Key Light **Intensity** — Lower = darker, moodier; higher = flatter, brighter
- Key Light **Color** — Warm (`#FFF4E6`) = friendly; cool blue = sci-fi; red = danger
- Fill Light **Intensity** — Fills the shadows. Too high kills the 3D look
- Key Light **Rotation** — Moves the shadows on the backdrop

The shadows on the backdrop are what make this look 3D. If you rotate the Key Light, check that shadows still land on the backdrop (z = +2) and not off the edge.

To change ambient light: **Window → Rendering → Lighting** → *Environment* → *Ambient Color*. Keep it dark; the scene is designed around a dark ambient.

---

## 4. HUD and UI

The HUD is a Canvas in `Game/HUD` with four text objects: `Score`, `Lives`, `Title`, `Status`.

- **Text content** — Select the text object, edit the `Text` field
- **Font size** — `Text` component → *Font Size*
- **Colour** — `Text` component → *Color*
- **Position** — Drag it in the Game view, or edit the RectTransform
- **Font** — Import a `.ttf` into the project, drag it into the `Text` → *Font* slot
- **Which text the script updates** — `Game/HUD` → `HUD` component → the three slots

The Canvas uses a **1920 × 1080 reference** and scales with the screen, so it stays consistent at any window size.

### Status message colours
`HUD` has three colour fields — `Ready Color`, `Game Over Color`, `Victory Color` — used for the bottom message depending on the game state.

### Adding a new HUD element
1. Right-click `Game/HUD` → **UI → Text - Legacy**.
2. Position it, style it.
3. To make it show live data, add a field to `HUD.cs`:
   ```csharp
   public Text timeText;
   ```
   and set it in `Update()`.

If you want buttons, you must also add an **Event System** object (GameObject → UI → Event System), otherwise clicks are ignored.

---

## 5. Sound

1. Put `.wav` / `.mp3` files into `Assets/_Project/Audio/`.
2. Select `Game/Game Manager`.
3. Drag the clips into the **AudioManager** slots: `Paddle Hit`, `Brick Break`, `Wall Hit`, `Life Lost`.

The four clips shipped with the project were generated procedurally — replace them.

### Making sounds feel less repetitive
In `AudioManager.Play()`, add a small random pitch:
```csharp
source.pitch = Random.Range(0.92f, 1.08f);
```
Every hit sounds slightly different, which stops it feeling mechanical.

---

## 6. Effects

### Brick break effect
`Brick` has a **Burst Prefab** slot. Whatever prefab is there is spawned at the brick's position when it breaks, and the particle colour is tinted to the brick's colour.

- Use the included `Prefabs/BrickBurst`, or make your own.
- It can be a Particle System, a small animated mesh, a Blender explosion — anything.
- It is destroyed after 2 seconds (`Destroy(burst, 2f)` in `Brick.cs`). Raise that number if your effect is longer.

### Ball trail
Select `Prefabs/Ball`, then the **Trail Renderer**:
- **`Time`** — How long the trail survives (0.28 s)
- **`Start Width` / `End Width`** — Thickness at the ball and at the tail
- **`Color Gradient`** — The fade from bright to transparent

Turn it off entirely by unticking the component if you want a cleaner look.

### Camera shake
`Brick` → `Shake Strength` (default 0.045). `GameManager` uses a stronger shake when a life is lost. Lower values feel more premium; high values feel arcade-y.

---

## 7. Levels

Select `Game/Level`. The `LevelBuilder` component has two parts.

**Brick Types** — a list of every kind of brick that can appear. Each entry is one **prefab** plus its rules. The whitelabel ships with five entries (`Brick_1` … `Brick_5`), each with its own material.

**Rows** — a text grid that says which type goes where:

```
1111111111
2222..2222
3333333333
44.4444.44
5555555555
```

- **`1` … `9`** — brick type 1 … 9, in the order of the Brick Types list
- **`X`** — shortcut for type 1
- **`.` or space** — empty gap

- One string = one row, read from top to bottom.
- Rows are centred automatically; rows can have different lengths.
- Hit points and points come from the **brick type**, not from the grid.

### Adding your own brick model

1. Duplicate one of the `Brick_N` prefabs (`Ctrl+D`).
2. Open it and replace the `Visual` child with your Blender model — see `BLENDER_TO_UNITY.md`.
3. Drag the new prefab into the **Brick Types** list on `Game/Level`.
4. Set its `Label`, `Hit Points` and `Points`.
5. Paint it into the grid with its number.

Because every type is a separate prefab, a level can mix a crate, a crystal, a book and a cake in the same wall.

### Level design tips
- Start with a symmetric shape — it reads as deliberate.
- Put the high-hit-point bricks near the middle or bottom, not the top.
- Leave gaps early; a solid wall of bricks is boring to break.
- 4–6 rows is a good size. More than 8 makes a level drag.

---

## 8. Tuning the game feel

- **Ball speed** — `Game/Ball` → Speed — 8 — 6 = calm, 10 = tense, 12+ = chaotic
- **Paddle responsiveness** — `Game/Paddle` → Follow Speed — 20 — Lower = floaty, higher = snappy
- **Keyboard speed** — `Game/Paddle` → Keyboard Speed — 16 — Only affects arrow keys / A-D
- **Max bounce angle** — `Game/Ball` → Max Bounce Angle — 60° — Higher = more control from paddle edges
- **Minimum vertical share** — `Game/Ball` → Min Vertical Share — 0.3 — Higher = less horizontal stalling
- **Lives** — `Game/Game Manager` → Starting Lives — 3
- **Brick shake** — `Brick` prefab → Shake Strength — 0.045
- **Camera margin** — `Main Camera` → CameraFit → Margin — 0.7 — Space around the field

**Ball speed above ~14** starts to risk tunnelling through thin colliders even with continuous collision detection. Test before shipping.

---

## 9. Camera: orthographic or perspective

The camera can look two ways. Switch any time by ticking **Orthographic** on the `Main Camera` component — `CameraFit` adapts automatically.

- **Orthographic (default)** — flat, no perspective; a brick is the same size near or far — classic arcade Breakout, predictable aiming
- **Perspective** — closer objects look bigger; real 3D depth — showing off your models, a dramatic look

### Making the 3D look stronger

In perspective mode, move the camera **closer** to the play field:

- `Main Camera` → Transform → **Z** from `-12` to `-9` or `-8`.

`CameraFit` widens the field of view to keep the whole field visible, so nothing is cut off — the closer the camera, the more dramatic the perspective. Move it further away (Z = `-20`) for a flatter, calmer look.

### Tilting the camera

You can rotate the camera for a dramatic angle. `CameraFit` measures the four corners of the play field, so the field stays inside the view even when tilted. Keep the tilt modest (10–20°); more than that makes the field look skewed and aiming harder.

### The knobs

- **`Margin`** — `Main Camera` → CameraFit — Extra space around the field. Higher = smaller bricks on screen
- **`Min Field Of View`** — `Main Camera` → CameraFit — Perspective only: flattest allowed view (20°)
- **`Max Field Of View`** — `Main Camera` → CameraFit — Perspective only: widest allowed view (100°). Raise it if the camera is very close

Do not set the camera's **Field of View** by hand in perspective mode — `CameraFit` recalculates it whenever the window, camera position or camera rotation changes. Use `Margin` and the camera's Z position instead.

To change the play field itself, edit `Scripts/PlayArea.cs` and move the walls to match. That is a bigger change — do it before you build levels.

---

## 10. Build a playable `.exe`

**Menu → Breakout → Build Windows Player**

The result lands in `Build/Windows/BreakoutWhitelabel.exe`. Send that whole folder to anyone — it runs without Unity installed.

Before you build:
- Scene saved
- Console has no red errors
- You tested the build, not just Play mode
- `Breakout.unity` is in **File → Build Settings → Scenes In Build**

---

## 11. See also

- Models and animations → `BLENDER_TO_UNITY.md`
- New mechanics → `GAMEPLAY_IDEAS.md`
- What each object is → `PROJECT_MAP.md`
- Something is broken → `TROUBLESHOOTING.md`
