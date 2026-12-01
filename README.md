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
| WASD, mouse | left stick, right stick | move, look |
| W / S in a car | RT / LT (R2 / L2) | accelerate / brake and reverse |
| A / D in a car | left stick | steer |
| Shift | B / Circle (hold) | sprint |
| Space | A / Cross | jump (handbrake in a car) |
| F | Y / Triangle | get in or out of a car |
| E | X / Square | use a shop, the gym or the spray garage (stand on a red marker); also leaves it |
| 1 2 3 | D-pad up / down, then A / Cross; B / Circle leaves | choose from a shop menu |
| Space at the gym | A / Cross | lift / sprint burst |
| Left mouse | RT / R2 | fire, or punch with no gun |
| | LT / L2 (hold, on foot) | aim |
| Q | RB / LB (R1 / L1) | next / previous weapon |
| H | left stick click (L3) | horn |
| [ ] | D-pad left / right | time of day back / forward |
| F5 | Back / View (Share) | save |
| Esc | Start / Menu (Options) | pause menu; navigate it with the d-pad or left stick, A / Cross to choose, B / Circle to resume |

Gamepad tuning lives in `Assets/Scripts/GameInput.cs`: a stick dead zone (`stickDeadZone`, 0.15) and trigger dead zone (`triggerDeadZone`, 0.1). The right stick look speed can be changed in the pause menu ("Stick look speed", shown while a gamepad is plugged in) and is remembered.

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
- **Import**: `CharacterImport.cs` sets the rig and clip settings on every import. To rebuild the controller from the command line, run `-executeMethod PalmCity.DevTools.CharacterImport.BuildFromCommandLine`. `CharacterProbe.Run` lines everyone up in a test scene and saves pictures to `DevLog/shots/`.

## Third-party assets (all CC0, licence files kept beside them)

- Free Low Poly Vehicles Pack by rgsdev: `Assets/Resources/Vehicles/`
- City Kit Commercial and City Kit Suburban by Kenney: `Assets/Resources/City/`
- Universal Base Characters, Universal Animation Library, Ultimate Modular Men and Ultimate Modular Women by Quaternius: `Assets/Resources/Characters/` (details in `CREDITS.md`)

Everything else (city, textures, sounds, shaders) is made by this project's own code and Blender scripts.

## Not built yet

Online play (the per-player state above is ready for it), buying houses, gas station, missions, swimming, bikes, boats and planes, radio, and more of the San Andreas list.
