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

Car doors: where a model has its own door parts (the `door_*` nodes), they are hinged as they are; where it has none, `Blender/vehicles/tevy_convert.py` cuts each front door out of the body shell along the door lines and gives it a dark inner skin, so every car's doors swing on a hinge.

Getting in and out, carjacking, bailing out and the people who drive (`Assets/Scripts/Occupant.cs`) are animated by this project's own code on the code-driven body rig; no outside animation clips are used.

Everything else (city layout, textures, sounds, shaders, player model) is made by this project's own code and Blender scripts.
