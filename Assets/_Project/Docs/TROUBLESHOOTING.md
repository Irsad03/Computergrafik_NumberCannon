# Troubleshooting

Symptom → cause → fix. Start with the quick list; detailed explanations follow.

---

## Quick reference

- **Everything is pink/magenta** — Material uses the built-in shader, project is URP — Change shader to `Universal Render Pipeline/Lit`, or run the Render Pipeline Converter
- **Ball falls straight through the paddle** — Ball is kinematic / gravity on / collider disabled — Check the Ball's Rigidbody: **Is Kinematic off** during play, **Use Gravity off**
- **Ball passes through walls** — Speed too high, or wall collider deleted — Keep continuous collision detection on; restore the wall colliders
- **Paddle does not move** — Mouse is outside the Game view, or the scene is not playing — Click inside the Game view, press Play
- **Ball never launches** — Clicking outside the Game view, or state is not `Ready` — Click inside the Game view; press Space
- **No bricks appear** — `LevelBuilder` has no brick types, or the grid is all dots — Check `Brick Types` and `Rows` on `Game/Level`
- **My changes vanished** — You edited during Play mode — Stop, change again, save
- **Prefab edit did nothing** — You edited a scene copy, not the prefab — Open the prefab (double-click) and edit there
- **Model is invisible** — Scale 0, or hidden behind the backdrop, or no material — Check scale, z position, and material
- **Model is huge/tiny** — Blender scale not applied — Re-export with `Ctrl + A` → Apply All Transforms, or change Scale Factor
- **Animation does not play** — Animator on the root instead of `Visual` — Move the Animator to the `Visual` child
- **No sound** — Clips not assigned, or volume 0 — Check `AudioManager` slots and the AudioSource volume
- **HUD text is invisible** — Font missing, or text is off-screen — Check the `Text` component's font and the RectTransform anchors
- **Build fails** — Compile errors — Open the Console, fix the first red line
- **"Rebuild" deleted my scene** — You ran **Breakout → Rebuild Whitelabel Project** — It replaces the scene and prefabs. Restore from version control if you have it
- **Game runs at 20 fps** — Scene view open while playing — Close the Scene view, or switch to the Game tab
- **Bricks near the edges are cut off** — `Margin` is too small, or the perspective view is clamped — Raise `Margin` on `Main Camera`, or move the camera back (Z more negative)
- **Perspective looks flat / barely 3D** — Camera is too far away — Move `Main Camera` closer (Z toward 0), e.g. -9
- **Perspective looks distorted at the edges** — Camera is too close and the FOV hit `Max Field Of View` — Move the camera back, or raise `Max Field Of View`
- **Warning: "This project uses Input Manager, which is marked for deprecation"** — Active Input Handling is set to the old backend — **Breakout → Enable Input System**, then restart Unity
- **`InvalidOperationException: You are trying to read Input using the UnityEngine.Input class`** — Scripts were compiled for the old backend while the new one is active — this happens after changing Active Input Handling without restarting Unity — **Restart Unity** so everything recompiles. All game input goes through `InputCompat.cs`

---

## 1. Pink / magenta materials

**Cause:** the material's shader does not exist in this render pipeline. The project uses **URP**; a material made for the built-in pipeline has no valid shader here.

**Fix (one material):**
1. Select the material.
2. Inspector → **Shader** → `Universal Render Pipeline/Lit`.
3. Reassign the texture to **Base Map**.

**Fix (many at once):**
**Window → Rendering → Render Pipeline Converter** → tick **Material Upgrade** → **Initialize and Convert**.

**Prevention:** when importing from Blender, assign one of the project's materials (`M_Paddle`, `M_Ball`, `M_Brick_1…5`) instead of letting Unity create a new one.

---

## 2. The ball falls through the paddle

Check, in this order:

1. Select `Game/Ball`. Its **Rigidbody** must have:
   - **Use Gravity** ❌ off
   - **Is Kinematic** — the script sets this. While waiting it is ON; when launched it is OFF. If it stays ON after launching, the script did not run (check the Console).
2. **Constraints**: Freeze Position Z and Freeze Rotation must be ticked.
3. The **SphereCollider** must be enabled and have radius `0.18`.
4. The paddle must still have its **BoxCollider** (2.2 × 0.45 × 0.6).
5. If the ball tunnels through at high speed, lower `Speed` (12+ can tunnel even with continuous detection).

---

## 3. The ball passes through walls or bricks

- The walls need their **BoxCollider** and the bouncy physics material `PM_Bouncy`.
- If you scaled a wall down, its collider scaled too — restore the size.
- If a brick passes through, check that you did not set its collider to **Is Trigger**.
- Very high ball speed (>14) can still tunnel. Continuous collision detection helps but is not perfect.

