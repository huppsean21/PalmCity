# PalmCity acceptance criteria

Status: draft 1, 1 Dec 2026 (America/Boise). Text only. No Rockstar, GTA or mod footage or assets are in this file or in the repo; every clip is a link used as **reference only**.

Michael's rule (1 Dec 2026, 11:17 MT): *use these as minimum acceptance criteria for each mechanic, not just visual inspiration.* A mechanic is **done** only when (1) every criterion below for its phase passes its automated smoke check, **and** (2) a side-by-side video of PalmCity next to the reference clip has been watched by eye and looks at least as good as San Andreas (and better than Vice City). Passing tests alone never closes a mechanic.

## Sources

| Source | What it gives |
|---|---|
| Guide 1, "Gameplay & visual reference guide" (Palm City Stories) | police, pedestrians, driving, bikes, death and arrest, night and weather, quality targets |
| Guide 2, "Phone & social gameplay" | phone, contacts, dating, affection, NPC personality, minimum checklist |
| Guide 3, "Expanded development guide" | traversal, melee, gunplay, vehicle damage and ownership, living city, interiors, progression, phone apps, multiplayer, immersion, 3-phase roadmap, reference games |
| Michael's clips (t137u, t138u) | jump/fall, fight, run/stamina, climb, swim, vehicle theft, aim at police, three crash comparisons |
| `palmcity-ref/movement_refs.md` | beat-by-beat breakdown of the first four clips (reused, not repeated here) |
| `Assets/Scripts/Smoke*.cs` on the open branches | the existing automated checks (482 distinct check names across the branches on 1 Dec 2026) |

