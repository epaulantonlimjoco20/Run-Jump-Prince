# RUN JUMP PRINCE - Icy Tower style vertical platformer

A complete 2D platformer built in **Unity 6000.6.3f1**. Open the project folder
with Unity Hub and press **Play** - `Assets/Scenes/Main.unity` is already the
first (and only) build scene.

This is a **vertical tower climb**, not a side-scrolling course. The camera
follows the character up and down, locked horizontally over the middle of the
tower. It sits only just above the character, and leads downwards during a fast
fall, so there is always a clear view of both the floor you are jumping to and
the drop you are falling towards. Falling off the bottom of the tower sends you
back to the starting line.

---

## Controls

| Action | Keys |
| --- | --- |
| Move left | `A` or `Left Arrow` |
| Move right | `D` or `Right Arrow` |
| Jump | `Space`, `W` or `Up Arrow` |
| Restart the climb | `R` |

There is no jump button on screen. You hold a direction and tap jump over and
over; the trick is chaining jumps from one floor to the next without touching
the ground.

---

## The tower

**50 floors, 196 units of climb**, roughly 2-3 minutes for a full run once you
count the falls. The layout is generated from a **fixed seed**, so the tower is
identical on every attempt - the challenge comes from learning it, not from
randomness. That is what makes a run worth repeating.

| Zone | Floors | Introduces |
| --- | --- | --- |
| 1 - Warm up | 1-14 | plain ledges, the basic rhythm, nothing else |
| 2 - Moving floors | 15-26 | a ledge that slides back and forth |
| 3 - Crumbling & springs | 27-37 | a ledge that drops out, or a launch pad |
| 4 - Ice | 38-45 | slippery ledges |
| 5 - The summit | 46-49 | a mix, and the narrowest ledges |
| Finish | 50 | goal flag, `LEVEL COMPLETE!` |

The tower is 18 units wide with solid rock walls on both sides, so you cannot
wander off sideways.

### Half the tower per floor, and a guaranteed way up

This is the single most important rule in the level, and it exists because of a
bug that made the game unplayable.

**Even floors build their ledges in the LEFT half of the tower. Odd floors build
in the RIGHT half.** The two halves are separated by a 1.6 unit open channel down
the middle.

Because the floor above you is always in the *opposite* half, **there is never a
ledge horizontally above the one you are standing on.** You can jump from
anywhere on a floor with clear sky over your head, and you can never clip a
ceiling on the way up.

Earlier versions offset ledges at random, which regularly put a ledge directly
over the next one. You would stand on a platform with a ceiling above your head,
jump, hit it, land back on the same floor, and have nowhere to go - stuck, with
no way to progress. That was the "I'm stuck on floor 2" bug.

| | |
| --- | --- |
| Floors | 50, 200 units of climb |
| Floor spacing | 4 units, against a 6.5 unit jump |
| Character speed | 6.5 units/second |
| Open channel | 1.6 units, all the way up |
| Step across a floor | always the same small hop |

Every ledge reaches the middle line, so the step across to the next floor is
always the same short, comfortable hop no matter how wide the ledge is.

### Ledges are a different size on every floor

Widths are redrawn per floor, so no two floors look alike:

* a floor is either **one generous ledge** (4.6 to 7.6 units), or
* a **main ledge at the middle line** (3 to 4.6 units) plus a **smaller shelf
  against the wall** (2 to 4 units)

`LedgesVaryInWidthFromFloorToFloor` fails the build if the widths stop changing.

### Ledges never overlap

* the middle line is computed first and the ledges are grown outward from it, so
  **two ledges can never overlap**
* a sliding ledge runs back along its own half and is clamped so it can never
  reach the wall or close up against the ledge beside it. When two ledges on the
  same floor both slide, they each get only half the spare room between them
* sliding and crumbling floors are scaled by reading the **prefab's own collider
  width**, not a hard coded number - the two had drifted apart, which made every
  one of them a quarter too wide
* crates rest **on top of** a ledge rather than being sunk into it

`ProjectValidator` fails the build if any two ledges on a floor overlap, or if the
clear air between them drops below the minimum. It now reports **zero errors and
zero warnings**.