---

## 4. The paddle does not follow the mouse

- The mouse only controls the paddle when the **Game view** has focus. Click once inside it.
- If you are using the Scene view, the paddle is not reading that.
- Arrow keys / A-D work regardless — try them to confirm the paddle is alive.
- If it moves but only in jumps, `Follow Speed` may be very low. Set it back to `20`.

---

## 5. Nothing launches

- The game only launches from the `Ready` state. If the status text does not say **CLICK TO LAUNCH**, the game is in another state.
- Click must be inside the Game view.
- Space also works.
- If the ball is missing from the scene, `GameManager.ball` is empty → the launch call does nothing.

---

## 6. No bricks / wrong bricks

- `Game/Level` → **Brick Types** must contain at least one entry with a prefab.
- The `Rows` array must contain at least one `1`–`9` or `X`.
- If bricks appear in the wrong place, check `Top Y` and the gaps.
- If a brick shows the wrong model, check which number it uses in the grid and which prefab sits at that position in the list.

---

## 7. My changes disappeared

**Cause:** you edited while in **Play mode**. Unity discards all changes made during play when you stop.

**Fix:** stop, make the change again, then `Ctrl + S`.

**Related:** changes to a *scene copy* of a brick are pointless — the level destroys and respawns bricks at runtime. Edit the **Brick_N prefab** instead.

---

## 8. A prefab change does not show up

- Did you open the prefab (double-click in `Assets/_Project/Prefabs`) or edit the copy in the scene?
- Scene copies can have **overrides** that win over the prefab. Right-click the object in the Hierarchy → **Prefab → Revert** to drop the overrides.
- Some changes only apply after pressing Play again.

---

## 9. Model problems

- **Invisible** — Scale is 0, or it sits behind the backdrop (z > 2), or no material
- **Too big / too small** — Apply transforms in Blender and re-export, or change **Scale Factor** on import
- **Rotated wrong** — Wrong Forward/Up in the FBX export — re-export with `-Z Forward, Y Up`
- **Offset from the pivot** — Set the child's local position to `0, 0, 0`
- **Looks flat / no shadows** — The material is unlit, or the object is outside the shadow distance
- **Ball bounces oddly off it** — The mesh collider is being used instead of the root's BoxCollider — turn off *Generate Colliders* on import

---

## 10. Animation does not play

1. Is the **Animator** on the `Visual` child, not the root?
2. Is an **Animator Controller** assigned to it?
3. Does the controller contain the clip, and is that state the **default** state?
4. Is **Loop Time** ticked on the clip if it should repeat?
5. If you trigger it from code, does the parameter name match exactly?

---

## 11. No sound

- `Game/Game Manager` → **AudioManager**: are the four clips assigned?
- Is there an **AudioSource** on the same object? (There is by default.)
- Is the AudioSource volume above 0, and **Spatial Blend** at 0 (2D)?
- Check the Windows volume mixer — Unity has its own slider.

---

## 12. Text is invisible or misplaced

- Select the text object (`Game/HUD/Score` etc.). Its `Text` component needs a **Font**.
- If the RectTransform anchors are wrong, the text can sit off-screen. Reset with the anchor presets (top-left of the RectTransform).
- The HUD Canvas is 1920 × 1080 reference; text sized 20–40 reads well on a projector.

---

## 13. Build fails

- Read the **Console**: fix the first red error, then rebuild. Later errors are often consequences of the first.
- Make sure `Assets/_Project/Scenes/Breakout.unity` is in **File → Build Settings → Scenes In Build**. The project sets this automatically, but check if you renamed the scene.
- If the build succeeds but the game is black, the scene may not be in the build list.

---

## 14. I ran "Rebuild Whitelabel Project" and lost my work

That menu item **replaces the scene and the four prefabs** with fresh copies. Scripts, materials and imported models are untouched, but anything you changed in the scene or prefabs is gone.

- Undo does **not** recover it.
- If the project is under version control, restore the scene and prefabs from the last commit.
- If not: rebuild, then redo your scene-level changes. From now on, keep your own work in *new* prefabs and materials so a rebuild cannot destroy it.

---

## 15. Performance

- Close the **Scene view** while playing — otherwise Unity renders the scene twice.
- Lower **MSAA** on `Settings/URP_Asset.asset` (4 → 2) if the machine is weak.
- Keep particle counts modest; 16 particles per brick is plenty.
- Many bricks with shadows is fine; hundreds is not.

---

## 16. Still stuck?

Before asking for help, gather these three things — they solve most problems instantly:

1. The **exact** red text from the Console.
2. Which object and which component you changed last.
3. Whether the problem happens in Play mode only, or also in the editor.

Then check `NUMBER_CANNON.md` for what that object is supposed to do.