The three PDFs are saved beside this file in `palmcity-ref/`. Their own scope notes say they are proposed checklists, not audits, and their search links are unverified; the clip picks below are mine, from titles, lengths and chapters (and, for Michael's own clips, from contact sheets I made with time stamps).

## How to read a criterion

Sections are grouped under their phase, but the **Ph tag on each row wins**: a few rows inside a Phase 1 section are tagged P2 or P3 (for example hotwiring, rebinding controls, sandstorms) and a few inside Phase 2 are tagged P3 (business ownership).

Each row: **ID | Phase | Status | Must-have, stated measurably | Smoke check**.

- **Phase** follows guide 3's roadmap. **P1** responsive movement, combat, driving, police, basic NPC reactions, save/load and multiplayer foundations. **P2** phone, recurring NPC identities, dating, interiors, economy and customization. **P3** richer NPC schedules, emergent encounters, business ownership and environmental polish.
- **Status** is measured against the code on the open branches' heads on 1 Dec 2026 (not just `main`, which is only the first commit). **EXISTING**: a smoke check for it exists on some branch. **PARTIAL**: some of it is built or checked, not all. **MISSING**: no code or no check. Many branches are still unmerged PRs; "existing" means "will exist once Sean merges", and the branch is named where it matters. In-flight work that is not pushed yet (the car crash and damage rewrite in GR-20, and the movement fall/tumble work in GR-13) is **not** counted.
- **Smoke check**: `E:` quotes an existing check name (branch in brackets). `NEW:` is a proposed check name for `SmokeTest*.cs`, written as `Section: what it asserts`. Every NEW check must fail on the current code before the feature lands, and a check may never be loosened to pass.
- Numbers are starting values taken from the reference clips and the constants already in the game. They can be changed only after a side-by-side shows the new number looks closer to the reference.
- **Visual** lines are the by-eye requirement, judged against the clip named. A check cannot satisfy them.

## Rules that apply to every section

1. **Content.** Adults only. Nothing beyond kissing is shown on screen; anything sexual fades to black with suggestive audio and no pain sounds. No on-screen oral sex and no Hot Coffee-style minigame. All other rules from the project's CREDITS and content notes stay in force (slurs banned except the agreed in-group use in the agreed districts).
2. **Originality.** Clips are for observing behaviour. No GTA, Rockstar or mod assets, voices, music or footage in the repo. Phone UI, animations, HUD and death and arrest presentation are original.
3. **Controller.** Every on-foot, vehicle and phone action works with a gamepad (the gamepad checks on `fix/known-issues` are the pattern).
4. **Multiplayer.** See section P1-12: server authority, and replication of NPCs, vehicles, damage, police and weather, is a requirement of every gameplay mechanic here, not a later add-on. Each mechanic's checks must also pass with a second client attached (once the netcode exists) or against the `PlayerState` authority API until then.
5. **Targeted tests.** Run the checks for the section you changed, then the whole smoke once per batch before a PR.

## Quality targets (from guide 1, made testable)

| Area | Target | How it is judged |
|---|---|---|
| Police and pedestrian AI | San Andreas or better | P1-08, P1-09 checks plus side-by-side with R11, R14, R15 |
| Driving | San Andreas arcade handling | P1-04 checks plus side-by-side with R17 |
| Collision physics | Between San Andreas and GTA IV | P1-06 checks plus side-by-side with R08, R09, R10, R25 |
| Character models | Enhanced PS2-era graphics | By eye only (characters are on hold; world first) |
| Lighting and weather | Modernized Vice City / modded San Andreas | P1-13 plus side-by-side with R20, R21 |
| World atmosphere | GTA VI-inspired Miami | By eye with R21 and R20 night and rain |
| Multiplayer | Synchronized NPCs, vehicles and physics | P1-12 |

## Reference clips

"Mac" = copy under `/Users/iconaagent/PalmCity-box/palmcity-ref/movement-refs/`. Time stamps for Michael's clips come from my own time-stamped contact sheets. Everything else is a **candidate** chosen from title, length and uploader chapters; none has been watched frame by frame yet, so each must be watched before it is cited as formal evidence (the guides say the same).

| ID | Clip (YouTube id) | Length | Use (time stamps) |
|---|---|---|---|
| R01 | Jump and fall `WkuHqTOt2bs` (Mac `jump_fall.mp4`) | 9.5 s | 1.0-1.4 walk to edge; 1.4-2.2 takeoff; 2.2-7.0 tumble; ~7.0-7.3 impact; 7.3-8.0 crumple; 8.0-9.5 death lie |
| R02 | Fight `a235CRGJ3U0` (Mac `fight.mp4`) | 13.9 s | 1-7 jab/cross/hook; 7-11 knockdown; 11-14 body stays, CJ walks off |
| R03 | Run and stamina `k8-YetuUVSw` (Mac `run_stamina.mp4`) | 61.6 s | SA section ~19-32: sprint gait, then tired pose |
| R04 | Climb and vault `wIDVdhLlxT4` (Mac `climb.mp4`) | 43.9 s | SA vault ~20-32 (reach, vault, drop, keep running) |
| R05 | Swimming `v7yKtUo5q44` (Mac `swim.mp4`) | 18:02 | surface stroke visible from behind ~2:00 and ~4:00-4:30; murky underwater 5:00-13:30; shore and exit ~1:30, 8:30-9:30; dock 14:00. One long SA swim with no commentary; times are from a 30 s sheet |
| R06 | NPC car theft `_IoP3arZr4Q` (Mac `car_enter.mp4`) | 20 s | **Correction: this clip is "what happens if you leave your car alone": criminal NPCs steal parked cars.** 0-3 NPC opens a parked car's door; 8-10 steals the player's own car; 14-17 steals a bike from an open garage. It is not the player's enter/exit animation; see R22 |
| R07 | Aim at police `SYz-AdR4aI4` (Mac `aim_shoot.mp4`) | 28.9 s | SA 10-13: one star, the cop holds his ground; VC 6-9; IV 14-17 cop arrests; V 17-20 three stars, cop fires back |
| R08 | High-speed crashes `zOMmc8RzhgY` (Mac `car_damage_1.mp4`) | 58.3 s | car hits pedestrian: SA 12-17; IV 28-38 (thrown, tumbles, gets up ~36); V 42-48 |
| R09 | Reverse into a pole `FfHUWQDCZDg` (Mac `car_damage_2.mp4`) | 46 s | SA 14-19 dented boot and cracked rear glass; IV 30-36 heavy crumple; V 38-44 |
| R10 | Shoot a parked car `1jPgR4k7v8U` (Mac `car_damage_3.mp4`) | 51.3 s | V 6-10 windows crack and shatter; VC 18-20 car catches fire; V 22-30 hood and glass; V 38-40 burning wreck; VI 42-50 explosion |
| R11 | 6-star rampage `335nSlfrUf0` (PDF) | 21:53 | 0:00-4:40 building wanted level and six stars; 4:40-7:20 helicopter chase; 7:20-10:20 escape; 10:20 on-foot shootout; 19:58 and 20:35 escape tricks (Pay 'N' Spray) |
| R12 | Busted compilation `DUAbCWFuWW0` (BLG, replaces the PDF's videoclip.bg link) | 9:59 | whole clip: pulled from car, hands up, cuffed, fine, station respawn |
| R13 | Evolution of 6-star chases `zCMMcsVan-E` | 11:40 | SA 4:23-7:02 against III (0:00), VC (2:18), IV (7:02), V (9:17) |
| R14 | 25 details and physics `4uacSkOdlqk` (PDF) | 33:33 | 11:46 pedestrian feels threatened if you keep bumping; 13:31 people admire a sports car; 12:38 driving skill changes driving; 16:52 voice lines; 24:02 tapping sprint; 26:39 rival gang vandalizes a car; 30:33 passenger lines when running people over; 0:00 slim, buff and fat |
| R15 | NPCs fighting back `nQC_Ddev-Ys` (Dankito, part 4) | 4:16 | pedestrians fighting back and fleeing; candidate, second `oo2ZvRgzadk` |
| R16 | Hit by car `p-JTSUwvumo` (SA, 17 s) with R08 IV 28-38 | 17 s | SA pedestrian reaction against IV ragdoll |
| R17 | Driving `QSZIoDNVjmo` (SA driving school, no commentary), `nSJUo6AwTw8` (SA drift), `JtmBUhmfJHE` (Infernus) | 7:31 / 1:38 / 4:43 | handling, handbrake turns, chase camera |
| R18 | Bikes `xAMc4I5W6HU` (NRG stunts), `9efsizlD_QA` (bike falls), `4TSTfhVNpCE` (BMX SA vs V) | 3:14 / 1:57 / 4:45 | lean, wheelie, jump; ejection; pedal and hop |
| R19 | Wasted and Busted `_HhNMT-Nh1Q` (PDF; **actually "Wasted Compilation #2", plain SA, not modded**), `SAEZ4NnCvYI` (Wasted evolution), `-yG0ZEjeySc` (Busted evolution) | 13:08 / 1:52 / 1:47 | slow-mo fall, desaturate, caption, hospital or station respawn |
| R20 | Weather showcase `ceG8Gq7yPAg` (PDF) | 10:26 | 0:00 rain; 1:30 sandstorm; 2:46 sunny; 3:22 fog; 4:18 rainstorm; 6:05 foggy night; 7:25 time-lapse; 8:56 rainy night drive. Also `DuFTlBL8Mys` (RenderHook night and rain, 3:57), `kNiOpksYVOs` (Project2DFX, 22:04), `RfJIhNURUc8` (Vice City night cruise, 3:57; stands in for the guide's "Nextgen Edition" search, which found nothing usable) |
| R21 | World visuals benchmark `kqQoBjroPD0` | n/a | the modded-SA benchmark Michael set earlier |
| R22 | SA carjacking `101dfTTsATI` (31 s) and `3rnaOYww1s0` (carjacking logic across games, 13:27) | | player pulls a driver out; NPC resistance |
| R23 | SA melee `FbH_T9MZ_gw` (gyms and fight moves, 4:42), `rnyTuswB-f8` (fighting styles compared, 8:35), `X2NLQtkUoXI` (boxing, kung fu, kickboxing, 3:48) | | styles, block, grapple |
| R24 | Cover and drive-by `CBycFbd3kCQ` (GTA V drive-by, 1:12), `WfyWTk7J4Q4` (GTA IV shootout, 5:51) | | cover, shooting from a car |
| R25 | Car damage depth `7dMu6b0JqCQ` (IV deformation, 4:02), `Oguxispj_Lw` (V vs IV damage, 11:27) | | dents, glass, panels |
| R26 | Garage `YomAgIDV-Wo` (full customization, 8:47), `ENmUAdLip98` (lowriders, 14:05) | | paint, parts, repair |
| R27 | Emergency services `mhW5oytEQEQ` (V, 19:26), `LCxA_0CkdxI` (2:17) | | ambulance, fire, police response |
| R28 | Random events `zKu5l_drJiE` (V, 1:38:48), `wQfvgYEKTvc` (12:04) | | robbery, stranded motorist, fight |
| R29 | NPC routines `MrUJJgppMn4` (follow an NPC all day, 8:43), `NRNccBqswoQ` (54:27) | | work, eat, sleep loops |
| R30 | Interiors: gym `FbH_T9MZ_gw`, clothes and barber `46INw2_Zblg` (6:43) and `ak_6c030P38` (14:15), safehouses `-AxQlniU0Yk` (17:56), bowling `gMVJ9a6RWIU` (10:08), pool `Vzd-7XCugQ0` (9:09). **No usable arcade or nightclub clip found.** | | |
| R31 | Progression `S29tXit0tOY` (slim, buff, fat, 6:06), `K7cR4U5KJ00` (stats, 8:29), `kSJ6_WfJUKk` (stamina, 15:44) | | |
| R32 | Appearance and tattoos `kSQWoDskfWk` (V customization, 6:36) | | |
| R33 | Business `v7dq35V0gm8`, `Q_sCxTyxMX0` (VCS empire building, 25:27) | | |
| R34 | Phone: GTA V `gS4JGrA9QAI` (texts, 3:21), `RhNVDyH_v-A` (texts and calls, 32:24); Cyberpunk `ahb6LJ0hkhs` (Panam texts, 2:50:07), `y7gIOy3nn7A` (reply choices, 37:43). **No usable clip of the GTA V app list (GPS, camera, bank) was found; the search only returns phone-port videos.** | | |
| R35 | Meeting NPCs: RDR2 greet and antagonize `wOOilDCwYS4` (15:50), `ppqSHWTUIuU` (1:03); GTA IV girlfriends guide `_l7wJgCyahQ` (PDF direct, 3:29:32). **No usable "exchange numbers in GTA RP" clip found.** | | GTA IV chapters: 1:36 Michelle introduction; 2:56 Michelle activities; 20:36 her calls; 1:01:26 online dating; 1:02:10 Carmen introduction; 1:05:03 Carmen activities; 1:38:06 Carmen messages and calls (98:06); 2:25:20 Alex messages and calls (145:20) |
| R36 | SA dates: `ERivo1pKsY4` (3:47 date activities; 5:41 jealous girlfriends; 6:58 bonuses; 8:40 Denise), `TvSaSwGR1XY` (Denise, 14:48), `23STP1OaVpc` (bad date, 16 s), `Rmw17jUY1rE` (kiss, 1:20) | | |
| R37 | Cyberpunk hangouts `hoPUY5uz7Fo` (6:32), `tn-rHeaPWKs` (7:50) | | |
| R38 | Sims 4 affection: `DfI9GrYJEQc` (kisses and interactions, 14:19), `fCZGq86UQ5s` (Lovestruck features, 14:42), `wf2DFFG80YQ` (hand-in-hand walk, 31 s, fan animation) | | |
| R39 | GTA IV calls (includes cut content; inspiration only) `b0ivC6Rwfw8` (PDF) | 51:03 | |
| R40 | Multiplayer: proximity voice `yVR5xwtUQxw` (17:39) and `8qUIEM1bTzA` (RP, 3:26:13); gifting vehicles `HML9OlJqQrY` (2:46) | | |
| R41 | Cheats `EfImVFJsJYo` (all SA cheats demo, 11:02) | | |
| R42 | Street details: traffic, trains `9coTt1BHNbU` (2:12), `656epkV1NAw` (12:39); weather and physics details `0941WDtJyxo` (IV vs RDR2, 10:10), `LEABdZA98EM` (8:14) | | |
| R43 | Honor and NPC reactions RDR2 `VevVwox76kA` (3:10), `A4pdNI6q6OQ`; Watch Dogs 2 `YvysoKZ_WV0` (NPC day in the life, 12:11) | | |

# PHASE 1: movement, combat, driving, police, basic NPC reactions, save/load, multiplayer foundations

## P1-01 Traversal: run, stamina, jump, fall, vault, climb, swim, dive, cover

Refs: R01, R03, R04, R05, `movement_refs.md`. San Andreas is the minimum; IV and V are the direction after SA is matched.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| TRV-01 | P1 | EXISTING | Sprint gait is a real run: trunk leans 15-32 degrees, planted foot slides under 10% (walk and run) and 25% (sprint); speeds walk 1.6, jog 5.7, sprint held 6.7, tapped 9.4 m/s | E: `sprint: the trunk leans into the run like San Andreas (hips to neck 15-32 degrees forward)`, `player steps match ground speed (planted foot slide under 10% at walk and run, 25% at sprint)`, `on foot paces match San Andreas: walk 1.6, jog 5.7, sprint held 6.7, tapped 9.4 m/s` [movement, density] |
| TRV-02 | P1 | PARTIAL | Running into a car or wall stops the run within 0.2 s and plays a bump; legs do not keep pumping on the spot | NEW: `Move: running into a car stops the stride (animation speed under 0.3 of run) within 0.2 s` |
| TRV-03 | P1 | PARTIAL | Out of stamina: sprint **stops**, winded pose 3-4 s (hands on knees or hips, per what R03 shows at the SA section), then walk or jog only until breath is back above 30% | E (partial): `sprinting uses up breath: flat out it runs out in 3-8 s, then only a jog` [movement] checks the drain and the jog cap only. NEW: `Move: breath empty enters the winded pose for 3-4 s with the sprint input ignored, then returns to idle`, `Move: sprint is refused until breath is over 30%` |
| TRV-04 | P1 | PARTIAL | Starting and stopping have weight: 0.2-0.6 s each, under 1.5 m to stop from a jog; 180 degree turn at a jog in 0.2-0.6 s | E: `starting and stopping have a little weight...`, `turning round at a jog is snappy, not instant` [movement] |
| TRV-05 | P1 | PARTIAL | Camera on foot has give: spring lag, bob, lens widens in a sprint, sits 5-6 m back; never a locked offset | E: `sprinting widens the lens a touch with a subtle shake, then it settles` [movement]. NEW: `Cam: camera trails the player by 0.1-0.4 s on a 90 degree turn (not locked to the root)` |
| TRV-06 | P1 | MISSING | Jump has a takeoff (knee up, arms up) and a short-fall landing: knees bend, a beat of recovery, health loss scales with height | NEW: `Jump: takeoff pose plays before the feet leave the ground`, `Jump: a 2 m drop costs health and plays the hard-landing state, a 0.5 m drop costs none` |
| TRV-07 | P1 | MISSING | Long fall (over about 8 m): jump pose is dropped, the body tumbles and windmills for the whole fall, then crumples on impact into a death lie; camera pulls back and looks down, cuts to a hold on the body | NEW: `Fall: a 19 m fall plays the tumble state (angular speed over 90 degrees/s on the trunk), not a rigid pose`, `Fall: fatal landing ends in the crumple then the lie, never a loose balloon within 0.5 s` |
| TRV-08 | P1 | EXISTING | A long fall widens the lens and shakes it harder, then settles | E: `a long fall widens the lens and shakes it harder, then it settles on landing` [movement] |
| TRV-09 | P1 | MISSING | Vault: a 1.0-1.3 m wall is vaulted in 0.8-1.2 s: hands plant on the lip, one knee up, body over, lands moving and keeps the run. A wall over about 1.8 m is not vaultable and the player just stands | NEW: `Vault: sprinting at a 1.2 m wall ends on the far side within 1.2 s with speed over 3 m/s`, `Vault: hands are within 10 cm of the lip during the hang`, `Vault: a 2.2 m wall is refused (no jump spam)` |
| TRV-10 | P1 | MISSING | Climb (mantle) a 1.8-2.2 m wall or fence with both hands on the lip (SA minimum is the low vault; the mantle is the IV target) | NEW: `Climb: a 2 m ledge is mounted in 1.5-2.5 s, feet end on top` |
| TRV-11 | P1 | EXISTING | Swimming: breaststroke at the surface about 1.9 m/s, crawl when sprinting about 3.4 m/s, head and shoulders out; wading is safe | E: `walking into deep water: swimming breaststroke at the surface (~1.9 m/s)`, `sprint in the water: the front crawl, faster (~3.4 m/s)`, `swimming at the surface: the head and shoulders are out of the water...` [movement] |
| TRV-12 | P1 | EXISTING | Entry splash, spray from strokes, foam wake, surfacing with a splash ring and head shake, climbing out onto the beach | E: `swimming at the surface throws up spray...`, `surfacing like San Andreas...`, `he shakes the water off his head after surfacing`, `swimming to the shore climbs out onto the beach and walks on` [movement] |
| TRV-13 | P1 | EXISTING | Dive: swim down, murky blue-green view over sand with weed and rocks, breath runs out at its rate and then hurts, letting go floats up | E: `diving: under water, swimming down, breath running out at its rate`, `under water the view turns murky blue-green...`, `out of breath under water hurts...` [movement] |
| TRV-14 | P1 | PARTIAL | A dive from height (bridge, pier) plays a dive pose and enters the water head first without damage under 15 m | NEW: `Dive: jumping from a 6 m pier into water costs no health and plays the dive pose` |
| TRV-15 | P1 | EXISTING | Cover: snap to a wall, slide along it, pop up to shoot, lean out, leave by pulling away; thin trees and passers-by are not valid cover | E: the four `cover:` checks [movement]. NEW: `Cover: a tree under 0.6 m wide is not valid cover` |
| TRV-16 | P1 | MISSING | People in the water: no idle NPC floats under it; falling off the world respawns | E: `respawn when falling out of the world` [movement]. NEW: `Swim: no pedestrian is idle below the surface` |

Visual: PalmCity run, stamina, fall, vault and swim each beside R03 (SA section), R01, R04 (SA section) and R05, same camera distance. The character must not look like skating; the tumble must read as a tumble.

## P1-02 Melee: punch, kick, block, dodge, grapple, fighting styles, hit reactions

Refs: R02, R23, `movement_refs.md` section 2.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| MEL-01 | P1 | EXISTING | Combo jab, cross, hook on presses in the window (0.43 s, 0.77 s); pressing too late restarts with a jab; each hit does 9, 13.5, 22.5; the hook knocks down | E: `the combo chains jab, cross, hook...`, `pressing too late starts the combo over with a jab`, `each hit registers its damage (9, 13.5, 22.5) and the hook knocks down` [movement] |
| MEL-02 | P1 | PARTIAL | Each punch has a chamber (0.1-0.2 s wind-up) and a follow-through; the hook is slower than the jab | NEW: `Melee: jab, cross and hook each have a wind-up phase before the hit frame (jab 0.08-0.15 s, hook 0.18-0.3 s)` |
| MEL-03 | P1 | EXISTING | A punched body gives way away from the fist, takes a stumbling step; knocked-down people lie about 3 s then get up | E: `a punched body gives way away from the fist...`, `a blow knocks the body back a stumbling step...`, `someone knocked down gets back up (about 3 s on the ground...)` [movement] |
| MEL-04 | P1 | EXISTING | Kick and stomp: kick 20 x 1.5, knocks down; stomp 25 x 1.5 on someone lying | E: `a kick lands (20 x 1.5)...`, `a stomp lands on someone on the ground...` [movement] |
| MEL-05 | P1 | EXISTING | Block: locked on and holding jump, fists up, a punch does a quarter of its harm | E: `block: locked on and holding jump...` [movement] |
| MEL-06 | P1 | MISSING | Dodge: a sidestep or duck with 0.3-0.5 s of invulnerability to melee, cooldown 0.6 s | NEW: `Melee: dodge input avoids a punch thrown at the dodge start, and not one thrown 0.5 s later` |
| MEL-07 | P1 | MISSING | Grapple: grab an NPC within 1.2 m, throw or hold for 1-2 s, victim animated and released cleanly | NEW: `Melee: grapple moves both bodies in sync and ends with both controllable` |
| MEL-08 | P1 | MISSING | Fighting styles learned at a gym (boxing, kung fu, kickboxing as the reference shows): each changes the move set and damage; the style is saved | NEW: `Styles: learning a style at the gym changes the combo list`, `Styles: the style survives save and load` |
| MEL-09 | P1 | EXISTING | Lock-on picks the nearest person in front, holds, lets go, re-picks; fighters' bodies do not pass into each other | E: `lock-on picks the nearest person in front...`, `the fighters' bodies don't pass into each other during the combo` [movement] |
| MEL-10 | P1 | PARTIAL | Nearby people react to a fight (alarm, flee, or join); none frozen | E: `a nervous person runs from trouble`, `an aggressive person fights back` [main]. NEW: `Melee: pedestrians within 15 m of a fight change state within 1 s` |
| MEL-11 | P1 | EXISTING | A knocked-out or killed person falls under physics in one piece, keeps proportions, comes to rest, is not lost off-frame | E: `a killed person goes limp under physics (11 jointed bodies)...`, `a ragdoll is taken apart again for reuse...` [movement] |

Visual: PalmCity fight beside R02 and R23 from a side-on camera 3-5 m away; hits must show chamber and weight, and the hit reaction must not be a stiff snap.

## P1-03 Gunplay: aim, reload, recoil, weapon switching, shooting from vehicles

Refs: R07, R24.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| GUN-01 | P1 | EXISTING | Aiming pulls the camera in; zoom steps further; eases out; unarmed players cannot fire; rate of fire is capped | E: `aiming a gun pulls the camera in, zoom steps further in...` [movement], `unarmed players cannot fire`, `guns cannot fire faster than their rate` [main] |
| GUN-02 | P1 | EXISTING | Spread blooms: first pistol shot true, sustained SMG fire widens the cone, closes after letting off | E: `bullet spread: a careful first pistol shot is true...` [movement] |
| GUN-03 | P1 | PARTIAL | Visible recoil: the weapon kicks 3-6 degrees per shot and the camera kicks up 0.5-1.5 degrees, recovering in 0.3 s | NEW: `Gun: each shot adds a muzzle climb and recovers` (the `Recoil` animation hook exists in Models.cs, no check) |
| GUN-04 | P1 | EXISTING | Weapon switch: old gun to the hip, new one up, no shot until it is up | E: `switching weapons: the old gun goes down to the hip...` [movement] |
| GUN-05 | P1 | MISSING | Reload: a 1.5-2.5 s reload animation, no fire during it, magazine count correct | NEW: `Gun: reload blocks fire for 1.5-2.5 s and refills the magazine` |
| GUN-06 | P1 | MISSING | Shoot from a vehicle (drive-by): aim from the driver or passenger seat to the side, 90 degree arc, the car keeps driving, bullets damage targets | NEW: `Gun: drive-by fires from a moving car (speed over 8 m/s) and hits a target at 20 m`, `Gun: drive-by ends cleanly on leaving the car` |
| GUN-07 | P1 | EXISTING | Aiming at police: at 1 star the cop does not instantly shoot (SA); at 3 stars police fire back (V) | E (partial): `a bullet damages a car and brings the police`, `hitting a cop raises your stars`. NEW: `Gun: aiming a pistol at a cop at 1 star raises no more than 1 star and the cop holds, at 3 stars he fires within 2 s` |
| GUN-08 | P1 | EXISTING | A pistol is drawn in the right hand while aiming; officers hold a pistol in the right hand | E: `the player's pistol is drawn in the right hand while aiming`, `the officer holds a pistol in his right hand` [player-state] |
| GUN-09 | P1 | EXISTING | Blood round the screen edges on damage, more for a bigger hit, lingering when badly hurt | E: `taking damage puts blood round the screen edges...` [movement] |

Visual: aim, recoil and the drive-by beside R07 (SA frames) and R24; the pistol must read in the hand at 3 m.

## P1-04 Driving feel and chase camera

Refs: R17, R14 (12:38, 24:37).

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| DRV-01 | P1 | EXISTING | Four turning wheels, car rests on the road, mounts a kerb without launching, handbrake stops the car, engine pitch rises with speed | E: `car has four turning wheels`, `car rests on road`, `kerb does not launch the car`, `handbrake stops car`, `engine sound rises with speed`, `engine pitch rises with speed in every vehicle class` [main, sound] |
| DRV-02 | P1 | EXISTING | Class differences: supercar pulls away quickest, box truck slowest; masses differ; top speeds ordered | E: `a supercar pulls away quickest and a box truck slowest`, `vehicle masses differ by class`, `top speeds: supercar > sports > sedan > pickup and box truck` [vehicles] |
| DRV-03 | P1 | MISSING | Arcade handling: a handbrake turn at 15 m/s rotates the car at least 60 degrees in 1.2 s and lets it be caught with a countersteer in 1 s | NEW: `Drive: handbrake turn at 15 m/s yaws 60-120 degrees and recovers with countersteer in 1 s` |
| DRV-04 | P1 | MISSING | Speed-sensitive steering: the steering angle at 25 m/s is under 50% of the angle at 5 m/s | NEW: `Drive: max steer angle falls with speed` |
| DRV-05 | P1 | MISSING | Suspension and weight: body pitches 1-4 degrees under braking and squats under acceleration; lands from a 1 m jump with at most one rebound | NEW: `Drive: body pitch moves with brake and throttle`, `Drive: no more than one rebound after a 1 m drop` |
| DRV-06 | P1 | MISSING | Tire smoke and skid marks during a drift or handbrake turn | NEW: `Drive: a drift emits smoke particles and skid decals` |
| DRV-07 | P1 | PARTIAL | Chase camera: smooth follow with 0.1-0.3 s lag, pulls back and widens with speed, never clips into walls, swings behind when steering | E (partial): `a hard crash hurts the player at the wheel... and jolts the camera` [movement]. NEW: `Cam: car chase camera distance and FOV grow with speed`, `Cam: camera never inside geometry for 10 s of city driving` |
| DRV-08 | P1 | EXISTING | Traffic drives itself, obeys lights, and never passes through the player (solid collision) | E: `traffic drives itself`, `traffic lights built and cycling` [main]. NEW: `Traffic: a player car driven into a traffic car at 10 m/s does not overlap (penetration under 10 cm)` |
| DRV-09 | P1 | MISSING | Weight on both: a sports car admired by pedestrians; a driver's skill changes handling over time | NEW: `Drive: driving skill stat changes grip or steering by 5-15%` (P2 for the admire reaction) |
| DRV-10 | P1 | EXISTING | At least 5 vehicle classes mixed in traffic; every class spawns every model | E: `traffic mixes at least 5 vehicle classes`, `every vehicle class spawns in each of its models` [vehicles] |

Visual: PalmCity drive, handbrake turn and chase camera beside R17 on a similar road; no float, no ice.

## P1-05 Vehicle interaction: enter, exit, carjack, locked, passengers, NPC theft

Refs: R06 (NPC theft), R22 (carjack). Michael's `_IoP3arZr4Q` is an NPC-theft clip; R22 covers the player's side.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| VEH-01 | P1 | EXISTING | Enter and exit by the doors: walk round, door swings about 64 degrees, sit, door shuts; works for cars, truck, cab, bikes, quad | E: `getting in and out by the doors...`, `doors swing open (about 64 degrees...)`, `animated entry ends in the driver's seat`, `animated exit ends standing by the car` [carjack, main] |
| VEH-02 | P1 | EXISTING | Carjack: driver dragged out and thrown, player ends in the seat; cop who sees it adds a star, one behind a wall does not | E: `carjack: the driver is dragged out...`, `a cop who sees a carjack adds a star...` [carjack] |
| VEH-03 | P1 | EXISTING | NPC resistance: punched or shot drivers flinch, take damage and bail out; a jacked driver flees, fights or pulls a gun | E: `a driver can be punched through the open window...`, `a driver can be shot through the windscreen...`, `a jacked driver gets up and reacts...` [carjack] |
| VEH-04 | P1 | PARTIAL | Locked cars: police cars locked when parked; some civilian cars locked at random (about 20%) and the handle rattles | E: `a locked car stays shut...` [carjack] covers police only. NEW: `Veh: about 10-30% of parked civilian cars spawn locked` |
| VEH-05 | P1 | PARTIAL | Passenger seats: the player enters the passenger side; an NPC driver keeps driving; the player can leave at stop | E: `keyboard (F / G) and gamepad (Y / d-pad up) get in by the driver's or passenger's door and out` [carjack]. NEW: `Veh: player enters the passenger seat of an NPC-driven taxi and the car keeps its route` |
| VEH-06 | P1 | EXISTING | Drivers sit at the wheel for every model (hips within 4 cm of the seat, hands on the wheel); bails out at speed with a tumble | E: `drivers sit in plain view at the wheel...`, `bailing out at speed: dive out, tumble, get hurt...` [carjack] |
| VEH-07 | P2 | MISSING | Hotwire: a locked or keyless car can be started after a 3-6 s animation, noise raises police attention | NEW: `Veh: hotwire takes 3-6 s and can be interrupted` |
| VEH-08 | P1 | MISSING | NPC car thieves: criminal NPCs sometimes steal a parked car (chance very small, about 1 in 200 per parked car per game hour) in Grove-Street-like districts | NEW: `Veh: a criminal NPC walks to a parked car, opens the door, drives away` (R06 0-10 s) |
| VEH-09 | P1 | EXISTING | Distant traffic draws no driver and driver bodies are pooled (no leak) | E: `distant traffic draws no driver, and driver bodies are pooled` [carjack] |

Visual: carjack, enter and exit beside R22 and R06; doors must hinge and the driver must be thrown, not teleported.

## P1-06 Vehicle damage and collisions

Refs: R08, R09, R10, R25. Quality target: between San Andreas and GTA IV.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| DMG-01 | P1 | EXISTING | A wrecked car cannot be driven; a bullet damages a car and brings the police; health and a spray garage repair | E: `a wrecked car cannot be driven`, `a bullet damages a car and brings the police`, `spray garage repairs and repaints` [main] |
| DMG-02 | P1 | MISSING | Cars collide solidly (no passing through traffic or the player); a 12 m/s impact into a parked car moves both and leaves the closing speed under 1 m/s within 1 s | NEW: `Crash: rams a parked car at 12 m/s, no overlap over 5 cm, both cars displaced` (written in GR-20; not on a branch yet) |
| DMG-03 | P1 | MISSING | Body deformation: panels dent at impacts above about 5 m/s, scaled by speed, and stay dented (R09 SA 14-19, IV 30-36) | NEW: `Damage: a 10 m/s hit moves at least 3 body vertices over 3 cm and keeps them moved after 10 s` |
| DMG-04 | P1 | MISSING | Windows crack then shatter after a heavy hit or 3-6 bullets, and stay broken (R10 V 6-10) | NEW: `Damage: windscreen state goes intact, cracked, shattered under impacts and shots` |
| DMG-05 | P1 | MISSING | Doors, bonnet and boot can hang loose or detach after repeated hits; a detached door is a physics object | NEW: `Damage: a door detaches after N hits and becomes a rigid body` |
| DMG-06 | P1 | MISSING | Flat tires: shooting a wheel deflates it, the car pulls toward that side, top speed falls by at least 30% | NEW: `Damage: shot wheel pulls the car toward its side and caps speed` |
| DMG-07 | P1 | MISSING | Engine smoke under 30% health, fire under 15%, explosion at 0% after a 3-6 s fuse, lights can break | NEW: `Damage: smoke at 30% health, fire at 15%, explosion in 3-6 s, light state changes` (R10 VC 18-20, V 38-40) |
| DMG-08 | P1 | PARTIAL | Burnt-out wreck stays as a charcoal shell obstacle then is cleaned up after about 60 s out of sight | E (partial): charcoal burnt-out state exists in Car.cs [carjack]; no check. NEW: `Damage: a wreck stays 60 s, then is removed out of view` |
| DMG-09 | P1 | PARTIAL | Hit people: a car at over 5 m/s hits a pedestrian, they are thrown, tumble, take damage scaled by speed and get up if alive (R08 IV 28-38) | E (partial): `a killed person goes limp under physics...` [movement]. NEW: `Crash: car at 10 m/s hits a pedestrian: thrown over 2 m, damage over 30, ragdoll, alive ones stand within 8 s` |
| DMG-10 | P1 | PARTIAL | Crashes hurt the driver, not fatally in one hit, and jolt the camera; sparks, scrape sound; passengers hurt too | E: `a hard crash hurts the player at the wheel...` [movement]. NEW: `Crash: sparks and crash sound on a 10 m/s impact` |
| DMG-11 | P1 | MISSING | Damage state is synced: panels, glass, wheels, fire and occupants match on every client | NEW: `Net: damage state of a car equals on the server and a second client after 2 s` (needs netcode) |

Visual: ram a parked car, hit a pole in reverse, hit a pedestrian and shoot a parked car, each beside R09, R08, R10; the crash must look heavier than III and Vice City and at least SA.

## P1-07 Motorcycles, bicycles and bikes crashing

Refs: R18. Existing on `feature/vehicles`: 26 classes including bikes, quad and BMX with rider IK.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| BIK-01 | P1 | EXISTING | Mount, speed, steer and lean, brake, no tip, rider on seat, pegs and grips, camera, dismount, crash for each bike class | E: `riding works through the {how} (mount, speed, steer and lean, brake, no tip, rider on seat/pegs/grips, camera, dismount, crash)` [vehicles] |
| BIK-02 | P1 | EXISTING | A cyclist pedals (legs go round) and stays on the saddle; pedal bikes stay at cycling speed | E: `a cyclist is seen riding and pedalling...`, `a tractor is slow but pulls hard off the line; pedal bikes stay at cycling speed` [vehicles] |
| BIK-03 | P1 | MISSING | Lean follows steering up to about 35 degrees at speed | NEW: `Bike: lean angle at 20 m/s full steer is 25-40 degrees` |
| BIK-04 | P1 | MISSING | Wheelie: held acceleration at low speed lifts the front 20-60 degrees, balances, falls back on release | NEW: `Bike: wheelie holds a front pitch of 20-60 degrees for 2 s` |
| BIK-05 | P1 | MISSING | Rider ejected on a frontal impact above about 8 m/s (or when the bike is thrown): thrown forward, tumbles, takes damage, can get up and remount; the bike keeps its own physics | NEW: `Bike: 12 m/s head-on ejects the rider over 2 m, damage over 20`, `Bike: rider remounts a fallen bike within 3 s` |
| BIK-06 | P1 | MISSING | BMX: pedalling accelerates, bunny hop clears a 0.4 m obstacle | NEW: `BMX: bunny hop clears 0.4 m` |
| BIK-07 | P1 | EXISTING | A rider knocked off counts as a jack and the player rides away | E: `a rider is knocked off a bike (counts as a jack)...` [carjack] |

Visual: NRG-style ride and jump, a bike crash and BMX hop beside R18; the rider must lean and be thrown, not slide.

## P1-08 Police and wanted stars

Refs: R11, R12, R13, R07. Wanted code exists on `feature/density` (roadblocks, SWAT, police by stars).

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| POL-01 | P1 | EXISTING | Crimes add stars (cap 6 as in R11, 5 on a branch today) with repeat throttling; stars fade one at a time out of sight; heat resets when seen | E: `a crime raises stars (to five at most), repeats are throttled, heat is full`, `stars fade out of sight one at a time, and being seen resets the heat` [fix/known-issues]. NEW: `Wanted: six stars is reachable` (the guide's 6-star rampage) |
| POL-02 | P1 | EXISTING | Response scales: 1, 3, 4, 6 and 8 cars; roadblocks at 4+ stars and SWAT at 5+; police reach the player at three stars | E: `police response grows with the stars (1, 3, 4, 6 and 8 cars)`, `roadblocks at four stars and SWAT at five`, `{d}: police reach the player at three stars` [density, world] |
| POL-03 | P1 | MISSING | Police ram the player's car at 2+ stars: a cruiser closes to under 3 m and hits at over 8 m/s at least once in 30 s | NEW: `Police: at 3 stars a cruiser rams the player's car within 30 s` |
| POL-04 | P1 | PARTIAL | Interception: police predict and cut off the player instead of only tailing; roadblocks are placed ahead of the player's route | E: `a police car chases its own wanted player and reads their stars`. NEW: `Police: a roadblock spawns 150-400 m ahead on the player's road` |
| POL-05 | P1 | EXISTING | Foot pursuit: officers get out to chase and get back in when the suspect drives; armed officers aim at the player | E: `a police officer gets out of the cruiser (door opens) to chase on foot...`, `the officer faces and aims at the player during an arrest` [carjack, player-state] |
| POL-06 | P1 | MISSING | Helicopters at 4+ stars: a helicopter follows the player and a spotlight at night | NEW: `Police: a helicopter spawns at 4 stars and holds within 80 m` (R11 4:40-7:20) |
| POL-07 | P1 | EXISTING | Busted: pulled out, fined $150 per star, wanted level cleared, bust counted, other player unaffected, never takes more than owned and costs at least one star | E: `busted: $150 a star, wanted level cleared, bust counted`, `a bust never takes more than the player has...`, `busting one player leaves the other alone` [fix/known-issues] |
| POL-08 | P1 | MISSING | Car-door arrest: an officer opens the driver's door, pulls the player out, cuffs (visual) within 4 s when the car is stopped and 1 star or more | NEW: `Police: a stopped player in a car is pulled out by an officer within 4 s` (R12) |
| POL-09 | P1 | PARTIAL | Cooldown: out of sight for N seconds, a star drops each 15-30 s; a Pay 'N' Spray (respray) clears the wanted level | E: `respray clears the wanted level` [main]. NEW: `Wanted: stars drop one per 15-30 s out of sight` |
| POL-10 | P1 | EXISTING | Police passes traffic in either lane without hitting it; reach chase speed; off-duty police stay off duty | E: `a police car passes traffic in either lane without hitting it`, `police car reaches chase speed`, `a police car after a player with no stars stays off duty` [fix/known-issues] |
| POL-11 | P1 | EXISTING | Sirens wail in a chase and the radio calls it in | E: `police sirens wail in a chase, and the radio calls it in` [sound] |
| POL-12 | P1 | PARTIAL | Police respond to NPC crimes (a mugging, a fight) not only the player's | NEW: `Police: a witnessed NPC assault draws one cruiser within 60 s` (see CTY-03 for the full emergency services) |

Visual: a 4-star chase and an arrest beside R11 (4:40-7:20 and 10:20) and R12; police must ram, block and pull the player out rather than only trail.

## P1-09 Pedestrian reactions and basic NPC behaviour

Refs: R14 (11:46, 13:31, 30:33), R15, R16, R08 (IV). Persistent NPC identity is in section P2-06; this section is the minimum for any NPC.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| PED-01 | P1 | EXISTING | Pedestrians have temperaments (nervous, aggressive); a nervous one runs from trouble, an aggressive one fights back | E: `pedestrians have different temperaments`, `found a nervous and an aggressive person`, `a nervous person runs from trouble`, `an aggressive person fights back` [main] |
| PED-02 | P1 | PARTIAL | Gunfire panic: people within 30 m flee for 5-15 s, away from the shooter, within 1 s of the first shot; some drop and cower | E: `cower reaction fires a flee line and holds still` [people]. NEW: `Ped: pedestrians within 30 m of a gunshot are fleeing within 1 s` |
| PED-03 | P1 | MISSING | Threat reaction: bumping into the same person 3 times in 10 s makes them shout, then push or fight (R14 11:46) | NEW: `Ped: repeated bumps escalate shout then shove` |
| PED-04 | P1 | EXISTING | Walking round people in a hug or couple; passers-by do not walk through them | E: `passers-by walk round a couple in a hug, not through them` [body] |
| PED-05 | P1 | PARTIAL | Hit by a car: thrown, ragdoll, stumble, recover or die (see DMG-09); nearby people shout a hit line | E: `speech covers the everyday street situations` [people] |
| PED-06 | P1 | EXISTING | Every active pedestrian animated, none in a T-pose; steps match walking speed; distant people animate cheaply | E: `every active pedestrian is animated, none in a T-pose ({when})`, `pedestrians' steps match their walking speed...`, `people close by animate fully and distant ones cheaply` [density] |
| PED-07 | P1 | EXISTING | Crowds fill in and leave, pools do not leak, downtown busier than the edge, streets thin out at night, 60-100 people and 30-50 cars at noon, 60 fps | E: `Busy streets downtown at noon reach the San Andreas bands...`, `the pools do not leak...`, `the streets thin out at night`, `at least 60 frames per second at full density` [density] |
| PED-08 | P1 | EXISTING | Speech banks: no repeated line until the pool is used, at least 6 baked lines per bank, banned slurs absent (tagged in-group vernacular allowed) | E: `a voice bank does not repeat a line until the pool has been used`, `each people voice bank has at least 6 baked lines`, `attitude and speech lines have no banned slurs...` [people] |
| PED-09 | P1 | MISSING | Admire reaction: a sports car at over 8 m/s makes 1 in 5 nearby people stop and look (R14 13:31) | NEW: `Ped: nearby people turn toward a passing supercar` |
| PED-10 | P1 | EXISTING | Peds are adults at real heights, many ethnicities, about half women, many body types | E: `people stand at real adult heights...`, `about half the crowd are women`, `a street camera sees several ethnicities`, `a street camera sees several archetypes` [body, people] |

Visual: shoot into a crowd, run over a pedestrian and bump someone repeatedly, beside R14, R15 and R08; nobody may stand frozen.

## P1-10 Death and arrest presentation

Refs: R19, R12. All presentation original.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| DTH-01 | P1 | PARTIAL | Death: control lost, 1-2 s slow-motion fall, colour drains over 1.5 s, original "wasted"-style caption fades in, ragdoll lies, audio ducks | NEW: `Death: control disabled, time scale under 0.5 for 1 s, saturation falls below 0.3, caption visible` (respawn paths exist: `respawn from water` [main]; no presentation check) |
| DTH-02 | P1 | MISSING | Hospital respawn: after 4-6 s the player wakes at the nearest hospital, loses money (about $100) and weapons are kept or removed per the design, camera and control restored | NEW: `Death: respawn at the nearest hospital within 6 s, control restored, money reduced` |
| DTH-03 | P1 | PARTIAL | Busted presentation: hands up, cuffs, fade, station respawn with fine and weapons removed | E: `busted: fined, stars gone, back at the start` [main]. NEW: `Busted: weapons removed and position is the police station` |
| DTH-04 | P1 | MISSING | Death and arrest in multiplayer affect only that player | E (partial): `busting one player leaves the other alone`. NEW: `Death: killing player A leaves player B state unchanged` |

Visual: death and arrest beside R19 and R12: timing, camera and mood are matched, nothing copied.

## P1-11 Save and load

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| SAV-01 | P1 | EXISTING | Save and load; body stats, guns, ammunition, look, wanted level, heat and busts saved; old saves still load; out-of-range values clamped; test never touches a real save | E: `save and load`, `body stats are saved`, `guns and ammunition are saved`, `look is saved`, `wanted level, heat and busts are saved and loaded`, `an old save without a wanted level still loads, with no stars`, `out-of-range saved values are clamped` [main, fix/known-issues] |
| SAV-02 | P1 | MISSING | Owned vehicles, fighting style, skills and reputation are saved | NEW: `Save: an owned car, style and skill levels return after a restart` |
| SAV-03 | P1 | PARTIAL | Save version number with migration; a corrupt file falls back to a backup rather than crashing | NEW: `Save: a corrupt save file loads the backup and logs a warning` |

## P1-12 Multiplayer foundations

Requirement for every mechanic. Today only the authority layer exists (`PlayerState`, branch `feature/player-state`, written for host-authoritative Netcode for GameObjects). There is **no netcode package or `NetworkBehaviour` in the code yet**, so all replication criteria are MISSING.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| MPF-01 | P1 | EXISTING | Server-authoritative player state: money, health, wanted level change only through the authority API; an online client without authority changes nothing | E: `without authority (an online client) nothing changes`, `earning adds money, refuses negatives and stops at the cap` [player-state, fix/known-issues] |
| MPF-02 | P1 | EXISTING | Two players are independent; a second starts fresh; a leaver is removed | E: `two players stay independent`, `a second player starts fresh`, `a player that leaves is removed` [fix/known-issues] |
| MPF-03 | P1 | MISSING | A netcode layer (host plus clients) with a connection, player spawn and 20 Hz or better state sync | NEW: `Net: a client joins, spawns, and sees the host player move within 0.2 s` |
| MPF-04 | P1 | MISSING | Vehicles replicated: position, velocity, damage state, occupants, doors | NEW: `Net: a car driven on the host moves on the client within 0.2 s of lag`, `Net: occupant seats match` |
| MPF-05 | P1 | MISSING | NPCs and traffic replicated for nearby players (spawned by the server only); same NPC seen by both clients | NEW: `Net: nearest 40 NPCs are the same ids on both clients` |
| MPF-06 | P1 | MISSING | Police and wanted state replicated per player; weather and time of day synced within 1 s | NEW: `Net: weather state and clock equal on both clients` |
| MPF-07 | P1 | MISSING | Paired and combat animations replicate (fight, carjack, hug); a late joiner sees the current state | NEW: `Net: a punch plays on the client within 0.2 s`, `Net: late join sees a current car damage state` |
| MPF-08 | P1 | MISSING | Cheat resistance: damage, money, kills computed on the server; a client request to change them is refused | NEW: `Net: client sends money +9999 and the server refuses` |
| MPF-09 | P1 | MISSING | Reconnect restores a valid state without duplicating the player or their vehicle | NEW: `Net: drop and reconnect keeps one player and one vehicle` |

Visual: two clients side by side watching the same fight and crash; the same events at the same time.

### Vehicle networking checks (ChatGPT vehicle-networking decision record, 2026-12-01)

Decision: server-authoritative Rigidbody vehicles with interpolated replicas (Stage A); physics 60 Hz, NGO tick 30 Hz,
100 ms interpolation buffer, ~100 ms extrapolation cap, 250 ms input expiry; driver prediction only later (Stage B) and only if
NET-V05 fails. Player and police drive through one input interface (`IVehicleInput` / `VehicleCommand`: throttle, brake, steer,
handbrake). All six are required Phase 1 checks and are MISSING (NOT RUN) until NGO exists.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| NET-V01 | P1 | MISSING | Ownership: two clients request one seat at once; exactly one succeeds. Non-driver input and spoofed transforms cannot change the car | NEW: `Net: one seat, two requests, one driver`, `Net: spoofed transform and non-driver input are ignored` |
| NET-V02 | P1 | MISSING | Collision at 0/80/150/200 ms RTT: side and rear rams, head-on, ramp jumps, barrier contacts. The server resolves each impact once; no tunnelling, duplicate damage or divergent destruction | NEW: `Net: each impact resolved once at every RTT` |
| NET-V03 | P1 | MISSING | Police and player use the same controller; LOS, target matching, Held-to-Booked arrest and water escape stay correct across latency and disconnects | NEW: `Net: police arrest rules hold at 150 ms RTT and through a disconnect` |
| NET-V04 | P1 | MISSING | Recovery: 20–40 ms jitter, 1–5% loss; release controls, disconnect mid-chase, reconnect, late-join a damaged car. No stuck throttle, orphaned seats or stale deformation | NEW: `Net: no stuck throttle or orphaned seat after loss and reconnect`, `Net: late joiner sees current damage` |
| NET-V05 | P1 | MISSING | Feel: remote vs host on the same slalom/drift course; log input-to-visible response, correction distance and frequency. Prediction gate: p95 non-impact correction < 0.25 m, no repeated snaps > 1 m | NEW: `Net: remote driving correction p95 < 0.25 m` |
| NET-V06 | P1 | MISSING | Budget: 2, 4, then 8 players for two hours with traffic and police; on the agreed MacBook Pro at 1080p, p95 frame ≤ 16.7 ms; log physics time, tick overruns, bandwidth, memory; no sustained tick backlog or duplicate gameplay events | NEW: `Net: 8 players, 2 h, p95 ≤ 16.7 ms, no tick backlog` |


## P1-13 Night, weather and atmosphere

Refs: R20, R21. Wet-road reflections, rain, night lighting, storms and many world checks exist on `feature/graphics` and `feature/world`. Dusk grade, fog and clouds are not fixed yet (GR-14).

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| ATM-01 | P1 | EXISTING | Rain makes roads wet and shiny, reflections visible (probe follows the camera), raindrops bead on cars | E: `rain makes the roads wet and shiny`, `wet roads mirror the street...`, `wet-road reflections are visible...`, `raindrops bead on car paint and glass in the rain, and dry off after` [graphics, world] |
| ATM-02 | P1 | EXISTING | Storms look grey and wet, lightning flashes, thunder follows the flash by the speed of sound, sky recovers, frame rate holds | E: `storms look grey and wet...`, `a lightning flash happens in a storm`, `thunder follows lightning by the speed of sound`, `sky brightness recovers after a storm`, `frame rate holds in a storm` [graphics, sound, world] |
| ATM-03 | P1 | EXISTING | Night is dark and blue with lamp pools, shop spill and neon | E: `midnight is dark and blue...`, `night lights placed: lamp pools, shop spill, car lamps, neon`, `night: lamp pools and shop light brighten the street` [world, graphics] |
| ATM-04 | P1 | PARTIAL | Wet-road puddles are patchy with blurred reflections, not a mirror | NEW: `Weather: wet road reflection roughness varies, with at least 20% of pixels over 0.3 roughness` |
| ATM-05 | P1 | MISSING | Fog: density rises, view distance under 150 m, lamps glow in it (R20 3:22, 6:05) | NEW: `Weather: fog state cuts view range under 150 m` |
| ATM-06 | P1 | MISSING | Time-of-day transitions are smooth (no pop above 5% brightness per second) with a warm low sun at dusk | NEW: `Time: hourly brightness steps under 5% per second and dusk has colour temperature under 5000 K` (R20 7:25) |
| ATM-07 | P1 | PARTIAL | Clouds are puffy cumulus and the sun is not a blown-out white disc | E: the clouds and sky shader checks [graphics, world] (`clouds and sea shaders work`, `photographed sky in use`). NEW: `Sky: sun disc under 1% blown-out pixels at dusk` |
| ATM-08 | P1 | EXISTING | Walls do not flicker (z-fighting under 0.1% pixel jump with a 1 cm camera move) | E: `walls along the drive street do not flicker...` [world] |
| ATM-09 | P1 | MISSING | Distant lights (Project2DFX style): far lamps glow as points up to 400 m at night | NEW: `Night: far lamps drawn as points beyond 150 m` (R20 `kNiOpksYVOs`) |
| ATM-10 | P3 | MISSING | Sandstorm and heat-haze variety (R20 1:30) | NEW: `Weather: sandstorm state exists and cuts view range` |

Visual: the same street, same hour, same weather beside R20 (and R21); no blown sun, no tinfoil sea, no mirror roads.

## P1-14 Controls and cheats

Refs: R41.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| CTL-01 | P1 | EXISTING | Gamepad: walk, steer, accelerate, brake, fire, jump, sprint, shop menus, pause, weapon change; keyboard unchanged | E: the `gamepad ...` checks (about 30) and `keyboard still maps the same` [fix/known-issues] |
| CTL-02 | P1 | EXISTING | Typed cheat codes work (all 16), unknown ones are rejected, wanted and weapons cheats work | E: `HESOYAM`, `unknown cheat rejected`, `wanted cheats`, `weapons cheat`, `spawn cheat` [main] |
| CTL-03 | P1 | MISSING | Cheat codes are disabled in public multiplayer sessions and enabled in single player and authorized private sessions; the server decides | NEW: `Cheat: a cheat typed in a public session does nothing`, `Cheat: allowed in single player` |
| CTL-04 | P2 | MISSING | Rebindable keyboard and gamepad controls, saved, with conflict warnings | NEW: `Controls: rebinding Jump to another key works and saves` |
| CTL-05 | P1 | PARTIAL | Movement and vehicle transitions responsive with a controller: input to first motion under 100 ms | NEW: `Input: stick to movement within 0.1 s; vehicle enter to control within 2 s` |

## P1-15 Integration test groups (INT-A/B/C) (from ChatGPT's Phase 1 architecture note, 2026-12-01)

Named smoke checks. Each ID is the section/check name used in `SmokeTest` (`int.*`). Cases marked MP need netcode and are
not run until multiplayer exists; they stay listed so the gate cannot pass without them.

One authoritative player state machine owns movement, swimming, vehicle occupancy, ragdoll, combat and terminal states
(Wasted/Busted). Components request transitions from it; none seizes or restores control on its own.

### INT-A Player and vehicle state transitions
| ID | Case | Pass only if |
|---|---|---|
| INT-A1 | Drive into deep water | the player leaves the sinking car and is swimming (state Swim), not respawned with "You can't swim yet"; the car's seat is clear |
| INT-A2 | Exit a moving vehicle | the player keeps the car's momentum (bail-out), takes speed-scaled damage, recovers to OnFoot with controls back; the car rolls on driverless |
| INT-A3 | Crash a motorcycle | a hard impact ejects the rider, the seat clears, the rider recovers (OnFoot) and can remount |
| INT-A4 | Die inside a vehicle | Wasted from inside: seat released, one respawn at the hospital, controls restored once |
| INT-A5 | Arrest while driving | Busted stops the car (no throttle input applied), seat released, one fine, respawn at the police station |
| INT-A6 | Enter a vehicle while attacking | the attack is cancelled, the player is seated and drives; no stuck melee/aim state after leaving again |
| INT-A7 (MP) | Two clients request one seat | exactly one succeeds |

### INT-B Vehicle physics vs police
Police drive through the same physical car controller as players (steering, throttle, brake commands); no artificial rotation or collision bypass.
| ID | Case | Pass only if |
|---|---|---|
| INT-B1 | Rear and side ramming | contact impulses from the physics solver move the player's car; no scripted yaw/velocity set on impact |
| INT-B2 | Ramp jump during pursuit | the player's car leaves the ramp with upward speed above 2 m/s and lands; police keep chasing |
| INT-B3 | Police car overturns | the officer gets out (or the car rights itself) within 6 s; no officer stuck seated in an upside-down car |
| INT-B4 | Player drives into water | police stop at the shore and do not drive in after him |
| INT-B5 | Player hides behind a building | police lose direct line of sight (LOS check through a wall is false) and the search radius starts |
| INT-B6 | Player stops behind a wall | no arrest through a wall: Busted needs line of sight and an officer physically beside him |
| INT-B7 | Police car destroyed | the pursuit carries on with other units / respawns; the dead unit's seat and target are released |

### INT-C Damage, crime, death and arrest
Damage, crime attribution and terminal transitions are centralised, each with an event ID so nothing is processed twice.
| ID | Case | Pass only if |
|---|---|---|
| INT-C1 | Vehicle strikes pedestrian | exactly one damage event per contact; a near miss (no contact) causes panic and no damage |
| INT-C2 | Drive-by shooting | the victim takes the weapon's damage once per hit and the crime (and wanted level) goes to the shooter |
| INT-C3 | Police shoot the player during an arrest | exactly one terminal outcome (Wasted or Busted, never both) |
| INT-C4 | Player dies during a carjacking | the victim ends in a valid state (on foot / fled / down) and the player respawns once |
| INT-C5 | Vehicle explodes during an arrest | one terminal outcome: no duplicate fines or respawns |
| INT-C6 (MP) | Two players commit separate crimes | each player's wanted level counts only their own crimes |
| INT-C7 (MP) | Disconnect during an arrest | no orphaned seat or police target |

## P1-16 Phase 1 release gate
Phase 1 is done only when all of these hold (measured, not estimated):
- Combined smoke suite on `feature/integration` (and later `main`): 100% pass.
- Every confirmed audit defect is fixed and has a regression test that failed before the fix.
- Each critical state transition (INT-A, INT-B, INT-C): 20 consecutive passes in a row.
- Multiplayer: 8 simultaneous players.
- Multiplayer endurance: one continuous 2-hour session.
- Save/load: 100 consecutive successful cycles.
- Zero unauthorized state changes, zero duplicate damage or transactions, zero unrecoverable (stuck) player states.
- Performance: stable 60 FPS at 1080p on the agreed hardware, Michael's Mac, with a p95 frame time of 16.7 ms or less.
- Human controller feel: reviewed by a person playing the integrated build with a controller (automated input does not count). NOT RUN; mandatory for final Phase 1 approval.
- Multiplayer acceptance: NET-V01..V06, INT-A7, INT-C6, INT-C7 with real clients. NOT RUN; mandatory for final Phase 1 approval.


# PHASE 2: phone, recurring NPC identities, dating, interiors, economy, customization

**Priority rule from guide 2:** a working end-to-end date loop (invite, accept, meet, activity, finish, follow-up text) comes before more NPCs or more activities. Order of work inside Phase 2: P2-01 (phone core) then P2-02 (one contact) then P2-03 (one date) then P2-04 (hold hands, hug, kiss) then everything else. Ship the loop with one NPC and one venue first.

The phone system, contacts, dates and relationship state do not exist in the code. The only related pieces are: the hug and compliment checks and "fit player gets a yes" on `feature/body`, and a prop phone on some pedestrians (`PedLife.HasPhone`, cosmetic only). Everything below marked MISSING is entirely new.

Content rule for this whole phase: **adult characters only, mutual consent, and nothing beyond a kiss is shown on screen; anything sexual fades to black** (the existing fade-to-black scene with sound only is the pattern, `somewhere private is a fade to black with sound only, no pain sounds, and restores health` [body]).

## P2-01 Phone interface, messaging and apps

Refs: R34 (GTA V phone; Cyberpunk texts). Original UI and assets.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| PHN-01 | P2 | MISSING | A compact phone opens and closes in under 0.4 s with one button on keyboard and gamepad; the game keeps running (not paused) in single player | NEW: `Phone: open and close with the gamepad button in under 0.4 s, world time keeps advancing` |
| PHN-02 | P2 | MISSING | Every phone screen is fully usable with a controller: d-pad or stick to move, A select, B back; no mouse-only element | NEW: `Phone: every screen can be reached and left by gamepad input alone (scripted walk of all screens)` |
| PHN-03 | P2 | MISSING | Contact list with name, portrait and relationship tag; sorted; at least 50 entries scroll without a frame over 20 ms | NEW: `Phone: contact list of 50 scrolls with frame time under 20 ms` |
| PHN-04 | P2 | MISSING | Message threads per contact: sent and received bubbles, time stamps, history persists between opens | NEW: `Phone: a thread shows messages in order with time stamps` |
| PHN-05 | P2 | MISSING | Unread notifications: a badge and a short HUD toast with sound on a new message; clears when the thread is opened | NEW: `Phone: an incoming message raises the unread count and a toast; reading clears both` |
| PHN-06 | P2 | MISSING | Reply choices (Cyberpunk style): 2-4 options picked by controller; the chosen one is sent and logged; choices depend on relationship state and context | NEW: `Phone: a prompt shows 2-4 options, selecting one sends it and changes the next NPC reply` |
| PHN-07 | P2 | MISSING | NPCs can send messages first, but only inside their availability window and never while the player is in combat or a chase | NEW: `Phone: an NPC unavailable at the current hour does not initiate a text`, `Phone: no NPC text arrives during a 3-star chase (queued instead)` |
| PHN-08 | P2 | MISSING | NPC replies respect availability: an NPC asleep or working replies later (delay of 5-30 game minutes), not instantly | NEW: `Phone: reply delay over 5 game minutes while the NPC is busy` |
| PHN-09 | P2 | MISSING | Calls: call a contact, answer or decline an incoming call; a call ends when the player dies or is arrested | NEW: `Phone: an incoming call can be declined and shows as missed` |
| PHN-10 | P2 | MISSING | Core apps (guide 3): contacts, messages, GPS (waypoint set from a message or contact), camera (photo saved; the camera is disabled during the fade-to-black scene), bank (balance and history), rides (call a taxi to the waypoint), music (radio station list), internet and jobs (stubs), friends (multiplayer list), settings | NEW: `Phone: each of the 12 apps opens and returns`, `Phone: GPS app sets a waypoint that the map shows`, `Phone: bank app balance equals PlayerState.Money` |
| PHN-11 | P2 | MISSING | Social features: NPCs send photos, invite the player to parties, share locations, introduce friends, and send a nudge after 24 game hours of an unanswered message | NEW: `Phone: an unanswered message triggers one follow-up after 24 game hours` |
| PHN-12 | P2 | MISSING | Phone data (contacts, threads, unread) survives save and load and reconnect; private messages are visible to one player only | NEW: `Phone: threads and unread count equal after save and load`, `Phone: player B cannot read player A's thread` |
| PHN-13 | P2 | MISSING | No two consecutive messages from the same NPC are the identical string; a repeat is allowed only after 10 other lines | NEW: `Phone: 50 generated texts from one NPC have no identical neighbours` |

Visual: the phone opened in a street scene, a thread with a reply choice, and a notification toast, beside R34 (layout and readability only; art is original). The text must be readable at 1080p and 720p.

## P2-02 Meeting NPCs and exchanging numbers

Refs: R35 (RDR2 greet; GTA IV online dating chapters), R14 (voice lines).

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| CON-01 | P2 | MISSING | Contextual approach: within 3 m the player can greet an NPC; the NPC reacts (greets back, ignores, or tells you off) by temperament, not always | NEW: `Social: greeting a nervous NPC at 2 m gets a response state within 1 s` |
| CON-02 | P2 | MISSING | Talk, introduce yourself, ask for contact information as separate steps; the NPC accepts or declines by a stored preference, mood and relationship (not random each time) | NEW: `Social: the same NPC with the same state gives the same answer over 10 asks`, `Social: a declining NPC does not add a contact` |
| CON-03 | P2 | MISSING | A contact is created only after the NPC agrees; a unique contact id equals the NPC's persistent id; no duplicates when the player asks twice | NEW: `Contacts: asking twice adds one contact`, `Contacts: a contact exists only after an accept` |
| CON-04 | P2 | MISSING | Friendship and romance are tracked separately (two values); a friend can decline romance and still be a friend | NEW: `Relationship: friendship and romance levels change independently` |
| CON-05 | P2 | MISSING | Not every NPC gives access: only NPCs flagged recurring accept; a random pedestrian declines or has no phone | NEW: `Social: a background pedestrian cannot be added as a contact` |
| CON-06 | P2 | MISSING | Contacts persist through save and load and reconnect; identity (name, face, voice bank, home) is unchanged after load | NEW: `Contacts: 3 contacts equal in id, name and look after save and load` |
| CON-07 | P2 | MISSING | Adults only: every contactable and dateable NPC has age 18 or more in data, and a check fails the build if not | NEW: `Social: every recurring NPC has age >= 18` |

Visual: the talk and number exchange beside R35 (GTA IV 1:02:10 and 1:05:03, RDR2 greet), watching the camera framing and the accept or decline animation. No "free" access to anyone.

## P2-03 Dates and relationship progression

Refs: R36 (SA 3:47 date activities, 5:41 jealous girlfriends, 6:58 bonuses), R35 (GTA IV 2:56, 20:36, 1:38:06, 2:25:20), R37. San Andreas and GTA IV are the baseline.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| DAT-01 | P2 | MISSING | Invite by text or call; the NPC accepts, declines, or proposes another time (per availability and relationship) | NEW: `Date: an invite at an available hour is accepted, at an unavailable hour is rescheduled` |
| DAT-02 | P2 | MISSING | An accepted date sets a time, a venue and a waypoint on the map | NEW: `Date: accept creates a dated event with a waypoint on the GPS` |
| DAT-03 | P2 | MISSING | Meet: the NPC is at the venue at the agreed time (or arrives within 5 game minutes); the player arriving within 30 game minutes of the time starts the date | NEW: `Date: NPC present at the venue within 5 game minutes of the time` |
| DAT-04 | P2 | MISSING | Pick-up and drop-off loop (SA): drive to the NPC's home, she gets in or the player walks her; a drop-off at the end | NEW: `Date: pick-up at home puts the partner in the passenger seat and drop-off removes her` |
| DAT-05 | P2 | MISSING | Activities: at least restaurant, bar or club, and one minigame (bowling, pool); each ends with a result and a mood change | NEW: `Date: finishing the restaurant activity raises relationship by a defined amount (1-10)` |
| DAT-06 | P2 | MISSING | Complete: a date ends on reaching the end condition or the player saying goodbye, a follow-up text arrives within 1-4 game hours, relationship is saved | NEW: `Date: completion sends a follow-up text within 4 game hours and saves the new level` |
| DAT-07 | P2 | MISSING | Cancel: the player or the NPC can cancel before the start; a cancelled date costs a defined penalty and sends a text | NEW: `Date: cancelling lowers the relationship by the defined amount and sends a text` |
| DAT-08 | P2 | MISSING | No-show recovery: if the player is over 30 game minutes late or absent, the date fails, the NPC sends a text and can be re-invited after a cooldown; no stuck waypoint or stuck NPC | NEW: `Date: 45 game minutes late fails the date and clears the waypoint and the NPC state` |
| DAT-09 | P2 | MISSING | Preferences and jealousy: each NPC has likes and dislikes (venues, clothes, fitness); a mismatch lowers mood (SA girlfriends have required fitness and clothes) | NEW: `Date: a disliked venue scores lower than a liked one` |
| DAT-10 | P2 | PARTIAL | Appearance reactions: a fit player is complimented, an unfit one put down | E: `a woman on the street compliments a fit player and puts down an unfit one`, `high appeal earns glances and compliments...`, `an unfit player gets turned down` [body] |
| DAT-11 | P2 | MISSING | Progression stages: stranger, acquaintance, friend, close or dating, partner; each stage unlocks new options; romance unlocks affection (P2-04) | NEW: `Relationship: stage thresholds unlock the matching options` |
| DAT-12 | P2 | MISSING | NPC-initiated invitations: at higher levels the NPC invites the player; declining is allowed with a consequence | NEW: `Date: a high-level NPC sends one invite per 2 game days at most` |
| DAT-13 | P2 | MISSING | Relationship state, completed dates and cooldowns persist and are per player | NEW: `Date: completed dates equal after save and load`, `Date: player B has no history with player A's contact` |

Visual: one full date (text, pick-up, restaurant, goodbye, follow-up text) recorded in one take beside R36 and R35 for pacing; nothing stuck, and no on-screen content past a kiss.

## P2-04 Affection: hold hands, hug, kiss

Refs: R38 (Sims 4), R36 (SA kiss `Rmw17jUY1rE`, `23STP1OaVpc` bad date). Existing on `feature/body`: hug on screen for a fit player, hand placement on her back, she stands for the hug.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| AFF-01 | P2 | PARTIAL | A hug: both characters aligned face to face, arms placed, animation start and end synchronized within 0.1 s, then both released to control | E: `a fit player gets a yes and a hug on screen`, `his hands sit on her back (behind her spine...)`, `she stands for the hug (standing idle, feet down)`, `passers-by walk round a couple in a hug` [body]. NEW: `Affect: hug start and end times differ by under 0.1 s between the two bodies` |
| AFF-02 | P2 | MISSING | Hold hands: offered by the player, accepted by the NPC; the hand IK touches within 5 cm; works standing | NEW: `Affect: held hands stay within 5 cm for 5 s standing` |
| AFF-03 | P2 | MISSING | Hold hands while walking: the partner matches the player's pace within 15%, keeps within 1.0 m, and turns together; breaks cleanly at obstacles, stairs and sprint | NEW: `Affect: walking 30 m hand in hand, mean gap under 1.0 m, grip break when sprinting` |
| AFF-04 | P2 | MISSING | Kiss: shown, short (2-4 s), mutual, only at a relationship stage that allows it; heads align by height; the camera frames both | NEW: `Affect: kiss only runs at romance stage 2 or more` |
| AFF-05 | P2 | MISSING | Mutual consent: the NPC may refuse any affection, with a refusal animation and line; refusal never forces the action; a refused action costs mood | NEW: `Affect: a refusing NPC cancels the action before any contact` |
| AFF-06 | P2 | MISSING | Adults only: affection is available only with NPCs flagged adult; never with a pedestrian of a child body model | NEW: `Affect: the target NPC has age >= 18 and an adult model`; repeats CON-07 |
| AFF-07 | P2 | MISSING | Height support: for height differences up to 25 cm, hands and heads meet using offsets (an adjustable pair anchor), no hovering | NEW: `Affect: heights 1.55 and 1.90 m: hand gap under 5 cm during a hug` |
| AFF-08 | P2 | MISSING | No clipping: hands, arms and heads do not intersect torsos by more than 3 cm during any affection animation; hair and clothes do not pass through the partner | NEW: `Affect: max penetration under 3 cm across all poses and a set of 6 body types` |
| AFF-09 | P2 | MISSING | Clean interruption: damage, a gunshot, a nearby crash, a police arrival, a car entry, death or disconnect ends the animation within 0.3 s and both characters regain valid, upright control with no T-pose or stuck IK | NEW: `Affect: a gunshot within 20 m interrupts, and both characters are controllable in 0.5 s` |
| AFF-10 | P2 | EXISTING | Anything beyond a kiss fades to black with sound only, no pain sounds, and restores health | E: `somewhere private is a fade to black with sound only, no pain sounds, and restores health`, `fade-to-black scene: rocking, creaks, kisses and playful lines, no pain sounds` [body, sound]. NEW: `Affect: no rendered frame in the fade scene shows two bodies (screen is black from the cut)` |
| AFF-11 | P2 | MISSING | Replication: paired animations are replicated to nearby players; only the server decides whether the pair starts | NEW: `Net: a hug between host player and an NPC plays on the client with start difference under 0.2 s` |

Visual: hold hands while walking, a hug and a kiss, from two angles, with a short and a tall partner, beside R38 and R36. The framing and sync must read as natural; no sliding or hovering.

## P2-05 Walking and travelling together

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| WLK-01 | P2 | MISSING | A partner follows or walks beside the player (within 2.5 m, speed matched), navigates obstacles with the nav system, avoids traffic | NEW: `Companion: follows over 80 m of pavement with at most 4 s over 4 m behind` |
| WLK-02 | P2 | MISSING | Recovery when separated: after over 25 m, the partner teleports to a valid spot out of view or calls out; no stuck partner | NEW: `Companion: partner stuck behind a wall reaches the player within 15 s or is re-placed out of view` |
| WLK-03 | P2 | MISSING | Vehicle: the partner enters the passenger seat when the player drives, exits when the player stops | NEW: `Companion: partner is in the passenger seat while driving at 15 m/s` |
| WLK-04 | P2 | PARTIAL | Existing NPC follow code is reused for it | E (partial): follow logic exists in Pedestrians and Occupant [people], no check for a companion |

Visual: a long walk and drive with a partner beside R37, R38 (`wf2DFFG80YQ`) and R36.

## P2-06 World interruptions of social actions

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| INT-01 | P2 | MISSING | Combat near a date or affection: the partner reacts (flees or fights per temperament), the date is suspended or fails per the situation | NEW: `Interrupt: a fight within 10 m suspends the date for the partner` |
| INT-02 | P2 | MISSING | Police pursuit (1 star or more) suspends the date and any phone text-initiated meetings; resumes or fails after the chase | NEW: `Interrupt: a wanted level pauses the date timer` |
| INT-03 | P2 | MISSING | Vehicle entry: a hug or hold hands ends cleanly when the player gets in a car | NEW: `Interrupt: entering a car ends hand holding with both controllable` |
| INT-04 | P2 | MISSING | Player or NPC death, arrest, or a disconnect ends or suspends the action safely; no stuck animation, waypoint or NPC state | NEW: `Interrupt: dying during a hug leaves the NPC free and the date failed` |
| INT-05 | P2 | MISSING | Server timeouts: a partner or date state with no update for 60 s resets (multiplayer) | NEW: `Net: a disconnect during a date resets the NPC to free` |

## P2-07 NPC identity and personality (recurring NPCs)

Refs: R35, R39 (inspiration only; includes cut content), R43. Prioritise recurring and relationship NPCs before simulating everyone (guide 3).

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| IDN-01 | P2 | PARTIAL | Persistent identity: unique id, name, age, occupation, home, personality, preferences and memories, stored and reloaded | E (partial): archetype, temperament and voice-bank variety exist (`a street camera sees several archetypes`, `pedestrians have different temperaments`) [people, main]. NEW: `Identity: a recurring NPC keeps name, home and look after save and load` |
| IDN-02 | P2 | MISSING | At least 8 recurring NPCs (4 women, 4 men) at launch with distinct preferences (venue, clothing, fitness) and availability windows | NEW: `Identity: 8 recurring NPCs have distinct preference vectors (no two identical)` |
| IDN-03 | P2 | MISSING | Memory: the NPC remembers the last 5 interactions (a no-show, a gift, a refused kiss) and a line references them | NEW: `Identity: after a no-show the next greeting is the no-show line` |
| IDN-04 | P2 | MISSING | Rejection and rescheduling: a decline gives a reason; a rescheduled time is within the next 3 days | NEW: `Identity: a decline carries a reason id; reschedule is within 72 hours` |
| IDN-05 | P2 | MISSING | NPC-initiated contact respects availability and relationship; at most one unprompted text per NPC per game day | NEW: `Identity: no NPC sends over one initiated text per day` |
| IDN-06 | P2 | PARTIAL | No repeated identical lines | E: `a voice bank does not repeat a line until the pool has been used` [people] (voice only). NEW: texts: see PHN-13 |
| IDN-07 | P2 | MISSING | Reputation: NPC reactions and relationship reputation (the same reaction for acquaintances: a good reputation yields a warmer greeting) | NEW: `Reputation: a high-reputation player gets a warm greeting line, a low one a cold line` |
| IDN-08 | P2 | MISSING | Special abilities per partner (GTA IV chapters 94:44, 142:31, 188:29) are optional and cosmetic or small economy bonuses | NEW: `Identity: a partner bonus applies and does not stack beyond its cap` |

Visual: two recurring NPCs shown over a day (greeting, text, date) beside R35 and R43; they must be visibly distinct people, not one model with a new name.

## P2-08 Interiors and activities

Refs: R30. Existing: gym with treadmill, bench and bike, a chicken shack, a barber, a clothes shop, spray garage, gun store, safehouse markers; the shop-interior look-through is checked on `feature/world`.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| INR-01 | P2 | EXISTING | Gym: lifting, treadmill, exercise bike, boxing bag, workouts raise muscle, stamina and burn fat; gym-goers use the machines | E: `start lifting`, `lifting builds muscle`, `treadmill builds stamina`, `get on the exercise bike`, `the bike burns fat`, `lying bench press: flat on the back on the bench...`, `gym-goers work out at the machines...` [main, body] |
| INR-02 | P2 | EXISTING | Clothes: a new top, trousers and shoes bought; barber: haircut, dye and beard; look saved | E: `clothes shop: new top, trousers and shoes`, `barber: haircut, dye and beard`, `look is saved`, `camera returns after the barber` [main] |
| INR-03 | P2 | PARTIAL | Shops have walk-in interiors: enter a door, see an interior, leave; no pop through walls | E: `you can see into the shops through their windows (interior shows vs opaque glass)` [world] covers windows only. NEW: `Interior: walking through a shop door loads an interior with a clear exit within 5 s` |
| INR-04 | P2 | MISSING | Bowling minigame: 10 frames, 2 throws, correct scoring (strike and spare), partner turns, a date activity | NEW: `Bowling: a scripted game of strikes scores 300` |
| INR-05 | P2 | MISSING | Pool minigame: balls, pockets, turns, a win condition | NEW: `Pool: potting the 8-ball last wins` |
| INR-06 | P2 | MISSING | Arcade minigames (at least 2 cabinets) | NEW: `Arcade: a cabinet starts, scores and exits` |
| INR-07 | P2 | PARTIAL | Homes and safehouses: buy a property (cost, ownership saved), enter, save, change clothes, store a car; safehouse markers exist in the map | E (partial): `a police station in every district`, `the chains are in the districts (... safehouses, police)` [world]. NEW: `Home: buying a house deducts the price, saves ownership, and the front door enters it` |
| INR-08 | P2 | MISSING | Nightlife and food as date venues: a bar, a club, a restaurant, each with seating, music and a menu; a date at each is scorable | NEW: `Venue: the bar, the club and the restaurant each have seating for 2 and a date hook` |
| INR-09 | P2 | EXISTING | Eating costs money, heals, adds fat; ordering food | E: `eating costs money, heals and adds fat`, `order food`, `eating chicken raises fat...` [main, body] |
| INR-10 | P2 | MISSING | Interior and exterior NPC counts: interiors hold their own pool of NPCs and do not leak crowd | NEW: `Interior: NPC pool count returns to baseline on exit` |

Visual: walk into a gym, a clothes shop, a bar and a restaurant, play a bowling frame, beside R30; interiors must look lived in at SA level or better.

## P2-09 Progression and economy

Refs: R31, R33.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| PRG-01 | P2 | EXISTING | Muscle, fat, stamina, strength, hunger, sex appeal; they drift with time; fat slows you; muscle toughens; stats saved | E: `body stats are saved`, `muscle, strength and stamina drift down slowly`, `fat slows you down; stamina makes sprints and breath last longer`, `stats screen shows fat, stamina, muscle, strength, hunger and sex appeal`, `strength and hunger are saved...`, `training raises punch power` [main, body] |
| PRG-02 | P2 | EXISTING | Body morphs: fat is deeper and wider, muscle is broader, 5 body types visible | E: `body morph: fat is deeper and wider than normal`, `body morph: muscular is broader than normal` [body] |
| PRG-03 | P2 | MISSING | Weapon skill (accuracy and reload speed rise with use) | NEW: `Skill: 100 pistol hits raises pistol skill and lowers spread` |
| PRG-04 | P2 | MISSING | Driving skill and bike skill rise with use | NEW: `Skill: 10 minutes of driving raises driving skill by at least 1%` |
| PRG-05 | P2 | EXISTING | Money: earning refuses negatives and caps; spending refuses overspend; broke players cannot spend | E: `earning adds money, refuses negatives and stops at the cap`, `cannot overspend`, `a broke player cannot spend` [fix/known-issues, main] |
| PRG-06 | P2 | MISSING | Properties: buy and own with income per game day (a rent or a small business income) | NEW: `Economy: a bought property pays its income each game day` |
| PRG-07 | P3 | MISSING | Business ownership (VCS style): buy a business, protect it, collect income, expand; rivals and police react | NEW: `Business: owning 1 business yields income and a rival event within 3 game days` (R33) |
| PRG-08 | P2 | MISSING | Relationship reputation and wealth have effects: NPC reactions change with both | NEW: `Reputation: wealth and fitness change a stranger's greeting line` |
| PRG-09 | P2 | MISSING | Economy balance: a $200 job pays back a date cost of $50-120 in under 10 minutes of play | NEW: `Economy: a scripted job pays at least 2x the cost of one date` |

Visual: before and after bodies and the stats screen beside R31; the body change must read at a glance.

## P2-10 Customization and ownership

Refs: R26, R32.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| CUS-01 | P2 | PARTIAL | Appearance: clothing, hair, dye and beard exist; accessories and tattoos do not | E: `barber...`, `clothes shop...` [main]. NEW: `Appearance: a hat and a tattoo can be bought and saved` |
| CUS-02 | P2 | MISSING | Tattoos: at least 8 original designs on arms, torso and legs, hidden by clothes correctly, saved | NEW: `Tattoo: a bought tattoo is drawn on the arm mesh and saved` |
| CUS-03 | P2 | EXISTING | A spray garage repairs and repaints | E: `spray garage repairs and repaints`, `respray clears the wanted level` [main] |
| CUS-04 | P2 | MISSING | Vehicle customization (SA Transfender): wheels, spoiler, paint, vinyl and engine tier; changes visible and saved | NEW: `Garage: a bought spoiler and wheels draw and save`, `Garage: an engine upgrade raises top speed by 5-15%` |
| CUS-05 | P2 | MISSING | Personal vehicles: the player owns a car that persists after save and load, is parked in a garage or at home, and cannot be stolen while stored | NEW: `Ownership: an owned car returns at its garage after a restart` |
| CUS-06 | P2 | MISSING | Vehicle repair costs money, scaled by damage | NEW: `Garage: repair cost is proportional to damage and deducts money` |
| CUS-07 | P2 | MISSING | Towed vehicles (R14 14:04): an abandoned owned car is towed, not deleted, and can be retrieved for a fee | NEW: `Ownership: an abandoned owned car is towed and can be retrieved` |

Visual: a tuning shop and a garage visit beside R26; paint and parts must look like paint and parts, not a recolour.

## P2-11 Multiplayer social and communication

Refs: R40.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| MSO-01 | P2 | MISSING | Proximity text chat and voice (heard within 25 m, falling off by distance); push-to-talk and a mute toggle | NEW: `Chat: a message is delivered only to players within 25 m`, `Voice: gain at 20 m is under 40% of gain at 3 m` |
| MSO-02 | P2 | MISSING | Mute and block: a muted player's chat and voice are not heard; a blocked player cannot message or invite; saved | NEW: `Chat: a blocked player's message is dropped on the receiver` |
| MSO-03 | P2 | MISSING | Report: a report captures the last 50 chat lines, the reporter and target ids, and is queued for review; no auto-ban | NEW: `Report: a report stores context and ids` |
| MSO-04 | P2 | MISSING | Trading and gifting: both parties confirm, items and money move atomically, a cancel leaves both unchanged | NEW: `Trade: both confirm moves items; one cancel moves nothing` |
| MSO-05 | P2 | MISSING | Shared vehicles: multiple players in one vehicle with seat sync; a co-op mission starts and ends for the group | NEW: `Net: 2 players in one car see the same driver and passenger` |
| MSO-06 | P2 | MISSING | Sessions: private (invite only) and public; persistent inventories, homes and vehicles; join and leave without losing state | NEW: `Session: a private session refuses a non-invited join` |
| MSO-07 | P2 | MISSING | Player-to-player consensual social animations (hug, handshake, dance): both must accept; either can cancel | NEW: `Social: a hug request needs the target's accept; decline cancels` |
| MSO-08 | P2 | MISSING | Private phone messages are scoped to the intended player; a second client cannot read them even by crafting a request | NEW: `Net: request for another player's thread returns refused` |
| MSO-09 | P2 | MISSING | Persistence per player: inventory, phone, relationships, possessions have no cross-player leakage after restart | NEW: `Save: two players' data stay separate across a restart` |

Visual: two clients in a hug, a trade, and a shared car, beside R40 for chat feel; both views agree.

# PHASE 3: NPC schedules, emergent encounters, business ownership, polish

Build on the Phase 1 and 2 systems; do not start before the date loop and the multiplayer foundations are stable. Guide 3: "Prioritize recurring and relationship NPCs before simulating everyone."

## P3-01 Living city: routines, emergency services, encounters, persistent identities

Refs: R27, R28, R29, R43.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| CTY-01 | P3 | MISSING | Daily routines for recurring NPCs: wake, travel, work, eat, shop, exercise, socialize, return home, sleep; at least 5 states per day tracked by the clock | NEW: `Routine: a recurring NPC is at work at 11:00, at home at 03:00, on 8 of 10 test days` |
| CTY-02 | P3 | MISSING | Crowd NPCs follow simple loops (walk, shop, sit, jog) for the rest; light simulation only near the player | E (partial): `gym-goers work out at the machines...`, `people swim in the sea and lie, stand about or walk along the beach` [body, people]. NEW: `Routine: 100 background NPCs spend time in at least 3 states` |
| CTY-03 | P3 | MISSING | Emergency services: an injured or dead NPC calls an ambulance that drives with siren, parks within 5 m, paramedics treat or collect (R27); a fire dispatches a fire truck with a hose; a crime dispatches police | NEW: `Emergency: a dead pedestrian draws an ambulance within 90 s`, `Emergency: a burning car draws a fire truck within 120 s`, `Emergency: a witnessed mugging draws police within 60 s` (an ambulance vehicle class and siren audio exist; there is no response AI) |
| CTY-04 | P3 | MISSING | Random encounters: robbery, a fight, an accident, a stranded motorist, a street performer, a stranger asking for help; at most one active per 200 m, each can be ignored, resolved or fail, and leaves no stuck state | NEW: `Encounter: 6 types each spawn, resolve or time out and clean up` |
| CTY-05 | P3 | MISSING | Persistent identities: recurring NPCs exist in the world at their routine place, with home and memory; swapped out of memory and back without change | NEW: `Identity: unload and reload keeps name, home, memory` |
| CTY-06 | P3 | MISSING | Emergent interplay: a crime near an NPC makes them flee, call police, and later talk about it (remembered); two systems influence each other, not only scripts | NEW: `City: witness NPC calls police within 10 s of a crime in view and refers to it in the next greeting` |
| CTY-07 | P3 | MISSING | Rival or protective reactions to carjacking, robbery and fights from gangs by district (R14 26:39 vandalize) | NEW: `Gang: a gang member vandalizes a car in a rival district at 1 in 5 passes` |
| CTY-08 | P3 | MISSING | NPC profiling and info (RDR2 and Watch Dogs 2): hovering an NPC shows name and occupation for recurring NPCs only | NEW: `City: only recurring NPCs show a name` |

Visual: a day of one recurring NPC, an ambulance response and one random encounter beside R29, R27 and R28.

## P3-02 Small details with high immersion value

Refs: R42, R43. Existing: traffic lights, radio, 3D audio, wet roads; weather and the prop umbrellas on carts are on `feature/world`.

| ID | Ph | Status | Must-have | Smoke check |
|---|---|---|---|---|
| IMM-01 | P3 | EXISTING | Working traffic lights, 3D positional sound and a radio with mixer groups | E: `traffic lights built and cycling` [main], `sounds are 3D in the world and flat in menus`, `radio plays through the Music mixer group`, `mixer routes each kind of sound to its group` [sound, radio] |
| IMM-02 | P3 | MISSING | Cars obey lights: traffic stops at red within 1 s of the change and moves on green (no running red at over 10% of arrivals) | NEW: `Traffic: arrivals at red stop in over 90% of 50 samples` |
| IMM-03 | P3 | MISSING | Gas stations: refuel at a pump, fuel level and a cost, an empty tank slows the car, the store has food | NEW: `Fuel: an empty tank stops the car; paying refills` |
| IMM-04 | P3 | MISSING | Trains and public transport: a train on a track with stations and a timetable, a bus on a loop, a taxi on request; riding is possible and the player is safe | NEW: `Transit: a train runs a loop at 15-25 m/s and a player can board and exit` |
| IMM-05 | P3 | MISSING | Footprints in sand and wet pavement that fade in 20-60 s | NEW: `Trace: footprints appear on sand and fade in 20-60 s` |
| IMM-06 | P3 | MISSING | Blood trails: a wounded person bleeds decals along the path, drying in 60 s | NEW: `Trace: a hurt walker leaves decals` |
| IMM-07 | P3 | MISSING | Wet clothing after rain or swimming, drying in 120 s; NPCs use umbrellas in rain | NEW: `Wet: clothing wetness is 1 after swimming and under 0.2 after 120 s`, `Rain: at least 20% of walking NPCs carry an umbrella in rain` |
| IMM-08 | P3 | MISSING | Destructible street objects: bins, signs, bollards, fences and benches react to a hit (fall, bend or break) | NEW: `Props: a 10 m/s hit knocks a bin over and a bollard bends` |
| IMM-09 | P3 | PARTIAL | Greeting and antagonizing strangers (RDR2): greet gets a reply, antagonize starts a fight or a flee; both give lines | E (partial): speech for bump, dodge, shove situations [people]. NEW: `Social: greet and antagonize both change state and speak` |
| IMM-10 | P3 | MISSING | Police recognizing crimes: a witnessed crime adds stars, an unwitnessed one does not | E: `a cop who sees a carjack adds a star (one behind a wall sees nothing)` [carjack]. NEW: same for assault and theft |
| IMM-11 | P3 | PARTIAL | Idle animations: people shift, check phones, smoke, stretch; no frozen T-pose | E: `every active pedestrian is animated, none in a T-pose` [density]. NEW: `Idle: an idle NPC changes pose at least once in 20 s` |
| IMM-12 | P3 | EXISTING | Environmental audio follows district and hour, rain sound with rain, engine and traffic sounds; footsteps follow the ground | E: `ambience follows the district and the hour`, `rain sound comes with rain`, `footsteps follow the ground (grass, sand, road, water)`, `nearby traffic has engine sound` [sound] |

Visual: a rainy street with umbrellas, footprints and wet clothes; a gas station stop; a train ride; beside R42.

# Gap list and ranking, and notes

The ranked gap list (missing items, Phase 1 first) is a separate file, `palmcity-ref/feature_gap_list.md`, and is copied in the repo as `Docs/FeatureGapList.md`. Summary below.

## What to build first (Phase 1 missing, by importance)

1. A real netcode layer and replication (MPF-03 to MPF-09, DMG-11): every other mechanic must be synced, and retrofitting is the most expensive.
2. Vehicle damage and collision (DMG-02 to DMG-07, DMG-09): Michael's most-asked-for gap, and the weakest area by eye.
3. Police behaviour beyond tailing (POL-03, POL-04, POL-06, POL-08, POL-09, POL-12).
4. Fall, jump and vault (TRV-06, TRV-07, TRV-09, TRV-10), and the stamina winded pose (TRV-03).
5. Driving feel (DRV-03 to DRV-07).
6. Bike physics and ejection (BIK-03 to BIK-06).
7. Death and hospital respawn (DTH-01, DTH-02).
8. Gunplay (GUN-03, GUN-05, GUN-06) and melee (MEL-02, MEL-06 to MEL-08).
9. Atmosphere (ATM-04 to ATM-06, ATM-09), and cheat gating (CTL-03).

## Reference notes and corrections found while checking the clips

- Michael's `_IoP3arZr4Q` is "what happens if you leave your car alone": NPCs steal parked cars. It is not the player's enter and exit animation. R22 stands in until Michael sends an SA enter and exit clip.
- Michael's aim clip `SYz-AdR4aI4` is "aim at police in every GTA game", about police reactions, not about aiming mechanics, recoil or weapon switching. Gunplay still needs a clip.
- The three crash clips map as: `zOMmc8RzhgY` hits on pedestrians and high-speed crashes, `FfHUWQDCZDg` reverse into a pole, `1jPgR4k7v8U` shooting a parked car. Michael asked for "cars breaking"; shot-up cars, fire and explosions come from the third.
- Guide 1's "San Andreas Wasted compilation" (`_HhNMT-Nh1Q`) is "Wasted Compilation #2", plain San Andreas, although the guide calls it "modded". Its Busted link points to videoclip.bg, not YouTube; `DUAbCWFuWW0` replaces it.
- Guide 2's two direct links are the GTA IV girlfriends guide (`_l7wJgCyahQ`; the guide uses it twice) and the GTA IV phone calls compilation (`b0ivC6Rwfw8`, which includes cut content).
- No usable clip was found for: GTA V phone app list, number exchange in GTA RP, an arcade cabinet, a nightclub. These need a Michael pick or a later search.
- Most picked clips are by title and chapter only, not watched; watch before treating one as formal evidence.

## Smoke check inventory (what exists, where)

The 482 distinct check names are in `Assets/Scripts/Smoke*.cs` across the branches. Existing checks cited here live on: `main` (95), `fix/known-issues` (49 more), `feature/player-state` (14), `feature/vehicles` (14 plus 12 rides), `feature/carjack` (22), `feature/density` (14), `feature/graphics` (29), `feature/sound` (17), `feature/body` (55), `feature/world`, `feature/people`, `feature/radio`, `feature/characters`, `feature/movement` (66 new). None of those branches is merged to `main` yet, so a mechanic is only "done" after the PRs land and the full smoke passes on `main`.

## Open decisions for Michael

1. Which clip to use for an SA enter and exit, gunplay (aim, recoil, reload), an arcade, a nightclub, and the phone app list.
2. Whether a 6-star maximum (as in the 6-star clip) replaces the current 5-star cap.
3. Which netcode library: the existing code was written for Netcode for GameObjects, host-authoritative; the package is not in the manifest yet.
