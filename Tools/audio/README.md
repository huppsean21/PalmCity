# Sound pipeline

1. `manifest.txt` lists the freesound.org sounds by bank (all checked CC0 1.0 on their pages before download).
   Kenney packs (Impact Sounds, Interface Sounds, RPG Audio, Voiceover Pack; CC0) come from kenney.nl.
2. `tts_gen.py` makes the voice lines with Kokoro-82M (`pip install kokoro-onnx`, model files from the kokoro-onnx releases).
3. `process.py` trims, levels, loops, pitches and filters everything into `Assets/Resources/Audio/<Event>/` as Ogg Vorbis
   and writes the credit list used in `CREDITS.md`.

Each folder under `Assets/Resources/Audio` is one sound event (`Sfx.Play("Footsteps/Grass")`); engines are
`Vehicles/Engine/<Set>/<Idle|Low|Med|High>` loops recorded at about 850, 1450, 2000 and 2550 rpm.

4. Radio stations: `radio/stations.json` plus `radio/fetch_radio.py` (Kevin MacLeod, CC BY 4.0) and `radio/generate_voices.py` (Piper TTS for DJs, ads and talk). Tracklist and licences: `radio/TRACKLIST.md`. User-track notes: `RADIO.md`.
