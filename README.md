# Number Cannon — Unity 6.3 LTS

Breakout, seriously enhanced for mental math. Instead of a paddle you control a cannon, every cannonball carries a number,
and the bricks show tasks. **Load the answer. Find the task.**

Team GraphiX — Esma Canbaz, Irsad Celik, Ali Kilci. Computer Graphics course, FH Vorarlberg.
Built on the course's Breakout whitelabel project.

## Open it

1. Unity Hub → **Add → Add project from disk**, select this folder
2. Open with **Unity 6000.3.27f2**
3. Open `Assets/_Project/Scenes/Title.unity` and press **Play**
   (`Breakout.unity` starts directly in world 1, wall 1)

A Windows build is in `Build/Windows/NumberCannon.exe` after **Number Cannon → Build Windows Player**.

## Controls

- **A / D** move the cannon
- **Mouse** or **Left / Right** aim while the ball is loaded, move while it flies
- **Space** or **click** fire
- **Esc** pause
- **M** sound on / off (mute mode)
- Menus: **Up / Down**, **Left / Right** to change a value, **Enter**

## Documentation

In `Assets/_Project/Docs/`:

- **`NUMBER_CANNON.md`** — start here: the game, scenes, every script, the Blender assets and who made what
- **`AUDIO_ELEVENLABS.md`** — prompts for sounds, voice and music, and where the files go
- `BLENDER_TO_UNITY.md`, `UNITY_BASICS.md`, `TROUBLESHOOTING.md` — general help from the template
- `PROJECT_MAP.md`, `CODE_TOUR.md`, `CUSTOMIZE.md`, `GAMEPLAY_IDEAS.md` — describe the original whitelabel template

## Folders

- `Assets/_Project/` — the game (scenes, scripts, prefabs, materials, art, sounds)
- `BlenderSource/` — the `.blend` files and the export scripts
- `Tools/` — batch helpers (Unity command line, placeholder sounds)

## Rebuild

- **Number Cannon → Rebuild Scenes and Prefabs** regenerates both scenes and all prefabs from the Blender exports
  (overwrites changes made by hand in the scenes)
- **Number Cannon → Build Windows Player**
