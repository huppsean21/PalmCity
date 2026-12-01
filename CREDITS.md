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

## Other packs

| Pack | Author | Folder | Licence |
|---|---|---|---|
| Free Low Poly Vehicles Pack | rgsdev | `Assets/Resources/Vehicles/` | CC0 1.0 |
| City Kit Commercial, City Kit Suburban | Kenney | `Assets/Resources/City/` | CC0 1.0 |

The Kenney colour maps (`City/*/Textures/colormap.png`) were regraded (less saturated, warmer, sun-faded) by this project.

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

Everything else (city layout, generated textures, sounds, shaders, weather, colour grade) is made by this project's own
code and Blender scripts.
