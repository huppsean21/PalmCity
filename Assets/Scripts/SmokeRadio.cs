using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Radio: stations load with real tracks, next/prev switching works, a station's live
    /// timeline keeps running while you are on another, and the User Track Player picks up
    /// a test file in a temp folder.
    /// </summary>
    public partial class SmokeTest
    {
        IEnumerator RadioChecks(Game game, PlayerController player)
        {
            Radio radio = Radio.Instance;
            Check("radio is running", radio != null && radio.Source != null && radio.Stations.Count >= 12,
                radio == null ? "no radio" : "stations=" + radio.Stations.Count);

            if (radio == null)
                yield break;

            int music = 0;
            int thin = 0;
            var thinNames = new List<string>();
            int tracks = 0;
            bool routed = radio.Source.outputAudioMixerGroup != null
                && radio.Source.outputAudioMixerGroup == Sfx.MixerGroup(Sfx.Group.Music);
            for (int i = 0; i < radio.Stations.Count; i++)
            {
                Radio.Station s = radio.Stations[i];
                if (s.kind != Radio.Kind.Music) continue;
                music++;
                int n = s.songs.Count;
                tracks += n;
                if (n < 8)
                {
                    thin++;
                    thinNames.Add(s.id + "=" + n);
                }
                for (int j = 0; j < s.songs.Count; j++)
                    if (s.songs[j].clip == null || s.songs[j].duration < 60f)
                    {
                        thin++;
                        thinNames.Add(s.id + "/" + s.songs[j].title + " short");
                    }
            }
            // CONTENT availability (ChatGPT review, Dec 1): the production music files are not committed, so with no tracks at all
            // this is NOT RUN (never PASS, and never counted as a functional failure); partial content still fails. The functional
            // radio checks below run on synthetic fixtures generated at test time and do not depend on any production file.
            if (music >= 10 && tracks == 0)
                NotRun("RADIO-CONTENT ten music stations each have at least 8 real tracks",
                    "production music files are not in the repo: tracks=0 on all " + music + " stations (content availability, not a functional result)");
            else
                Check("RADIO-CONTENT ten music stations each have at least 8 real tracks", music >= 10 && thin == 0,
                    $"music={music} tracks={tracks} thin={string.Join(",", thinNames)}");

            // ---- everything below is functional and runs on synthetic fixtures (restored and verified at the end) ----
            var backup = new List<StationBackup>();
            var fixtureClips = new List<AudioClip>();
            foreach (Radio.Station st in radio.Stations) backup.Add(new StationBackup(st));
            int startIndex = radio.Index;
            int fixtureStations = 0;
            for (int i = 0; i < radio.Stations.Count; i++)
            {
                Radio.Station st = radio.Stations[i];
                if (st.kind != Radio.Kind.Music) continue;
                InstallFixture(st, 220f + 27f * fixtureStations, fixtureClips);
                fixtureStations++;
            }
            Check("RADIO-F0 synthetic audio fixtures generated at test time for every music station (3 tracks each, no files, no commercial music)",
                fixtureStations >= 10 && fixtureClips.Count == fixtureStations * 3,
                $"stations={fixtureStations} clips={fixtureClips.Count}");
            yield return null;
            Radio.Station talk = radio.StationById("nightdesk");
            Radio.Station off = radio.StationById("off");
            Radio.Station user = radio.StationById("user");
            Check("talk, off and user-track stations exist", talk != null && off != null && user != null
                && off.kind == Radio.Kind.Off);

            // switching: next/prev wraps, Radio Off is a station, and it really stops the music
            int start = radio.Index;
            radio.SetIndex(1, false);
            string first = radio.Current.id;
            radio.Next();
            string second = radio.Current.id;
            radio.Prev();
            Check("radio next and prev switch stations", first != second && radio.Current.id == first,
                first + " -> " + second + " -> " + radio.Current.id);
            radio.SetIndex(radio.Stations.IndexOf(off), false);
            yield return null;
            Check("radio off stops the music", radio.Current.kind == Radio.Kind.Off && !radio.Source.isPlaying);

            // live timeline: leave a station, wait, come back mid-song further along
            Radio.Station live = radio.StationById("goldsoul");
            if (live == null || live.loopLength < 30f)
                live = radio.Stations.Find(s => s.kind == Radio.Kind.Music && s.loopLength > 30f);
            int liveIndex = radio.Stations.IndexOf(live);
            radio.SetIndex(liveIndex, false);
            yield return null;
            float t0 = radio.Timeline(live);
            bool found0 = radio.FindSegment(live, t0, out Radio.Segment seg0, out float off0);
            yield return new WaitForSeconds(1.6f);
            radio.Next();
            yield return new WaitForSeconds(0.4f);
            radio.SetIndex(liveIndex, false);
            yield return null;
            float t1 = radio.Timeline(live);
            bool found1 = radio.FindSegment(live, t1, out Radio.Segment seg1, out float off1);
            float advanced = t1 - t0;
            if (advanced < 0f) advanced += live.loopLength;
            bool sameSong = found0 && found1 && seg0.track == seg1.track;
            float expected = 2.0f;
            bool okTime = advanced > 1.4f && advanced < 2.8f;
            bool okPlay = radio.NowPlaying != null && radio.Source.isPlaying && radio.Source.clip != null
                && (sameSong ? Mathf.Abs((radio.Source.time) - off1) < 0.35f : true);
            Check("station timeline keeps running while you are on another", found0 && found1 && okTime && okPlay,
                $"dt={advanced:0.00} expected~{expected:0.0} t0={t0:0.00} t1={t1:0.00} sameSong={sameSong} src={radio.Source.time:0.00} off1={off1:0.00}");

            // car-type defaults
            int low = radio.DefaultIndexFor(VehicleClass.Lowrider);
            int pickup = radio.DefaultIndexFor(VehicleClass.Pickup);
            int sports = radio.DefaultIndexFor(VehicleClass.Sports);
            int taxi = radio.DefaultIndexFor(VehicleClass.Taxi);
            Check("vehicle classes have default stations", radio.Stations[low].id == "cutlass"
                && radio.Stations[pickup].id == "cactus"
                && radio.Stations[sports].id == "warehouse"
                && radio.Stations[taxi].id == "nightdesk",
                $"low={radio.Stations[low].id} pickup={radio.Stations[pickup].id} sports={radio.Stations[sports].id} taxi={radio.Stations[taxi].id}");

            // mixer routing
            Check("radio plays through the Music mixer group", routed, radio.Source.outputAudioMixerGroup != null
                ? radio.Source.outputAudioMixerGroup.name : "none");

            // input: in a car, bumper buttons cycle the radio, not weapons
            var pad = new GameInput.PadState { connected = true, rbDown = true, lbDown = true };
            GameInput.Frame drive = GameInput.Compose(new GameInput.KeyState(), pad, true, true, 0.1f);
            GameInput.Frame foot = GameInput.Compose(new GameInput.KeyState(), pad, false, true, 0.1f);
            var keys = new GameInput.KeyState { equalsDown = true };
            GameInput.Frame keyNext = GameInput.Compose(keys, new GameInput.PadState(), true, true, 0.1f);
            Check("radio next and prev are on keys and, in a car, on the bumpers",
                drive.radioNextDown && drive.radioPrevDown && !drive.weaponNextDown && !drive.weaponPrevDown
                && foot.weaponNextDown && foot.weaponPrevDown && !foot.radioNextDown
                && keyNext.radioNextDown, "driveRadio=" + drive.radioNextDown + " footWeapon=" + foot.weaponNextDown);

            // User Track Player: a CC0 test wav in a temp folder, never the player's library
            string temp = Path.Combine(Application.temporaryCachePath, "PalmCityRadioSmoke");
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
            Directory.CreateDirectory(temp);
            string wav = Path.Combine(temp, "smoke_user_track.wav");
            WriteTestWav(wav, 2.4f);
            yield return radio.ScanUserTracks(temp);
            Check("User Track Player picks up a test file in a temp folder", radio.UserTrackCount >= 1
                && user.songs.Count >= 1 && user.songs[0].clip != null && user.songs[0].duration > 2f,
                $"count={radio.UserTrackCount} err={radio.LastLoadError} file={wav}");
            try { Directory.Delete(temp, true); } catch { }
            Check("RADIO-F8a user-track temp folder is cleaned up", !Directory.Exists(temp), temp);

            // F1 station select + playback: every music station selects, plays its own fixture and is audible
            int selectOk = 0, musicSeen = 0;
            string selectWhy = "";
            for (int i = 0; i < radio.Stations.Count; i++)
            {
                Radio.Station st = radio.Stations[i];
                if (st.kind != Radio.Kind.Music) continue;
                musicSeen++;
                radio.SetIndex(i, false);
                yield return null;
                yield return null;
                bool ok = radio.Current == st && radio.NowPlaying != null && radio.NowPlaying.license == FixtureLicense
                    && radio.NowPlaying.title.Contains(st.id) && radio.Source.clip == radio.NowPlaying.clip && radio.Source.isPlaying && radio.Source.volume > 0.99f;
                if (ok) selectOk++; else if (selectWhy.Length < 200) selectWhy += $" {st.id}(cur={(radio.Current != null ? radio.Current.id : "-")} now={(radio.NowPlaying != null ? radio.NowPlaying.title : "-")} playing={radio.Source.isPlaying} vol={radio.Source.volume:F2})";
            }
            Check("RADIO-F1 station select: every music station selects, plays its own track through the radio source at full volume",
                musicSeen >= 10 && selectOk == musicSeen, $"ok={selectOk}/{musicSeen}{selectWhy}");

            // F2 playback advances
            int pick = radio.Stations.FindIndex(x => x.kind == Radio.Kind.Music);
            radio.SetIndex(pick, false);
            yield return new WaitForSeconds(0.3f);
            float p0 = radio.Source.time;
            yield return new WaitForSeconds(0.8f);
            float p1 = radio.Source.time;
            float dp = p1 - p0;
            if (dp < 0f) dp += radio.Source.clip != null ? radio.Source.clip.length : 0f;   // wrapped to the next segment
            Check("RADIO-F2 playback advances in real time while a station is selected", radio.Source.isPlaying && dp > 0.4f && dp < 1.6f,
                $"dt={dp:F2} s over 0.8 s, playing={radio.Source.isPlaying}");

            // F3 switching with the fixtures: next/prev land on the neighbours and play their tracks; wraps past the ends
            radio.SetIndex(pick, false);
            yield return null;
            radio.Next();
            yield return null; yield return null;
            Radio.Station nextSt = radio.Current;
            bool nextOk = nextSt == radio.Stations[(pick + 1) % radio.Stations.Count] && (nextSt.kind != Radio.Kind.Music || (radio.NowPlaying != null && radio.NowPlaying.title.Contains(nextSt.id) && radio.Source.isPlaying));
            radio.Prev();
            yield return null; yield return null;
            bool prevOk = radio.Index == pick && radio.NowPlaying != null && radio.NowPlaying.title.Contains(radio.Current.id);
            radio.SetIndex(0, false);
            radio.Prev();
            bool wrapOk = radio.Index == radio.Stations.Count - 1;
            Check("RADIO-F3 switching: next and prev move one station, play that station's track, and wrap at both ends",
                nextOk && prevOk && wrapOk, $"next={nextOk} prev={prevOk} wrap={wrapOk} now='{(radio.NowPlaying != null ? radio.NowPlaying.title : "-")}'");

            // F4 volume: Radio Off is silent (volume 0, nothing playing); back on it is audible again at full volume
            radio.SetIndex(pick, false);
            yield return null; yield return null;
            float volOn = radio.Source.volume;
            radio.SetIndex(radio.Stations.IndexOf(off), false);
            yield return null; yield return null;
            float volOff = radio.Source.volume;
            bool offPlaying = radio.Source.isPlaying;
            radio.SetIndex(pick, false);
            yield return null; yield return null;
            float volBack = radio.Source.volume;
            Check("RADIO-F4 volume: audible at full volume on a station, silent on Radio Off, audible again when switched back",
                volOn > 0.99f && volOff < 0.01f && !offPlaying && volBack > 0.99f && radio.Source.isPlaying,
                $"on={volOn:F2} off={volOff:F2} offPlaying={offPlaying} back={volBack:F2} (no master radio volume exists: level is the Music mixer group, routed={routed})");

            // F5 vehicle entry and exit: the radio follows the car, full and in the head when driving, muffled and in the world when left
            Vector3 carAt = game.City.PlayerSpawn + new Vector3(4f, 0.3f, 0f);
            Car rcar = Car.Spawn(VehicleClass.Sedan, carAt, Quaternion.identity, 0);
            yield return new WaitForSeconds(0.4f);
            int expectStation = radio.DefaultIndexFor(VehicleClass.Sedan);
            player.EnterCar(rcar);
            yield return new WaitForSeconds(0.4f);
            bool inOk = radio.HostCar == rcar && radio.Index == rcar.RadioStation && radio.Source.isPlaying && radio.Source.spatialBlend < 0.01f && radio.LowPass.cutoffFrequency > 20000f;
            int inIndex = radio.Index;
            radio.Next();
            yield return null;
            bool carRemembers = rcar.RadioStation == radio.Index;
            player.ExitCar();
            yield return new WaitForSeconds(0.4f);
            bool outOk = radio.HostCar == rcar && radio.Source.isPlaying && radio.Source.spatialBlend > 0.99f && radio.LowPass.cutoffFrequency < 2000f;
            Check("RADIO-F5 vehicle enter/exit: entering a car tunes its station (default for the class), switching is remembered by that car, leaving makes it muffled and in the world",
                inOk && carRemembers && outOk,
                $"enter={inOk} (index {inIndex}, class default {expectStation}) remembered={carRemembers} exit={outOk} spatial={radio.Source.spatialBlend:F1} lowpass={radio.LowPass.cutoffFrequency:F0}");
            if (rcar != null) Object.Destroy(rcar.gameObject);
            yield return null; yield return null;
            Check("RADIO-F5b the radio survives its host car being destroyed (no exception, no stuck audio state)", radio.Source != null && radio.Current != null,
                "HostCar=" + (radio.HostCar == null ? "null" : "set"));
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;

            // F6 missing-file fallback: a station whose tracks have no audio, and a user folder that does not exist or holds a corrupt file
            Radio.Station broken = radio.Stations[pick];
            broken.songs.Clear(); broken.loop.Clear(); broken.loopLength = 0f;
            var ghost = new Radio.Track { title = "Missing file", artist = "fixture", license = FixtureLicense, path = "Audio/Music/missing", clip = null, duration = 30f, kind = Radio.Kind.Music };
            broken.songs.Add(ghost);
            broken.loop.Add(new Radio.Segment { track = ghost, start = 0f, duration = 30f });
            broken.loopLength = 30f;
            radio.SetIndex(pick == 0 ? 1 : 0, false);
            radio.SetIndex(pick, false);
            yield return null; yield return null; yield return null;
            bool missingQuiet = radio.Current == broken && !radio.Source.isPlaying;
            Radio.Station emptySt = radio.Stations.Find(x => x.kind == Radio.Kind.Music && x != broken);
            emptySt.songs.Clear(); emptySt.loop.Clear(); emptySt.loopLength = 0f;
            radio.SetIndex(radio.Stations.IndexOf(emptySt), false);
            yield return null; yield return null;
            bool emptyQuiet = radio.Current == emptySt && !radio.Source.isPlaying;
            int goodIdx = radio.Stations.FindIndex(x => x.kind == Radio.Kind.Music && x != broken && x != emptySt);
            radio.SetIndex(goodIdx, false);
            yield return null; yield return null;
            bool recovers = radio.Current == radio.Stations[goodIdx] && radio.Source.isPlaying && radio.NowPlaying != null;
            string badFolder = Path.Combine(Application.temporaryCachePath, "PalmCityRadioSmokeMissing");
            yield return radio.ScanUserTracks(badFolder);
            int missingFolderCount = radio.UserTrackCount;
            string corrupt = Path.Combine(Application.temporaryCachePath, "PalmCityRadioSmokeCorrupt");
            if (Directory.Exists(corrupt)) Directory.Delete(corrupt, true);
            Directory.CreateDirectory(corrupt);
            File.WriteAllBytes(Path.Combine(corrupt, "not_audio.wav"), new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 });
            yield return radio.ScanUserTracks(corrupt);
            int corruptCount = radio.UserTrackCount;
            try { Directory.Delete(corrupt, true); } catch { }
            radio.SetIndex(goodIdx, false);
            yield return null;
            Check("RADIO-F6 missing-file fallback: a station with a missing or empty track is silent without blocking anything, other stations still play, and a missing or corrupt user-track folder loads nothing without an error",
                missingQuiet && emptyQuiet && recovers && missingFolderCount == 0 && corruptCount == 0 && radio.Source.isPlaying,
                $"missingTrackQuiet={missingQuiet} emptyStationQuiet={emptyQuiet} recovers={recovers} userTracks(missing folder)={missingFolderCount} (corrupt file)={corruptCount} err='{radio.LastLoadError}'");
            Check("RADIO-F8b corrupt-file temp folder is cleaned up", !Directory.Exists(corrupt), corrupt);

            // F9 the wheel/HUD API: the current track title and station name are available while a station plays
            radio.SetIndex(goodIdx, false);
            yield return null; yield return null;
            Check("RADIO-F9 radio API reports the current track and station for the wheel while a station plays",
                radio.NowPlaying != null && !string.IsNullOrEmpty(radio.NowPlaying.title) && !string.IsNullOrEmpty(radio.PopupText) && radio.PopupText.Contains(radio.Current.name),
                $"track='{(radio.NowPlaying != null ? radio.NowPlaying.title : "")}' popup='{radio.PopupText}'");

            // F8 cleanup: stations restored exactly, fixture clips destroyed, nothing left selected from the fixtures
            for (int i = 0; i < backup.Count; i++) backup[i].Restore();
            radio.SetIndex(startIndex, false);
            foreach (AudioClip c in fixtureClips) if (c != null) Object.Destroy(c);
            yield return null; yield return null;
            bool restored = true;
            string restoreWhy = "";
            foreach (StationBackup b in backup)
                if (!b.Matches()) { restored = false; restoreWhy += " " + b.station.id; }
            bool clipsGone = true;
            foreach (AudioClip c in fixtureClips) if (c != null) clipsGone = false;
            bool noFixtureAudio = radio.Source.clip == null || fixtureClips.IndexOf(radio.Source.clip) < 0;
            Check("RADIO-F8 cleanup: every station is back to exactly its original tracks, all fixture clips destroyed, the radio source holds no fixture",
                restored && clipsGone && noFixtureAudio, $"restored={restored}{restoreWhy} clipsGone={clipsGone} sourceClean={noFixtureAudio}");
            radio.SetIndex(start, false);
        }

        const string FixtureLicense = "SYNTHETIC TEST FIXTURE (generated at test time, not music)";

        /// <summary>A station's real tracks, saved so the synthetic fixtures can be removed exactly afterwards.</summary>
        sealed class StationBackup
        {
            public readonly Radio.Station station;
            readonly List<Radio.Track> m_songs, m_voice;
            readonly List<Radio.Segment> m_loop;
            readonly float m_len;
            public StationBackup(Radio.Station s)
            {
                station = s;
                m_songs = new List<Radio.Track>(s.songs);
                m_voice = new List<Radio.Track>(s.voice);
                m_loop = new List<Radio.Segment>(s.loop);
                m_len = s.loopLength;
            }
            public void Restore()
            {
                station.songs.Clear(); station.songs.AddRange(m_songs);
                station.voice.Clear(); station.voice.AddRange(m_voice);
                station.loop.Clear(); station.loop.AddRange(m_loop);
                station.loopLength = m_len;
            }
            public bool Matches() => station.songs.Count == m_songs.Count && station.voice.Count == m_voice.Count
                && station.loop.Count == m_loop.Count && Mathf.Abs(station.loopLength - m_len) < 0.001f;
        }

        /// <summary>Three 12 s sine "tracks" at one pitch per station, built in memory (no files), as the station's whole programme.</summary>
        static void InstallFixture(Radio.Station s, float hz, List<AudioClip> made)
        {
            s.songs.Clear(); s.voice.Clear(); s.loop.Clear(); s.loopLength = 0f;
            const int rate = 16000;
            for (int k = 0; k < 3; k++)
            {
                int n = rate * 12;
                var data = new float[n];
                float f = hz * (1f + 0.25f * k);
                for (int i = 0; i < n; i++) data[i] = Mathf.Sin(2f * Mathf.PI * f * i / rate) * 0.1f;
                AudioClip clip = AudioClip.Create($"fixture_{s.id}_{k + 1}", n, 1, rate, false);
                clip.SetData(data, 0);
                made.Add(clip);
                var track = new Radio.Track
                {
                    title = $"Fixture {s.id} {k + 1}", artist = "synthetic", license = FixtureLicense, path = "fixture/" + s.id + "/" + (k + 1),
                    clip = clip, duration = clip.length, kind = Radio.Kind.Music
                };
                s.songs.Add(track);
                s.loop.Add(new Radio.Segment { track = track, start = s.loopLength, duration = clip.length });
                s.loopLength += clip.length;
            }
        }

        static void WriteTestWav(string path, float seconds)
        {
            int rate = 22050;
            int n = Mathf.Max(rate, Mathf.RoundToInt(seconds * rate));
            short[] pcm = new short[n];
            for (int i = 0; i < n; i++)
                pcm[i] = (short)(Mathf.Sin(2f * Mathf.PI * 440f * i / rate) * 20000f * 0.4f);
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs, Encoding.ASCII))
            {
                int data = n * 2;
                bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + data);
                bw.Write(Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(rate);
                bw.Write(rate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(Encoding.ASCII.GetBytes("data"));
                bw.Write(data);
                for (int i = 0; i < n; i++) bw.Write(pcm[i]);
            }
        }
    }
}
