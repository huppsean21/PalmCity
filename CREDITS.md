# Credits

Third-party assets used by Palm City. Licence files are kept beside the assets.
In-game vehicle names are parodies; no real brands are used.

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

## City and people

- City Kit Commercial and City Kit Suburban by Kenney (CC0): `Assets/Resources/City/`
- Animated Human by Quaternius (CC0): `Assets/Resources/People/`
- Animated Woman by Quaternius (CC0, https://quaternius.com/packs/animatedwoman.html): `Assets/Resources/People/AnimatedWoman.fbx` (the "_smooth" version) and `People/WomanTextures/`
- Sign lettering for Iron Grotto (gym) and Pluckin' Belle (chicken shack), `Assets/Resources/City/Signs/`: drawn by this project, set in Oswald (SIL Open Font License 1.1). Both names are parodies, not real brands.
- Gym equipment (`Assets/Resources/Models/Gym/`, 26 models: power rack, benches, dumbbell, kettlebell and plate racks, barbells, treadmills, bikes, rower, leg press, lat pulldown, heavy bag, lockers, towels, fan, clock, cooler, mats): "Gym and Fitness Studio" pack by 3D Assets, https://3dassets.dev/packs/gym-and-fitness-studio (CC0 1.0). Converted from GLB to OBJ by `Blender/gym/glb2obj.py` (box-projected UVs added for the wear texture); the wear texture is generated in code.
- Gym posters (`poster_nopain`, `poster_lift`, `poster_pump` in `Assets/Resources/City/Signs/`): drawn by this project, set in Oswald (SIL Open Font License 1.1).

Car doors: where a model has its own door parts (the `door_*` nodes), they are hinged as they are; where it has none, `Blender/vehicles/tevy_convert.py` cuts each front door out of the body shell along the door lines and gives it a dark inner skin, so every car's doors swing on a hinge.

Getting in and out, carjacking, bailing out and the people who drive (`Assets/Scripts/Occupant.cs`) are animated by this project's own code on the code-driven body rig; no outside animation clips are used.

Everything else (city layout, textures, sounds, shaders, player model) is made by this project's own code and Blender scripts.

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
- Voice/ComplimentF: "Well, hello there, handsome." (af_bella); "Mmm. Looking good." (af_heart); "Somebody's been working out." (af_nicole); "Nice ride, baby." (af_sarah); "Call me sometime, okay?" (af_bella)
- Voice/DissF: "Ew. Keep walking." (af_sarah); "Not in a million years." (af_nicole); "Maybe lay off the burgers, huh?" (af_heart); "Don't even think about it." (af_bella)
- Voice/AcceptF: "Okay, you're kinda cute." (af_bella); "Sure, why not?" (af_heart); "Come here, you." (af_nicole); "Mmm, I like you." (af_sarah)
- Voice/RefuseF: "In your dreams." (af_sarah); "Uh, no thanks." (af_nicole); "I don't think so, honey." (af_heart); "Try the gym first." (af_bella)
- Voice/PrivateF: "Wanna go somewhere private?" (af_bella); "Your car or mine?" (af_heart); "Let's get out of here." (af_nicole)


### Generated voice lines (Piper TTS, MIT; voices listed below; a short street reverb was added)

Piper itself is MIT-licensed (https://github.com/rhasspy/piper). Only commercially safe voices were used, all public-domain training data, trained from scratch or (john) finetuned from another public-domain voice. Voices with a non-commercial or research-only licence (including Ryan, hfc_female, Lessac, and models finetuned from them) were not used. Accents were not faked by pitching a mismatched voice.

- kristin (en_US, female, public domain, LibriVox, trained from scratch): https://librivox.org — training notes https://brycebeattie.com/files/tts/
- ljspeech (en_US, female, public domain, LJ Speech, trained from scratch): https://keithito.com/LJ-Speech-Dataset/
- norman (en_US, male, public domain, LibriVox, trained from scratch): https://librivox.org
- john (en_US, male, public domain, LibriVox, finetuned from kristin): https://librivox.org
- bryce (en_US, male, public domain, the speaker's own recordings): https://brycebeattie.com/files/tts/

Baked lines live in `Assets/Resources/Audio/Voice/<Bank>/piper_*.ogg` and are listed with the spoken text in `Tools/audio/tts_piper_meta.json`. Banks cover greetings, insults, panic, being bumped, a near-miss, a carjack, cop speech, compliments and put-downs tied to appeal, plus territorial turf and status snubs (harsh language is allowed; no real-world racial or ethnic slurs).


## NON-COMMERCIAL — replace before any sale

PalmCity is personal use only for now. The assets below use non-commercial or
research licences. They must be swapped for commercially licensed voices before
any sale or paid distribution. The Voice Id column is the in-game bank or
speaker key used to swap a voice without rewriting the lines.

| Voice Id | Use | Engine / model | Licence | Replace with |
| --- | --- | --- | --- | --- |
| *(none in this commit)* | — | — | — | — |

VoiceStudio (https://github.com/debpalash/VoiceStudio, AGPL-3.0) is used only
as an offline recording tool. None of its application code is vendored into
this repository. Generated audio is not covered by the AGPL. Each engine's
own weight licence is recorded in this table when a line from that engine is
added.

Still never used: Rockstar or other game audio, and clones of real actors or
celebrities.

### Generated hood in-group lines (Kokoro-82M TTS, Apache 2.0; output is ours)

Additional casual in-group hood lines live in `Assets/Resources/Audio/Voice/HoodIn`
and `Voice/HoodInF`. Spoken text and tags (speaker ethnicity, in-group only,
friendly / banter / casual-anger) are listed in `Tools/audio/tts_kokoro_hood_meta.json`.
These voices are commercially usable (Apache-2.0). They are a clearer step than
Piper but are still below recorded San Andreas actors and are not called finished.
