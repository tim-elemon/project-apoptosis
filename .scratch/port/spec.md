# Plan: port Immune Defense to Godot (`Project: Apoptosis`)

Ten phases. Each ends with something you can play. After each one I commit and stop for your feedback. The Roblox version stays untouched and is the ground truth: when in doubt, Godot does what Roblox does.

**PC only.** No phones, no touch controls, no app stores.

**Nothing is built until you confirm this plan.**

**The first big decision is after phase 2:** you play one arena, one class and three enemies. If it doesn't feel right, we stop there and little is lost.

## How every step is built: designer, builder, picky expert

1. **Designer** writes a one-page brief before any code: what the player sees and does, layout and sizes, the numbers from the Roblox version, and the reference pictures.
2. **Builder** (me, or several helpers on separate files) builds it with tests.
3. **Expert reviewer** checks **every single step** before the next one starts, by putting the Roblox and Godot versions side by side. For steps without a picture, they compare the numbers. They start fresh each time, changes nothing and doesn't take the builder's word. They run the game, take screenshots, read the code and score three things from 1 to 10:
   - **Usability:** readable in a hectic fight, every press answers, works with mouse, keyboard and gamepad, no motion or flicker problems.
   - **Reference accuracy:** same numbers, timing, look and feel as Roblox, compared side by side. Every difference is either fixed or listed as intended.
   - **Quality:** no errors, tests that would really fail, smooth frame rate, no leftovers, no unfinished parts.
4. **Passing** needs at least 8 in all three and no serious problem. Otherwise it goes back to the designer and builder with a concrete list.
5. After three failed rounds I bring it to you with pictures instead of going in circles.
6. Neither of them can hear or feel the game. **Sound and movement feel are always your call.**

## Fixed technical choices
- **C# on .NET 10**, which Godot 4.8 requires. Checked: your C# Godot 4.8 and .NET SDK build and run it.
- **The rules are a separate plain C# project** that doesn't need Godot. Its tests run in seconds, without opening a game window.
- **One Godot unit = one Roblox stud.** All speeds, ranges and sizes stay the same numbers, so nothing has to be converted and rebalanced.
- **Playing alone is hosting a match with one player.** Rules run on the host, and each player only draws and moves themselves, as today. That way multiplayer isn't bolted on at the end.
- **Data stays data:** classes, cards, enemies, waves and all `Tuning` values become plain tables you can edit.

## Phase 0: Groundwork
1. Start Git in the project folder, with a first commit of the empty project. Then add the C# solution: game, rules and tests.
2. Create the folders: `rules`, `host`, `player`, `ui`, `arena`, `assets`, `tests`, `tools`.
3. Build a map of the Roblox code with graphify, so every helper finds the original quickly.
4. Collect the reference: screenshots of every screen, arena, enemy, gun and effect from Roblox Studio, plus a list of every feature to tick off. I do this myself in Studio.
5. Write one check command: build without warnings, all tests, a start of the game, and a scan for warnings. No commit without it.
6. Write a screenshot tool that starts any scene, waits, and saves a picture. A game window will pop up briefly when it runs.
7. Import the drawings, textures and light shaft. Rebuild all sounds with `make_sfx.py`.
8. Export all 31 Sculta sculptures again and paint them with `bake_models.py`, glow included. The lobby keeps its smooth versions, as you wanted.
9. Add the four fonts (Fredoka One, Nunito, Michroma, Roboto Mono) after checking their licenses.
10. Start a new `HANDOFF.md` with your rules, thematic decisions and lessons that still apply.

**Done when:** the check runs clean, and a test room shows every model, texture and sound.

## Phase 1: The rules, without graphics
11. Port the tables: `Tuning`, `Classes`, `Adaptations` (46 cards), `Progression` (perks, guns, ultimates), `Stages`, `Difficulty`, `Patients`, `Objectives`.
12. Port the calculations: `CombatMath`, `MoveMath`, `OrganMotion`, `WaveState`, `Boarding`, `Chips`.
13. Let the original Luau code write its results to a file, and compare the Godot results with it. This proves the numbers match.
14. Port the matching tests.

**Done when:** both versions give the same results for every table and calculation.

## Phase 2: First playable version (your decision point)
15. Movement: run, jump, auto-hop, slide, dash, wall jump and coasting, on a body that keeps its speed.
16. Heart arena: living floor, walls and ceiling with their double thump, pillars with shelves, wall pairs, spawn holes, sealed roof and floor.
17. Check that nobody gets stuck: a bot dropped at random places in the moving arena.
18. NKT: Perforin Shotgun with reload, aiming, recoil, sway and tracers, and the Grappling Hook for enemies and terrain.
19. Staph, Strep and Salmonella: swimming, steering around cover, biting, dying, weak points, health bars.
20. The organ with its health, five waves, victory and defeat.
21. Basic HUD: your original border with moving eye, tongue and tentacles, cell in the round window, ammo belt, hotbar, ability, crosshair, hit markers.
22. Main effects and sounds: shot, hit, kill, being hurt.
23. Heart lighting: color grade, fog, glow, pulsing veins, light shafts.
24. Second player on the same PC joins the match, to prove the host design early.

