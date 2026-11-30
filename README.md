# Palm City

An original open-world game in Unity 6, inspired by GTA San Andreas: a Florida-style city with driving, traffic, pedestrians, police and a wanted level, guns, a gym, food, barber, clothes shop, spray garage, day and night, and typed cheat codes. None of Rockstar's maps, models or code are used.

## Open it

1. Install **Unity 6000.6.0f1** through Unity Hub (other Unity 6 versions may work but are untested).
2. Unity Hub → Add → Add project from disk → choose this folder.
3. Open `Assets/Scenes/Main.unity` and press Play. The scene is empty on purpose: the whole city, sky, cars and people are built by code at startup (`Assets/Scripts/Game.cs`).

## Controls

| Key | Action |
|---|---|
| WASD, mouse | move, look |
| Shift / Space | sprint / jump (handbrake in a car) |
| F | get in or out of a car |
| E | use a shop or the gym (stand on a red marker) |
| 1 2 3 | choose from a shop menu |
| Left mouse | fire, or punch with no gun |
| Q | change weapon |
| H | horn |
| [ ] | time of day back / forward |
| F5 | save |
| Esc | pause menu |

Cheat codes are typed during play (no text box): HESOYAM, AIWPRTON, VROCKPOKEY, JQNTDMH, OLDSPEEDDEMON, NIGHTPROWLER, AFZLLQLL, GOODBYECRUELWORLD, BTCDBCB, JYSDSOD, KVGYZQK, VKYPQCF, OSRBLHH, ASNAEB, LJSPQK, LXGIWYL. The pause menu lists them.

## Regression check (run before and after every change)

`Assets/Scripts/SmokeTest.cs` plays through every feature by code and logs one line per check.

1. Create an empty file `DevLog/smoke.request` in the project folder (make the `DevLog` folder if it is missing).
2. Press Play and wait about two minutes.
3. In the Console, every line should read `SMOKE PASS`; the last is `SMOKE DONE pass=94 fail=0` (or higher as checks are added).

The test backs up and restores your save file. It drives the game by code, so it does not replace playing it by hand.

Rule: every new feature adds its own checks to `SmokeTest.cs`, and nothing is merged unless the whole test passes.

## Where things are

| Area | File |
|---|---|
| Start-up, camera, money, saving | `Assets/Scripts/Game.cs` |
| City layout, buildings, street detail | `Assets/Scripts/CityBuilder.cs`, `CityKit.cs` |
| Trees, palms, grass | `Assets/Scripts/Foliage.cs` |
| Day and night, lamps, traffic lights | `Assets/Scripts/World.cs` |
| Generated textures and materials | `Assets/Scripts/Prims.cs` |
| Player body, car models | `Assets/Scripts/Models.cs` |
| Player control | `Assets/Scripts/PlayerController.cs` |
| Car physics and damage | `Assets/Scripts/Car.cs` |
| Gym, food, shops, body stats | `Assets/Scripts/Lifestyle.cs` |
| Traffic | `Assets/Scripts/Traffic.cs` |
| Wanted level and police | `Assets/Scripts/Wanted.cs` |
| Guns and fists | `Assets/Scripts/Weapons.cs` |
| Pedestrians | `Assets/Scripts/Pedestrians.cs` |
| HUD, pause menu, cheat codes | `Assets/Scripts/Hud.cs` |
| Sound (all generated) | `Assets/Scripts/Sfx.cs` |
| Picture effects and shaders | `Assets/Scripts/PostFX.cs`, `Assets/Resources/Shaders/` |
| Automated test | `Assets/Scripts/SmokeTest.cs` |
| Editor helper for automated runs | `Assets/DevTools/Editor/DevBridge.cs` |
| Blender scripts for the player model | `Blender/` |

## Third-party assets (all CC0, licence files kept beside them)

- Free Low Poly Vehicles Pack by rgsdev: `Assets/Resources/Vehicles/`
- City Kit Commercial and City Kit Suburban by Kenney: `Assets/Resources/City/`
- Animated Human by Quaternius: `Assets/Resources/People/`

Everything else (city, textures, sounds, shaders, player model) is made by this project's own code and Blender scripts.

## Not built yet

Online play, buying houses, gas station, missions, swimming, bikes, boats and planes, radio, and more of the San Andreas list.
