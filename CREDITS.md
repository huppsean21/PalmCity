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

Everything else (city, textures, sounds, shaders) is made by this project's own code and Blender scripts.
