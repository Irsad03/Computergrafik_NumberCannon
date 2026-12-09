# Sound, Voice and Music with ElevenLabs

The game finds its sounds **by file name**. Nothing has to be dragged into the Inspector.

## Where the files go

```
Assets/_Project/Resources/Audio/
```

Save each ElevenLabs download there under exactly the name from the tables below, for example
`Assets/_Project/Resources/Audio/cannon_fire.mp3`. `.mp3`, `.wav` and `.ogg` all work.

- The game looks in `Resources/Audio/` first.
- If a file is not there, it uses the simple synthesised stand-in from `Resources/Audio/Placeholder/` (sound effects only).
- If a file is in neither folder, that sound is simply silent. Nothing breaks, so you can add the files one by one.

After copying files, click into the Unity window once (it imports them) and press Play. For the `.exe`, build again:
**Number Cannon → Build Windows Player**.

Do not put your files into the `Placeholder` folder and do not delete it.

---

## 1. Sound effects (ElevenLabs → Sound Effects)

Settings for all of them: *Prompt influence* high (about 70 %), no loop.

| File name | Length | Prompt |
|---|---|---|
| `cannon_fire` | 1.0 s | Deep, punchy medieval cannon shot, heavy low boom with a short crack, slight stone courtyard echo, cartoon game style, no voice |
| `brick_burst` | 1.2 s | Stone block shattering into chunks with a bright magical sparkle burst on top, satisfying rewarding game sound, short, no voice |
| `brick_wrong` | 0.5 s | Soft dull wooden thud, a ball gently bouncing off a stone block, friendly and quiet, not harsh, no buzzer, no voice |
| `ball_catch` | 0.5 s | Heavy iron ball dropping into a metal cannon barrel, short clunk with a small metallic ring, no voice |
| `wall_bounce` | 0.3 s | Very short soft stone tick, small iron ball tapping a castle wall, subtle, no voice |
| `ball_lost` | 1.0 s | Iron ball falling away into the distance with a soft descending whoosh and a quiet far thud, gentle, not scary, no voice |
| `powerup_drop` | 0.8 s | Light magical shimmer, small wooden crate appearing with a twinkle, friendly game pickup spawning sound, no voice |
| `powerup_collect` | 1.0 s | Bright rising magical chime arpeggio, reward pickup collected, cheerful, short, no voice |
| `streak_up` | 0.4 s | Short rising fiery whoosh, a small flame flaring up, energetic, no voice |
| `menu_move` | 0.2 s | Tiny stone click, moving a selection in a medieval game menu, subtle, no voice |
| `menu_select` | 0.6 s | Cannonball hitting a stone plate, short solid thunk with a small bright confirm tone, no voice |
| `star_pop` | 0.6 s | Single bright bell ding with sparkle, a star being awarded, clean, no voice |
| `level_complete` | 2.5 s | Short triumphant medieval fanfare with horns and a final sparkle, victory jingle for a children's game, no voice |
| `game_over` | 2.0 s | Short gentle descending melody on a lute, sad but kind and encouraging, children's game, no voice |

---

## 2. Voice lines (ElevenLabs → Text to Speech)

Pick **one** voice and keep it for all lines: warm, friendly, energetic, clearly spoken English, suited to children of 10 to 12
(for example a "narrator / storyteller" or "friendly game announcer" voice). Model: Eleven v3 or Multilingual v2, stability about 45 %.

The file name is on the left, the text to type is on the right.

| File name | Text |
|---|---|
| `voice_title` | Number Cannon! |
| `voice_ready` | Load the answer. Find the task! |
| `voice_correct_1` | Boom! |
| `voice_correct_2` | Direct hit! |
| `voice_correct_3` | Great shot! |
| `voice_streak` | Hot streak! |
| `voice_wrong_1` | Not quite. Look again. |
| `voice_wrong_2` | Close! Check the task. |
| `voice_powerup_scatter` | Scatter shot! |
| `voice_powerup_slow` | Slow rebound! |
| `voice_powerup_aim` | Aim line! |
| `voice_powerup_hot` | Hot shot! |
| `voice_level_complete` | Wall cleared! |
| `voice_three_stars` | Three stars! Perfect! |
| `voice_game_over` | Out of cannonballs. Try again! |
| `voice_world_unlocked` | New world unlocked! |

