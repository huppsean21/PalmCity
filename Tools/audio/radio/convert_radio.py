#!/usr/bin/env python3
import subprocess, sys
from pathlib import Path

FFMPEG = Path("/Users/iconaagent/Tools/piper-venv/lib/python3.9/site-packages/imageio_ffmpeg/binaries/ffmpeg-macos-aarch64-v7.1")
ROOT = Path("/Users/iconaagent/Projects/PalmCity-radio/Assets/Resources/Audio/Music")

def convert(src: Path, dest: Path, args):
    if dest.exists() and dest.stat().st_size > 4000:
        return "have", dest.stat().st_size
    tmp = dest.with_name(dest.stem + ".tmp.ogg")
    cmd = [str(FFMPEG), "-y", "-i", str(src), *args, "-f", "ogg", str(tmp)]
    p = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    if p.returncode != 0 or not tmp.exists() or tmp.stat().st_size < 2000:
        if tmp.exists(): tmp.unlink()
        raise RuntimeError(p.stderr.decode()[-400:])
    tmp.replace(dest)
    return "got", dest.stat().st_size

def main():
    ok = skip = fail = 0
    jobs = []
    for src in sorted(ROOT.rglob("*")):
        if src.suffix.lower() == ".mp3":
            jobs.append((src, src.with_suffix(".ogg"), ["-ac","2","-ar","44100","-c:a","libvorbis","-q:a","3"]))  # ~96-112k
        elif src.suffix.lower() == ".wav" and "TRACKLIST" not in src.name:
            jobs.append((src, src.with_suffix(".ogg"), ["-ac","1","-ar","22050","-c:a","libvorbis","-q:a","2"]))
    for i,(src,dest,args) in enumerate(jobs,1):
        try:
            flag, size = convert(src, dest, args)
            if flag=="got": ok += 1
            else: skip += 1
            print(f"[{i}/{len(jobs)}] {flag} {dest.relative_to(ROOT)} mp3/wav={src.stat().st_size} ogg={size}", flush=True)
            if flag=="got" or (dest.exists() and dest.stat().st_size > 4000):
                # drop the bulky original once we have the ogg
                try: src.unlink()
                except OSError: pass
        except Exception as e:
            fail += 1
            print(f"[{i}/{len(jobs)}] FAIL {src}: {e}", flush=True)
    print(f"done got={ok} skip={skip} fail={fail} total={len(jobs)}")
    return 1 if fail else 0

if __name__ == "__main__":
    sys.exit(main())
