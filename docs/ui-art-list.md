# UI drawings to make

Everything below is still built from plain boxes, bars and fonts. Draw what you like, in any order, and drop the files into `assets/ui/` under the names given. Tell me when some are in. I wire them to the game and make them move.

**Already yours and finished:** cell integrity (six states), ability ready and down, weapon slot and selected slot, ammo belt and bullets.

## How to draw them

- **PNG with a transparent background.** The canvas sizes are about 3 times the size on screen, so lines stay crisp.
- **No text and no numbers in the drawings.** The game writes those, so they can change. Leave the marked area calm and dark.
- **Layers and states of one thing share one canvas size** and line up exactly, like your two ammo belt files.
- **Leave about 12 px empty at every edge.** The drawings wriggle and would be cut off otherwise.
- **Grey-white where the colour changes in the game.** I tint those. Everything else in its real colours.
- **Style:** thick uneven ink lines and wet flesh inside the body. The lobby screens (part 4) are cold, clean and medical, with the same ink line.

## 1. Always on screen in a fight (start here)

| # | What | Files | Canvas | What I do with it |
|---|---|---|---|---|
| 0 | **Screen border** (yours, in the game) | `borderleft.png`, `borderright.png` | 960 x 1080 each | Shown whole and stretched to the screen, in its own colours with a hint of your class. The iris, tongue and tentacles move: after changing the drawing I run `cut_border.py` and upload again. Your cell sits in the round window, the ultimate between the teeth |
| 1 | **Patient monitor** | `organbar_frame.png` flesh frame with an open channel, and a calm spot at the right end for the pulse number | 1560 x 200 | Sits top centre and squirms, harder as the organ weakens. I draw the live heart trace in the channel |
| | | `organbar_fill.png` blood or tissue filling the whole channel | 1560 x 200 | Cut off from the right as health drops; tinted pale, then dark red |
| | | `organbar_damage.png` cracks and wounds over the whole bar | 1560 x 200 | Fades in as health is lost |
| 2 | **Organ icons** | `organ_heart.png`, `organ_lungs.png`, `organ_liver.png`; later also `organ_mouth.png`, `organ_kidneys.png`, `organ_brain.png`, `organ_eyes.png` | 256 x 256 | At the left end of the bar; beats, breathes or churns with the arena |
| 3 | **Enemies left** | `enemycount.png` a small germ or blob, calm in the middle | 320 x 200 | The number goes on it; it jumps when an enemy dies |
| 4 | **Crosshair** | `crosshair_rifle.png`, `crosshair_smg.png`, `crosshair_sniper.png`, `crosshair_shotgun.png` in grey-white | 192 x 192 | Opens with recoil, tinted by ammo type |
| 5 | **Hit marker** | `hit.png`, `hit_weak.png`, `hit_kill.png` | 192 x 192 | Pops and turns on every hit |
| 6 | **Dash charges** | `dash_full.png`, `dash_empty.png` one droplet | 64 x 64 | One per dash; refills by growing |
| 6b | **Damage digits** (new) | `digits.png` the digits 0 to 9 in one row, grey-white with a thick ink line, each in a 96 px cell | 960 x 128 | Pop out of the enemies you hit; tinted, gold on weak points |
| 7 | **Enemy health bar** | `enemybar_frame.png`, `enemybar_fill.png` (grey-white) | 512 x 96 | Floats over each enemy; the fill shrinks and is tinted |

## 2. Now and then in a fight

