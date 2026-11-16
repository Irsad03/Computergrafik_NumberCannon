# Getting Around Unity

A survival guide for the editor. You do not need to understand Unity — you need to know where things are and how not to lose your work.

---

## 1. First open

1. Unity Hub → **Add → Add project from disk** → select `Breakout Example`.
2. Open with **Unity 6000.3.27f2**.
3. Wait. The first import takes a minute or two. The status bar at the bottom right shows progress.
4. If Unity asks to **upgrade** or **convert** anything, say **no** — the project is already on 6.3.
5. Open `Assets/_Project/Scenes/Breakout` from the Project window (double-click).

---

## 2. The windows you actually need

- **Project** — Your files on disk. This is the file browser. — Bottom, by default
- **Hierarchy** — Everything that exists in the current scene. — Left
- **Scene** — The 3D editing view — where you move things. — Centre
- **Game** — What the player sees, i.e. the camera view. — Centre tab next to Scene
- **Inspector** — The settings of whatever you selected. — Right
- **Console** — Errors, warnings and your own debug messages. — **Window → General → Console**

If a window disappears: **Window → General →** pick it. If the layout is a mess: **Window → Layouts → Default**.

---

## 3. Moving around the Scene view

- **Look around** — **Right mouse button + drag**
- **Pan** — **Middle mouse button + drag**
- **Zoom** — **Scroll wheel**
- **Frame the selected object** — Select it, then press **F**
- **Fly to a point** — Hold right mouse, then press **W A S D** while dragging

The game is flat, so the fastest way to get a clean view is to select **Main Camera** in the Hierarchy and press **F** — you land in the same framing as the game.

### The 2D toggle
At the top of the Scene view there is a **2D** button. Turning it on locks the view to a straight-on shot. That is often easier when you are positioning bricks or the paddle.

---

## 4. Selecting and finding things

- Click an object in the **Hierarchy** to select it.
- Click a mesh in the **Scene** view to select it directly.
- **Double-click** an object in the Hierarchy to frame it in the Scene view.
- Can't find something? Type its name into the **search box** at the top of the Hierarchy.
- To select hidden objects, use the Hierarchy — not everything is clickable in the Scene view.

---

## 5. Play mode — the most important rule

Press **▶ Play** at the top to run the game. Press it again to stop.

**Everything you change while in Play mode is thrown away when you stop.**
That is not a bug. It is how Unity works. If you moved the paddle or changed a value during play and it disappeared afterwards — that is why.

**Rule:** experiment in Play mode, then stop, then make the change again *outside* Play mode if you want to keep it.

While playing you can:
- Move the mouse to steer the paddle.
- Click to launch the ball.
- Press **R** after game over.

The Game view has an **Aspect** dropdown at the top left. Set it to **16:9** to see exactly what a 1280 × 720 window looks like.

---

## 6. Prefabs — editing a template

A **prefab** is a reusable template. The Paddle, Ball and Brick in the scene are copies of prefabs. If you edit the prefab, **every** copy updates.

To edit a prefab:
1. Double-click it in `Assets/_Project/Prefabs`.
2. You enter **Prefab Mode** — the rest of the scene turns grey. This is normal.
3. Make your changes.
4. Click the **`<`** arrow at the top left of the Hierarchy to go back.

Changes made in Prefab Mode are saved automatically to the prefab asset.

If you change a copy in the scene instead of the prefab, only that one copy changes. For bricks that is pointless — the level spawns fresh copies at runtime, so scene-level brick edits are overwritten. **Always edit the Brick prefab.**

---

## 7. Adding a component or a script

1. Select the object.
2. In the Inspector click **Add Component**.
3. Type the name (e.g. `Rigidbody`, or your script name).
4. Press Enter.

To remove one: right-click the component's header → **Remove Component**.

To create a new script: in the Project window right-click → **Create → C# Script**. Give it a name **exactly matching the class inside**, otherwise Unity refuses to attach it.

---

## 8. The Console

**Window → General → Console.**

- **Red** = error. The game will not run correctly until it is fixed.
- **Yellow** = warning. Usually harmless, but worth reading.
- **White** = normal log message.

Clear it with the **Clear** button before you press Play, so you only see new messages. A red error usually tells you the script name and the line number — read that line first.

---

## 9. Saving, undo, and not losing work

- **Save the scene** — `Ctrl + S`
- **Undo** — `Ctrl + Z`
- **Redo** — `Ctrl + Y`
- **Duplicate an object** — `Ctrl + D`
- **Play / stop** — `Ctrl + P`

- Unity does **not** auto-save the scene. Save before you close.
- Scripts are saved when you press `Ctrl + S` in the code editor.
- If Unity crashes, the scene is usually recovered from the last save only.

---

## 10. Shortcuts worth memorising

- **`Q`** — Hand (pan)
- **`W`** — Move
- **`E`** — Rotate
- **`R`** — Scale
- **`T`** — Rect tool (UI)
- **`F`** — Frame selection
- **`Ctrl + P`** — Play / stop
- **`Ctrl + S`** — Save scene
- **`Ctrl + Shift + S`** — Save as
- **`Ctrl + Z / Y`** — Undo / redo
- **`Alt + click` on Hierarchy arrow** — Expand the whole tree

---

## 11. "I'm lost" recovery

- **Everything is grey in the Hierarchy** — You are in **Prefab Mode**. Click the `<` arrow top-left.
- **I can't see the game** — Double-click `Main Camera` in the Hierarchy, press **F**, then switch to the **Game** tab.
- **The Scene view is at a weird angle** — Select `Main Camera` and press **F**, or press the **2D** toggle.
- **My window layout is broken** — **Window → Layouts → Default**.
- **Nothing responds to clicks** — You might be in Play mode. Press `Ctrl + P` to stop.
- **The Inspector is empty** — Nothing is selected — click an object in the Hierarchy.
- **Unity is slow** — Close the Scene view while playing; it renders twice otherwise.
- **A script has a red icon in the Project window** — There is a compile error. Open the Console, read the first red line.

---

## 12. What "done" looks like in the editor

Before you call a session finished:

- The Console shows **no red errors** after pressing Play.
- The scene is saved (`Ctrl + S`).
- You tested the change **outside** Play mode as well — i.e. it survives a stop/start.
- If you edited a prefab, you did it in Prefab Mode, not on a scene copy.