### Two tests guard the geometry

Both would have caught the stuck-on-floor-2 bug immediately:

* `NoLedgeEverSitsDirectlyAboveAnother` - walks the whole tower and fails if any
  ledge on floor N+1 is horizontally above a ledge on floor N
* `StartingLine_HasOpenSkyAboveIt` - nothing solid within 5 units above the spawn

### What is on each floor

At most **two** things besides the ledges, and only in the upper zones:

| Zone | Floors | Extra |
| --- | --- | --- |
| 1 - Warm up | 1-10 | nothing at all, just ledges |
| 2 - Moving floors | 11-24 | a ledge that slides |
| 3 - Crumbling & springs | 28-44 | a ledge that drops out, or a launch pad |
| 4 - Ice | 38-45 | slippery ledges |
| 5 - The summit | 46-49 | a mix, and the narrowest ledges |

The swinging pendulum hazards were removed entirely - their long chains swept
across the screen and read as random diagonal bars. The saw blades went next:
with them went the last way to lose a life, so this tower cannot kill you.

### The starting line has a gap on purpose

Floor 1 is split in two. You spawn on the left shelf, with open sky above you and
a wide gap immediately to your right. Run into it and you fall the whole way to
the bottom of the tower, then get put straight back on the starting line. It is
the easiest thing in the game to demonstrate, and the test
`FallingThroughTheStartingGap_ReturnsToTheStart` checks it.

### What can and cannot kill you

| | Result |
| --- | --- |
| Nothing | **nothing in this tower is lethal** |
| Falling off the bottom | you are put back on the starting line, not killed |
| Falling off the tower | returned to the starting line |
| Landing on a platform | nothing |
| Running into a wall or a platform side | nothing |
| Crumbling or missing floor | returned to the starting line |

Nothing in this tower is lethal. Everything else is just physics - nothing
respawns you for touching geometry, which used to be the most annoying bug in the
game. A fall is never a game over: you simply start the climb again.

The fall trigger is a single wide box parked below the bottom of the tower
(`FallDetector`), so it can never clip a platform you are standing on.
ProjectValidator fails the build if anything at all carries the Hazard
component, if any spike strip exists, or if that trigger drifts into the level.
trigger drifts up into the level.

### Why the tower is always climbable

The generator is not random noise - it is checked. `ProjectValidator` re-derives
every floor from the real jump arc in `PlayerController` and fails the build if:

* a floor has no platform at all
* the closest platform needs a longer jump than the character can make
* the platform below is capped by another platform directly overhead, leaving
  nowhere to jump from
* a spike strip exists anywhere in the tower - there are none by design
* the side walls do not span the full height of the climb

Current status: **51 floors, 0 empty, 0 unreachable, 0 blocked by a ceiling, 0
death traps.**

### Objects, not decoration

* **Launch pads** - fire the character about three floors straight up
* **Crumbling floors** - shake, then drop out from under you and return later
* **Moving floors** - kinematic bodies that slide across their slot and carry the
  player with them
* **Ice floors** - near-zero friction physics material
* **Pendulum weights** - removed, see above
* **Crates and iron balls** - dynamic Rigidbody2D props you can shove, stand on
  or knock off the edge; all resettable

Anything implementing `IResettable` snaps back to its authored transform when the
player respawns, so the tower is never left in an unsolvable state.

---

## Project layout

```
Assets/
  Art/
    Player/        12 character frames (fighter_00 .. fighter_11)
    Environment/   grass / wood / ice / metal / wall tiles, crates
    Background/    sky, clouds, hills
    UI/
  Animations/Player/   Animator Controller + 5 animation clips
  Audio/               AshfallTheme.wav (looping background music)
  Materials/           Mat_Ground, Mat_Player, Mat_Crate, Mat_Slick, Mat_Metal
  Prefabs/             Player, PhysicsCrate, PhysicsBall, MovingPlatform,
                       FallingPlatform, RotatingHazard (unused),
                       Checkpoint, PlayerSpawnPoint
  Scenes/Main.unity    the whole game
  Scripts/
    Player/            PlayerController, PlayerVisual, IPlatformSurface
    Level/             Hazards, floors, props, finish, fall detection
    Systems/           GameManager, RespawnManager, AudioManager, TowerCamera,
                       ParallaxLayer, PlayerSpawnPoint, IResettable
    UI/                HUDController, FloorCounter
  Editor/              build tooling + ProjectValidator
  Tests/PlayMode/      automated play-mode tests
Tools/                 the Python generators for the placeholder art and music
```

