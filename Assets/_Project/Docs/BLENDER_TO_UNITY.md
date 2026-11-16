# Blender → Unity

Everything you need to get your models and animations into the game without breaking it.

The game expects your art to replace the **`Visual` child** of a prefab. Nothing else.

---

## 1. Checklist before you export from Blender

Do these in Blender first. Fixing them afterwards in Unity is painful.

- **Apply transforms.** Select your object → `Ctrl + A` → *All Transforms*. Otherwise Unity imports a weird scale or rotation.
- **Put the origin where you want the object to pivot.** For the paddle, the origin should be the centre of the paddle. For the ball, the centre of the sphere. *Object → Set Origin → Origin to Geometry*.
- **Apply modifiers** (unless you intentionally want them live).
- **Check the size.** A brick is 1.4 × 0.45 × 0.4 units in Unity. One Unity unit ≈ one metre. A Blender default cube is 2 m — too big.
- **Name things clearly.** `paddle_v1`, `brick_crate`, `ball_energy`.
- **Materials:** use simple Principled BSDF materials. Complex node setups do not survive the FBX export.

---

## 2. Export settings

**File → Export → FBX (.fbx)**

- **Limit to** — **Selected Objects** — Stops you exporting the whole scene by accident
- **Apply Scalings** — **FBX All** — Keeps the units consistent
- **Forward / Up** — **-Z Forward, Y Up** — Unity's convention
- **Apply Unit** — ✅ on — Uses metres
- **Apply Modifiers** — ✅ on (if you want them baked)
- **Smoothing** — **Normals Only** — Keeps hard edges hard
- **Armatures / Animation** — ✅ on, if the object is animated
- **Bake Animation** — ✅ on, if animated
- **Path Mode** — **Copy**, with the 📦 (embed) button on — Textures travel with the model

**glTF (`.glb`) is also fine** and often simpler — it carries materials and textures more reliably. Use FBX if you need animation with a rig.

---

## 3. Import settings in Unity

1. Drag the `.fbx` / `.glb` into `Assets/_Project/Art/` (create subfolders — see `Art/README.md`).
2. Select the file in the Project window. The Inspector shows the **Model** tab.

- **Scale Factor** — Leave at 1 first. If the model is tiny or huge, change this (0.01 or 100 are the usual fixes).
- **Convert Units** — ✅ on
- **Import Cameras / Lights** — ❌ off — you do not want Blender's camera in your game
- **Generate Colliders** — ❌ **off** — the prefab root already has the right collider
- **Read/Write Enabled** — only if a script needs to touch the mesh data
- **Normals / Tangents** — **Import** / **Calculate**
- **Material Creation Mode** — **Standard**

Click **Apply** after changing anything.

**Why colliders off?** The game's collision is designed around the root's BoxCollider / SphereCollider. A generated mesh collider would fight it and make the ball behave unpredictably.

---

## 4. Swapping the `Visual` — step by step

Example: replacing the paddle's cube with your model.

1. Open `Assets/_Project/Prefabs/Paddle.prefab` (double-click).
2. In the Hierarchy you see:
   ```
   Paddle
     └── Visual
   ```
3. Drag your imported model from the Project window **onto `Paddle`** — it becomes a child of the root.
4. Delete the old `Visual` cube.
5. **Rename your model object to exactly `Visual`.** Capital V. This matters — the level builder and the brick colouring find it by name.
6. In the Inspector set:
   - **Position** `0, 0, 0`
   - **Rotation** `0, 0, 0`
   - **Scale** `1, 1, 1` (adjust only if the model is the wrong size)
7. Press the `<` arrow to leave Prefab Mode.
8. Press **Play**. The paddle should look like your model and still bounce the ball.

The same procedure works for `Ball.prefab` and for each brick prefab (`Brick_1` … `Brick_5`). Every brick type is its own prefab, so replacing brick art means repeating this on the prefab for that type.

### What stays on the root
- **Paddle** — BoxCollider — 2.2 × 0.45 × 0.6
- **Ball** — SphereCollider — radius 0.18
- **Brick** — BoxCollider — 1.4 × 0.45 × 0.4

If your model is much bigger than its collider, the ball will look like it passes through it. Either scale the model down, or edit the collider size on the root to match. Changing the paddle's collider is safe — `PaddleController` measures it at startup.

---

## 5. Scale and orientation