| # | What | Files | Canvas | What I do with it |
|---|---|---|---|---|
| 8 | **Adaptation card** | `card.png`, `card_selected.png` with a calm middle | 642 x 720 | Three side by side; the chosen one swells |
| 9 | **Card icons** | `trait_survival.png`, `trait_ability.png`, `trait_control.png`, `trait_offense.png`, `trait_reload.png`, `trait_synergy.png` | 192 x 192 | One per card, by kind |
| 10 | **Adaptation list** | `list_panel.png` | 642 x 900 | Left edge; grows with the number of adaptations |
| 11 | **Sniper scope** | `scope.png` a ring, clear in the middle, dark outside | 1080 x 1080 | Fills the screen height; the ring tightens as you aim |
| 12 | **Rally buff** | `rally.png` | 660 x 100 | Under the organ bar; empties as the buff runs out |
| 13 | **Hurt edge** | `hurt_vignette.png` flesh or blood creeping in, clear in the middle | 1920 x 1080 | New. Fades in with damage, beats when you are nearly dead |
| 13a | **Hit direction** (new) | `hurt_side.png` torn flesh along the top edge, clear below | 1920 x 1080 | Turned to the side a hit came from |
| 13b | **Patient alert** | `patient_alert.png` | 1160 x 130 | Under the monitor: PATIENT CRITICAL, CARDIAC ARREST; beats with the pulse |
| 14 | **Key caps** | `keycap.png` | 96 x 80 | Behind F, 1, 2 and 3 |
| 14b | **Status chips** | `chip_<card>.png`, for example `chip_engulf.png`; as many or few as you like | 128 x 128 | Round, in the row above the ability. Emoji stand in for them now; the names are in `rules/Chips.cs` |
| 14c | **Ultimate button** (new) | `ultimate_ready.png`, `ultimate_down.png`, the round sister of the ability button, calm in the middle | 256 x 256 | Between the teeth of the border. It fills from the bottom while it recovers and glows gold while the ultimate runs |
| 14d | **Ultimate pictures** (new) | `ult_<name>.png`, for example `ult_fever.png`; twelve in all, as many or few as you like: fever, swallow, regenerate, great_net, swarm_call, overdrive, antibody_storm, plasma_turret, perfect_match, death_grip, rip_cord, execution | 192 x 192 | In the middle of the button |
| 14e | **Level strip** (new) | `dna_strip.png` a small capsule, empty at the left, calm at the right | 450 x 84 | Above the cell integrity. I draw the turning DNA in it and write the level |
| 14f | **Level up note** (new) | `levelup.png` | 1290 x 186 | Drops in from the top when a class gains a level |
| 14g | **Mark slots** (new, B-Cell) | `mark_slot.png`, `mark_slot_full.png` in grey-white | 180 x 60 | Three or four beside the level strip. The name of the marked species goes on it |
| 14h | **Mark on an enemy** (new, B-Cell) | `mark_enemy.png` in grey-white | 96 x 96 | Floats over every marked enemy, seen through walls |
| 14i | **Hold bar** (new, B-Cell) | `hold_frame.png`, `hold_fill.png` | 192 x 36 | Under the crosshair while you hold Clonal Strike |
| 14j | **Weak point ring** (new) | `weak_ring.png` in grey-white | 192 x 192 | On every weak point during Perfect Match, seen through walls |
| 14k | **Doctor caption** (new) | `caption.png` a soft dark strip, calm in the middle | 1560 x 66 | Under the monitor while the doctors speak; until then it is only outlined text |

### For the objectives and events (being built now, step by step)

| # | What | Files | Canvas | What I do with it |
|---|---|---|---|---|
| O1 | **Objective panel** (in the game now) | `objective_panel.png` with a calm middle | 1050 x 180 | Under the patient monitor. I write the name, the task and the time; a thin bar at the bottom empties |
| O2 | **Objective icons** | `obj_second_front.png`, `obj_hemorrhage.png`, `obj_oxygen_run.png`, `obj_tumor.png`, `obj_gene_splice.png`, `obj_nerve_relay.png`, `obj_plaque.png`, `obj_pacemaker.png` | 192 x 192 | In the panel and on the markers |
| O3 | **Marker** (in the game now) | `marker.png` in grey-white, pointing down | 128 x 160 | Floats over holes, nodes and terminals, seen through walls; waits at the edge of the screen when the place is behind you |
| O4 | **Use button** (in the game now) | `use.png`, and `use_fill.png` the same shape, full | 690 x 126 each | Under the crosshair at something you can use, with the words on it: "[E] CLOSE THE WOUND". The full one is uncovered from the left while you hold |
| O5 | **What you carry** | `carry_cell.png` a red blood cell | 256 x 256 | Above the ability while you carry it. For now you only see the 3D cell in front of you |
| O6 | **Health on a marker** (in the game now) | `mark_frame.png`, `mark_fill.png` in grey-white | 222 x 24 each | Under the marker of the lymph node, a wound you are shooting shut, a plaque, the pacemaker (its progress) and the next nerve (how long the signal still lasts) |
| O7 | **Bases of the Gene Splice** (in the game now) | `base_a.png`, `base_t.png`, `base_c.png`, `base_g.png` | 160 x 160 each | They float over the four bases in the arena, instead of plain letters. A and T must look like partners (I use gold and orange), and so must C and G (blue and green). These may contain their letter. There is no puzzle panel any more: you run between the bases |
| E1 | **Event banners** | `event_good.png`, `event_neutral.png`, `event_bad.png` | 1500 x 420 | Swells in between two waves. I write the name and what it does |
| E2 | **Event icons** | `ev_<name>.png`: optimal_treatment, super_immune, vaccination, adrenaline, transfusion, seizure, growth_spurt, blackout, side_effects, placebo, inflammation, adaptation, zebra, misdiagnosis, ulcer | 256 x 256 | On the banner, and small beside the monitor while the event lasts |
| E3 | **Boss health bar** | `boss_frame.png`, `boss_fill.png` | 1500 x 150 | For the Zebra Disease. The name goes above it |
| E4 | **Under water** | `flood.png` ripples and bubbles at the edges, clear in the middle | 1920 x 1080 | Over the picture during Severe Inflammation |

