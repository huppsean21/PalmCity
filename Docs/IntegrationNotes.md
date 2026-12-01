# feature/integration: all Phase 1 feature branches in one build

Built 2026-12-01 (MT) by the GTA Repo bot for Michael Lynch, for Sean to review. It replaces merging the feature PRs one at a time:
every branch is merged here in dependency order, conflicts are resolved keeping both features' behaviour, and the combined smoke
suite runs on the single result.

Baseline: `origin/main` b9fb19d374c03457d11d41fc2464e60a92eb4678.

## Merge order and source tips

Committed tips only. Lanes still working in their local checkouts were fetched read-only as a git remote (`lanes`); nobody's
checkout was touched and no uncommitted work is included.

| # | Branch | Tip merged | Source | Notes |
|---|---|---|---|---|
| 1 | feature/gamepad-input | dec1b13 | origin | no conflicts |
| 2 | feature/player-state | 1096bba | origin (the local lane ref 99b85a7 is older, contained) | includes PR #3 characters, already merged into it by Sean |
| 3 | feature/characters | a899a09 | origin | already contained via player-state |
| 4 | fix/known-issues | 8be2ce6 | origin | |
| 5 | feature/vehicles | 138c3af | origin | |
| 6 | feature/graphics | b20f785 | origin | |
| 7 | feature/density | 56666d8 | origin | |
| 8 | feature/carjack | 959c072 | origin | |
| 9 | feature/world | 139c2ee | local lane (one commit ahead of origin 421c94d) | |
| 10 | feature/sound | e75c59c | origin | |
| 11 | feature/movement | 24ed0dc, then 633fdba | local lane = origin | merged twice: 633fdba (DMG-09) landed during integration |
| 12 | feature/radio | 89cd52c | origin | |
| 13 | feature/hud-vehicles | 5551eed | local lane = origin | includes the audit fixes (save, car ground/ramp/yaw, police LOS/arrest) |
| 14 | feature/acceptance-criteria | 2130caf | origin | docs only |
| – | feature/body | cb8c199 | NOT MERGED | blocked: see "Not merged" |
| – | feature/people | 8cf8cf6 | NOT MERGED | blocked: see "Not merged" |

After the merges, one integration-only change: `IVehicleInput` (see below).

## Not merged (needs a decision)

**feature/body and feature/people** are built on the old lineage: the procedural/legacy body and the `People/AnimatedHuman` +
`AnimatedWoman` crowd on legacy `Animation` (women, hugs, joggers, gym-goers, PedLife/PedSpeech/PedAttitude/PedBody). Everything
else (characters, density, world, movement) moved to the Quaternius Humanoid rig with an Animator crowd (`Characters/Crowd`),
pooling, LOD and world grids. A trial merge of body gave modify/delete conflicts on `Models/Character.fbx` and
`Blender/character.py`, rename collisions (People/AnimatedWoman → Characters/) and 13 `Pedestrians.cs` hunks between two whole crowd
systems, so it was aborted rather than resolved by deleting one crowd. Recommendation: a dedicated port of the body/people crowd
features onto the Humanoid Animator crowd, as its own PR on top of this branch. feature/people also contains commit 422d35a
("People: mature nudity…", `PedMature.cs`), which needs Michael's content decision before it is ported (house rule: no explicit
sexual content, fade to black).

## Conflict log

Every conflict and how it was resolved, merge by merge. "Both" means both features' behaviour is kept.
gamepad-input, player-state and characters merged without conflicts.

