# PalmCity feature gap list

Text only. Generated from `acceptance_criteria.md` (1 Dec 2026, America/Boise). Status is measured against the open branches' heads, not `main`; in-flight unpushed work (GR-20 crash and damage, GR-13 fall and tumble) is not counted. Phase 1 gaps come first, ranked by importance; the full criteria, thresholds and proposed smoke checks are in `acceptance_criteria.md`.

Counts: P1 missing 46, P1 partial 25, P2 missing 81, P2 partial 8, P3 missing 18, P3 partial 2 (of 242 criteria).

## Phase 1: missing (build these first)

| Rank | ID | Gap | Why it ranks here |
|---|---|---|---|
| 1 | MPF-03 | A netcode layer (host plus clients) with a connection, player spawn and 20 Hz or better state sync | Netcode and replication must exist before other systems can be synced; the guide makes multiplayer a requirement. |
| 2 | MPF-04 | Vehicles replicated: position, velocity, damage state, occupants, doors | Netcode and replication must exist before other systems can be synced; the guide makes multiplayer a requirement. |
| 3 | MPF-05 | NPCs and traffic replicated for nearby players (spawned by the server only); same NPC seen by both clients | Netcode and replication must exist before other systems can be synced; the guide makes multiplayer a requirement. |
| 4 | MPF-06 | Police and wanted state replicated per player; weather and time of day synced within 1 s | Netcode and replication must exist before other systems can be synced; the guide makes multiplayer a requirement. |
| 5 | MPF-07 | Paired and combat animations replicate (fight, carjack, hug); a late joiner sees the current state | Netcode and replication must exist before other systems can be synced; the guide makes multiplayer a requirement. |
| 6 | MPF-08 | Cheat resistance: damage, money, kills computed on the server; a client request to change them is refused | Netcode and replication must exist before other systems can be synced; the guide makes multiplayer a requirement. |
| 7 | MPF-09 | Reconnect restores a valid state without duplicating the player or their vehicle | Netcode and replication must exist before other systems can be synced; the guide makes multiplayer a requirement. |
| 8 | DMG-02 | Cars collide solidly (no passing through traffic or the player); a 12 m/s impact into a parked car moves both and leave… | Michael's most repeated complaint (cars pass through each other, no real damage). |
| 9 | DMG-03 | Body deformation: panels dent at impacts above about 5 m/s, scaled by speed, and stay dented (R09 SA 14-19, IV 30-36) | Michael's most repeated complaint (cars pass through each other, no real damage). |
| 10 | DMG-04 | Windows crack then shatter after a heavy hit or 3-6 bullets, and stay broken (R10 V 6-10) | Michael's most repeated complaint (cars pass through each other, no real damage). |
| 11 | DMG-05 | Doors, bonnet and boot can hang loose or detach after repeated hits; a detached door is a physics object | Michael's most repeated complaint (cars pass through each other, no real damage). |
| 12 | DMG-06 | Flat tires: shooting a wheel deflates it, the car pulls toward that side, top speed falls by at least 30% | Michael's most repeated complaint (cars pass through each other, no real damage). |
| 13 | DMG-07 | Engine smoke under 30% health, fire under 15%, explosion at 0% after a 3-6 s fuse, lights can break | Michael's most repeated complaint (cars pass through each other, no real damage). |
| 14 | DMG-11 | Damage state is synced: panels, glass, wheels, fire and occupants match on every client | Michael's most repeated complaint (cars pass through each other, no real damage). |
| 15 | POL-03 | Police ram the player's car at 2+ stars: a cruiser closes to under 3 m and hits at over 8 m/s at least once in 30 s | Core San Andreas loop: police only tail the player today. |
| 16 | POL-06 | Helicopters at 4+ stars: a helicopter follows the player and a spotlight at night | Core San Andreas loop: police only tail the player today. |
| 17 | POL-08 | Car-door arrest: an officer opens the driver's door, pulls the player out, cuffs (visual) within 4 s when the car is st… | Core San Andreas loop: police only tail the player today. |
| 18 | TRV-06 | Jump has a takeoff (knee up, arms up) and a short-fall landing: knees bend, a beat of recovery, health loss scales with… | No vault, climb or tumbling fall; stamina has no winded pose. |
| 19 | TRV-07 | Long fall (over about 8 m): jump pose is dropped, the body tumbles and windmills for the whole fall, then crumples on i… | No vault, climb or tumbling fall; stamina has no winded pose. |
| 20 | TRV-09 | Vault: a 1.0-1.3 m wall is vaulted in 0.8-1.2 s: hands plant on the lip, one knee up, body over, lands moving and keeps… | No vault, climb or tumbling fall; stamina has no winded pose. |
| 21 | TRV-10 | Climb (mantle) a 1.8-2.2 m wall or fence with both hands on the lip (SA minimum is the low vault; the mantle is the IV … | No vault, climb or tumbling fall; stamina has no winded pose. |
| 22 | TRV-16 | People in the water: no idle NPC floats under it; falling off the world respawns | No vault, climb or tumbling fall; stamina has no winded pose. |
| 23 | DRV-03 | Arcade handling: a handbrake turn at 15 m/s rotates the car at least 60 degrees in 1.2 s and lets it be caught with a c… | Arcade handling, camera and tire smoke are unchecked. |
| 24 | DRV-04 | Speed-sensitive steering: the steering angle at 25 m/s is under 50% of the angle at 5 m/s | Arcade handling, camera and tire smoke are unchecked. |
| 25 | DRV-05 | Suspension and weight: body pitches 1-4 degrees under braking and squats under acceleration; lands from a 1 m jump with… | Arcade handling, camera and tire smoke are unchecked. |
| 26 | DRV-06 | Tire smoke and skid marks during a drift or handbrake turn | Arcade handling, camera and tire smoke are unchecked. |
| 27 | DRV-09 | Weight on both: a sports car admired by pedestrians; a driver's skill changes handling over time | Arcade handling, camera and tire smoke are unchecked. |
| 28 | BIK-03 | Lean follows steering up to about 35 degrees at speed | Bikes exist but have no wheelie, lean check or rider ejection. |
| 29 | BIK-04 | Wheelie: held acceleration at low speed lifts the front 20-60 degrees, balances, falls back on release | Bikes exist but have no wheelie, lean check or rider ejection. |
| 30 | BIK-05 | Rider ejected on a frontal impact above about 8 m/s (or when the bike is thrown): thrown forward, tumbles, takes damage… | Bikes exist but have no wheelie, lean check or rider ejection. |
| 31 | BIK-06 | BMX: pedalling accelerates, bunny hop clears a 0.4 m obstacle | Bikes exist but have no wheelie, lean check or rider ejection. |
| 32 | DTH-02 | Hospital respawn: after 4-6 s the player wakes at the nearest hospital, loses money (about $100) and weapons are kept o… | Death has no presentation or hospital respawn. |
| 33 | DTH-04 | Death and arrest in multiplayer affect only that player | Death has no presentation or hospital respawn. |
| 34 | GUN-05 | Reload: a 1.5-2.5 s reload animation, no fire during it, magazine count correct | No reload, drive-by or visible recoil checks. |
| 35 | GUN-06 | Shoot from a vehicle (drive-by): aim from the driver or passenger seat to the side, 90 degree arc, the car keeps drivin… | No reload, drive-by or visible recoil checks. |
| 36 | MEL-06 | Dodge: a sidestep or duck with 0.3-0.5 s of invulnerability to melee, cooldown 0.6 s | Dodge, grapple and styles are missing. |
| 37 | MEL-07 | Grapple: grab an NPC within 1.2 m, throw or hold for 1-2 s, victim animated and released cleanly | Dodge, grapple and styles are missing. |
| 38 | MEL-08 | Fighting styles learned at a gym (boxing, kung fu, kickboxing as the reference shows): each changes the move set and da… | Dodge, grapple and styles are missing. |
| 39 | VEH-08 | NPC car thieves: criminal NPCs sometimes steal a parked car (chance very small, about 1 in 200 per parked car per game … | Hotwire and NPC car theft are missing. |
| 40 | ATM-05 | Fog: density rises, view distance under 150 m, lamps glow in it (R20 3:22, 6:05) | Fog, dusk, puddles and distant lights are open art-lane items. |
| 41 | ATM-06 | Time-of-day transitions are smooth (no pop above 5% brightness per second) with a warm low sun at dusk | Fog, dusk, puddles and distant lights are open art-lane items. |
| 42 | ATM-09 | Distant lights (Project2DFX style): far lamps glow as points up to 400 m at night | Fog, dusk, puddles and distant lights are open art-lane items. |
| 43 | CTL-03 | Cheat codes are disabled in public multiplayer sessions and enabled in single player and authorized private sessions; t… | Cheats must be off in public sessions. |
| 44 | PED-03 | Threat reaction: bumping into the same person 3 times in 10 s makes them shout, then push or fight (R14 11:46) | Basic NPC reactions need escalation and admire. |
| 45 | PED-09 | Admire reaction: a sports car at over 8 m/s makes 1 in 5 nearby people stop and look (R14 13:31) | Basic NPC reactions need escalation and admire. |
| 46 | SAV-02 | Owned vehicles, fighting style, skills and reputation are saved | Owned vehicles and skills are not saved yet. |

## Phase 1: partial (finish after the missing items)

| ID | Gap |
|---|---|
| DMG-08 | Burnt-out wreck stays as a charcoal shell obstacle then is cleaned up after about 60 s out of sight |
| DMG-09 | Hit people: a car at over 5 m/s hits a pedestrian, they are thrown, tumble, take damage scaled by speed and get up if a… |
| DMG-10 | Crashes hurt the driver, not fatally in one hit, and jolt the camera; sparks, scrape sound; passengers hurt too |
| POL-04 | Interception: police predict and cut off the player instead of only tailing; roadblocks are placed ahead of the player'… |
| POL-09 | Cooldown: out of sight for N seconds, a star drops each 15-30 s; a Pay 'N' Spray (respray) clears the wanted level |
| POL-12 | Police respond to NPC crimes (a mugging, a fight) not only the player's |
| TRV-02 | Running into a car or wall stops the run within 0.2 s and plays a bump; legs do not keep pumping on the spot |
| TRV-03 | Out of stamina: sprint **stops**, winded pose 3-4 s (hands on knees or hips, per what R03 shows at the SA section), the… |
| TRV-04 | Starting and stopping have weight: 0.2-0.6 s each, under 1.5 m to stop from a jog; 180 degree turn at a jog in 0.2-0.6 s |
| TRV-05 | Camera on foot has give: spring lag, bob, lens widens in a sprint, sits 5-6 m back; never a locked offset |
| TRV-14 | A dive from height (bridge, pier) plays a dive pose and enters the water head first without damage under 15 m |
| DRV-07 | Chase camera: smooth follow with 0.1-0.3 s lag, pulls back and widens with speed, never clips into walls, swings behind… |
| DTH-01 | Death: control lost, 1-2 s slow-motion fall, colour drains over 1.5 s, original "wasted"-style caption fades in, ragdol… |
| DTH-03 | Busted presentation: hands up, cuffs, fade, station respawn with fine and weapons removed |
| GUN-03 | Visible recoil: the weapon kicks 3-6 degrees per shot and the camera kicks up 0.5-1.5 degrees, recovering in 0.3 s |
| MEL-02 | Each punch has a chamber (0.1-0.2 s wind-up) and a follow-through; the hook is slower than the jab |
| MEL-10 | Nearby people react to a fight (alarm, flee, or join); none frozen |
| VEH-04 | Locked cars: police cars locked when parked; some civilian cars locked at random (about 20%) and the handle rattles |
| VEH-05 | Passenger seats: the player enters the passenger side; an NPC driver keeps driving; the player can leave at stop |
| ATM-04 | Wet-road puddles are patchy with blurred reflections, not a mirror |
| ATM-07 | Clouds are puffy cumulus and the sun is not a blown-out white disc |
| CTL-05 | Movement and vehicle transitions responsive with a controller: input to first motion under 100 ms |
| PED-02 | Gunfire panic: people within 30 m flee for 5-15 s, away from the shooter, within 1 s of the first shot; some drop and c… |
| PED-05 | Hit by a car: thrown, ragdoll, stumble, recover or die (see DMG-09); nearby people shout a hit line |
| SAV-03 | Save version number with migration; a corrupt file falls back to a backup rather than crashing |

## Phase 2: missing, in build order (date loop first)

Order inside Phase 2 follows guide 2: phone core, one contact, one date, then affection, then everything else.

| Order | Area | Missing | Partial |
|---|---|---|---|
| 1 | Phone UI, messaging and apps | PHN-01, PHN-02, PHN-03, PHN-04, PHN-05, PHN-06, PHN-07, PHN-08, PHN-09, PHN-10, PHN-11, PHN-12, PHN-13 | - |
| 2 | Meeting NPCs and exchanging numbers | CON-01, CON-02, CON-03, CON-04, CON-05, CON-06, CON-07 | - |
| 3 | Dates and relationship progression | DAT-01, DAT-02, DAT-03, DAT-04, DAT-05, DAT-06, DAT-07, DAT-08, DAT-09, DAT-11, DAT-12, DAT-13 | DAT-10 |
| 4 | Hold hands, hugs, kisses | AFF-02, AFF-03, AFF-04, AFF-05, AFF-06, AFF-07, AFF-08, AFF-09, AFF-11 | AFF-01 |
| 5 | Walking together | WLK-01, WLK-02, WLK-03 | WLK-04 |
| 6 | World interruptions | INT-01, INT-02, INT-03, INT-04, INT-05 | - |
| 7 | NPC identity and personality | IDN-02, IDN-03, IDN-04, IDN-05, IDN-07, IDN-08 | IDN-01, IDN-06 |
| 8 | Interiors and activities | INR-04, INR-05, INR-06, INR-08, INR-10 | INR-03, INR-07 |
| 9 | Progression and economy | PRG-03, PRG-04, PRG-06, PRG-08, PRG-09 | - |
| 10 | Customization and ownership | CUS-02, CUS-04, CUS-05, CUS-06, CUS-07 | CUS-01 |
| 11 | Multiplayer social | MSO-01, MSO-02, MSO-03, MSO-04, MSO-05, MSO-06, MSO-07, MSO-08, MSO-09 | - |
| 12 | Vehicle interaction | VEH-07 | - |
| 13 | Controls | CTL-04 | - |

## Phase 3: missing

| ID | Gap |
|---|---|
| ATM-10 | Sandstorm and heat-haze variety (R20 1:30) |
| PRG-07 | Business ownership (VCS style): buy a business, protect it, collect income, expand; rivals and police react |
| CTY-01 | Daily routines for recurring NPCs: wake, travel, work, eat, shop, exercise, socialize, return home, sleep; at least 5 s… |
| CTY-02 | Crowd NPCs follow simple loops (walk, shop, sit, jog) for the rest; light simulation only near the player |
| CTY-03 | Emergency services: an injured or dead NPC calls an ambulance that drives with siren, parks within 5 m, paramedics trea… |
| CTY-04 | Random encounters: robbery, a fight, an accident, a stranded motorist, a street performer, a stranger asking for help; … |
| CTY-05 | Persistent identities: recurring NPCs exist in the world at their routine place, with home and memory; swapped out of m… |
| CTY-06 | Emergent interplay: a crime near an NPC makes them flee, call police, and later talk about it (remembered); two systems… |
| CTY-07 | Rival or protective reactions to carjacking, robbery and fights from gangs by district (R14 26:39 vandalize) |
| CTY-08 | NPC profiling and info (RDR2 and Watch Dogs 2): hovering an NPC shows name and occupation for recurring NPCs only |
| IMM-02 | Cars obey lights: traffic stops at red within 1 s of the change and moves on green (no running red at over 10% of arriv… |
| IMM-03 | Gas stations: refuel at a pump, fuel level and a cost, an empty tank slows the car, the store has food |
| IMM-04 | Trains and public transport: a train on a track with stations and a timetable, a bus on a loop, a taxi on request; ridi… |
| IMM-05 | Footprints in sand and wet pavement that fade in 20-60 s |
| IMM-06 | Blood trails: a wounded person bleeds decals along the path, drying in 60 s |
| IMM-07 | Wet clothing after rain or swimming, drying in 120 s; NPCs use umbrellas in rain |
| IMM-08 | Destructible street objects: bins, signs, bollards, fences and benches react to a hit (fall, bend or break) |
| IMM-10 | Police recognizing crimes: a witnessed crime adds stars, an unwitnessed one does not |

## Not a code gap, but blocking the checks

- No clip yet for: SA enter and exit, gunplay (aim, recoil, reload), arcade, nightclub, phone app list, number exchange.
- No netcode package in the project manifest.
