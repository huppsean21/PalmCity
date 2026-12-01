# Palm City radio

San Andreas-style radio, on `feature/radio`, built on the sound mixer from `feature/sound`.

## Stations

Ten music stations (12 original CC BY 4.0 tracks each), Night Desk AM talk radio, Radio Off, and a User Track Player.

See `Tools/audio/radio/TRACKLIST.md` and the copy under `Assets/Resources/Audio/Music/TRACKLIST.md`.

## Controls

In a car:

- Keyboard: `-` / `=` or `,` / `.` or the mouse wheel cycles stations. Hold `R` for the radio wheel.
- Gamepad: `LB` / `RB` cycle stations (weapons stay on the bumpers when you are on foot). Hold d-pad down for the wheel.

The station keeps a live timeline, so switching away and back lands mid-song. Each vehicle class has a default station until that car is retuned. Outside the car the radio stays in the vehicle and sounds muffled. Voices already duck the Music mixer group.

## User Track Player

Your Music can be set up later. The feature is in, and it is the same idea as San Andreas' User Track Player:

- Folder: `~/Music/PalmCity` (created on first run, with a README). You can also use `Application.persistentDataPath/UserTracks`.
- Reads `.m4a`, `.mp3`, `.ogg`, `.wav`, `.aac`.
- Purchased iTunes songs are DRM-free AAC `.m4a` and can play on macOS through `UnityWebRequestMultimedia` with `AudioType.AUDIOQUEUE` (falling back to `AudioType.ACC`).
- Apple Music subscription streams are DRM-protected and will not play. If a purchased `.m4a` fails to decode, convert it to `.wav`, `.ogg` or `.mp3` and drop it in the folder.
- The folder is gitignored. Nothing you own is copied into the repository.

## Refreshing the shipped music

`Tools/audio/radio/fetch_radio.py` downloads the curated Kevin MacLeod tracks listed in `stations.json`.
`Tools/audio/radio/generate_voices.py` rebuilds DJ, ad and talk lines with Piper.

Do not add covers of copyrighted popular songs.
