# Breakout Whitelabel — Start Here

A complete, playable Breakout game in Unity 6.3 LTS (6000.3.27f2). It is a **starting point**, not a finished game: everything is deliberately simple and meant to be replaced with your own art, animation and ideas.

---

## 1. Open the project

1. Open **Unity Hub**.
2. **Add → Add project from disk**.
3. Select the folder **`Breakout Example`** (the one containing `Assets`, `Packages`, `ProjectSettings`).
4. Open it with **Unity 6000.3.27f2**.
5. In the Project window go to `Assets/_Project/Scenes` and double-click **`Breakout`**.
6. Press **Play** (▶ at the top of the window).

The first open takes a minute or two — Unity imports the Universal Render Pipeline and builds its caches.

---

## 2. How to play

- **Move the paddle** — Mouse, touchpad, finger (touch screen), or ← → / A D
- **Launch the ball** — Left click, tap, or Space
- **Restart after game over / victory** — Click, or press R

**Rules:** 3 lives. Destroy every brick to clear the level. A brick marked with a digit in the level grid needs that many hits.

---

## 3. The documentation map

Read these in the order that matches what you are doing.

- **`PROJECT_MAP.md`** — Understand **what is what** — every folder, every object in the scene, every script, every setting. Start here on day one.
- **`UNITY_BASICS.md`** — Learn **how to get around Unity** — the windows, moving the camera, Play mode, editing prefabs, the Console.
- **`BLENDER_TO_UNITY.md`** — Bring **your Blender models and animations** into the game, correctly.
- **`CUSTOMIZE.md`** — **Reskin** the game — colours, UI, sounds, levels, effects, feel.
- **`GAMEPLAY_IDEAS.md`** — Decide **what you can build next** — a catalogue of mechanics, ranked by difficulty, with starting points.
- **`CODE_TOUR.md`** — Read **the code** and understand how the scripts work together.
- **`TROUBLESHOOTING.md`** — Fix something that **looks broken**.

---

## 4. The 60-second tour

- **`Assets/_Project/` is yours.** Everything you are meant to touch lives there. Leave the rest of `Assets` alone.
- The game is **one scene**: `Scenes/Breakout.unity`.
- The Hierarchy is split into three ideas:
  - **`Game`** — the logic and actors: Game Manager, Level, Paddle, Ball, HUD.
  - **`Play Area`** — the physical box the ball bounces in: Backdrop, three walls.
  - **Root** — Main Camera, Key Light, Fill Light, Post FX.
- Every gameplay object is built in two parts: a **root** with the collider and the script, and a child named **`Visual`** with only the mesh. **You replace the `Visual` child, never the root.**
- Levels are a **text grid** in the Inspector on `Game/Level`. No coding required.
- The whole project can be regenerated from **Menu → Breakout → Rebuild Whitelabel Project**. Do not run that after you have customised the scene — it replaces the scene and the prefabs.

---

## 5. Three rules that keep you out of trouble

1. **Change the `Visual` child, not the root.** The root holds the collider, the Rigidbody and the script. Deleting or renaming the root breaks the game.
2. **Never rename a script or move it out of `Scripts/`.** Unity links scripts to objects by name; renaming breaks every reference.
3. **Save the scene (Ctrl+S) before you close Unity.** Play-mode changes are lost when you stop playing.

---

## 6. Controls cheat sheet

- **`Ctrl+S`** — Save the current scene
- **`Ctrl+Z` / `Ctrl+Y`** — Undo / redo
- **`F`** — Focus the Scene view on the selected object
- **`W` `E` `R`** — Move / rotate / scale tool
- **`Ctrl+P`** — Play / stop
- **Right mouse drag** — Look around in the Scene view
- **Scroll wheel** — Zoom in the Scene view

More in `UNITY_BASICS.md`.

---

## 7. Where to start

If you have ten minutes, do these three things — none requires code:

1. **Recolour the bricks** — open `Assets/_Project/Materials/M_Brick_1` … `M_Brick_5` and change *Base Color*.
2. **Redesign the level** — select `Game/Level`, edit the `Rows` strings. `1`–`9` pick a brick type, `X` is type 1, `.` is a gap.
3. **Change the feel** — select `Game/Ball`, change `Speed` (6 = easy, 12 = brutal).

Then read `PROJECT_MAP.md` to learn where everything else lives.
