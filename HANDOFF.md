# HANDOFF: Project: Apoptosis

The Godot port of the Roblox game Immune Defense. Read `CLAUDE.md` first (the rules), then `.scratch/port/spec.md` (the plan with all decisions). The Roblox `HANDOFF.md` in `/home/kotaf/Documents/roblox` explains every system of the original.

## 1. Where things are
| Folder | What |
|---|---|
| `rules/` | Numbers and calculations in plain C#, without Godot |
| `tests/` | Their tests |
| `game/` | Everything that needs Godot. `game/world` the arena and its light, `game/player` movement and first-person eyes, `game/practice` the heart to run around in (starts with Play, until there is a match), `game/dev` tools, `game/showroom` the test room |
| `assets/` | `models` (painted GLBs with glow), `audio`, `textures`, `ui` (the user's drawings), `fonts` (Open Font License, Permanent Marker under Apache 2.0; texts beside them) |
| `tools/` | `check.sh`, `shoot.sh`, and `art/`, which makes the models, textures and sounds |
| `docs/reference/` | What the Roblox version looks like and does: `features.md` (505 things to tick off), pictures, `model_sizes.txt`, `moves/` (recorded runs, see section 5), `still_*.jpg` (three views to match light against). `assets/world/` holds every part of every place |

## 2. Commands (from WSL, in the project folder)
- `bash tools/check.sh`: build without warnings, tests, import, a start without errors, movement against Roblox, bots that try to get stuck, a whole fight, every card, perk and ultimate, and two games that join each other. No commit without it.
- `bash tools/shoot.sh res://scene.tscn name [seconds] [WxH] [-- args]`: a picture in `shots/`.
- A picture from a fixed spot: `bash tools/shoot.sh res://game/practice/practice.tscn name 2 1338x495 -- still=1 clean=1 eye=0,10.49,36.5 at=0,10.3,60` is the view of `docs/reference/still_start.jpg`. `still_organ`: eye 70,30,100 at 0,12,0. `still_far`: eye -20,22,40 at -200,60,60. Lungs and liver (`still_lungs_*`, `still_liver_*`): the same, but `start` is eye 0,14,36.5 at 0,13.8,60.
- For pictures of a fight: `start=waves|practice|join|menu`, `stage=lungs`, `bed=hard`, `hud=1`, `enemies=3` or `enemies=EColi,Candida`, `kill=0.12` (all enemies die that many seconds before the picture), `organ=0.15` (what is left of the organ, 4 s after the start), `press=ability`, `harm=60` (hurt), `harm=500` (dead), `end=1` (lost), `sheet=1` (all effects in a row, against `docs/reference/effects_sheet.jpg`). A host for a second picture: `open=1`.
- Classes in pictures: `class=BCell perks=perfect_match cards=isotype_switch marks=EColi press=ultimate ago=1` (pressed one second before it), `start=waves deal=1` opens the card choice. Tries of single cards: `res://game/dev/card_test.tscn -- only=fever,swallow`.
- One recorded run, line by line: `$GODOT --headless --path $WIN res://game/dev/move_test.tscn -- move=walls`. More bots or other luck: `bots=300 seed=5`.
- Speed without the limit of the screen: add `fps=1` to a picture; it prints the average over five seconds and the slowest frame. On an RTX 3060 at 1080p (2026-12-30): with 60 enemies 402 fps in the heart, 415 in the lungs, 398 in the liver (slowest frame 10 ms).
- Models: `python3 tools/art/sculta/facet.py <low>` (needs the `sculta` program), then `python tools/art/textures/bake_models.py <low> assets/models [model...]`. The three `lobby_*` models are the smooth ones and must not be baked over. They came from `glow_into_lobby.py`.
- Sounds: `python tools/art/make_sfx.py assets/audio`. Border parts: `python tools/art/cut_border.py assets/ui`.
- The scripts in `tools/art` need numpy, scipy and Pillow: `python3 -m venv ~/.venvs/art && ~/.venvs/art/bin/pip install numpy scipy pillow`, then use that Python. `facet.py` needs the `sculta` program (`~/src/sculta/target/release` on the PATH).
- One model, part by part: `bash tools/shoot.sh res://game/showroom/showroom.tscn name 1 1920x1080 -- model=staph`.
- After changing `check.sh`: `bash tools/check_the_check.sh` breaks things on purpose and expects a failure.
- Hear every sound: run the showroom scene with the user argument `sounds`.

## 3. State
Phases 0 (groundwork), 1 (the rules, in `rules/`) and 2 (first playable version) are finished and approved by the user (2026-12-30). Phase 3 is built and passed review; the user plays it next: lungs and liver, all twelve kinds of enemies, bolts, bursts, charges and buds, fifteen waves, organ and bed to choose in the start menu, the doctors with captions and the defibrillator.
- `game/match/Match*.cs`: the host decides about everything. `Ask...` methods come from a player's screen, `Show...` methods go to all screens. Playing alone is hosting with one player.
- Phase 4 is built and passed review; the user plays it next: all classes, eight guns, 46 cards, 23 perks, 12 ultimates. Each class has its own file `game/match/<Class>Kit.cs` for what only it can do; `Kit.cs` lists what a kit may change. `game/fx/Acts.cs` shows what kits do, `game/fx/ZoneLook.cs` draws traps, nets and turrets.
- Objectives come in phase 6. Until then every one counts as won, so cards come after every third wave.
- In practice `B` chooses class, perks and cards. `game/dev/CardTest.cs` tries every one of them and fails if a new card or perk has no check.
- `rules/Doctors.cs` says when the doctors do what; `game/hud/Monitor.cs` shows and plays it.
- `rules/` holds every table and pure calculation of Roblox's `src/shared`, without Godot. The C# files are the source now: change numbers there (`Tuning.cs` first).
- Not ported yet, because they belong to screens or light: `Comfort` (settings). `CueTimes` is not needed: every sound is a file of its own.
- Left out for good, because nothing in Roblox used them: the old pull cone and its numbers, the flat steering, `ORGAN_NAME`, the hit result's `appliedTag`.
Reference pictures of objectives and the end screens are not taken yet. Whoever builds one of them takes them first.

## 4. Differences from Roblox
Everything that is not the same, on purpose or not yet.

| What | Why |
|---|---|
| No phone buttons or layouts | PC only |
| Doctors have captions, no voice | Roblox made the voice. The user records lines later |
| Sounds are one file each, not one sheet of cues | The sheet only existed for Roblox's uploads |
| E. coli, Strep, Aspergillus, Candida, Trypanosoma, the tumor, the artery's blood and the Macrophage gun's muscle glow | They were painted with glow, but Roblox never finished their texture packs |
| Every jump reaches its full height | Roblox's own character code (the Humanoid) sometimes eats part of it: a jump out of a slide uphill hardly leaves the ground, a hop after a deep landing gets about 60%. Nothing in the game asked for that, and in Godot there is no Humanoid |
| You slide out of tight corners where Roblox holds you | The same Humanoid brakes on edges that are too steep |
| Movement is worked out 120 times a second, Roblox 60, and drawn in between | Smoother on fast screens |
| Practice and matches use class level 10 | Until progress is saved (phase 7), so that everything can be tried. `level=` on the command line changes it |
| Mouse speed 0.26 degrees per count | The user's Roblox setting at the time of the port. Becomes a setting |
| Steps and landings sound damp | The user's wish: in Roblox they sound like concrete. They chose damp on 2026-12-30, without the small sinking tones ("pac-man"). `K` in practice compares three versions, and every WAV put into `sound_options/` (not in Git: bought sounds may not be shared) |
| A teammate is a faceted cell in their class's colour with a dark nucleus | Decided: no Roblox avatars |
| The HUD stays the same number of pixels on big screens | As in Roblox. It may look small on a 4K screen: a size setting is an option for phase 8 |
| A match starts from a plain menu with an organ and a bed to choose, and ends with PLAY AGAIN | Until the lobby and the title screen exist |
| The end screen waits for a click instead of ending after 12 s | There is no lobby to go back to yet |
| Teammates do not stop hooks | They only stop shots. Ask the user when several people can play |
| The traps, nets and antigens of somebody who leaves go with them | In Roblox they stay until they run out. Nobody is left to earn their kills |
| Joining only works on the same PC | Codes over the internet come in phase 9 |
| The DNA knots of enemies shine, but without a halo | With one, an enemy at your face turned the screen white |
| The droplets' shine is missing | Small; later with the polish |
| A Giant Cell is larger to look at and looks from higher up, but bumps into walls at its usual size | So that growing never gets you stuck |
| The whole border drawing is shown | Roblox rejected its left half |

The changes decided for later phases (lobby in first person, own title screen, teammates as cells, joining by code, and so on) are in the plan under "Decided".

## 4b. Building the places and models from the reference
**World data** (`assets/world/`)
- `*.jsonl`: every part. `cf` is the middle of the part's box and a rotation vector (axis times angle). Left out when usual: `Transparency` 0, `CanCollide` true, and so on (see `export_world.luau`).
- `places.json`: what is not a part: spawn holes with their direction, cover circles (enemies steer around them), player spawn, organ, wall height.
- A `Block` with a `SpecialMesh` child is drawn as an ellipsoid of the block's size (over 450 per organ). `OrganCore` is a `Ball` of 9.5 x 11.5 x 8.8, but Roblox draws and collides a ball as wide as its smallest side: 8.8.
- Cylinders lie along x in Roblox, along y in Godot.
- **Tissue** (one picture covers 22 studs, 24 for BioLab): `CardiacTissue` = `cardiac`, `CardiacRib` = `rib`, `AlveolarMembrane` = `alveolar`, `HepaticTissue` = `hepatic`, `BioLabMembrane` = `biolab`. The part's `Color` tints it. `CeramicTiles`, `DiamondPlate` and `sparkles_main.dds` belong to Roblox: make our own.
- **Light, fog and colour grade** per place are in Roblox's `src/shared/SceneGrade.luau`.

**Models**
- **Half a turn:** Roblox parts are turned 180 degrees around y compared with the GLBs. Enemies and guns point to -z in the GLB, Godot's forward, and to +z in Roblox. A part with rotation 0 in the lobby or lab data needs the extra half turn.
- **Factor from GLB to studs** (the asset only; an enemy's `sizeScale` in `WaveState` comes on top): Aspergillus, Candida, Entamoeba, Influenza, Trypanosoma 3.0, Staph 3.17, Klebsiella 2.81, Tuberculosis 2.80, Salmonella 2.625, `bacterium` (E. coli) 2.61, Strep 2.34, tumor 2.25; SMG 2.04, spray 1.90, Macrophage gun 1.84, mortar 1.705, Double Barrel 1.66, shotgun 1.65, Repeater 1.60, sniper 1.45, ammo glob 1.6; `fx_props`, `objective`, `lab_ally`, `villus` 1.0. `lab_scene` is 1:10, and its `dish_rim` is stretched to a height of 116.
- **The GLB's origin is not the Roblox pivot.** After factor and half turn, move the model so that each part's middle is at its `at` in `model_sizes.txt`. `sizeScale` then scales around that pivot. The move in studs (x, y, z):
  Aspergillus, Candida, Entamoeba, Influenza, Trypanosoma y -1.65; Staph 0.04, -1.82, 0.25; tumor 0.02, -1.62, 0.09; Tuberculosis 0.03, -1.54, -0.04; Klebsiella y -1.52; Salmonella y -1.45; E. coli y -1.43; Strep 0.03, -1.32, 0.46; SMG 0, -0.69, -0.21; Macrophage gun 0, -0.60, -0.03; spray 0, -0.59, -0.22; mortar 0, -0.48, 0.01; Double Barrel 0, 0, 0.20; Repeater 0, 0.07, 0.12; shotgun 0, -0.01, 0.05; sniper 0, 0.03, -0.03.
  In `fx_props` and `objective`, place each part by its own middle.
- Lab names differ: `eye_l`, `eye_r`, `foldB_*`, `foldC_*` in the GLB are `eye_left`, `eye_right` and three times `foldA_*` in the data. Match those by place.
- A gun's `chamber` has the colour of the ammo. On the SMG, sniper and shotgun that is all; the other five also have painted scales in Roblox. There `Gun.Pale` takes the paint's colour out first.
- `lab_scene`, `lab_ally` and `antibody` are white: code colours them (`LabBuilder.luau`).
- `organ.glb` is not used: every organ is a plain ball on a pedestal, on the user's wish.

### Odd behaviour in Roblox
Marked `(odd: ...)` in `docs/reference/features.md` with file and line. Copy them exactly first. **Decided by the user on 2026-12-29, to change after the exact copy is done:**
1. Enemy bolts fly through walls and cover: fix, they must hit cover.
2. Rooted, trapped or pinned enemies still bite and shoot (only hooked ones stop): fix.
3. An ability on cooldown gives no answer: a small buzzer sound, no text. (Low, never squeaky.)
4. The `V` list stays open over the card choice, death and end screens: fix, it closes.
5. Reduced motion leaves out recoil, view bob and camera lean: each gets its own switch, three in all.
6. Only the whole-screen hurt flash is limited to three a second: fix, the edge and side flashes count too.

Not decided yet:
- Enemies choose their target by flat distance, so height does not count.
- Great Net holds enemies at any height, but its card says "Web the floor".
- Keys 1-3 still switch ammo while a menu is open.
- The adaptation list and the lab menu have no gamepad button. (The plan wants every screen usable with a gamepad.)
- The death card first says "RESPAWNING IN", then "RECOVERY IN".

## 5. Lessons
### Godot
- **The worlds are data.** Roblox builds each arena from fixed random seeds, so it is always the same. `assets/world/*.jsonl` holds every part of the three organs, the lobby and the lab as they stood in the running game (`tools/roblox/export_world.luau`): place as x, y, z and a rotation vector, `p` the parent, `on` the part it is welded to. Load these instead of porting the generators.
- **Glow maps carry the colour of the part.** Roblox multiplies glow with the colour, Godot adds it as light, and a white mask burns out.
- **Godot 4.8 needs `net10.0`.** `net8.0` fails when the packages are restored.
- **A class must have the same name as its file,** or Godot does not find the script.
- **WSL can have an old Windows PATH.** The editor then says ".NET Sdk not found". `tools/env.sh` adds the folder.
- **Give `dotnet` Windows paths** when calling it from WSL.
- **A GLB may carry its glow** (`emissiveTexture`). Roblox could not, so there it was a second file.

- **A pipe hides a failed build.** `build | grep && fail` let code through that did not compile. Ask the program's own exit code.
- **A window with a title bar is smaller than asked.** `shoot.sh` uses one without, so pictures are exactly as large as wanted.

- **Prove a port with the original's own answers.** `tools/roblox/golden.sh` runs the frozen Roblox rules and writes their tables, about 12,000 answers and 24 whole matches, and the line-up of all 540 waves to `tests/golden/`; `tests/GoldenTests.cs` asks C# the same questions. When a rule changes on purpose, add its path to the `allowed` list there and a line to section 4.
- **Whole numbers divide differently.** In C# `7 / 2` is 3. Numbers in `Tuning` are `double`, except counts of things.
- **Luau's `%` is never negative, C#'s is.** The heartbeat asks for times before 0.
- **Tests run side by side.** One that changes `Tuning` must be in the xunit collection "Changes Tuning", together with those that read the same value.
- **Print numbers with the invariant culture,** or a German Windows writes "0,5".

- **Record the original, then replay it.** `docs/reference/moves/` are runs in Roblox, one line per step: time, place, velocity, camera, step, keys. `MoveTest` presses the same keys and measures the distance. It found in minutes what no eye would: the floor stood 0.25 too high, a key works one step late. On the moving floor Godot stays within 0.05 studs of Roblox while standing. Before recording: take out the enemies (you run into them), start the match with the arena already still (switching it off later freezes the pose of that moment, with its speed), and pin the floor layout.
- **Do not chase a difference that starts at one moment.** Look at that moment line by line. It was an enemy, the Humanoid, a landing that missed its limit by a hair, or the replay's guess of when a key counts; never the formula.
- **A moved node reaches the physics only at the end of the frame,** and everyone would stand on the floor of one step ago. `ForceUpdateTransform()` sends it at once. Not `PhysicsServer3D.BodySetState`: it wraps every transform in a new object, and collecting those froze the game for 70 ms every ten seconds. Godot's query results pile up too, more slowly, and froze it for up to 190 ms about once a minute. So `Arena` collects once a second (`GC.Collect(1)`, about 2.5 ms each time), and `MoveTest` limits the garbage per step.
- **Measure single long frames, not only the average.** 248 fps on average hid that freeze. Use `Time.GetTicksUsec()`: Godot smooths `delta`, which said 8 ms during a freeze of 188.
- **`CastMotion` only comes close.** For an exact height take the touching point and normal, and work out the plane.
- **Reuse query objects.** Sixteen rays a step, each with a new `PhysicsRayQueryParameters3D`, make thousands of objects a second.
- **Fit light, do not guess it.** Light adds up, so render ambient, lamps and fog apart and let least squares find how strong each is in Roblox's picture. The colours only fitted after Roblox's film curve (Narkowicz' ACES) was in. `SceneGrade` bakes the curve and the grade into one colour table.
- **A new `Camera3D` sees 75 degrees,** the game 84. Pictures from different angles cannot be compared.
- **A material per batch must be the same object** if code changes it later. Only one of five got the glow of the veins.
- **.NET holds pictures until after Godot has shut down,** which prints errors at exit. Drop them in `_ExitTree`.

- **Bloom takes everything bright, not only what glows.** Bright enemies right in front of the camera whitened the whole screen. The threshold lies above all else, and neon gets three times the light in its strongest channels (`Arena.Shine`), less in the others: more, and orange glows red. With a threshold of 0.3 the halo had the purest colour, but an enemy at your face blinded you; 0.8 is the balance. Only the three narrowest glow levels are used: wider ones are twice as broad as in Roblox.
- **Wait for Roblox's best graphics before taking a reference.** Studio starts at the lowest level and climbs for about 45 s (`settings().Rendering.AutoFRMLevel`, wait for 20). Before that there is no glow and tissue looks soft; a whole fit was made against such pictures. All `still_*` are from level 20 or 21 since 2026-12-30, without the gun.
- **Neon in Roblox is about 1.6 times brighter than its colour,** not whiter.
- **Roblox places a mesh by its middle.** A file whose origin is at its foot stands half its height too high; it hid the glowing tips of the villi.
- **Compare the contrast, not only the colour.** The average colour was right while fine lines were up to 1.5 times as strong as in Roblox. Far tissue fades a little towards a smoother picture (`blurred` in `tissue.gdshader`).
- **Roblox's "organic" material pattern mixes pieces of the picture.** In the liver it comes out finer than its 22 studs: 19 fit there.
- **A see-through ball must not be drawn from inside.** With an enemy at your face the camera is in its weak spot, and the whole screen turned orange.
- **Zoom into small things on both pictures.** Two faults with the villi were invisible at full size.
- **A colour given to one object's shader (`SetInstanceShaderParameter`) is made linear by Godot.** Light that is linear already comes out darker and wrong in hue: pass numbers (`Fx.Numbers`).
- **Roblox's light wraps around surfaces.** Godot's falls to nothing at 90 degrees, so sides that face away came out half as bright, whatever the strengths. `light()` in `tissue.gdshader` reaches further round (`wrap`), and the error of the three compared pictures fell from 13 to 9.
- **Fit on several views and on single areas.** A good average over the whole picture hid a floor that was a third too dark.
- **Load models before the fight.** Godot drops a file nobody holds, so the first enemy of a wave stopped the game for 156 ms (33 ms now). `Match` holds them all (`Models.All`). `fps=1` with `start=waves` shows the slowest frame.
- **Volume and speed belong to a player, not to a sound.** Playing again with other values changes what still sounds. `Sfx` gives each of the four overlapping voices its own player.
- **Bad moments need tests:** leaving while a hook is out, dying in flight or during a reload, joining while an enemy appears. A normal run never meets them, and a reviewer found all four.
- **Commit only behind the check:** `tools/check.sh && git commit`. One version was saved with a failing test because the two were separate commands.
- **An object that is created but never put into the scene is reported as a leak** when the game quits. Create it when it is needed.
- **`GetNode` paths must be the same on both screens** or no message arrives: the host and the guest need the same scene at the same place.
- **Test rounding with a tolerance.** `Assert.Equal(a, b, 5)` rounds both sides first and fails when a value lies on the edge.

- A test that fails now and then is a broken test. Ours measured its firing lane while the player was still falling. Freeze the arena before it is built into the scene, wait until the player stands, and run a new test eight times before trusting it.
- What flies leaves a flat ribbon turned to the camera (`Fx.Trail`). Boxes show their sides and ends.
- In a test, free the bodies you add. A teammate left standing caught every later shot, and forty checks failed for that one reason.
- Look at the time and what the ray hit before changing the game: nearly every failure of the first card test was the test's own (two enemies in one spot, a lane without a wall at its end, acid reaching the enemy behind).

### Still true from Roblox
- **"In the air" is measured from what is under the feet,** not from the floor of the arena, or the top of a pillar becomes a safe place.
- **Squeaky is a pitch, muffled is missing noise.** We first avoided squeaks by cutting everything above 1.8 kHz, which also removed the crack that makes a gun feel close. Noise has no pitch, so it may go up to 15 kHz; only high *tones* are banned.
- **Saturate the crack, not the whole mix.** Driving everything together let the bass win: 2% of the energy was crack, against 25 to 50% now.
- **One player per sound cuts its own tail.** Fast guns need several voices taking turns, and a limiter behind them.
- **Measure from the objective when placing spawns.** Placing them as a share of the wall's distance put some 28 to 80 studs from the organ, inside the enemies' firing range.
- **Save what was earned, not the total.** `Progress` adds new DNA to whatever is stored. A trip has two servers saving the same player around the same moment, and a total from the older one would undo the newer one.
- **A failed load must not look like an empty save.** The player keeps earning, choices are refused, and the next save still only adds.
- **Place detail by raycasting the real walls**, which are about 40 studs thick; the old veins were buried inside them.
- **Judge lighting from the player's position.** A capture from a far camera shows light-grid artefacts that players do not see, and the reverse.
- **Being unable to fall counts as standing.** Without that rule a player wedged between a hill and a wall is "in the air" for ever and cannot jump.
- **"It does not work" can mean "it never comes up".** Engulf worked in every test and failed in every match: at 20% health a Phagocyte shot kills before the window opens. Play a card in an ordinary wave (`playWave` in `tests/test_game_server.luau`), not only on dummies.
- **Standing still on purpose is not being stuck.** Enemies hovering at `Tuning.Enemies.BiteFrom` were thrown about by the rescue for stuck ones, until holding still reset its timer.
- **Collisions must never add speed.** Physics pushing a player out of a wall turned 56 into 77. Only `Movement` and `Movement.launch` may raise speed.
- **The floor may not drop faster than gravity**, or players float off it at every beat. A test checks this.
- **Moving scenery needs no network traffic** when it is a pure function of `GetServerTimeNow()`. The server poses its own copy in a `WorldModel` for hit tests.
- **Speeding a sound up raises its pitch.** `Sfx.play` only allows a speed of 1 or less.
- **Reel the player to where the body fits, not to the hit point.** Aiming at the surface itself snagged on the way for grazing shots.
- **Cap the reel speed to the distance left**, or a fast pull overshoots and swings around its goal.
- **Pull enemies on the server and smooth them on the client.** Server steps alone look like teleporting.
- **A filter cannot bring back what a sound never had.** The first dull sounds were cut at 900 Hz when they were made, so opening the in-game filter changed nothing. Clarity comes from a quiet layer of noise up to 1.7 kHz; the tones stay low.
- **Do not test on the edge of a time window.** A kill 1.0 s after the hook passed or failed by rounding, depending on how much test time had gone by before.
- **Pale bone burns out close to the camera.** The view model tints its `SurfaceAppearance` slightly darker.
- **Inked beams turn grey at a distance**, so strands need a `Brightness` above 1.
- **An optional argument can hide a reset.** `startNextWave(…, stageId)` called `setStage`, which refilled the organ at every wave, while the test passed because it left the argument out. The argument is gone.
- **Lay big nets on the floor.** Great Net was first a wide `weave`; its curved strands crossed the whole screen. Now each knot is cast down onto the moving floor every frame (`layNet`).
- **Leave room to see what you grab.** Several enemies on hooks at the normal distance hid everything, so Death Grip holds them 11 studs further away in rows.
- **Never weave a net where a player stands.** Up close the strands fill the screen. Places to stand in get a thin skin and motes (`patch` in `Effects`), and a beacon hangs above the head.
- **Every kill goes through `applyKillRewards`.** Use `hurtEnemy` for damage that is not a shot, and `heal` for health given or taken as a price (it never kills). Blasts and burns once had their own copies, and burns forgot the credit.
- **Shotgun pellets are cast first and do damage after.** Otherwise the pellet that kills makes the rest fly through, and "every pellet hits" can never happen on a kill.
- **The last round starts the reload before its hit counts.** Anything that puts rounds back uses `putBack`, which also calls that reload off.
- **An obstacle circle must not protect a player inside it.** Enemies steer around cover, but ignore a circle their target stands in, or the space between two walls would be perfectly safe.
- **Test a wall jump with the camera square to the wall and W and S in turn**, about 0.25 s apart. Pressing jump alone never reaches a wall.
- **A scrolling picture is the cheapest live trace.** Each heart monitor is one tiled image that slides sideways, one property per frame. The beep fires when the drawn spike reaches the edge of the screen.
- **A tissue pattern on furniture reads as stone.** Only living things get tissue; man-made props are plain facets.
- **Give every facet its own tone, from its direction.** Light alone is too even in the arenas to show facets, and a tone per triangle would split flat sides in two.
- **Removing several enemies in one step breaks loops over the list.** The enemy loop checks for nil, because a burst can take its neighbours along.
- **Enemies notice players from only 24 studs.** One that hunts needs `sees` in its definition, or it never gets to use its trick.
- **White props burn out under a light of their own.** The lobby gets its brightness from ambient and nine ceiling lamps; the surgical lamps only add a hint.
- **Judge a giant from the floor.** The scientist looked fine from the side, but from the dish the head was above the screen. It had to come down and forward.
- **An invisible wall reads as a bug.** Whatever stops the player has to be visible at that height.
- **A border drawn once fits every screen** by stretching. The user's drawing has detail up to its edge, so it is shown whole and only THIN enlarges it past the screen. It breathes by growing only, or gaps open at the edges.
- **Bring a flat drawing to life by cutting it, not redrawing it:** the moving bits become a small sheet of frames bent row by row (tips move, roots stay), and what lay behind them is filled in from around. Pieces that touch are cut along their shared ink line, which both keep.
- **Flesh moves piece by piece, each by the motion at its own middle.** Something on a wall needs that middle (`Home` attribute), not its own place. On the floor even that is wrong, because the mounds overlap and take turns in being on top: ask `G.floor` again each step.
- **An untended objective must be lost.** The first Second Front was won by a player who only watched. Let the bot do nothing once before you call the numbers good.
- **Per-frame damage must not become per-frame messages.** Burns and traps hurt every frame. `tally` adds them up and sends ten times a second, and at once only for a direct hit.
- **Big effects at the gun start a few studs ahead of the player's own camera** (`draw.beam`). Others see them whole.
- **Tests of a changed rule can die of old age.** Two new tests failed only because the test player had been killed or the target stood outside the dish. Refill `hum.Health` and keep `Tuning.Lab.Ahead` inside the radius.

## 6. Thematic decisions
- **Hand-inked and organic:** wine-crimson flesh, bone-cream text, cream-yellow lipid accents. Rounded lettering, never robotic or sci-fi panels in the arenas.
- **Show, don't count:** health is a cell drawing, ammo is a cartridge belt, the ability is a sphincter that opens. Avoid bars and numbers where a drawing can carry it.
- **DNA is a helix, never a plain bar.** Its rungs light up in the class colour, tall in the loadout and small above the cell in a match.
- **Two alphabets:** `Michroma` headings and `RobotoMono` readouts on dark glass in the lobby, round `FredokaOne` inside the body.
- **The infection leaks into the lobby:** flesh grows out of the wall behind every patient. It is the only warm, organic thing in the room.
- **The outside world is above.** Monitor, alarm, doctors and shocks come from one point high over the organ, dull and echoing, as if heard through the patient's own body (`Sfx.outside`). Everything inside the body stays crisp.
- **The organ's health is the patient's pulse.** The trace reaches only as far as there is life left and lies flat beyond.
- **One medical pitch:** monitors beep on a soft low G (392 Hz), and the flatline at a defeat is two last beats and then that same note held.
- **Hub against body:** the hospital is cold, clean and white-cyan; the organs are warm, wet and enclosed with no visible sky.
- **Medical voice:** patients, procedures, diagnostics; defeat screens read like a cause of death.
- **Each organ has its own temperature:** heart arterial crimson, lungs rose and lilac, liver rust and amber. Light comes from inside the tissue, never from a sky.
- **Glow means life:** capillaries, lipid beads, lamps and pathogen membranes glow in their own colour and flush with the heartbeat. Dead matter (mounds, ribs, tendons) stays dark.
- **Relief stays soft and wet.** Normal maps average about 12 degrees of tilt; stronger ones read as pitted skin.
- **The arena is a living body, not a room with moving props.** Floor, walls and ceiling are one continuous surface, and everything growing on it moves with it.
- **Each organ moves by its own rhythm:** the heart thumps, the lungs breathe, the liver crawls. Glow and motion share the same beat.
- **Comfort is part of the ward:** the switches sit at the bed, in the lobby's medical style, and never cost DNA or difficulty.
- **A card shows that it works.** Dim: waiting, filling ring: progress, lit: working, flash: just triggered. Never more than six at once, in a fixed order, and no text in the middle of the screen except two words after a press.
- **Aiming at any part of an enemy counts.** Clonal Strike used to measure the angle to the *middle* of an enemy, but the core sits 3 to 5 studs in front of it, so close enemies could not be marked from the side. Ray first (`G.enemyAt`), nearest one second.
- **What the screen shows must be what the server knows.** Dying cleared the marks on the server but not on the screen, and the next strike did nothing. When a death resets `data.kit`, check which attributes it leaves behind.
- **A press always answers.** An ability that finds nothing says so in two words under the crosshair (`G.cue`), otherwise it feels broken. Clonal Strike did nothing silently when nobody was near the crosshair, and the user took it for not working.
- **Big moments come in three beats: gather, throw, land.** Clonal Strike spins one antibody per marked species in front of the gun while the key is held, throws them in wide arcs, and stabs its targets nearest first with one deep hit each. A row of hits is heard and felt; ten at once is only noise. The damage waits for the antibody, so what you see is what happens.
- **Reward the next kill, never the wait.** The player should always want to finish this enemy and get to the next. No perk, card or ultimate may pay for keeping an enemy alive, held or merely wounded (the user's rule after the first NKT perks did). Payoffs trigger on the kill, and bigger the faster it comes.
- **The screen is an opening in flesh** (the user's wish, after Cruelty Squad). The border is always there, in every place: warm and in the class colour in the body, pale and cold in the hospital. It is the user's own drawing: teeth, hands, an eye that looks around, machinery grown into meat. New HUD art should look at home in it. It is part of the body too, so it breathes, sickens with the organ and flushes when you are hit.
- **Being hit is loud, and says from where:** whole screen, edge, view and thud together. But never more than three full flashes a second.
- **Damage numbers add up.** One number per enemy that grows, not a cloud. The user wants numbers here although the rest of the HUD avoids them.
- **No perk may take the challenge away.** The user removed Bedside Manner for that. Strength is welcome when it has to be earned: by kills, aim, movement or a price in health.
- **Power without a cap needs a price and a clock.** Second Wind stacks for ever, but it drains life faster and falls apart as soon as the kills or the health run out. It never kills.
- **Abilities should work together:** acid on a trap, a bounce that leaves two spikes, a grapple that opens the next fight. Prefer this over a bigger number.
- **The one beam of light is Cytokine Echo.** The user asked for it; everything else stays matter.
- **A good card should feel like luck.** Commons are plainly weaker or have a price, rares change the fight. The badge names the strength (rose, cyan, gold), not a category.
- **Height is grown, not built:** shelves wind up the pillars like bracket fungus, and walls stand in pairs like folds of tissue.
- **Movement is momentum:** the player keeps speed by chaining dash, slide, jump and wall. Only something solid may take it at once. No slam, no stamina bar.
- **Guns crack, flesh bursts, the ward stays soft.** Combat sounds are close to real guns: instant, bright noise over a low thump, one voice per class. Lobby sounds stay below 1.8 kHz. Nothing squeaky or with a high pitch, ever; the generator enforces it.
- **Steps and landings are wet flesh, not concrete** (the user, 2026-12-30): a soft push, slime squeezed out, the flesh letting go. Damp was chosen, not wetter. It is noise only: small sinking tones ("bubbles") sounded like Pac-Man to the user, rising ones would squeak.
- **Gold means "shoot here".** Only the weak point of an enemy is a golden knot, so a teammate's nucleus is dark.
- **Guns are grown, not built:** muscle, bone ribs and tendon around a glowing chamber. No metal, no straight edges.
- **Everything is faceted** (the user's wish): arenas, enemies, guns, props in the hub, and the pieces and sprites of every hit, blast and death. No round, airbrushed shapes. An enemy has 330 to 870 triangles, a gun 1,000 to 2,000.
- **Each pathogen has one colour, one silhouette and one trick.** You should know from afar what to do about it: thin out, keep away, sidestep, finish both halves. The glowing knot of DNA inside is the weak point.
- **Effects are matter, not light:** flat shards, angular rings, chunks and DNA strands. A kill bursts the cell and throws its nucleoid out. No neon lines or plain spheres.
- **The Testing Lab is an experiment, and you are in the dish.** The arena is agar with colonies for cover, the light is the lens of a microscope, and somebody far bigger is watching. Organs are warm and wet; the lab is pale, dry and clean, so that enemies and effects stand out.
- **Pickups and buffs can be told apart by ear.** Each has its own cue: notes climb when you gain something, stay on one pitch when something gets ready, and growl or beat when you grow dangerous. Stacking buffs change pitch with each step (Affinity Maturation climbs, Giant Cell gets deeper). All of them stay below 450 Hz, so even the coin-like antigen pickup is never squeaky.
- **Objectives are illnesses you treat by hand:** close a wound, carry oxygen, guard a lymph node, cut out a tumor. Never a generic "capture point". Gold marks what matters now, pale rose what lies out of sight.
- **Cards are earned, not handed out.** Losing an objective costs the card but never ends the match, and the free reroll makes the next one a little better.
