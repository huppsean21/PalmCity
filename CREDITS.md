# Credits and licences

Every third-party asset in Palm City is CC0 1.0 (public domain,
https://creativecommons.org/publicdomain/zero/1.0/). The original licence file of each pack is kept beside its files.
Nothing here needs attribution, but the authors deserve it.

## Characters (`Assets/Resources/Characters/`)

| Pack | Author | Source | Licence | Used for |
|---|---|---|---|---|
| Universal Base Characters (free version) | Quaternius | https://quaternius.com/packs/universalbasecharacters.html (also https://quaternius.itch.io/universal-base-characters) | CC0 1.0 | the player (`Player/Player.fbx`: body, head, hair and beard parts) |
| Universal Animation Library (free version) | Quaternius | https://quaternius.com/packs/universalanimationlibrary.html (also https://quaternius.itch.io/universal-animation-library) | CC0 1.0 | every animation (`Animations/HumanAnims.fbx`: idle, walk, run, sprint, jump, driving, punch, pistol aim and shoot, death and more) |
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

Everything else (city, textures, sounds, shaders) is made by this project's own code and Blender scripts.
