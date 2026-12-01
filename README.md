# Palm City

An original open-world game in Unity 6, inspired by GTA San Andreas: a Florida-style city with driving, traffic, pedestrians, police and a wanted level, guns, a gym, food, barber, clothes shop, spray garage, day and night, and typed cheat codes. None of Rockstar's maps, models or code are used.

## Open it

1. Install **Unity 6000.6.0f1** through Unity Hub (other Unity 6 versions may work but are untested).
2. Unity Hub → Add → Add project from disk → choose this folder.
3. Open `Assets/Scenes/Main.unity` and press Play. The scene is empty on purpose: the whole city, sky, cars and people are built by code at startup (`Assets/Scripts/Game.cs`).

## Controls

Keyboard and mouse, and any Xbox or PlayStation style gamepad (through Unity's Input System package), work side by side.

| Keyboard / mouse | Gamepad (Xbox / PlayStation) | Action |
|---|---|---|
| WASD, mouse | left stick, right stick | move (a light push on the stick walks, full tilt jogs), look |
| W in a car | RT / R2 | accelerate (GTA V style) |
| S in a car | LT / L2 | brake; held when stopped, reverse |
| A / D in a car | left stick | steer |
| mouse in a car | right stick | camera only; it never works the throttle |
| F on a locked car | Y / Triangle on a locked car | the handle rattles and "Locked" shows mid-screen; find another car (only about 1 parked car in 25 is locked) |
| Shift | B / Circle | sprint: hold to run (6.7 m/s), tap repeatedly to go flat out (~9.4 m/s); it uses up breath |
| Space | A / Cross | jump (handbrake in a car) |
| F | Y / Triangle | get in or out of a car by the driver's door (drags out anyone at the wheel; press it at speed to dive out) |
| G | D-pad up | get in by the passenger's door and slide across to the wheel |
| E | X / Square | use a shop, the gym or the spray garage (stand on a red marker); also leaves it |
| 1 2 3 | D-pad up / down, then A / Cross; B / Circle leaves | choose from a shop menu |
| Space at the gym | A / Cross | lift / sprint burst |
| Left mouse | RT / R2 | fire; bare handed, punch: press again in the second half of a punch for jab, cross, hook; at a run it's a kick, on someone down a stomp |
| Right mouse (hold) | LT / L2 (hold, on foot) | aim; bare handed, lock on to the nearest person in front |
| Space while locked on | A / Cross while locked on | block (hold) |
| Shift while locked on | B / Circle while locked on | kick |
| Q | RB / LB (R1 / L1) | next / previous weapon |
| Tab | R3 / right stick click (hold) | weapon wheel |
| R | D-pad down (hold, in a car) | radio wheel (shows the current track) |
| P | | set or clear a GPS waypoint where you are looking |
| H | left stick click (L3) | horn |
| [ ] | D-pad left / right | time of day back / forward |
| F5 | Back / View (Share) | save |
| Esc | Start / Menu (Options) | pause menu; navigate it with the d-pad or left stick, A / Cross to choose, B / Circle to resume |

Gamepad tuning lives in `Assets/Scripts/GameInput.cs`: a stick dead zone (`stickDeadZone`, 0.15) and trigger dead zone (`triggerDeadZone`, 0.1). The right stick look speed can be changed in the pause menu ("Stick look speed", shown while a gamepad is plugged in) and is remembered.

If a pad drives the wrong way (for example RT reversing), open the pause menu: under the entries it shows which controller the game sees (Input System layout, connection, maker, product) and its live readings. Holding RT should read `RT 1.00   LT 0.00`, and the right stick should only change the right stick numbers. If they read otherwise, the Input System is mapping that controller wrongly; the same line is written to the Player log as `PAD: ...`. Please send it along with the controller model and how it is connected (USB or Bluetooth).

Cars work the San Andreas way: walk or run to the door (round the car if need be), open it on its hinge, climb in, sit, and shut it; getting out is the reverse. A driver in the seat is dragged out and thrown down, then flees, fights back, or (gang members) pulls a gun; a cop who sees it adds a star. Riders are shoved off bikes and quads. Parked police cars and some other parked cars are locked: the handle rattles and the door stays shut. Getting out above about 6 m/s is a dive and a tumble. Police officers get out of their cruisers to chase a suspect on foot and get back in to drive (roadblocks live on the density branch and can use the same `Occupant.GetOut`). The code is in `Assets/Scripts/Occupant.cs` (drivers, riders, officers) and `PlayerController.cs` (the player's side).

Cheat codes are typed during play (no text box): HESOYAM, AIWPRTON, VROCKPOKEY, JQNTDMH, OLDSPEEDDEMON, NIGHTPROWLER, AFZLLQLL, GOODBYECRUELWORLD, BTCDBCB, JYSDSOD, KVGYZQK, VKYPQCF, OSRBLHH, ASNAEB, LJSPQK, LXGIWYL. The pause menu lists them.

## Regression check (run before and after every change)

`Assets/Scripts/SmokeTest.cs` plays through every feature by code and logs one line per check.

1. Create an empty file `DevLog/smoke.request` in the project folder (make the `DevLog` folder if it is missing).
2. Press Play and wait about two minutes.
3. In the Console, every line should read `SMOKE PASS`; the last is `SMOKE DONE pass=145 fail=0` (or higher as checks are added). 28 of those check keyboard and gamepad input, using a virtual gamepad added through the Input System, 18 check each player's money and wanted level, and 5 check that every police car model reaches chase speed and passes traffic without hitting it.

The test runs headless too: `Unity -batchmode -projectPath <project>` (no `-quit`, no `-nographics`) with `DevLog/smoke.request` present and the number of seconds to play written into `DevLog/play.request`; the results go to `DevLog/play.txt`. The `contact shadows running` check draws the camera into a texture itself, so it passes with or without a visible Game view, and it also checks that the contact-shadow layer really has shaded and unshaded parts. A headless run should log no errors at all.

`DevTools/Editor/DevBridge.cs` waits for Unity's own start-up jobs before it enters play mode. Entering play mode before them made Unity's search indexer throw an `ArgumentOutOfRangeException` (`SearchDatabase.EnumerateAll`) on every headless run, because it would not create its index (`UserSettings/Search.index`) while play mode was starting. If an old error like that ever comes back, quit Unity and delete `UserSettings/Search.index` and `Library/Search`; Unity rebuilds them.

The test backs up and restores your save file. It drives the game by code, so it does not replace playing it by hand.

Rule: every new feature adds its own checks to `SmokeTest.cs`, and nothing is merged unless the whole test passes.

## Where things are

| Area | File |
|---|---|
| Start-up, camera, saving | `Assets/Scripts/Game.cs` |
| Each player's money, wanted level and counters | `Assets/Scripts/PlayerState.cs` |
| City layout, buildings, street detail | `Assets/Scripts/CityBuilder.cs`, `CityKit.cs` |
| Trees, palms, grass | `Assets/Scripts/Foliage.cs` |
| Day and night, lamps, traffic lights | `Assets/Scripts/World.cs` |
| Generated textures and materials | `Assets/Scripts/Prims.cs` |
| Player body, car models | `Assets/Scripts/Models.cs` |
| Player control | `Assets/Scripts/PlayerController.cs` |
| Keyboard, mouse and gamepad input | `Assets/Scripts/GameInput.cs` |
| Car physics and damage | `Assets/Scripts/Car.cs` |
| Gym, food, shops, body stats | `Assets/Scripts/Lifestyle.cs` |
| Traffic | `Assets/Scripts/Traffic.cs` |
| Police: dispatch, chases, fading stars, busts | `Assets/Scripts/Wanted.cs` |
| Guns and fists | `Assets/Scripts/Weapons.cs` |
| Pedestrians | `Assets/Scripts/Pedestrians.cs` |
| Character models, animator and police officers | `Assets/Scripts/Characters.cs`, `Assets/Scripts/Models.cs` (`CharacterAnimator`), `Assets/DevTools/Editor/CharacterImport.cs` |
| HUD, pause menu, cheat codes | `Assets/Scripts/Hud.cs` |
| Sound (all generated) | `Assets/Scripts/Sfx.cs` |
| Picture effects and shaders | `Assets/Scripts/PostFX.cs`, `Assets/Resources/Shaders/` |
| Automated test | `Assets/Scripts/SmokeTest.cs` |
| Editor helper for automated runs | `Assets/DevTools/Editor/DevBridge.cs` |
| Blender scripts that trim the player model and animations | `Blender/` |

## Players: money and the wanted level

Each player has a `PlayerState` component (`Assets/Scripts/PlayerState.cs`) on their character. It holds their money (starts at $5,000), wanted stars (0-5) and heat, times busted, crimes committed and money earned and spent. `Game.Me` and `PlayerState.Local` are the player on this machine; `PlayerState.All` lists everyone.

Nothing else writes those values. Every change goes through one small API on `PlayerState`:

| Call | Used for |
|---|---|
| `TrySpend(amount)` | shops, food, barber, clothes, guns, respray. Refuses when the player can't afford it |
| `Earn(amount)` | cash dropped by people, cheats. Capped at $999,999,999 |
| `AddHeat(crime, stars, cooldown)` | every crime, credited to the player who did it |
| `SetStars`, `ClearWanted` | cheats, respray, new game |
| `Bust()` | the fine: $150 a star (at least one), never more than the player has |
| `TickWanted(dt, seen)` | stars fade one at a time after 10 s + 4 s a star out of police sight |
| `ResetToNew`, `Restore` | new game and loading |

Heat runs from 1 (just seen or just committed a crime) down to 0, when a star fades. Each call first checks `HasAuthority`. In single player that is always true. For online play (Netcode for GameObjects with the host in charge) only the host will have authority: a client's call is refused locally, the network layer sends it to the host as a request, the host runs the same method, and the values sync back (the `Changed` event is the hook for that).

The police (`Wanted.cs`) work per player: every `PoliceCar` has a `Target` player, chases that player's position and reads that player's stars. Cars are sent for each wanted player, an idle car takes up a wanted player close by, and a bust only fines and moves the player who was caught.

The save file (`save.json`, version 2) now keeps the wanted level, heat and times busted. Version 1 saves still load, with no wanted level, and out-of-range values are clamped.

## Characters

The player, the police and the crowd are CC0 Quaternius models (see `CREDITS.md`) in `Assets/Resources/Characters/`, all on Unity Humanoid rigs and one shared animator, `Animations/Human.controller`.

- **Player**: `Player/Player.fbx` (Universal Base Characters). Gym muscle and belly still scale the arm and spine bones, the barber swaps the hair and beard meshes, and the clothes shop and spray colours tint the materials.
- **Police**: `Police/Officer.fbx` sits in every police car. When the car stops near a wanted player on foot, he steps out and aims, fires when the car shoots, and gets back in when it drives on. If the player takes the car, he's gone.
- **Crowd**: ten men and women from Ultimate Modular Men and Women (`Crowd/`), each spawned with a random skin and hair tint.
- **Animator**: a speed blend tree on the base layer (idle, walk, run, sprint), plus jump, driving, punch and death. An upper-body layer handles pistol aim and shoot. Clip speed follows ground speed so feet don't skate. Gameplay code only sets `Speed`, `Grounded` and `Seated` and the layer weight, so movement and AI logic didn't change.
- **Fighting** (`Melee.cs`): San Andreas's standard fist style. Jab 0.43 s, cross 0.77 s, hook 0.87 s (the hook knocks down), a kick and a stomp, lock-on and block. People and officers flinch, get knocked down, lie there and get up (`MeleeReactions`). Hitting an officer raises the wanted level.
- **Moving** (`PlayerController.Move`): CJ's paces (walk 1.6, jog 5.7, sprint 6.7, tapped up to 9.4 m/s) with a little momentum, turns that shed speed, and breath for sprinting (the treadmill's stamina stat makes it last longer).
- **Hands**: every body has a relaxed finger curl, from two finger layers on the controller. `CharacterKit.SetGrip(animator, CharacterKit.Hand.Left / Right / Both, 0..1)` closes a hand into a grip (wheel, handlebar, gun, fist), and `CharacterKit.RelaxHands(animator)` opens it again. `CharacterKit.FingerCurl(animator, left)` measures it. Vehicles call these, and nothing else is needed.
- **Import**: `CharacterImport.cs` sets the rig and clip settings on every import. To rebuild the controller from the command line, run `-executeMethod PalmCity.DevTools.CharacterImport.BuildFromCommandLine`. `CharacterProbe.Run` lines everyone up in a test scene and saves pictures to `DevLog/shots/`.

## Third-party assets (all CC0, licence files kept beside them; full list in CREDITS.md)

- Free Low Poly Vehicles Pack by rgsdev (CC0): `Assets/Resources/Vehicles/`
- BMX by Grab3D (CC0): `Assets/Resources/Vehicles/Kickflip.fbx`
- Vehicles from tevy.dev (CC0): detailed models with separate wheels, glass and lamps, converted by `Blender/vehicles/`: `Assets/Resources/Vehicles/`
- City Kit Commercial and City Kit Suburban by Kenney: `Assets/Resources/City/`
- Universal Base Characters, Universal Animation Library, Ultimate Modular Men and Ultimate Modular Women by Quaternius: `Assets/Resources/Characters/` (details in `CREDITS.md`)

Everything else (city, textures, sounds, shaders) is made by this project's own code and Blender scripts.

## Vehicles

Every vehicle belongs to a class in `Assets/Scripts/Vehicles.cs`: one row per class with its parody name, models, mass, top speed, engine push and torque curve, steering, grip, handbrake drift, suspension roll, centre of mass, ride height, size, paints and how common it is downtown and in the outskirts.

| Class | Name | Top speed | Mass | Feel |
|---|---|---|---|---|
| Supercar | Vortex | 58 m/s | 1350 kg | fastest, sharp steering, stiff |
| Sports | Kestrel | 48 m/s | 1300 kg | quick and grippy |
| Muscle | Brawler | 45 m/s | 1650 kg | big shove off the line, loose rear |
| Lowrider | Cruzado | 34 m/s | 1750 kg | slammed, soft and wallowy |
| Sedan | Mariner | 38 m/s | 1400 kg | the everyday car |
| Compact | Pipsqueak | 34 m/s | 1000 kg | light and nimble |
| '80s pickup | Bisonte '84 | 33 m/s | 2100 kg | square body, leans in corners |
| SUV | Landstrider | 36 m/s | 2300 kg | tall and heavy |
| Van | Haulmaster | 30 m/s | 2600 kg | slow, slides on the handbrake |
| Box truck | Cargomax | 25 m/s | 7000 kg | very slow and heavy, shoves cars |
| Taxi | Palm Cab | 37 m/s | 1450 kg | keeps its livery |
| Police | Interceptor | 38 m/s | 1600 kg | five models |
| Ambulance | Lifeline | 33 m/s | 3200 kg | keeps its livery |
| Motorbike | Hornet | 50 m/s | 230 kg | leans into turns |
| Farm truck | Hayseed '79 | 29 m/s | 2300 kg | soft, tired, out in the country |
| Tractor | Furrow | 11 m/s | 4200 kg | crawls, but pulls hard off the line |
| Combine harvester | Reaper | 8 m/s | 11000 kg | enormous; never in street traffic |
| Bicycle | Spoke | 12 m/s | 90 kg | pedalled, rider leans over the bars |
| Mountain bike | Ridgeline | 11 m/s | 100 kg | pedalled, more upright |
| Dirt bike | Mudlark | 38 m/s | 200 kg | light, loose, quick |
| Quad | Burrow | 27 m/s | 330 kg | sits astride, leans in corners |
| Golf cart | Caddie | 11 m/s | 450 kg | electric whine, open seat |
| Forklift | Liftmaster | 7 m/s | 4000 kg | heavy counterweight, tight turns |
| Scooter | Zipper | 24 m/s | 140 kg | buzzy city runabout |
| Tow truck | Wrecker | 28 m/s | 6000 kg | long and heavy |
| BMX | Kickflip | 11 m/s | 85 kg | small and twitchy, pedalled hard |

Bikes, quads, scooters and golf carts are ridden in plain view. Each model carries marker points for the seat, footpegs or pedals and grips (made by `Blender/vehicles/tevy_convert.py`); the rider's hips sit on the seat and arms and legs reach the grips and pegs, so feet follow the turning cranks on a bicycle. The rider leans with the bike. A hard hit into something above 9 m/s throws the rider off. Tractors, forklifts and the combine hide their driver in the cab. Because a rider must be seen, these park at the kerb but don't drive around empty in traffic. Farm trucks, tractors, quads and dirt bikes mostly turn up outside downtown.

Traffic and parked cars draw classes from a shuffled bag weighted by area (more cabs and fast cars downtown, more pickups, vans and lowriders in the outskirts), so the streets always show a mix. Paint is random from the colours each class suits. Car materials are set from each model's material names: clear-coated paint (never brighter than an albedo of 0.82, so white cars don't glare), tinted glass, rubber, chrome, and head and tail lamps that glow. `Car.Spawn(VehicleClass.X, ...)` spawns any class; the older `Car.Spawn(CarType ...)` still works.

## Not built yet

Online play (the per-player state above is ready for it), buying houses, gas station, missions, swimming, bikes, boats and planes, radio, and more of the San Andreas list.
