# Ambiance

A living backdrop for TowerFall versus rounds - weather, mist, animals, a crowd, marks
of the fight - without touching the game: nothing here pushes, hurts, slows or helps
anyone. A mod for **FortRise 5**.

## What it adds

### Marks of the fight

- **Blood** - each death throws droplets; they fall and stick to the scenery until the
  round ends. The amount goes from *Little* to *Insane* (ten times Normal, flying
  further), the colour is blood red or the archer's own colour.
- **Gore on explosions** - an archer killed by an explosion bursts into pieces: chunks of
  flesh and bones fly everywhere, bounce, bleed in the air and stay stuck to the walls.
- **Tombstones** - a small `RIP` stone where an archer fell, planted on the ground once
  the body stops, with a flower in their colour.
- **Footprints** - an archer who walks through a stain carries its colour for a few
  steps, prints fading slowly. In snow, the snow itself keeps the track.
- **Dust and debris** - a heavy landing kicks dust out on both sides; an arrow that
  sticks in a wall knocks stone chips back out, one that lands on the floor a puff.

### Weather

Each round draws its sky. In **Auto**, half the rounds have none at all; the other half
follow the tower (snow on Frostfang, rain and storms on Sunken City and the forests,
never anything in the fire and cave towers).

- **Rain** - diagonal streaks falling everywhere in front of the scenery, like the snow
  (closed ceilings do not stop it), splashes where drops hit a platform top, puddles that build up on the
  floors and splash under running feet.
- **Snow** - flakes falling everywhere in front of the scenery, settling on platform
  tops; feet pack it down and leave a grey track. A snowy tower starts snowy.
- **Storm** - heavier, windier rain, and lightning: the whole tower flashes white (some
  strikes double) and the thunder follows a moment later, the screen trembling.
- **Waterfalls** - when it rains, water pours from the narrow holes in the ceiling,
  runs along the platform it lands on to the nearest edge, falls again, and so on down
  to the bottom of the level, with foam at each impact. A basin closed by walls stops it.

**Weather amount** sets how hard it comes down, from *Little* (a few drops or flakes)
to *Insane* (fifteen times Normal): more drops and flakes, a stronger wind, longer rain
streaks, big flakes among the small ones, snow up to six pixels thick on the platforms,
wider waterfalls with a thicker sheet of water on the floors, and lightning up to three
times as often.

Birds and butterflies stay away when it rains or snows.

### Ground fog

A thick bank of mist at the **bottom** of the tower - three layers over the lowest
floors and over the pits - that archers tear through: it parts, thins, and closes back
behind them. On dry rounds, mist also **pours from the ceiling holes** in slow falls
that spread and fade. More often in the forests and swamps.

### Animals

Drawn at random each round - sometimes none, sometimes one kind, sometimes all (a quarter
of the rounds have no animal at all):

- **Birds** that peck around and fly off when an archer or an arrow comes near, a new
  one landing somewhere else later; **butterflies** that flutter and flee upward.
- **Bats** hanging under the ceilings; the first arrow flying near them, or an archer
  getting close, sends the whole colony flapping away.
- **Rats** running across a platform from one end to the other now and then, bolting
  when someone comes.
- **A ginger cat** asleep on a platform (little `z`s); come close or plant an arrow next
  to it and it arches its back, hisses, and runs off.

### Crowd

Three rows of spectators in the decorated side panels of the screen. They sway during
the round, stand up and wave flags in the killer's colour at each kill (louder for the
kill that ends the round), and boo a suicide or a death by the scenery. Only around a
standard-width tower: in 8-player (Wider) or Zoom levels the tower fills the screen and
there is no crowd.

### Ambient sound

A quiet loop under the music, chosen by tower: wind, fire, water, night forest, cave
drips. Rain has its own loop, the storm its thunder, the crowd its cheers and boos
(these follow only the main volume, to be heard over the music).

## Settings

| Setting | Effect |
|---------|--------|
| Blood | the droplets and marks |
| Blood amount | `Little`, `Normal`, `Lots`, `Huge`, `Insane` |
| Blood colour | `Red`, or `Archer` (the archer's colour) |
| Gore on explosions | the flying chunks and bones |
| Tombstones | the stones |
| Ambient sounds | the tower loop, rain, thunder, crowd, cat |
| Ambient volume | 10 to 100, for the tower loop, rain and thunder |
| Birds and butterflies | the birds and butterflies |
| Bats, rats and cat | the other animals |
| Weather | `Auto`, `Random`, `Off`, or one sky forced: `Rain`, `Snow`, `Storm` |
| Weather amount | `Little`, `Normal`, `Lots`, `Huge`, `Insane` |
| Ground fog | `Auto` (by tower), `Always`, `Off` |
| Footprints | the coloured prints |
| Dust and debris | landing dust and arrow chips |
| Crowd in the side panels | the spectators |

## How it is built

- **Nothing is hooked into gameplay.** One observer per level compares each frame with
  the previous one (arrows that changed state, archers that just landed) and the
  weather, fog and animals are plain entities. Deaths come from `Session.OnPlayerDeath`.
- **Drawn outside the lighting.** Everything drawn inside a level goes through the
  towers' lighting: in a dark tower, mist, rain, waterfalls and small animals turned into
  an invisible grey. They are drawn on the interface layer instead, at world positions
  through the camera matrix (the Zoom mod's pull-back included).
- **WiderSet shifts the interface layer 50 pixels to the right**, always. In Standard mode
  the level is shifted by the same amount when it is copied to the screen, so both line
  up; in Wider mode the 420-pixel level fills the screen unshifted, and everything drawn
  this way landed 50 pixels right of the world. The shift is taken back out when
  WiderSet's wide mode is on (read by reflection, no dependency).
- **The crowd is drawn after the side panels.** The panels are painted by the screen
  itself (`Screen.PadRender`), in window pixels, after the whole scene; the crowd hooks
  right after, at their scale. The Upscale mod enlarges everything opened with
  `SpriteBatch.Begin` except between its own prefix and postfix on `PadRender`, and
  whether our postfix runs before or after its own depends on the mod load order, which
  changes from one launch to the next: the crowd came out two or three times too big -
  off screen - every other launch. It now opens its batch with the inverse scale whenever
  Upscale is scaling, so the order no longer matters.
- **Monocle does not call `Removed` at the end of a round**: the rain loop is stopped by
  hand when a new round begins or the game leaves the level.
- Randomness goes through a small `Rnd.Between(a, b)`: `Calc.Random.Range(a, b)` in the
  engine draws between `a` and `a + b`, not between `a` and `b`.

## Files

| File | Used for |
|------|----------|
| `Content/Atlas/tomb.png`, `bird.png`, `butterfly.png`, `bat.png`, `rat.png`, `cat.png` | the sprites |
| `Content/SFX/wind.wav`, `fire.wav`, `water.wav`, `forest.wav`, `cave.wav` | tower loops |
| `Content/SFX/rain.wav`, `thunder.wav` | the weather |
| `Content/SFX/cheer.wav`, `boo.wav` | the crowd |
| `Content/SFX/hiss.wav` | the cat |

All sounds and sprites are generated (synthesized or drawn in code), none is taken from
another game.

## Build / deployment

Build `VSCode/`, then deploy with `script/release_deploy.bat` (from PowerShell:
`cmd /c 'set "NoDefaultCurrentDirectoryInExePath=" && cd /d <repo>\\script && .\\release_deploy.bat'`).