## 3. Full screens

| # | What | Files | Canvas | What I do with it |
|---|---|---|---|---|
| 15 | **Victory** | `end_victory.png` | 1470 x 900 | Title and patient line go in the calm area |
| 16 | **Defeat** | `end_defeat.png` the same shape, dead | 1470 x 900 | Shown with the flatline sound; I draw the flat trace live across it |
| 17 | **You died** | `death_panel.png` | 1260 x 440 | Respawn timer in the middle |
| 18 | **Travel screen** | `travel_bg.png` a vein or needle to fly through | 1920 x 1080 | Behind "Entering patient…"; slowly zooms in |
| 19 | **Button** | `button.png`, `button_pressed.png` in grey-white | 600 x 160 | Used for every button; tinted |

## 4. Lobby and lab screens (medical style)

| # | What | Files | Canvas | What I do with it |
|---|---|---|---|---|
| 20 | **Patient board** | `chart_board.png` | 1240 x 740 | Above each bed: name, illnesses and countdown |
| 21 | **Waiting pad** | `pad.png` a round floor marking in grey-white | 1024 x 1024 | On the floor at each bed; turns, and fills with the countdown |
| 22 | **Ward signs** | `ward_heart.png`, `ward_lungs.png`, `ward_liver.png`; later also `ward_mouth.png`, `ward_kidneys.png`, `ward_brain.png`, `ward_eyes.png` | 900 x 160 | Hang over each ward |
| 23 | **Tube plate** | `tube_plate.png` | 840 x 420 | In front of each cell and enemy tube |
| 24 | **Class menu** | `menu_panel.png` | 1960 x 1024 | Dr. Ryan's comparison, and Dr. Bernstein's organ scan |
| 25 | **Class portraits** | `portrait_macrophage.png`, `portrait_neutrophil.png`, `portrait_bcell.png`, `portrait_nkt.png` | 512 x 512 | In the class menu |
| 26 | **Testing Lab panel** (changed) | `lab_panel.png` tall, calm inside | 1320 x 1920 | Now stands at the left edge. The old wide size is not needed any more |
| 26b | **Lab tabs and switches** (new) | `lab_tab.png`, `lab_button.png`, `lab_row.png` in grey-white | 405 x 108, 405 x 90, 1200 x 150 | Tabs at the top; species, amounts and switches; the wide rows of perks and cards. Tinted while on |
| 26c | **Leave button** (new) | `leave.png`, `leave_fill.png` | 1236 x 114 | The fill runs across while you hold it |
| 26d | **Loadout screen** (new) | `loadout_panel.png` | 2892 x 1530 | Cell tubes and Dr. Ryan open it. I draw the big DNA strand at the left |
| 26e | **Level nodes** (new) | `node.png`, `node_locked.png`, `node_selected.png` in grey-white | 216 x 174 | Ten in a row, one per level |
| 26f | **Perk card** (new) | `perk_card.png`, `perk_card_selected.png` in grey-white | 756 x 618 | Three side by side under the levels |
| 26g | **Comfort panel** (changed) | `comfort_panel.png` | 1290 x 660 | Four switches at the bottom of the lobby screen |
| 27 | **Wall posters** | `poster_1.png` and on, anything you like | 1300 x 540 | On the walls; these may contain text |