### fix/known-issues (8be2ce6) into gamepad+player-state+characters
- SmokeTest.cs: both sides appended new test helpers at the same spot (characters: Snapshot/LineUp pictures and CrowdSpeed; fix: PoliceModelSpeedChecks and ContactShadowCheck). Kept all four, each method closed separately.
- Wanted.cs (PoliceCar): characters added the on-foot Officer Update/OnDestroy; fix added PassTraffic lane-clearing steering. Kept both.
### feature/vehicles (138c3af)
- Models.cs (CharacterAnimator) — the big one. feature/characters (PR #3, already merged by Sean) replaced the procedural jointed player with the Quaternius Humanoid rig driven by an Animator; feature/vehicles was branched before that and added the bike/quad/cart rider pose (SetRide, SetRideTargets, ApplyRidePose, contact measurements) on the old procedural bones. Kept the Humanoid body (the accepted direction) and ported the rider API onto it: the same public members, hips moved onto the saddle, a rig-agnostic two-bone reach for legs (to the pedal/peg markers, so pedalling follows the cranks) and arms (palms to the grips), chest lean search kept. The Animator's Seated state is used while riding. The procedural figure's mesh builder and walk cycle (vehicles' side of the hunks) are dropped because the Humanoid rig replaces them.
- CarModel material work (CarSurface/CarMat/liveries) auto-merged.
- CREDITS.md / README.md: both sections kept (characters + vehicle roster).
### feature/graphics (b20f785)
- Car.cs (Car setup) and Traffic.cs (traffic car spawn): vehicles added per-class models, ride height and rider parts; graphics added night headlights (NightLights.AddCar). Kept both: the model/ride-height setup runs first, then the night lights are attached.
### feature/density (56666d8)
- Traffic.cs spawn: vehicles picks a VehicleSpec per street (area-weighted classes); density reuses pooled cars by CarType. Combined: pick the spec by street, reuse a pooled car only of the same spec (so a pooled bus never comes back as a taxi), else build a new one and count it. Reuse() now keeps the class-scaled cruise speed from vehicles.
- SmokeTest.cs: police-model speed checks (fix/known-issues) and gait checks (density) both kept.
### feature/carjack (959c072)
- Models.cs: carjack added the at-the-wheel driver pose (SetDriveTargets, SnapRide, AtWheel, HeadTopPosition, ContactHeadClear/Recline) to the procedural rider solver. Ported onto the Humanoid rider pose from the vehicles merge: the body scales to the cab, the hips follow the seat back's recline on top of the Animator's driving clip, chest lean is skipped at a wheel, roof head-clearance measured from the head bone.
- Wanted.cs (PoliceCar): two officer systems met. feature/characters seats a visual Quaternius `Officer` that steps out and aims; feature/carjack seats an `Occupant` cop who can be dragged out, chases on foot, aims and shoots. Kept one officer per car: the Occupant (it carries the behaviour), now built on the Quaternius police model (and SWAT uniform) through a new optional model argument on CharacterAnimator.Build. Occupant exposes Anim/Variant/Out/HasAimed/Gun/Hand so feature/characters' officer checks still run unchanged in substance (only the variable type in SmokeTest changed from Officer to Occupant). The old Officer.Tick/Shoot calls were removed from PoliceCar; the Officer class stays in Characters.cs (unused by police cars) for now.
- Car.cs: carjack's door/cabin/locks setup and graphics' night lights both kept. CREDITS.md: both kept, wording updated to the Humanoid rig.
### feature/world (139c2ee, local tip, one commit ahead of origin)
- Traffic.cs: world spawns per StreetGrid (core, farm, docks, highways) and picked a CarType with farm/docks truck weighting; vehicles/density pick a VehicleSpec per street and pool by spec. Combined: the spec is picked by street, then world's weighting swaps in farm trucks/pickups on farm roads (75%) and box trucks at the docks (50%); the pool returns only a car of the same spec (world's own fix for farm trucks turning into sedans, made exact); TrafficCar.Create takes the grid and the spec (overloads kept for the old CarType and grid-less callers); cruise speed = world's highway/street range x vehicles' class factor, at spawn and on reuse.
### feature/sound (e75c59c)
- Wanted.cs: sound added the loudhailer timer (m_nextHail) and the new pistol sample; density had already moved police shooting into PoliceCar.Shoot() (with the "calm" cheat and stars check). Kept density's method and both fields, and put sound's "Weapons/Pistol" sample in it.
- Weapons.cs (punch): characters' punch animation trigger and sound's whoosh/grunt both kept.
- CREDITS.md: sound credits appended.
### feature/movement (24ed0dc)
- Game.cs — the audit's conflict: world's fallback respawned the player in deep water with "You can't swim yet"; movement made the sea swimmable. **Swimming wins**: the respawn now only fires when the player falls below the sea bed (or below -1.6 m where there is no water), with the message "Fell off the world" and sound's splash sample.
- Two water models: movement's `Water` (surface/bed providers, written to be plugged into the world's water) and world's `Sea` (shelf beach, island shores, shore texture). CityBuilder now plugs world's Sea into Water.SurfaceProvider/BedProvider right after the shore is baked and sets Sea.PlayerCanSwim. The swimming surface is the sea's rest level (the 8 cm visual swell is not followed by swimmers).
- Two BeachLife classes: world's (beach crowd from the pedestrian pool: sunbathers, strollers, volleyball, frisbee, waders, swimmers) keeps the name and owns the beach; movement's (Animator swimmers with the swim stroke) is renamed SeaSwimmers and its smoke check follows the rename.
- Water.shader: world's shore texture/swell constants and movement's underwater clip parameters both kept. CityBuilder: movement's underside-of-the-surface quad and world's beach dressing both kept.
- Police officer melee: movement taught the old `Officer` to be punched and kicked (IMeleeTarget, Down, Incapacitated, StepOut). Police cars are driven by carjack's `Occupant` since the carjack merge, so Occupant now implements IMeleeTarget the same way (damage and heat through Occupant.Hurt, knockdown/flinch through MeleeReactions on the Humanoid animator), Melee.Targets() includes occupants on foot, Cover ignores them, and PoliceCar.Shoot keeps movement's "an incapacitated officer can't shoot" rule.
- CharacterAnimator: movement's swim pitch/lift and block layer kept with the rider/driver Seated flag; the ride pose now only squares the body back up once after a ride, so it no longer cancels the swim pitch every frame.
- GameInput: union of the new keys (rmb, gDown from carjack, cDown from movement). PlayerController: sound's positional footsteps at movement's sprint threshold. Pedestrians: movement's Melee.HurtPlayer with sound's hit/whoosh/insult audio; ragdoll clear and world's scripted reset both kept. Car.cs: carjack's throw-off constants and movement's driver-hurt constants both kept.
- SmokeTest: world's `only=` targeted sections and movement's fight/motion/video/cover modes both kept; all check sections from both sides run in the full smoke. SmokeCollisionLog: one class with both the detailed Log (world) and the Summary (fix/known-issues).
### feature/radio (89cd52c)
- GameInput: movement's cover key (C / right stick) and radio's station keys (-/= , . / mouse wheel / bumpers in a car) and the R radio wheel all kept; the bumpers switch weapons on foot and stations in a car (radio's rule).
- SmokeTest: movement's melee/hand/slope/swim sections and radio's RadioChecks all run.
- Integration breakage: Radio.cs loads the User Track Player with UnityWebRequest/DownloadHandlerAudioClip, but the project manifest never enabled those built-in modules (the radio lane had never compiled in the editor). Added com.unity.modules.unitywebrequest and com.unity.modules.unitywebrequestaudio to Packages/manifest.json.
- Music is all Kevin MacLeod CC BY 4.0 originals (TRACKLIST.md); no audio files committed; users' own tracks are git-ignored.
### feature/movement again (633fdba, DMG-09 car-hits-pedestrian fix, committed after the first movement merge)
- Pedestrians.Update: movement removed the per-pedestrian StruckByCars scan (audit defect: distance-only kill and peds×cars cost) in favour of one OverlapBox per moving car + closing-speed + barrier check. World had added `|| Scripted` to the early-out after that call. Resolution: the StruckByCars call is gone (movement), the `Dead || Scripted` early-out stays (world).
### feature/hud-vehicles (5551eed: radar, weapon wheel, pickups, crash damage/deformation, trailers, traffic LOD/avoidance, and the audit fixes for save, car ground/ramp/yaw and police LOS/arrest)
- Game.Load: hud's audit fix (TryReadSave main → .bak, validate, then CommitSave) replaces the inline load. CommitSave's position guard now uses world's WorldMap.OnLand (y up to 400 m) instead of the old island square, so a save anywhere on the big map still restores.
- Wanted: hud's physical arrest (BeginArrest → Held, bustTimer → Booked, CancelArrest; LOS-gated "close") kept, with world/density's `calm` flag (tests and pictures) still blocking arrest.
- Car.OnCollisionEnter: movement's driver-hurt/camera-jolt and hud's long-drop explosion both kept; hud's audit restructure (record the crash time even when audio is not ready, so steering yields to the collision) replaces the old early return on !Sfx.Ready.
- Traffic.TrySpawn: world's road-network spawn (any grid, along the whole road, Density ring and view test) kept, plus hud's "don't pop in beside or behind the camera" test using the same distance. Red lights: world's per-grid `signals` flag and hud's "fleeing drivers run it" both apply.
- GameInput: union of fields (movement's cDown/rsDown for cover, radio's station keys, hud's tabHeld/qHeld/pDown/rsHeld for the weapon wheel). Right stick: click = cover (movement), hold = weapon wheel (hud) — flagged for a controller-feel review.
- Pedestrians: movement's Melee.HurtPlayer (honours blocking) kept over hud's direct player.Hurt.
- Weapons: the player's shoot animation (body) and hud's drive-by counter both kept.
- SmokeTest: hud's PC_ONLY/SmokeWant suite filter kept for its suites (input, state, vehicles, rides, doors, carjack, drivers, sound, radio, hud, audit, shadows); movement's melee/hands/slopes/swim run under the key "movement"; with no filter (the full smoke) everything runs. World's `only=` and movement's fight/motion/cover/pedhit modes are unchanged.

### Integration-only change: one vehicle input interface (IVehicleInput)
- New `Assets/Scripts/VehicleInput.cs`: `VehicleCommand` (throttle 0..1, brake 0..1, steer -1..1, handbrake, sequence), `IVehicleInput`,
  `PlayerVehicleInput.Local` (reads GameInput) and `AiVehicleInput` (set by police and tests).
- `Car.FixedUpdate` reads one command per physics step from `Car.InputSource` (the player's input when a player is at the wheel, the
  car's `AiInput` when AI-driven), clamps it, records it as `Car.LastCommand`, and that single command drives the same handling,
  collisions and damage for both. Engine revs, skid audio and the front-wheel steer angle read the same command.
- `PoliceCar` (Wanted.cs) now drives with `Car.AiInput.Set(steer, throttle, brake, handbrake)` / `Stop()`. `Car.aiMove`/`aiHandbrake`
  remain as compatibility properties over AiInput (one remaining caller, SmokeVehicles).
- This is the Stage A input contract from the vehicle-networking decision below; no netcode yet.

## Decision: vehicle networking (ChatGPT decision record, 2026-12-01; adopted)
- Stage A: server-authoritative Rigidbody cars, interpolated client replicas, a single simulation writer. Clients send only
  throttle, brake, steering, handbrake and sequenced action requests (the `VehicleCommand` above), never positions or hit reports.
- Rates: physics 60 Hz (fixedDeltaTime 1/60), NGO network tick 30 Hz, 100 ms remote interpolation buffer, extrapolation capped at
  about 100 ms, stale input expires after 250 ms. Network ticks, physics steps and render frames stay separate.
- The server owns transforms, velocity, seats, collision impulses, damage, deformation, police commands and crime attribution.
  Host input goes through the same validation path. Late joiners get full state including deformation.
- Stage B (only later, only if NET-V05 fails at 80–150 ms RTT): local driver prediction with bounded input history and
  reconciliation; never rewinds the live world or replays damage, crime, audio or deformation; resets on impact, seat change,
  teleport, destruction or arrest.
- Checks NET-V01..V06 are in Docs/AcceptanceCriteria.md (P1-12) and are NOT RUN until NGO exists.


## Phase 1 integration test groups (from ChatGPT's Phase 1 architecture note, 2026-12-01)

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

## Phase 1 release gate
Phase 1 is done only when all of these hold (measured, not estimated):
- Combined smoke suite on `feature/integration` (and later `main`): 100% pass.
- Every confirmed audit defect is fixed and has a regression test that failed before the fix.
- Each critical state transition (INT-A, INT-B, INT-C): 20 consecutive passes in a row.
- Multiplayer: 8 simultaneous players.
- Multiplayer endurance: one continuous 2-hour session.
- Save/load: 100 consecutive successful cycles.
- Zero unauthorized state changes, zero duplicate damage or transactions, zero unrecoverable (stuck) player states.
- Performance: stable 60 FPS at 1080p on the agreed hardware, Michael's Mac, with a p95 frame time of 16.7 ms or less.

## Combined smoke results

Pending: the first full combined smoke on this branch is queued (one Unity at a time on Michael's Mac).

## Audit finding (body lane): `Lifestyle.Private` is not a date lifecycle (confirmed, not fixing now)

ChatGPT's audit flagged `Assets/Scripts/Lifestyle.cs` (`Private`, ~lines 1311-1335) where `Dates` is incremented after the fade to black.
Checked against the code on `feature/body` (c316857): **the finding is real.**

What the code does:
- `Private(p, car, speed)` sets `InDate = true`, freezes the player, fades to black, hides the partner, plays the audio-only `IntimateScene`, waits for it to finish, restores health, then does `Dates++`, re-places the partner on a pavement, fades back up and clears `InDate` / `Partner`.
- `Dates` is a bare `public int ... { get; private set; }`. It is counted when the scene ends, not when a date succeeds; there is no date start, accept/decline, cancel, no-show or end state.

Why that is not a lifecycle:
- No relationship state: nothing records *who* the date was with (the partner is dropped and re-placed as an anonymous pedestrian), no affection or progression, no memory. A repeat with the same NPC is indistinguishable from a stranger.
- `Dates` is **not saved or loaded** (no reference in the save code), so it resets every session and is not synced for multiplayer.
- No failure paths: `car.transform` is dereferenced without a null check, and the wait loop `while (LastScene != null && !LastScene.Finished)` has no timeout. If the scene never finishes, the player stays frozen on a black screen. Nothing interrupts it (damage, wanted level, partner or car destroyed).
- The health bonus and `Dates++` run before the fade-up completes, so an interruption in the fade leaves them counted.
- There is no consent or acceptance model beyond `Appeal >= 60` and a 6 s offer window; no phone, numbers, texting or NPC-initiated contact (the Phase 2 guides).

Decision: **no dating work now.** Dating/phone/relationships are Phase 2 and are gated until Phase 1 passes (integration, audit defects, 21 transition cases, networking, endurance).
When Phase 2 starts, replace this with a real state machine (offer -> accept/decline -> travel -> scene -> end, with cancel and interrupt paths), a persistent per-NPC relationship record that is saved, and checks for each transition. Until then the current fade-to-black stays as a self-contained, non-graphic scene, and the only smoke check covering it (`SmokeBody`, "dates == datesBefore + 1") should be read as "the fade works", not "dating works".

Note on where this applies: the date code (`Private`, `Dates`, `IntimateScene`) lives only on `feature/body` today. `main`'s `Lifestyle.cs` has no date or hug code (it has no `Dates` at all), because the body slice was stacked on `feature/sound` and was not part of `feature/integration`. Anything that ports the body slice to main's Humanoid rig must carry this finding with it: do not treat `Dates` as a lifecycle.