**Done when:** you have played it and say whether it feels right. **We only go on if you say yes.**

## Phase 3: All arenas, enemies and waves
25. Lungs and liver with their own motion, colors and sounds, and the floor that changes shape between waves.
26. Small detail: villi, capillaries, tendons, beads, bubbles.
27. The other enemies: E. coli, Klebsiella, Tuberculosis, Influenza, Aspergillus, Candida, Entamoeba, Trypanosoma, tumor cell.
28. Rescue for stuck enemies, and the rule that no hole opens near a player or the organ.
29. 15 waves with squad size and difficulty, pauses between waves, organ recovery.
30. The patient: heart trace, alarm, doctors with captions, defibrillator, reports at the end.
31. Speed test with 60 enemies.

## Phase 4: All classes and cards
32. Neutrophil: SMG, NETosis Trap, life drain, healing by kills.
33. B-Cell: sniper with scope, Clonal Strike by tap and hold, marks, antibody animation.
34. Macrophage: gun with three ammo types and the hotbar for them, Rallying Ligands.
35. NKT's remaining details, such as Swing.
36. The four level 9 guns: Glob Mortar, Acid Spray, Repeater, Double Barrel.
37. All 46 adaptations with card choice, rerolls and rarities.
38. All 23 perks and 12 ultimates.
39. A test for each card, perk and ultimate, in an ordinary wave and not only on dummies.
40. Status chips, unique pickup sounds, and all remaining combat effects.

## Phase 5: Full HUD and menus
41. Patient monitor, status chips, level strip, marks, ultimate, damage numbers, adaptation list on `V`.
42. Hurt flash with direction, low health edge with heartbeat, at most three full flashes a second.
43. Card choice, death, victory, defeat and pause screens.
44. Settings: sound, mouse, keys, field of view, and the four comfort switches. Roblox gave us part of this for free; here we build it.
45. Every screen usable with mouse, keyboard and gamepad.
46. Move your drawing list over, with the same file names, so new drawings only need to be dropped in.

## Phase 6: Objectives
47. The shared parts: announcement, panel, markers, Use key, time limit, reinforcements, reward or free reroll.
48. Second Front, Hemorrhage, Oxygen Run, Tumor.
49. Gene Splice with RNA, Nerve Relay, Plaque, Pacemaker.
50. A bot that does nothing must lose each one.

## Phase 7: Lobby, lab and progress
51. The hospital lobby: three wards with nine beds, random patients, tubes with cells and enemies, the doctors, monitors and room sounds.
52. Stepping on a bed pad with countdown, travel screen, and return to the lobby.
53. Loadout screen with the DNA helix, levels, perks and gun choice.
54. Saving on the player's own computer: DNA, choices and settings, with a backup copy in case a file breaks.
55. Testing Lab: petri dish, scientist, and the menu with enemies, cell, cards and tasks.

## Phase 8: Multiplayer for real
56. First a small test that Epic's service works without player accounts. You create a free Epic developer account for it. Then join by code, up to four players, with joining by address as a backup.
57. Everything in sync: movement, shots, enemies, traps, zones, hooks, cards, objectives, organ.
58. Joining in the lobby, leaving, a lost connection, and the host quitting, each with a clear message.
59. Tests with 2 and 4 players and artificial delay and lost data.
60. Send enemy movement sparingly, which was a known weak point on Roblox.

## Phase 9: Speed and release
61. Graphics settings from low to high, window size and fullscreen, wide and narrow screens.
62. Measure frame rate in the heaviest wave, then fix the slowest parts.
63. Windows build for friends, then the itch.io page.
64. Test that build on a second PC without Godot or .NET installed.
65. A final run by the expert through the whole feature list from step 4. Every line is ticked or named as missing.

## Phase 10: What Roblox didn't get yet
66. The 15 events, plus small, mostly good ones in waves 1 and 2 (details below).
67. Four new arenas and the lobby wards (details below).
68. Your own doctor voice lines.

## What will be different
- **No Roblox servers, accounts or matchmaking.** Friends join a player who hosts, with a code.
- **Saved progress starts at zero** and lives on each player's computer, so it can be edited by cheaters.
- **The doctors have captions but no voice at first.** Roblox made that voice for us. Your recordings replace it.
- **Small differences in light and physics** can't be avoided. The expert lists them for you.

## Risks
- **Movement feel** is the hardest part to copy, and the reason for the stop after phase 2.
- **Multiplayer** is the most work and the most likely to take longer than planned.
- **No browser version:** Godot can't export C# games to the web.
- **Weaker PCs:** the many moving arena parts may need a lighter graphics setting.