- Unity: **Y is up**, Z is forward.
- Blender: **Z is up**. The FBX exporter converts this for you — do not rotate your model manually to compensate.
- One Unity unit ≈ one metre. The play field is 16 × 9 units, the ball is 0.36 units across.
- If your model arrives lying on its side, the export settings were wrong (Forward/Up). Re-export rather than rotating in Unity.
- If the model is invisible: check its scale is not `0`, and that it is not inside the backdrop (z must be around 0).

---

## 6. Materials — the pink problem

This project uses the **Universal Render Pipeline (URP)**. Materials made for the old built-in pipeline render **pink/magenta** here. This is not a bug; it is a missing shader.

### Fix one material
1. Select the material Unity created on import (it sits next to your model).
2. Inspector → **Shader** → `Universal Render Pipeline/Lit`.
3. Set **Base Map** to your texture and **Base Color** to your tint.

### Fix a whole folder
**Window → Rendering → Render Pipeline Converter** → tick **Material Upgrade** → **Initialize and Convert**.

### Or reuse the project's materials
The simplest option: assign `M_Paddle`, `M_Ball` or `M_Brick_1…5` to your model's renderer. Consistent look, zero setup.

### Emission and bloom
Anything with **Emission** above 1.0 glows, because the scene has bloom. Set *Emission Color* to a colour and raise its intensity for neon effects.

---

## 7. Textures

- **Embedded** textures (Path Mode: Copy + embed) travel inside the FBX and import automatically.
- **External** textures: drag the image files into `Art/` too, then assign them to the material's *Base Map*.
- Textures used as colour maps must have **sRGB** ticked. Normal maps must **not**.
- If your model looks washed out or too dark, check the colour space first.

---

## 8. Animations

### Import
1. Export the animated object with **Animation** and **Bake Animation** enabled.
2. In Unity, select the `.fbx`. Open the **Animation** tab in the Inspector.
3. You will see the clips Unity found. Press ▶ at the bottom to preview them.

### Play them in the game
1. Open the prefab (`Paddle`, `Ball` or `Brick`).
2. Add an **Animator** component to the **`Visual`** child — not the root.
3. Create an **Animator Controller**: right-click in Project → **Create → Animation → Animator Controller**. Drag it into the Animator's *Controller* slot.
4. Open **Window → Animation → Animation**, select the `Visual` child, and drag your clip into the timeline.
5. Press Play.

### Trigger an animation from code
Give the Animator a parameter, then call it:

```csharp
// Example: play a "Hit" trigger on the paddle when the ball touches it.
Animator animator = GetComponentInChildren<Animator>();
animator.SetTrigger("Hit");
```

Add that line to `PaddleController.OnCollisionEnter`, after `ball.BounceFromPaddle(offset)`.

### Rules
- Animate the **`Visual` child only**. Animating the root fights the physics and the paddle/ball will behave strangely.
- Idle animations (a spinning ball, a breathing paddle) look great and cost nothing.
- If an animation does not play, check: is the Animator on `Visual`? Is the Controller assigned? Is the clip *Loop Time* ticked if it should loop?

---

## 9. Colliders — the thing everyone gets wrong

The collider is the **invisible physical shape**. The mesh is what you see. They do not have to match, but they should roughly.

- **Model is bigger than the old shape** — Scale the model down, or enlarge the collider on the root
- **Model is a weird shape (e.g. a crate with a hole)** — Keep the simple BoxCollider on the root — precise collision is not worth it
- **Ball model is not spherical** — Keep the SphereCollider; it is what makes the bounce predictable
- **You want the ball to pass through something** — Do not delete colliders — set the object's collider **Is Trigger** instead

**Never** delete the collider from the root. It is what makes the game work.

---

## 10. Common mistakes

- **Forgot `Ctrl + A` → Apply Transforms** — Model imports rotated or scaled oddly — Re-export after applying
- **Named the child something other than `Visual`** — Bricks stop being coloured, animations may not be found — Rename to `Visual`
- **Left **Generate Colliders** on** — Ball bounces off invisible geometry — Turn it off, delete the extra collider
- **Kept the old `Visual` cube** — Model is hidden inside a cube — Delete the old child
- **Used a built-in-pipeline material** — Everything is pink — Convert to URP/Lit
- **Animated the prefab root** — Paddle fights physics, jitters — Animate `Visual` only
- **Model is 100× too big** — Fills the screen — Scale Factor 0.01, or scale the child
- **Model is at the wrong height** — Ball passes above/below it — Set local position `0, 0, 0`

---

## 11. Final check before you press Play

- The prefab root still has its collider and script.
- The child is named `Visual`.
- Its position and rotation are `0, 0, 0`.
- No pink materials.
- Console has no red errors.
- The ball still bounces off it.