### Scripts

| Script | Job |
| --- | --- |
| `PlayerController` | movement, jumping, ground detection, respawn teleport |
| `PlayerVisual` | sprite flipping and the Animator parameters |
| `TowerCamera` | follows the character up and down, locked over the tower |
| `RespawnManager` | the starting line, respawning, resetting every prop |
| `FallDetector` | the only fall trigger: a wide box below the tower |
| `SpringPad` | launch pad; fires every time you stand on it |
| Hazard | unused - this tower has no lethal hazards |
| `GameManager` | run timer, level complete, restart |
| `AudioManager` | the single looping music source plus one-shot SFX |
| `MovingPlatform` | kinematic travel between two points, carries the player |
| `FallingPlatform` | shakes, falls away, then restores itself |
| RotatingHazard | unused - the saw blades were removed |
| `PhysicsCrate` | dynamic prop, resettable |
| `FinishPoint` | summit trigger, shows the completion panel |
| `FloorCounter` | the one permanent piece of UI |
| `HUDController` | fading controls hint and the completion panel |

### Layers, tags and sorting

| Layer | Used for |
| --- | --- |
| `Player` (6) | the character |
| `Ground` (8) | every surface the player can stand on, plus the tower walls |
| `Obstacle` (9) | solid props that block movement (pendulum weights) |
| Hazard (10) | unused - no lethal hazards remain |
| `PhysicsObject` (11) | crates and iron balls |
| `Finish` (12) | the summit trigger |

Tags: `Player`, `Finish`, `Hazard`, `Checkpoint`, `SpawnPoint`, `Crate`, `Platform`.

Sorting layers: `Background`, `Midground`, `Main`, `Player`, `Hazards`, `Foreground`.

Project gravity is `(0, -40)` and the character applies its own gravity so the
rise / fall / short-hop multipliers work. Jump force is derived from the
requested jump *height*, so you tune 4.6 units rather than a raw impulse.

---

## HUD

Deliberately almost empty:

* `FLOOR n` in the top left - a tower game is unreadable without it
* a controls hint at the bottom that **fades out by itself after 5 seconds**
* the `LEVEL COMPLETE!` panel, which only appears at the summit

There is no timer, no fall counter and no title bar over the play area.

---

## Background music

`Assets/Audio/AshfallTheme.wav` is a 29 second seamless loop, assigned to the
**MusicSource** child of the AudioManager with `Loop` enabled. It starts once
when gameplay begins and is never touched again, so it keeps playing across
every respawn.

To use your own track: drop an audio file into `Assets/Audio/`, select the
`AudioManager` object, and drag the clip into **Music Clip** (and the
**MusicSource** AudioSource). No code changes needed.

---

## Using your own character artwork

The twelve frames in `Assets/Art/Player` are 256x255 RGBA with a transparent
background, grouped the way they were drawn:

| File | Used for |
| --- | --- |
| `fighter_00 .. fighter_03` | **idle** - played while standing still |
| `fighter_04 .. fighter_07` | **jump** - played while rising, and again (faster) while falling |
| `fighter_08 .. fighter_11` | **run** - played while moving |

The Animator picks between them from two values the controller feeds it every
frame: `Grounded` and `Speed`. There is a test,
`Player_SpriteActuallyAnimates`, that plays the game and asserts the sprite really
does change - it samples the SpriteRenderer over two seconds of game time and
requires all four idle frames to appear, then requires run frames to appear once
the character moves.

