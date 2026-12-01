# Credits and licences

Every third-party asset in Palm City is CC0 1.0 (public domain,
https://creativecommons.org/publicdomain/zero/1.0/). The original licence file of each pack is kept beside its files.
Nothing here needs attribution, but the authors deserve it.

## Characters (`Assets/Resources/Characters/`)

| Pack | Author | Source | Licence | Used for |
|---|---|---|---|---|
| Universal Base Characters (free version) | Quaternius | https://quaternius.com/packs/universalbasecharacters.html (also https://quaternius.itch.io/universal-base-characters) | CC0 1.0 | the player (`Player/Player.fbx`: body, head, hair and beard parts) |
| Universal Animation Library (free version) | Quaternius | https://quaternius.com/packs/universalanimationlibrary.html (also https://quaternius.itch.io/universal-animation-library) | CC0 1.0 | every animation (`Animations/HumanAnims.fbx`: idle, walk, run, sprint, jump, driving, punch, pistol aim and shoot, death, the breaststroke swim and treading water, climbing up a ledge, and more; the front crawl is the breaststroke with one side's arm and leg shifted half a stroke, made in `Blender/characters_animations.py`) |
| Universal Animation Library 2 (free Standard version) | Quaternius | https://quaternius.itch.io/universal-animation-library-2 | CC0 1.0 | the melee hook and its recovery, the knockback onto the ground, getting up, the head-hit flinch, crouching and crouch-walking behind cover (in `Animations/HumanAnims.fbx`, merged by `Blender/characters_animations.py`) |
| Smoothed character meshes | made for Palm City (`Blender/characters_player.py`, `Blender/characters_crowd.py`) | - | same as the source models (CC0) | the player, crowd and police models re-exported with welded corners, smooth normals and once-subdivided hands (no new art, the Quaternius meshes cleaned up) |
| Kick, stomp, fists-up guard, relaxed and gripping hands | made for Palm City (`CharacterImport.AuthorClips`) | - | same as the game | humanoid muscle-curve clips in `Animations/Authored/`, timed to San Andreas's fight data (FightKick, FightA_G, FightA_block) |
| Ultimate Modular Men | Quaternius | https://quaternius.com/packs/ultimatemodularcharacters.html | CC0 1.0 | five crowd men (`Crowd/Man_*.fbx`) and the police officer (`Police/Officer.fbx`, the pack's SWAT outfit) |
| Ultimate Modular Women | Quaternius | https://quaternius.com/packs/ultimatemodularwomen.html | CC0 1.0 | five crowd women (`Crowd/Woman_*.fbx`) |

The player and the animation file were trimmed in Blender by `Blender/characters_player.py` and
`Blender/characters_animations.py` (only the clips the game plays, no finger bones) to keep the repo small.

## Vehicles (`Assets/Resources/Vehicles/`)

Every vehicle in the game is from tevy.dev (CC0 1.0, public domain), except the BMX, which is from Grab3D (CC0 1.0). All are converted by `Blender/vehicles/` (see the README there). The full list of files and source pages is in `Assets/Resources/Vehicles/License-tevy.txt` and `License-grab3d.txt`.

| Class (in-game name) | Models (tevy.dev source) |
|---|---|
| Supercar (Vortex) | Vortex (supercar) |
| Sports (Kestrel) | Kestrel (electric-gt) |
| Muscle (Brawler) | Brawler (muscle-car) |
| Lowrider (Cruzado) | Cruzado (classic-coupe), lowered |
| Sedan (Mariner) | Mariner (family-sedan), MarinerEstate (estate-car) |
| Compact (Pipsqueak) | Pipsqueak (hatchback) |
| Pickup (Bisonte '84) | Bisonte (pickup-truck, chrome bumpers) |
| SUV (Landstrider) | Landstrider (suv), Ridgeback (offroad-4x4) |
| Van (Haulmaster) | Haulmaster (delivery-van), Caravel (family-minivan) |
| Box truck (Cargomax) | Cargomax (cargo-hauler-van) |
| Taxi (Palm Cab) | PalmCab (yellow-taxi) |
| Police (Interceptor) | PoliceCruiser (police-car, recoloured black and white) |
| Ambulance (Lifeline) | Lifeline (ambulance) |
| Motorbike (Hornet) | Hornet (sport-motorcycle), Nomad (cruiser-motorcycle) |
| Farm truck (Hayseed '79) | Bisonte (pickup-truck), in work-worn colours |
| Tractor (Furrow) | Furrow (farm-tractor) |
| Combine harvester (Reaper) | Reaper (combine-harvester) |
| Bicycle (Spoke) | Spoke (road-bicycle), Promenade (city-bicycle) |
| Mountain bike (Ridgeline) | Ridgeline (mountain-bicycle) |
| Dirt bike (Mudlark) | Mudlark (dirt-bike) |
| Quad (Burrow) | Burrow (quad-bike) |
| Golf cart (Caddie) | Caddie (golf-cart) |
| Forklift (Liftmaster) | Liftmaster (forklift) |
| Scooter (Zipper) | Zipper (motor-scooter) |
| Tow truck (Wrecker) | Wrecker (tow-truck) |
| BMX (Kickflip) | Kickflip (Grab3D bmx-bike, https://grab3d.com/models/vehicles/bmx-bike/, CC0) |

The older Free Low Poly Vehicles Pack by Raphael Gonçalves (rgsdev, CC0) is still in the folder. It is only used if a model is missing.

## City

- City Kit Commercial and City Kit Suburban by Kenney (CC0): `Assets/Resources/City/`

The Kenney colour maps (`City/*/Textures/colormap.png`) were regraded (less saturated, warmer, sun-faded) by this project.
The suburban colour map is also copied to `Assets/Resources/Palettes/SuburbanColormap.bytes`; `HouseStyle.cs` repaints it
per lot at runtime (18 wall paints of stucco, brick, siding and paint, 6 roofs, 5 trims, plus grime) so no two
neighbouring houses look alike. The built house archetypes, yards, fences, garages and props are generated by code.

## Surface textures (`Assets/Resources/Textures/`)

Photographed PBR materials from **ambientCG** (https://ambientcg.com, by Lennart Demes, CC0 1.0), downloaded from the
official site at 1K, then resized, regraded and combined (lane markings, slab joints, windows, grime) by
`Tools/build_textures.py`. Only the finished colour and normal maps are kept.

| Texture | Built from (ambientCG asset) |
|---|---|
| `Road`, `Crosswalk` | Asphalt031 (https://ambientcg.com/view?id=Asphalt031) |
| `Asphalt` | Asphalt025C (https://ambientcg.com/view?id=Asphalt025C) |
| `Concrete` (pavements) | Concrete031 (https://ambientcg.com/view?id=Concrete031) |
| `Grass` | Grass004 and Ground037 (https://ambientcg.com/view?id=Grass004, https://ambientcg.com/view?id=Ground037) |
| `Sand` (beach, dirt lots) | Ground054 (https://ambientcg.com/view?id=Ground054) |
| `Facade`, `Stucco` | Plaster007 (https://ambientcg.com/view?id=Plaster007) |
| `FacadeBrick` | Bricks101 (https://ambientcg.com/view?id=Bricks101) |

## Leaves, palm fronds and chain-link fence (`Assets/Resources/Textures/Leaves.png`, `Frond.png`, `ChainLink.png`)

`Leaves.png` and `Frond.png` are built by `Tools/build_foliage.py` from photographed leaves in **ambientCG**
LeafSet022 (https://ambientcg.com/view?id=LeafSet022, CC0 1.0): individual leaves are cut out, recoloured to dusty
Californian greens and arranged into cluster cards and palm fronds. `ChainLink.png` (the see-through wire mesh) is
drawn by the same script. Trees, palms and bushes themselves are generated in code (`Foliage.cs`).

## Sky (`Assets/Resources/Sky/`)

HDRIs from **Poly Haven** (https://polyhaven.com, CC0 1.0), 1K `.hdr`, by Greg Zaal and the Poly Haven team:

| File | Poly Haven HDRI |
|---|---|
| `Day.hdr` | qwantani_afternoon_puresky (https://polyhaven.com/a/qwantani_afternoon_puresky) |
| `Dusk.hdr` | qwantani_dusk_2_puresky (https://polyhaven.com/a/qwantani_dusk_2_puresky) |
| `Night.hdr` | qwantani_night_puresky (https://polyhaven.com/a/qwantani_night_puresky) |
| `Overcast.hdr` | kloofendal_overcast_puresky (https://polyhaven.com/a/kloofendal_overcast_puresky) |

## Signs and posters (`Assets/Resources/Signs/`, `Textures/Awning.jpg`)

Original artwork made by `Tools/build_signs.py`. All shop names are parodies invented for Palm City (no real or
Rockstar brands). Lettering uses Google Fonts under the SIL Open Font License 1.1 (Bungee, Alfa Slab One, Archivo Black,
Black Ops One, Anton, Bebas Neue, Carter One, Oswald); the OFL allows fonts to be used in images like these.
The wider map's signs (Bun Slinger, Slice Palace, Cluck Shack, Hotel Palmera, Seabreeze Motel, The Coral Club,
Starlite Inn, Port of Palm City, Bayside Freight, Palm City Intl, Valley Feed & Seed, the safehouse and police signs)
come from the same script and fonts.

Everything else (city layout, generated textures, sounds, shaders, weather, colour grade) is made by this project's own
code and Blender scripts.

Car doors: where a model has its own door parts (the `door_*` nodes), they are hinged as they are; where it has none, `Blender/vehicles/tevy_convert.py` cuts each front door out of the body shell along the door lines and gives it a dark inner skin, so every car's doors swing on a hinge.

Getting in and out, carjacking, bailing out and the people who drive (`Assets/Scripts/Occupant.cs`) are animated by this project's own code on top of the shared Humanoid animator (rider and driver poses are two-bone reaches to the seat, pedal and grip markers); no outside animation clips are used.

## Graffiti tags (`Assets/Resources/Textures/Graffiti.png`)
Made for this game by `Tools/graffiti.py` (seed 1986): four invented tags (ZUMA, REKS 86, VYBE, KASPER), no real crews or gangs.
Lettering uses Google Fonts under the SIL Open Font License 1.1: Sedgwick Ave (Kevin Burke), Knewave (Tyler Finck), Rubik Spray Paint (NaN), Permanent Marker (Font Diner). The rendered image is ours, CC0.

## Wood planks and roof tiles (`Assets/Resources/Textures/Wood*.jpg`, `RoofTile*.jpg`)
From ambientCG (https://ambientcg.com), CC0 1.0: Planks021 (fences, porches, boardwalk) and RoofingTiles006 (house roofs). Colour maps desaturated and levelled by `Tools/grime_and_wood.py` so the game can tint them.

## Ground wear decals (`Assets/Resources/Textures/Grime.png`)
Made for this game by `Tools/grime_and_wood.py` (seed 1986): cracks, an oil stain, litter and a puddle. CC0.

## Grubby ground base (`Assets/Resources/Textures/Dirt.png`)
Made for this game by `Tools/grime_and_wood.py`: tiling dirt noise, heavier toward kerbs and walls, laid as multiply strips by the `PalmCity/GroundGrime` shader. CC0.

## Wall weathering (`Assets/Resources/Textures/Streaks.png`)
Made for this game by `Tools/grime_and_wood.py`: rain streaks from the roofline and sills, stained patches and a damp band under the eaves, laid on hood and dock walls as multiply quads. CC0.

## Clapboard siding (`Assets/Resources/Textures/Siding*.jpg`)
From ambientCG (https://ambientcg.com), CC0 1.0: WoodSiding008. Desaturated, levelled and given lap shadows by a small script so the game can paint it.

## Modelled shopfronts (`Assets/Resources/Shopfronts/*.fbx`)
Built for this game by `Tools/blender/storefront.py` (headless Blender) with painted parody signs and product packaging made by `Tools/blender/signs.py` (our own brands; lettering in the OFL Google fonts Anton, Archivo Black, Bebas Neue, Alfa Slab One and Oswald, which the OFL allows in images). The Blender preview renders use Poly Haven CC0 textures (painted_plaster_wall, concrete_floor_worn_001, red_brick_03, metal_plate, laminate_floor_02); in the game the walls use the game's own surfaces. CC0. Preview-and-grade loop inspired by the MIT-licensed gta-scout; no Rockstar or GTA files are used.

## Sound (`Assets/Resources/Audio/`)

Every sound is CC0 1.0 (public domain) or made for the game. Recordings were trimmed, levelled, looped and filtered by
`Tools/audio/process.py`; voice lines were generated with the Kokoro-82M text-to-speech model (Apache 2.0, the output is ours).
No real brands or places are named; the police are the Palm City Police.

### Kenney (kenney.nl, CC0 1.0)

- Impact Sounds
- Interface Sounds
- RPG Audio
- Voiceover Pack

### Freesound (freesound.org, each one checked as CC0 1.0 on its page)

| Used for | Sound | Author | Link |
|---|---|---|---|
| Vehicles/Engine/Sedan/Idle, Vehicles/Engine/Sports/Idle | SFX_Car_Engine_Outside_Idle.wav | GiocoSound | https://freesound.org/s/401552/ |
| Vehicles/Engine/Muscle/Idle | Muscle_Idle.ogg | FreeCarSoundsGaming | https://freesound.org/s/535038/ |
| Vehicles/Engine/Muscle/Low, Vehicles/Engine/Sedan/Low, Vehicles/Engine/Sports/Low | SFX_Car_Engine_Outside_RPMLow.wav | GiocoSound | https://freesound.org/s/401556/ |
| Vehicles/Engine/Muscle/Med, Vehicles/Engine/Sedan/Med, Vehicles/Engine/Sports/Med | SFX_Car_Engine_Outside_RPMMed.wav | GiocoSound | https://freesound.org/s/401555/ |
| Vehicles/Engine/Muscle/High, Vehicles/Engine/Sedan/High, Vehicles/Engine/Sports/High | SFX_Car_Engine_Outside_RPMHigh.wav | GiocoSound | https://freesound.org/s/401551/ |
| Vehicles/Engine/Truck/High, Vehicles/Engine/Truck/Idle, Vehicles/Engine/Truck/Low, Vehicles/Engine/Truck/Med | Bus Motor/Engine Sound Loop | qubodup | https://freesound.org/s/54909/ |
| Vehicles/Engine/Truck/Idle | Truck_Idle.ogg | FreeCarSoundsGaming | https://freesound.org/s/535044/ |
| Vehicles/Engine/Bike/Idle, Vehicles/Engine/Bike/Low, Vehicles/Engine/Bike/Med | Motorbike Idling.wav | lmbubec | https://freesound.org/s/119455/ |
| Vehicles/Engine/Bike/High | hayabusa2.aif | Heigh-hoo | https://freesound.org/s/49327/ |
| Vehicles/Engine/Scooter/High, Vehicles/Engine/Scooter/Idle, Vehicles/Engine/Scooter/Low, Vehicles/Engine/Scooter/Med | Scooter engine loop | Dmitry_mansurev64 | https://freesound.org/s/747916/ |
| Vehicles/EngineStart | SFX_Car_Engine_Outside_Start.wav | GiocoSound | https://freesound.org/s/401558/ |
| Vehicles/EngineStart | Car Ignition Key - Engine Starting Running Idle 2.wav | RutgerMuller | https://freesound.org/s/50898/ |
| Vehicles/EngineStop | SFX_Car_Engine_Outside_Stop.wav | GiocoSound | https://freesound.org/s/401557/ |
| Vehicles/Gear | gear select.wav | greatsoundstube | https://freesound.org/s/629324/ |
| Vehicles/Gear | Column Gear Select Up (mono).wav | E-Audio | https://freesound.org/s/118243/ |
| Vehicles/Skid | AE0092 Volvo 740 GLE handbrake turn 03.flac | audible-edge | https://freesound.org/s/76806/ |
| Vehicles/Skid | Chrysler LHS tire squeal 01 (04-25-2009).wav | audible-edge | https://freesound.org/s/71736/ |
| Vehicles/Skid | AE0091 Volvo 740 GLE handbrake turn 02.flac | audible-edge | https://freesound.org/s/76805/ |
| Vehicles/CrashLight | Fast Collision | qubodup | https://freesound.org/s/332056/ |
| Vehicles/CrashLight | Clank Car Crash Collision | qubodup | https://freesound.org/s/151624/ |
| Vehicles/CrashLight | Collision | qubodup | https://freesound.org/s/332058/ |
| Vehicles/CrashHeavy | Car Crash | squareal | https://freesound.org/s/237375/ |
| Vehicles/CrashHeavy | Car Crash (with Glass) | magnuswaker | https://freesound.org/s/592388/ |
| Vehicles/CrashHeavy | Crash.wav | CogFireStudios | https://freesound.org/s/420356/ |
| Vehicles/CrashHeavy | S36-07 Car crash sweetener; sideswiping fender.wav | craigsmith | https://freesound.org/s/675470/ |
| Vehicles/Explosion | Explosion_01.wav | tommccann | https://freesound.org/s/235968/ |
| Vehicles/Explosion | Explosion 1 (Burning Car rec by Ñado) | qubodup | https://freesound.org/s/843247/ |
| Vehicles/HornCar | Car Honking | MicktheMicGuy | https://freesound.org/s/434878/ |
| Vehicles/HornCar | car_horn.wav | KRAFTWERK2K1 | https://freesound.org/s/32417/ |
| Vehicles/HornCar | Car Honk | qubodup | https://freesound.org/s/185479/ |
| Vehicles/HornTruck | Industrial Air Horn | mcpable | https://freesound.org/s/131930/ |
| Vehicles/DoorOpen | Car Door Handle.wav | RutgerMuller | https://freesound.org/s/50697/ |
| Vehicles/DoorOpen | Vehicle_Car_Peugeot_106_Door_Open_Mono.wav | Nox_Sound | https://freesound.org/s/465610/ |
| Vehicles/DoorOpen | car door opening5 | supersnd | https://freesound.org/s/260078/ |
| Vehicles/DoorClose | car door close.wav | monotraum | https://freesound.org/s/208695/ |
| Vehicles/DoorClose | car door close.wav | ninebilly | https://freesound.org/s/173009/ |
| Vehicles/DoorClose | Car_Door_Closing_Dull_04 | BlondPanda | https://freesound.org/s/778421/ |
| Vehicles/DoorSlam | car-door_slam.wav | KRAFTWERK2K1 | https://freesound.org/s/32415/ |
| Vehicles/DoorSlam | Closing Car Door | Woodylein | https://freesound.org/s/213563/ |
| Vehicles/DoorSlam | Car Door.wav | amy2018 | https://freesound.org/s/415927/ |
| Vehicles/Handbrake | Handbrake.wav | ninebilly | https://freesound.org/s/173007/ |
| Vehicles/Alarm | Car Alarm in Parking Structure.wav | erkanozan | https://freesound.org/s/51747/ |
| Vehicles/Struggle | Man Struggle.wav | HenKonen | https://freesound.org/s/682137/ |
| Vehicles/Freewheel | bike-wheel-free-looped.flac | yurkobb | https://freesound.org/s/274481/ |
| Footsteps/Sand | Steps_Fine_Snow_Or_Sand_Strong_29 | BlondPanda | https://freesound.org/s/778568/ |
| Footsteps/Sand | sandwalking_step1.wav | BranndyBottle | https://freesound.org/s/464699/ |
| Footsteps/Sand | Foot_mud_sand_1.wav | mitchanary | https://freesound.org/s/505160/ |
| Footsteps/Metal | footstep_metal.ogg | raceynovel | https://freesound.org/s/398554/ |
| Footsteps/Metal | FootstepsOnMetal-07.wav | elgronbo | https://freesound.org/s/144103/ |
| Footsteps/Metal | metal footstep | atleastrelatively | https://freesound.org/s/816413/ |
| Footsteps/Metal | Boots_On_Hollow_Metal_Light_03 | BlondPanda | https://freesound.org/s/778437/ |
| Footsteps/Water, Water/SplashBig | SPLASH.wav | petenice | https://freesound.org/s/9508/ |
| Footsteps/Water, Water/Splash | Splash | swordofkings128 | https://freesound.org/s/398032/ |
| Footsteps/Water, Water/Splash | SPLASH (by blaukreuz) | qubodup | https://freesound.org/s/212143/ |
| Melee/Whoosh | Whoosh | qubodup | https://freesound.org/s/60013/ |
| Melee/Whoosh | SWOSH-01 44.1kHz | qubodup | https://freesound.org/s/59988/ |
| Melee/Whoosh | Swing Woosh | Jofae | https://freesound.org/s/389590/ |
| Melee/Whoosh | Basic Melee Swing / Miss / Whoosh | SypherZent | https://freesound.org/s/420668/ |
| Melee/Hit | Realistic Punch | JewTwinz | https://freesound.org/s/244513/ |
| Melee/Hit | Punch in the face | Huminaatio | https://freesound.org/s/390462/ |
| Melee/HitHeavy | Hitting in a Face | florianreichelt | https://freesound.org/s/460509/ |
| Melee/BodyFall | Body fall.wav | DylanTheFish | https://freesound.org/s/417994/ |
| Melee/BodyFall | Body Fall Over.wav | raubana | https://freesound.org/s/82027/ |
| Melee/BodyFall | BodyFall.wav | 000600 | https://freesound.org/s/187136/ |
| Weapons/Pistol | Pistol Shot | LeMudCrab | https://freesound.org/s/163456/ |
| Weapons/Pistol | 9mm pistol shot | michorvath | https://freesound.org/s/427592/ |
| Weapons/Shotgun | Shotgun Shot | LeMudCrab | https://freesound.org/s/163455/ |
| Weapons/Shotgun | shotgun.wav | Marregheriti | https://freesound.org/s/266105/ |
| Weapons/SMG | Machine Gun 001 - loop.ogg | pgi | https://freesound.org/s/212602/ |
| Weapons/SMG | Gunshot001 | mitchelk | https://freesound.org/s/136766/ |
| Weapons/Reload | 1911 Reload | nioczkus | https://freesound.org/s/396331/ |
| Weapons/Reload | Pistol Cock.wav | nebulasnails | https://freesound.org/s/405538/ |
| Weapons/DryFire | Empty Weapon Dry Fire | Qvantor | https://freesound.org/s/881271/ |
| Weapons/Ricochet | ricochet.mp3 | cedarstudios | https://freesound.org/s/148840/ |
| Weapons/Ricochet | Ricochet 2.wav | morganpurkis | https://freesound.org/s/392975/ |
| Weapons/Impact | bullet zip and hit.wav | TheLittleCrow | https://freesound.org/s/496509/ |
| Weapons/Glass | Glass Break | avrahamy | https://freesound.org/s/141563/ |
| Weapons/Glass | Hard Glass Impact | deleted_user_3656686 | https://freesound.org/s/418194/ |
| Gym/Effort, Voice/Grunt | Grunt 3 | aulix24 | https://freesound.org/s/795468/ |
| Gym/Effort, Voice/Grunt | MaleGrunt3.wav | BranndyBottle | https://freesound.org/s/464685/ |
| Gym/Effort, Voice/Grunt | Grunt | nomiqbomi | https://freesound.org/s/578788/ |
| Gym/Effort, Voice/Grunt | GruntM.ogg | egomassive | https://freesound.org/s/536751/ |
| Voice/Pain | Grunt2 - Death Pain.wav | tonsil5 | https://freesound.org/s/416838/ |
| Voice/Pain | Grunt1 - Death Pain.wav | tonsil5 | https://freesound.org/s/416839/ |
| Voice/Pain | gruntsound.wav | snaginneb | https://freesound.org/s/90164/ |
| Voice/Pain | Voice_AdultMale_PainGrunts_09.wav | MrFossy | https://freesound.org/s/547209/ |
| Voice/Pain | GRUNT 2.wav | vmgraw | https://freesound.org/s/257709/ |
| Voice/Pain | Oof (original) | unfa | https://freesound.org/s/719053/ |
| Voice/Pain | male pain sound effects.wav | rockittt | https://freesound.org/s/442288/ |
| Voice/Pain | Male Grunts | Kodack | https://freesound.org/s/256603/ |
| Voice/PainF | Ouch ! | Legnalegna55 | https://freesound.org/s/547344/ |
| Voice/PainF | ouch.wav | girlhurl | https://freesound.org/s/339162/ |
| Voice/PainF | Person Knocked Down | qubodup | https://freesound.org/s/222501/ |
| Voice/Scream | man-screaming.wav | mariateresa_garcia | https://freesound.org/s/219719/ |
| Voice/Scream | man scream.ogg | insanity54 | https://freesound.org/s/203594/ |
| Voice/Scream | Screaming "Help" | Fabrizio84 | https://freesound.org/s/457961/ |
| Voice/ScreamF | Girl_Scream.wav | tcrocker68 | https://freesound.org/s/235592/ |
| Voice/ScreamF | Girl Screaming_01.wav | tomattka | https://freesound.org/s/400183/ |
| Voice/ScreamF | Scream | claracarpintero | https://freesound.org/s/219856/ |
| Voice/ScreamF | WomanScream.wav | Archeos | https://freesound.org/s/261419/ |
| Voice/Panic | Crowd Screaming | DigestContent | https://freesound.org/s/459101/ |
| Voice/Laugh | Laughing (male) | dastudiospr | https://freesound.org/s/529818/ |
| Intimate/Giggle, Voice/LaughF | Woman laugh | Kalibrk | https://freesound.org/s/433921/ |
| Voice/LaughF | Girl's Laugh | tomattka | https://freesound.org/s/402395/ |
| Voice/FleeF | oh my god.wav | Reitanna | https://freesound.org/s/241482/ |
| Voice/Hey | Male_Heyyy_01 | Artmasterrich | https://freesound.org/s/345431/ |
| Voice/Hey | Heyy.mp3 | JPBILLINGSLEYJR | https://freesound.org/s/476542/ |
| Police/Siren | MISC_Police_Siren_Wailer_Static_001.wav | conleec | https://freesound.org/s/159753/ |
| Police/Siren | siren.wav | wolferCZ | https://freesound.org/s/395400/ |
| Police/Dispatch | Police Priority Traffic Dispatch | bluelinevibes | https://freesound.org/s/752406/ |
| Police/Radio | Scanner.ogg | egomassive | https://freesound.org/s/536801/ |
| Police/Radio | Police Chatter | -Andreas | https://freesound.org/s/648463/ |
| Police/Radio | Radio Sign Off / Squelch | JovianSounds | https://freesound.org/s/524205/ |
| Police/Radio | Police Radio Chirp | jimmefer | https://freesound.org/s/825989/ |
| Police/Radio | Walkie Talkie Beep | SoundBiterSFX | https://freesound.org/s/732209/ |
| Police/Megaphone | This is the police. we have the place surrounded | spenseriv | https://freesound.org/s/165341/ |
| Police/Heli | Helicopter Loop.flac | qubodup | https://freesound.org/s/187678/ |
| Ambience/Downtown | Paris_traffic.wav | lupalenzuela | https://freesound.org/s/512142/ |
| Ambience/Downtown | Piccadilly_Circus_Ambience.WAV | habbis92 | https://freesound.org/s/240233/ |
| Ambience/DowntownNight | Night city atmosphere | Soundkrampf | https://freesound.org/s/237329/ |
| Ambience/Suburb | just birds.wav | Littlebrojay | https://freesound.org/s/195437/ |
| Ambience/Crickets | AMBIENCE NIGHT FIELD CRICKET 01.wav | sengjinn | https://freesound.org/s/175020/ |
| Ambience/Beach | Ocean Waves.wav | Noted451 | https://freesound.org/s/531015/ |
| Ambience/Beach | Water wave Beach Field-recording 200815_0036.wav | szegvari | https://freesound.org/s/530699/ |
| Ambience/Wind | Rolling Wind - looping | ERR0 | https://freesound.org/s/210220/ |
| Ambience/Wind | Looping Gentle Wind Ambience on an Open Desert Plain.wav | dhallcomposer | https://freesound.org/s/697217/ |
| Ambience/Walla | Shopping Street Ambience | florianreichelt | https://freesound.org/s/451734/ |
| Ambience/Walla | Urban ambience with people talking | mcmikai | https://freesound.org/s/557197/ |
| Weather/Rain | Heavy Rain Sound - Inu Etc.mp3 | inuetc | https://freesound.org/s/507902/ |
| Weather/RainLight | Light Rain | soundrecorder7 | https://freesound.org/s/167034/ |
| Weather/RainLight | Slowly Raining Loop | unfa | https://freesound.org/s/177479/ |
| Water/Underwater | underwater | yosarrian | https://freesound.org/s/179927/ |
| Ambience/Gulls | sea gulls.wav | Snapper4298 | https://freesound.org/s/166703/ |
| Ambience/Gulls | Seagulls_short.wav | Lydmakeren | https://freesound.org/s/510917/ |
| Ambience/Birds | Birds Chirping 01 - Down small park lane | swiftoid | https://freesound.org/s/182503/ |
| Weather/ThunderNear | thunder3.ogg | Josh74000MC | https://freesound.org/s/475094/ |
| Weather/ThunderNear | thunder | netaj | https://freesound.org/s/193170/ |
| Weather/ThunderNear | thunder crack.wav by cognito perceptu |  | https://freesound.org/s/347853/ |
| Weather/ThunderFar | Thunder big | s-light | https://freesound.org/s/414050/ |
| Weather/ThunderFar | Thunder | AudioPapkin | https://freesound.org/s/712017/ |
| Weather/ThunderFar | Distant Thunder 3 | Fission9 | https://freesound.org/s/581124/ |
| Water/SplashBig | Big Water Splash | qubodup | https://freesound.org/s/442773/ |
| Water/Swim | Swimming.wav | 13FPanska_Marval_Lukas | https://freesound.org/s/379334/ |
| Water/Swim | POOL SWIMMING R-L | tbsounddesigns | https://freesound.org/s/530158/ |
| Water/Underwater | Bubbles 001.wav | ristooooo1 | https://freesound.org/s/539823/ |
| Gym/Weights | weights dropped.WAV | Millavsb | https://freesound.org/s/197899/ |
| Gym/Weights | OBJGym-Int_GymPlatesDrop_Zus_OwSfx_Hard | ZusIsKing | https://freesound.org/s/766862/ |
| Gym/Rack | OBJGym-Int_WeightRerack_Zus_OwSfx_Hard | ZusIsKing | https://freesound.org/s/766863/ |
| Gym/Rack | weights machine.WAV | Millavsb | https://freesound.org/s/197902/ |
| Gym/Bag | OBJPBag-Int_TwoHitPunchingBag_Zus_OwSFX_Hard | ZusIsKing | https://freesound.org/s/766865/ |
| Gym/Treadmill | Treadmill | guterton.wav | https://freesound.org/s/243654/ |
| Intimate/Creak | Bed creak.wav | MootMcnoodles | https://freesound.org/s/444389/ |
| Intimate/Creak, Intimate/Rock | Bed Creaking; Near.wav | Shamewap | https://freesound.org/s/389677/ |
| Intimate/Creak | Bed Creaking FX.wav | Santi171 | https://freesound.org/s/655947/ |
| Intimate/Rock | Old_Truck_Metal_Squeaks-Creaks-Rattle-Impact_Open_Door.wav | dilsun | https://freesound.org/s/508279/ |
| Intimate/Kiss | perfect_kiss.mp3 | gflower | https://freesound.org/s/179303/ |
| Intimate/Kiss | Kissing | Juandamb | https://freesound.org/s/430594/ |
| Intimate/Kiss | kisses | lantiphon | https://freesound.org/s/419020/ |
| Intimate/Kiss | Short kiss | Vospi | https://freesound.org/s/344209/ |
| Intimate/Giggle | Girl Chuckle.wav | BlueSiren | https://freesound.org/s/377742/ |
| Intimate/Giggle | giggle | Singger | https://freesound.org/s/635014/ |
| Intimate/Giggle | short - female - laugh - chuckle - giggle -  AIFF 24 bits | amoyssiadis | https://freesound.org/s/397673/ |
| Intimate/Murmur | Indoor adult murmur, couple.wav | SpliceSound | https://freesound.org/s/260124/ |

### Generated voice lines (Kokoro-82M TTS, Apache 2.0; radio, megaphone and muffle effects added)

- Gym/Line: "Come on, one more!" (am_michael); "Feel the burn!" (am_fenrir)
- Intimate/Line: "Come here, you." (af_bella); "Mmm, I missed you." (am_michael); "Oh, you're bad." (af_heart); "Hey, not so fast." (af_nicole); "You look amazing tonight." (am_adam); "Shh, somebody'll hear us." (af_bella)
- Police/Dispatch: "All units, suspect heading north on Coral Drive." (af_kore); "We have a grand theft auto in progress." (am_eric); "Shots fired. Requesting backup." (af_kore); "Suspect is in a stolen vehicle. Proceed with caution." (am_eric); "Unit twelve, respond to a disturbance downtown." (af_kore); "Copy that, en route." (am_eric)
- Police/Megaphone: "Pull over! Now!" (am_eric); "Stop the vehicle!" (am_eric); "This is the Palm City Police. Get on the ground!" (am_eric)
- Voice/Chatter: "Man, this city never sleeps." (am_michael); "I need a drink." (am_adam); "Yeah, I hear you." (am_puck); "Traffic's a nightmare today." (am_echo); "You see the game last night?" (am_fenrir)
- Voice/ChatterF: "Did you see that?" (af_heart); "Whatever, man." (af_sarah); "Nice day for the beach." (af_nicole); "Hey, how you doing?" (af_bella); "I am so done with this week." (af_heart)
- Voice/Flee: "Somebody call the cops!" (am_michael); "He's got a gun!" (am_fenrir); "Don't shoot! Don't shoot!" (am_adam); "Run! Everybody run!" (am_puck)
- Voice/FleeF: "Oh my God! Run!" (af_bella); "Help! Somebody help me!" (af_sarah); "Get away from me!" (af_nicole); "Somebody call nine one one!" (af_heart)
- Voice/Hey: "Hey!" (am_michael); "Watch it!" (am_adam); "Excuse you!" (am_puck)
- Voice/HeyF: "Hey!" (af_sarah); "Excuse me!" (af_bella); "Watch it!" (af_nicole)
- Voice/Insult: "Hey! Watch where you're going, asshole!" (am_michael); "Get the hell outta here!" (am_fenrir); "What the fuck is your problem, man?" (am_adam); "Back off, man! Back off!" (am_puck); "You crazy son of a bitch!" (am_echo); "Hey buddy, you wanna die?" (am_michael)
- Voice/InsultF: "Learn to drive, dumbass!" (af_nicole); "Screw you, jerk!" (af_sarah); "Are you out of your damn mind?" (af_bella); "Watch it, creep!" (af_heart); "Oh, hell no. Back off!" (af_nicole)
- Voice/Jacker: "Out of the car! Now!" (am_onyx); "Move it!" (am_onyx); "Get out!" (am_onyx); "Thanks for the ride, chump." (am_onyx)
- Voice/Victim: "Hey! That's my car!" (am_fenrir); "Thief! Somebody stop him!" (am_michael); "Are you kidding me?" (am_adam); "Hey! Get your hands off my car!" (am_echo)
- Voice/VictimF: "Get outta my car!" (af_sarah); "Not my ride! Come on!" (af_bella); "My car! Somebody stop him!" (af_nicole)
- Voice/AcceptF: "Okay, you're kinda cute." (af_bella); "Sure, why not?" (af_heart); "Come here, you." (af_nicole); "Mmm, I like you." (af_sarah)
- Voice/RefuseF: "In your dreams." (af_sarah); "Uh, no thanks." (af_nicole); "I don't think so, honey." (af_heart); "Try the gym first." (af_bella)

## Radio (`Assets/Resources/Audio/Music/`)

Ten parody music stations, Night Desk AM talk radio, Radio Off, and a User Track Player. The station list, titles, lengths, licences and source URLs are in `Assets/Resources/Audio/Music/TRACKLIST.md` (same file at `Tools/audio/radio/TRACKLIST.md`).

Every shipped music track is an original composition by [Kevin MacLeod](https://incompetech.com/music/royalty-free/) (incompetech.com), licensed [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). No covers of copyrighted popular songs are included.

Required attribution:

> Music by Kevin MacLeod (incompetech.com)
> Licensed under Creative Commons: By Attribution 4.0
> https://creativecommons.org/licenses/by/4.0/

DJ intros, station IDs, parody ads and Night Desk AM talk bits are original Palm City writing, voiced with [Piper](https://github.com/rhasspy/piper) open-source TTS and the `en_US-lessac-medium`, `en_US-amy-medium`, `en_US-ryan-medium`, `en_US-joe-medium` and `en_GB-alan-medium` voice models from [rhasspy/piper-voices](https://huggingface.co/rhasspy/piper-voices).

The User Track Player plays files from a local folder on the player's machine (`~/Music/PalmCity`). Those files are never committed.

## HUD and vehicle systems (original)

The rectangular radar, health and armour bars, radar icons, GPS route, police search circle, weapon wheel, radio-wheel track display, ground pickups, vehicle deformation, trailers and tow hooks are drawn or built by this project's own code. No Rockstar, GTA or third-party HUD or vehicle-damage assets are used.


## Gym and the chicken shack (`Assets/Resources/Models/Gym/`, `Assets/Resources/City/Signs/`)

- Sign lettering for Iron Grotto (gym) and Pluckin' Belle (chicken shack), `Assets/Resources/City/Signs/`: drawn by this project, set in Oswald (SIL Open Font License 1.1). Both names are parodies, not real brands.
- Gym equipment (`Assets/Resources/Models/Gym/`, 26 models: power rack, benches, dumbbell, kettlebell and plate racks, barbells, treadmills, bikes, rower, leg press, lat pulldown, heavy bag, lockers, towels, fan, clock, cooler, mats): "Gym and Fitness Studio" pack by 3D Assets, https://3dassets.dev/packs/gym-and-fitness-studio (CC0 1.0). Converted from GLB to OBJ by `Blender/gym/glb2obj.py` (box-projected UVs added for the wear texture); the wear texture is generated in code. `Blender/gym/preview_kit.py` (our own code) renders 4-view previews with a SHA-256 manifest and missing-material / blank-render flags. The workflow follows the idea of gta-scout by Dryxio (MIT, https://github.com/Dryxio/gta-scout); none of its code and no game files are used.
- Gym posters (`poster_nopain`, `poster_lift`, `poster_pump` in `Assets/Resources/City/Signs/`): drawn by this project, set in Oswald (SIL Open Font License 1.1).
