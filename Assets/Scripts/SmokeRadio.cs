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
            Check("ten music stations each have at least 8 real tracks", music >= 10 && thin == 0,
                $"music={music} tracks={tracks} thin={string.Join(",", thinNames)}");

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

            radio.SetIndex(start, false);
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
