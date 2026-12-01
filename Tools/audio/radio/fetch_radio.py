#!/usr/bin/env python3
"""Download curated CC BY 4.0 Kevin MacLeod tracks into Assets/Resources/Audio/Music/."""
import json, os, re, sys, time, urllib.parse, urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]  # PalmCity-radio
RADIO = Path(__file__).resolve().parent
DEST = ROOT / "Assets/Resources/Audio/Music"
DLLOG = RADIO / "fetch.log"

def slug(title):
    s = re.sub(r'[^A-Za-z0-9]+', '_', title).strip('_')
    return s[:80] or 'track'

def load():
    pieces = json.load(open(RADIO / "pieces.json"))
    by = {}
    for p in pieces:
        by.setdefault(p["title"], []).append(p)
    cat = json.load(open(RADIO / "stations.json"))
    return cat, by

def pick(hits, title):
    if title == "No Frills Cumbia":
        for h in hits:
            if h["filename"] == "CumbiaNoFrills.mp3":
                return h
    return hits[0]

def download(url, dest, tries=4):
    dest.parent.mkdir(parents=True, exist_ok=True)
    tmp = dest.with_suffix(dest.suffix + ".part")
    if dest.exists() and dest.stat().st_size > 50_000:
        return dest.stat().st_size, True
    err = None
    for i in range(tries):
        try:
            req = urllib.request.Request(url, headers={"User-Agent": "PalmCity-radio/1.0 (CC BY attribution fetch)"})
            with urllib.request.urlopen(req, timeout=60) as r, open(tmp, "wb") as f:
                while True:
                    chunk = r.read(1024 * 64)
                    if not chunk:
                        break
                    f.write(chunk)
            if tmp.stat().st_size < 20_000:
                raise IOError("too small: %s" % tmp.stat().st_size)
            tmp.replace(dest)
            return dest.stat().st_size, False
        except Exception as e:
            err = e
            time.sleep(1.5 * (i + 1))
    raise RuntimeError("failed %s: %s" % (url, err))

def main():
    cat, by = load()
    tracks = []
    missing = []
    for st in cat["stations"]:
        for title in st["titles"]:
            hits = by.get(title)
            if not hits:
                missing.append(title)
                continue
            p = pick(hits, title)
            fn = slug(title) + ".mp3"
            rel = f"{st['id']}/{fn}"
            url = cat["mp3_base"] + urllib.parse.quote(p["filename"])
            tracks.append(dict(station=st["id"], station_name=st["name"], title=title,
                               filename=p["filename"], length=p["length"], bpm=p.get("bpm"),
                               genre_id=p.get("genre"), dest=rel, url=url,
                               artist=cat["artist"], license=cat["license"],
                               license_url=cat["license_url"], source=cat["source"],
                               page=f"https://incompetech.com/music/royalty-free/index.html?isrc={p.get('isrc')}" if p.get("isrc") else cat["source"]))
    if missing:
        sys.exit("missing titles: " + ", ".join(missing))
    DEST.mkdir(parents=True, exist_ok=True)
    ok = fail = skip = 0
    for i, t in enumerate(tracks, 1):
        dest = DEST / t["dest"]
        try:
            size, already = download(t["url"], dest)
            t["bytes"] = size
            if already:
                skip += 1
                flag = "have"
            else:
                ok += 1
                flag = "got"
            print(f"[{i}/{len(tracks)}] {flag} {t['station']}/{t['title']} ({size} bytes)", flush=True)
        except Exception as e:
            fail += 1
            t["error"] = str(e)
            print(f"[{i}/{len(tracks)}] FAIL {t['title']}: {e}", flush=True)
    json.dump({"stations": cat["stations"], "tracks": tracks, "artist": cat["artist"],
               "license": cat["license"], "license_url": cat["license_url"], "source": cat["source"]},
              open(RADIO / "resolved_tracks.json", "w"), indent=2)
    print(f"done got={ok} skip={skip} fail={fail} total={len(tracks)}")
    return 1 if fail else 0

if __name__ == "__main__":
    sys.exit(main())