To swap in different artwork, replace the twelve PNGs keeping the names, then run
**Tools > Platformer > 0 - Reimport Character Art** (or just
**Tools > Platformer > Build Everything**, which does it for you). The clips are
generated from the files, so nothing else needs touching. The import settings are
applied automatically by `PlatformerArtImporter` (an `AssetPostprocessor`): sprite
type, 110 pixels-per-unit, point filtering, no compression, no mipmaps, alpha
transparency, and alpha-keying if the art arrives on a flat white background.

> **If your new artwork does not show up, this is why.**
> Replacing the files is not always enough on its own. If the new files carry an
> older timestamp than their `.meta` files - which is what happens whenever they
> come out of a zip, a download, or a version control checkout - Unity's import
> pipeline decides nothing has changed and keeps serving the *old* cached sprites.
> The game then shows the previous artwork no matter how many times you rebuild.
>
> `0 - Reimport Character Art` forces the update and re-stamps the files, so the
> new frames are definitely in. It is also wired into **Build Everything**, so a
> full rebuild can never pick up stale art.

**A built `.exe` always contains the art as it was at build time.** After swapping
artwork you must rebuild the game, not just reopen the scene.

The `Player` prefab's collider is tuned to the supplied framing - the character
occupies roughly y 44..231 of the 255 pixel tall texture, which at 110
pixels-per-unit puts its feet at about -0.94 and its head at +0.76. If your art
frames the character differently, nudge the `CapsuleCollider2D` offset and the
`Ground Check Offset` on the `PlayerController`.

---

## Rebuilding the project from scratch

The tower, prefabs, animator, physics materials, layers, tags and sorting layers
are all generated by editor tooling, so the whole game can be regenerated:

| Menu item | What it does |
| --- | --- |
| `Tools > Platformer > 1 - Configure Project` | folders, layers, tags, sorting layers, physics materials, gravity |
| `Tools > Platformer > 2 - Build Scene` | rebuilds `Assets/Scenes/Main.unity` |
| `Tools > Platformer > 3 - Build Animations` | regenerates the clips and Animator Controller |
| `Tools > Platformer > 4 - Build Prefabs` | regenerates every prefab |
| `Tools > Platformer > 5 - Validate Project` | full audit of the scene |
| `Tools > Platformer > Build Windows Player` | standalone build into `Builds/` |
| `Tools > Platformer > Capture Screenshots` | renders each zone to `Screenshots/` |
| `Tools > Platformer > Build Everything` | all of the above, in order |

Level numbers, zone difficulty and the tower height are all constants at the top
of `Assets/Editor/LevelBuilder.cs`. Change them, run **Build Everything**, and the
scene, prefabs and validation report all stay in sync.

---

## Verification

`ProjectValidator` audits the scene for missing sprites, unassigned references,
wrong layers or tags, colliders without bodies, and - importantly - that **every
floor of the tower is reachable from the one below**. It models the real jump arc
from `PlayerController`, including the reduced reach when the target is higher,
and fails the build if any floor cannot be cleared.

`Assets/Tests/PlayMode` contains automated play-mode tests that load the real
scene and drive the real character: movement, jumping, no double jumping, coyote
time, falling off the bottom of the screen, respawning at the starting line
(including the camera and the fall trigger resetting), prop reset, the camera
camera, the launch pad, the fading controls hint, looping music
that survives a respawn, and the finish line. They also fail automatically on any
unexpected error log, so they double as a smoke test.

### Current status

| Check | Result |
| --- | --- |
| C# compile errors / warnings | 0 / 0 |
| `ProjectValidator` errors / warnings | 0 / 0 |
| Tower floors | 50, none empty, none unreachable, no ceiling traps |
| Overlapping ledges | **0** |
| Play-mode tests | 27 / 27 passing |
| Standalone Windows build | builds, launches and runs with no errors |

Run them from Unity's **Window > General > Test Runner > PlayMode**, or head-less:

```
Unity.exe -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode
Unity.exe -batchmode -quit -nographics -projectPath . -executeMethod ProjectValidator.RunBatch
Unity.exe -batchmode -quit -projectPath . -executeMethod BuildScript.BuildWindowsBatch
```
