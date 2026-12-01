# Integration notes

## Audit finding: `Lifestyle.Private` is not a date lifecycle (confirmed, not fixing now)

ChatGPT's audit flagged `Assets/Scripts/Lifestyle.cs` (`Private`, ~lines 1311-1335) where `Dates` is incremented after the fade to black.
Checked against the code on `feature/body` (c316857): **the finding is real.**

What the code does:
- `Private(p, car, speed)` sets `InDate = true`, freezes the player, fades to black, hides the partner, plays the audio-only `IntimateScene`, waits for it to finish, restores health, then does `Dates++`, re-places the partner on a pavement, fades back up and clears `InDate` / `Partner`.
- `Dates` is a bare `public int ... { get; private set; }`. It is counted when the scene ends, not when a date succeeds; there is no date start, accept/decline, cancel, no-show or end state.

Why that is not a lifecycle:
- No relationship state: nothing records *who* the date was with (the partner is dropped and re-placed as an anonymous pedestrian), no affection or progression, no memory. A repeat with the same NPC is indistinguishable from a stranger.
- `Dates` is **not saved or loaded** (no reference in the save code), so it resets every session and is not synced for multiplayer.
- No failure paths: `car.transform` is dereferenced without a null check, and the wait loop `while (LastScene != null && !LastScene.Finished)` has no timeout. If the scene never finishes, the player stays frozen on a black screen. Nothing interrupts it (damage, wanted level, partner or car destroyed).
- The health bonus and `Dates++` run before the fade-up completes, so an interruption in the fade leaves them counted.
- There is no consent or acceptance model beyond `Appeal >= 60` and a 6 s offer window; no phone, numbers, texting or NPC-initiated contact (the Phase 2 guides).

Decision: **no dating work now.** Dating/phone/relationships are Phase 2 and are gated until Phase 1 passes (integration, audit defects, 21 transition cases, networking, endurance).
When Phase 2 starts, replace this with a real state machine (offer -> accept/decline -> travel -> scene -> end, with cancel and interrupt paths), a persistent per-NPC relationship record that is saved, and checks for each transition. Until then the current fade-to-black stays as a self-contained, non-graphic scene, and the only smoke check covering it (`SmokeBody`, "dates == datesBefore + 1") should be read as "the fade works", not "dating works".