The wrong-answer lines are deliberately kind: a wrong brick is information, not a punishment.

---

## 3. Music (ElevenLabs → Music)

Both are loops and are played quietly. Leave them out and the game simply has no music. Students can switch music off in **Settings → Music**.

| File name | Length | Prompt |
|---|---|---|
| `music_menu` | 45 s, loop | Instrumental only, no vocals. Calm, inviting medieval fantasy title menu theme at dusk for a children's game. Lute and soft strings with a light harp, a little mysterious and warm, slow tempo around 80 bpm, gentle and adventurous, even dynamics, loopable |
| `music_game` | 60 s, loop | Instrumental only, no vocals. Light, steady medieval fantasy background music for a children's math puzzle game in a castle at dusk. Plucked lute, soft hand drum, gentle recorder melody, warm and focused, calm but positive, not distracting, constant tempo around 95 bpm, even dynamics with no big build-ups, loopable |

The concept rule is "calm while you aim", so keep the game music quiet and even.

---

## 3b. Extra sounds for game juice (all generated, in `Resources/Audio/`)

| File name | What it is | Played by |
|---|---|---|
| `brick_burst_sandstone_1`, `_2` | soft sandstone crumbling | correct brick, world 1 |
| `brick_burst_brick_1`, `_2` | clay bricks cracking and tumbling | correct brick, world 2 |
| `brick_burst_wood_1`, `_2` | wooden planks splintering | correct brick, world 3 |
| `brick_burst_fieldstone_1`, `_2` | heavy field stone breaking | correct brick, world 4 |
| `brick_burst_basalt_1`, `_2` | volcanic rock shattering with a hiss | correct brick, world 5 |
| `brick_wrong_<world>_1`, `_2` | the ball bounces off the brick, which stays whole (same materials as above: sandstone, brick, wood, fieldstone, basalt) | wrong brick |
| `brick_land` | stone block thudding down | each brick of the level-intro drop |
| `ball_whoosh` | cannonball flying off | every shot, with `cannon_fire` |
| `hot_fire` | fiery roar | shot during a streak of 3+ or a Hot Shot |
| `streak_ignite` | cannon igniting | the moment the streak reaches 3 |
| `crate_open` | treasure crate bursting open | power-up caught |

Which brick sound a world uses is `MathWorld.sound` (for both the burst and the wrong hit). Each world has its own clear character:
sandstone soft and trickling, brick bright and rattly, wood splintering and hollow, field stone deep and heavy, basalt glassy with a lava hiss. The game picks one of the two variants at random and never plays the same one twice in a row
(`AudioManager.PlayVariant`). If a world's file is missing it falls back to `brick_burst`.

All files were trimmed (no silence at the start, so they hit exactly on the frame) and peak-normalized to −1 dB with ffmpeg.
The voice lines use the ElevenLabs voice **Riley** (model `eleven_v4`).

## 4. Where each sound is played

- **Fire** (`cannon_fire`, `ball_whoosh`, `hot_fire`) → `GameManager.Fire()` / `PlayShotJuice()`, `TitleMenu.FireAt()`
- **Correct brick** (`brick_burst_<world>_1/2`, `streak_up`, `streak_ignite`, `voice_correct_*`, `voice_streak`) → `GameManager.OnBrickHit()`
- **Wrong brick** (`brick_wrong_<world>_1/2`, falls back to `brick_wrong`; `voice_wrong_*`) → `GameManager.OnBrickHit()`
- **Catch / lost** (`ball_catch`, `ball_lost`) → `GameManager.OnBallCaught()` / `OnBallLost()`
- **Wall** (`wall_bounce`) → `BallController.OnCollisionEnter()`
- **Power-ups** (`powerup_drop`, `powerup_collect`, `voice_powerup_*`) → `GameManager.SpawnPowerUp()` / `CollectPowerUp()`
- **End of a wall** (`level_complete`, `star_pop`, `game_over`, `voice_*`) → `GameManager.WinLevel()` / `LoseLevel()`, `ResultsScreen`
- **Menus** (`menu_move`, `menu_select`) → `MenuList`, `TitleMenu`
- **Music** (`music_menu`, `music_game`) → `TitleMenu.Start()`, `GameManager.Start()`

To change a volume, look for the name in those functions: the second argument of `Play("name", volume)` is the loudness (0 to 1).
The master volume is in the game's Settings menu.
