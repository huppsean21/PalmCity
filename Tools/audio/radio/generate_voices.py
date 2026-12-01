#!/usr/bin/env python3
"""Generate DJ, ad and talk-radio lines with Piper (open-source TTS)."""
import json, os, shutil, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
RADIO = Path(__file__).resolve().parent
OUT = ROOT / "Assets/Resources/Audio/Music"
PIPER = Path("/Users/iconaagent/Tools/piper-venv/bin/piper")
VOICES = {
    "joe": Path("/Users/iconaagent/Tools/piper-voices/en_US-joe-medium.onnx"),
    "amy": Path("/Users/iconaagent/Tools/piper-voices/en_US-amy-medium.onnx"),
    "ryan": Path("/Users/iconaagent/Tools/piper-voices/en_US-ryan-medium.onnx"),
    "alan": Path("/Users/iconaagent/Tools/piper-voices/en_GB-alan-medium.onnx"),
    "lessac": Path("/Users/iconaagent/Tools/piper-voices/en_US-lessac-medium.onnx"),
}

def synth(text, voice, dest, length=1.0):
    dest.parent.mkdir(parents=True, exist_ok=True)
    if dest.exists() and dest.stat().st_size > 8000:
        return "have"
    model = VOICES[voice]
    cmd = [str(PIPER), "--model", str(model), "--output_file", str(dest),
           "--sentence-silence", "0.35", "--length-scale", str(length)]
    p = subprocess.run(cmd, input=text.encode(), stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    if p.returncode != 0 or not dest.exists():
        raise RuntimeError(dest.name + ": " + p.stderr.decode()[:400])
    return "got"

def main():
    data = json.load(open(RADIO / "scripts.json"))
    jobs = []
    ads_dir = OUT / "DJ" / "ads"
    for ad in data["ads"]:
        jobs.append((ad["text"], ad["voice"], ads_dir / (ad["id"] + ".wav"), 1.0))
    for sid, st in data["stations"].items():
        v = st["voice"]
        d = OUT / "DJ" / sid
        for i, t in enumerate(st["ids"]):
            jobs.append((t, v, d / ("id_%d.wav" % i), 1.0))
        for i, t in enumerate(st["intros"]):
            jobs.append((t, v, d / ("intro_%d.wav" % i), 0.95))
        for i, t in enumerate(st["outros"]):
            jobs.append((t, v, d / ("outro_%d.wav" % i), 1.0))
        # drop the shared ads into each station folder as well? Radio.cs loads DJ/<id> only.
        # Also copy ads into each station by synthesizing once and... Radio only loads per-station.
        # I'll also add ads into each station folder as hardlinks after.
    talk_dir = OUT / "Talk" / "nightdesk"
    for bit in data["talk"]["bits"]:
        jobs.append((bit["text"], bit["voice"], talk_dir / (bit["id"] + ".wav"), 1.05))

    ok = fail = skip = 0
    for i, (text, voice, dest, length) in enumerate(jobs, 1):
        try:
            flag = synth(text, voice, dest, length)
            if flag == "got":
                ok += 1
            else:
                skip += 1
            print(f"[{i}/{len(jobs)}] {flag} {dest.relative_to(OUT)} ({dest.stat().st_size} bytes)", flush=True)
        except Exception as e:
            fail += 1
            print(f"[{i}/{len(jobs)}] FAIL {dest}: {e}", flush=True)
    # place a copy of each ad in every station DJ folder so the radio loop can play them
    for sid in data["stations"]:
        dest_dir = OUT / "DJ" / sid
        dest_dir.mkdir(parents=True, exist_ok=True)
        for ad in data["ads"]:
            for ext in (".ogg", ".wav"):
                src = ads_dir / (ad["id"] + ext)
                dst = dest_dir / (ad["id"] + ext)
                if src.exists() and not dst.exists():
                    try:
                        os.link(src, dst)
                    except OSError:
                        shutil.copy2(src, dst)
    print(f"done got={ok} skip={skip} fail={fail} total={len(jobs)}")
    return 1 if fail else 0

if __name__ == "__main__":
    sys.exit(main())