## Time and tokens
C# is wordier than GDScript, so the port alone is about 1.1–1.6 million tokens and 4–6 hours. The designer and expert rounds make that roughly **2.5–4.5 million tokens and 7–12 hours of my time**, without phase 10 and without your playtesting. It's a rough guess. I'll give you a better one after phase 2, from what it really took.

## Decided in the grilling session
**The rule**
- Copy Roblox exactly first, frozen at commit `f7501d7`. No more Roblox changes. Improvements, events and new arenas come after.
- Every difference goes on a visible list. Allowed: no phone parts, fixes for what Roblox forced on us, and the changes below.
- The designer only invents where Roblox has nothing: title screen, settings, pause menu, teammates' bodies.
- I stop for you after every phase, and once more as soon as movement works.

**Release:** free on itch.io, Windows, "Project: Apoptosis", warning for cartoon gore. 60 frames per second at 1080p on a mid-range card about five years older than an RTX 3060.

**Different from Roblox on purpose**
- Own hospital lobby, invited friends only, no strangers.
- Join by short code through Epic Online Services. Joining by address stays as a backup.
- The whole group travels together, once everyone stands on the same pad. Same for the lab.
- Friends join only in the lobby. If the host leaves, the match ends and earned DNA is saved.
- Teammates are their class's cell instead of an avatar.
- Lobby in first person with empty hands and no border. The lab keeps the border.
- Title screen: Play, Join with code, Settings, Quit. `Esc` really pauses when alone.
- Settings: volumes, mouse sensitivity, keys, field of view, graphics, window mode, reduced motion, four comfort switches.
- Doctors have captions until you record your lines. No text chat.
- Everyone starts at level zero, saved on their own PC.

**Kept:** original red border with the skinned hand, ultimate in the white teeth at the bottom left.

**Working method:** code in `git@github.com:tim-elemon/project-apoptosis.git`, pushed after every passed step. Tasks as text files in `.scratch/`. I use Studio freely, and undo temporary changes there through Git.

---

# Details for phase 10, carried over from the last plan

## Events
- **When:** never before wave 3 (except the small ones), one at a time, with at least two quiet waves in between. After that each wave has a 50% chance, so about three per match. Never twice the same, never two bad ones in a row. Harder beds get more bad ones.
- The big ones avoid objective waves. A banner names each event and its effect in the pause before it.
- **Good**
  - *Optimal Treatment:* the organ heals fully and one species is gone for good, with fewer enemies as a result.
  - *Super Immune:* small friendly cells keep joining the fight until the end of the match.
  - *Vaccination:* one species takes 50% more damage for the rest of the match.
  - *Adrenaline:* everybody moves, fires and reloads 25% faster for one wave.
  - *Transfusion:* red blood cells that heal you rain down for one wave.
- **Neutral**
  - *Seizure:* the arena thrashes, and floor and walls throw everyone around for one wave.
  - *Growth Spurt:* new pillars, shelves and walls grow and stay.
  - *Blackout:* the light goes out for one wave. Only veins, enemies and weak points glow.
  - *Side Effects:* one random buff and one random debuff until the end.
  - *Placebo:* a wonderful announcement, and nothing happens.
- **Bad**
  - *Severe Inflammation:* no gravity, the arena floods with blood and water, you swim, and the organ cannot heal for one wave. Combat sounds stay crisp.
  - *Enemy Adaptation:* one species grows a peptidoglycan shell for good. Weak point hits go through it. Only bacteria can get it, as in real life.
  - *Zebra Disease:* a mini-boss with a rare real illness, worth ten kills. One per organ: melioidosis (lungs), noma (mouth), alveolar echinococcosis (liver), Weil's disease (kidneys), Whipple's disease (heart), Naegleria (brain), Acanthamoeba (eyes). They share three ways of fighting: charger, splitter, shooter.
  - *Misdiagnosis:* for one wave the enemies of another organ show up.
  - *Ulcer:* acid pools open in the floor and stay.
- If somebody has turned arena movement off, Seizure is swapped for another event.

## Arenas and lobby
- **First a cleanup:** the three organs are hard-wired in seven files. I move each organ's shape, motion, colors and sounds into one entry, checking that the old three stay the same. Then a new organ is mostly one new entry.
- **Mouth (easy):** the tongue is a rolling floor, teeth are cover and walls to jump between, and the ceiling gulps.
- **Kidneys (medium):** a bean shape with pyramids to climb and tubes whose current pushes you along.
- **Brain (hard):** deep folds as trenches and high ridges, with sparks running through the tissue.
- **Eyes (bonus):** a small round arena under a giant lens, 5 waves, at most one event. It is so short that its objectives come on waves 2 and 4.
- The new organs use the enemies we have, each with a true illness: strep throat, kidney infection, meningitis, fungal keratitis. No new regular enemies except the tumor.
- **Lobby:** three wards, Easy, Medium and Hard, with the two organs of each facing each other across the hall. Eyes gets a small bay near the entrance. That avoids a very long corridor.
