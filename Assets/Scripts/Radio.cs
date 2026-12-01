using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace PalmCity
{
    /// <summary>
    /// San Andreas-style radio: parody stations keep a live timeline so switching away and
    /// back lands mid-song, a next/prev control and a hold-to-open wheel, a name popup,
    /// a default station per vehicle class, a muffled car radio when you are outside,
    /// music ducked by speech (the Music mixer group), Radio Off, and a User Track Player
    /// that reads a local folder and never commits what it finds.
    /// </summary>
    public class Radio : MonoBehaviour
    {
        public static Radio Instance { get; private set; }

        public const string PrefKey = "PalmCity.RadioStation";
        public const string UserFolderName = "PalmCity";

        public enum Kind { Off, Music, Talk, User }

        public class Track
        {
            public string title, artist, license, sourceUrl, path;
            public AudioClip clip;
            public float duration;
            public Kind kind = Kind.Music;
        }

        public class Station
        {
            public string id, name, frequency, genre, dj;
            public Kind kind;
            public readonly List<Track> songs = new List<Track>();
            public readonly List<Track> voice = new List<Track>();
            public readonly List<Segment> loop = new List<Segment>();
            public float loopLength;
            public float epochOffset;
            public VehicleClass[] defaults;
        }

        public struct Segment
        {
            public Track track;
            public float start, duration;
        }

        public static readonly string[] MusicIds =
        {
            "cutlass", "goldsoul", "faultline", "cactus", "warehouse",
            "ironpalms", "reefrock", "callepalma", "bluehour", "palmpop"
        };

        static readonly string[] MusicNames =
        {
            "Cutlass 93.5", "Gold Soul 98", "Fault Line FM", "Cactus Country", "Warehouse 101",
            "Iron Palms", "Reef Rock", "Calle Palma", "Blue Hour Jazz", "Palm Pop 107"
        };

        static readonly string[] MusicFreq =
        {
            "93.5 FM", "98.1 FM", "104.2 FM", "97.3 FM", "101.1 FM",
            "88.7 FM", "105.9 FM", "96.6 FM", "90.3 FM", "107.3 FM"
        };

        static readonly string[] MusicGenre =
        {
            "West Coast hip-hop", "Funk and soul", "Rock", "Country", "House and dance",
            "Metal", "Reggae", "Latin", "Jazz", "Pop"
        };

        static readonly string[] MusicDj =
        {
            "Big Cee", "Lady Silk", "Crash Dillon", "Dusty Ray", "DJ Pulse",
            "Rox Hammer", "Irie Mo", "DJ Sol", "Miles Evening", "Jackie Bright"
        };

        /// <summary>Every station, in wheel order: Radio Off, the music stations, Night Desk AM, User Track Player.</summary>
        public readonly List<Station> Stations = new List<Station>();
        public int Index { get; private set; }
        public Station Current => Stations.Count == 0 ? null : Stations[Mathf.Clamp(Index, 0, Stations.Count - 1)];
        public string PopupText { get; private set; }
        public float PopupUntil { get; private set; }
        public bool WheelOpen { get; private set; }
        public AudioSource Source { get; private set; }
        public AudioLowPassFilter LowPass { get; private set; }
        public Car HostCar { get; private set; }
        public Track NowPlaying { get; private set; }
        public float SegmentTime { get; private set; }
        public int UserTrackCount { get; private set; }
        public string UserTracksFolder { get; set; }
        public bool UserShuffle = true;
        public string LastLoadError { get; private set; }

        /// <summary>Clock the live timelines run on (unscaled, so pause does not freeze the stations).</summary>
        public float Clock => Time.unscaledTime;

        int m_wheelIndex;
        float m_wheelHeld;
        Segment m_playing;
        bool m_userLoaded;
        readonly List<AudioClip> m_userOwned = new List<AudioClip>();

        public static Radio Create(Transform parent)
        {
            var go = new GameObject("Radio");
            go.transform.SetParent(parent, false);
            return go.AddComponent<Radio>();
        }

        void Awake()
        {
            Instance = this;
            Source = gameObject.AddComponent<AudioSource>();
            Source.playOnAwake = false;
            Source.loop = false;
            Source.spatialBlend = 0f;
            Source.dopplerLevel = 0f;
            Source.outputAudioMixerGroup = Sfx.MixerGroup(Sfx.Group.Music);
            LowPass = gameObject.AddComponent<AudioLowPassFilter>();
            LowPass.cutoffFrequency = 22000f;

            if (string.IsNullOrEmpty(UserTracksFolder))
                UserTracksFolder = DefaultUserFolder();

            BuildStations();
            Index = 0;
            int saved = PlayerPrefs.GetInt(PrefKey, int.MinValue);
            if (saved >= 0 && saved < Stations.Count)
                Index = saved;
            ShowPopup(false);
        }

        public static string DefaultUserFolder()
        {
            string home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(home))
                return Path.Combine(home, "Music", UserFolderName);
            return Path.Combine(Application.persistentDataPath, "UserTracks");
        }

        void BuildStations()
        {
            Stations.Clear();
            Stations.Add(Make("off", "Radio Off", "", "Silence", "", Kind.Off, null));

            for (int i = 0; i < MusicIds.Length; i++)
            {
                Station s = Make(MusicIds[i], MusicNames[i], MusicFreq[i], MusicGenre[i], MusicDj[i], Kind.Music, DefaultsFor(MusicIds[i]));
                LoadSongs(s, "Audio/Music/" + MusicIds[i]);
                LoadVoice(s, "Audio/Music/DJ/" + MusicIds[i]);
                BuildLoop(s);
                Stations.Add(s);
            }

            Station talk = Make("nightdesk", "Night Desk AM", "1090 AM", "Talk radio", "Howard Shade", Kind.Talk,
                new[] { VehicleClass.Taxi, VehicleClass.Police, VehicleClass.Ambulance });
            LoadVoice(talk, "Audio/Music/Talk/nightdesk");
            if (talk.voice.Count == 0)
                LoadSongs(talk, "Audio/Music/Talk/nightdesk");
            // talk beds are the voiced bits themselves
            foreach (Track t in talk.voice)
                talk.songs.Add(t);
            BuildLoop(talk);
            Stations.Add(talk);

            Station user = Make("user", "User Track Player", "", "Your music", "", Kind.User, null);
            Stations.Add(user);
        }

        static Station Make(string id, string name, string freq, string genre, string dj, Kind kind, VehicleClass[] defaults)
        {
            var s = new Station
            {
                id = id, name = name, frequency = freq, genre = genre, dj = dj, kind = kind, defaults = defaults
            };
            // stagger the live timelines so stations are not all on a downbeat together
            s.epochOffset = (id.GetHashCode() & 0x7fffffff) % 3600;
            return s;
        }

        static VehicleClass[] DefaultsFor(string id)
        {
            switch (id)
            {
                case "cutlass": return new[] { VehicleClass.Lowrider, VehicleClass.Muscle };
                case "goldsoul": return new[] { VehicleClass.Van, VehicleClass.BoxTruck };
                case "faultline": return new[] { VehicleClass.SUV, VehicleClass.Motorbike };
                case "cactus": return new[] { VehicleClass.Pickup, VehicleClass.FarmTruck, VehicleClass.Tractor, VehicleClass.Combine, VehicleClass.TowTruck };
                case "warehouse": return new[] { VehicleClass.Sports, VehicleClass.Scooter };
                case "ironpalms": return new[] { VehicleClass.DirtBike, VehicleClass.Quad };
                case "reefrock": return new[] { VehicleClass.GolfCart };
                case "callepalma": return new[] { VehicleClass.Compact };
                case "bluehour": return new[] { VehicleClass.Sedan };
                case "palmpop": return new[] { VehicleClass.Supercar, VehicleClass.Bicycle, VehicleClass.MountainBike, VehicleClass.BMX, VehicleClass.Forklift };
                default: return null;
            }
        }

        void LoadSongs(Station s, string resourcePath)
        {
            AudioClip[] clips = Resources.LoadAll<AudioClip>(resourcePath);
            if (clips == null) return;
            System.Array.Sort(clips, (a, b) => string.CompareOrdinal(a.name, b.name));
            for (int i = 0; i < clips.Length; i++)
            {
                AudioClip c = clips[i];
                if (c == null || c.length < 1f) continue;
                s.songs.Add(new Track
                {
                    title = Pretty(c.name), artist = "Kevin MacLeod", license = "CC BY 4.0",
                    sourceUrl = "https://incompetech.com/music/royalty-free/",
                    path = resourcePath + "/" + c.name, clip = c, duration = c.length, kind = s.kind
                });
            }
        }

        void LoadVoice(Station s, string resourcePath)
        {
            AudioClip[] clips = Resources.LoadAll<AudioClip>(resourcePath);
            if (clips == null) return;
            System.Array.Sort(clips, (a, b) => string.CompareOrdinal(a.name, b.name));
            for (int i = 0; i < clips.Length; i++)
            {
                AudioClip c = clips[i];
                if (c == null || c.length < 0.3f) continue;
                s.voice.Add(new Track
                {
                    title = Pretty(c.name), artist = s.dj, license = "CC BY 4.0 / generated voice",
                    path = resourcePath + "/" + c.name, clip = c, duration = c.length, kind = Kind.Talk
                });
            }
        }

        static string Pretty(string file)
        {
            if (string.IsNullOrEmpty(file)) return file;
            return file.Replace('_', ' ');
        }

        static void BuildLoop(Station s)
        {
            s.loop.Clear();
            s.loopLength = 0f;
            if (s.songs.Count == 0) return;

            int voice = 0;
            for (int i = 0; i < s.songs.Count; i++)
            {
                if (s.voice.Count > 0 && (i == 0 || i % 3 == 0))
                {
                    Track v = s.voice[voice % s.voice.Count];
                    voice++;
                    Push(s, v);
                }
                Push(s, s.songs[i]);
                if (s.voice.Count > 1 && i % 2 == 1)
                {
                    Track v = s.voice[voice % s.voice.Count];
                    voice++;
                    Push(s, v);
                }
            }
        }

        static void Push(Station s, Track t)
        {
            float d = t.duration > 0.05f ? t.duration : (t.clip != null ? t.clip.length : 0f);
            if (d < 0.05f) return;
            s.loop.Add(new Segment { track = t, start = s.loopLength, duration = d });
            s.loopLength += d;
        }

        /// <summary>Position, in seconds, on this station's looping live timeline.</summary>
        public float Timeline(Station s)
        {
            if (s == null || s.loopLength <= 0.05f) return 0f;
            float t = (Clock + s.epochOffset) % s.loopLength;
            if (t < 0f) t += s.loopLength;
            return t;
        }

        public bool FindSegment(Station s, float time, out Segment seg, out float offset)
        {
            seg = default;
            offset = 0f;
            if (s == null || s.loop.Count == 0) return false;
            for (int i = 0; i < s.loop.Count; i++)
            {
                Segment g = s.loop[i];
                if (time + 0.0001f >= g.start && time < g.start + g.duration)
                {
                    seg = g;
                    offset = time - g.start;
                    return true;
                }
            }
            seg = s.loop[s.loop.Count - 1];
            offset = Mathf.Min(seg.duration - 0.05f, Mathf.Max(0f, time - seg.start));
            return true;
        }

        public void Next() => SetIndex(Index + 1, true);
        public void Prev() => SetIndex(Index - 1, true);

        /// <summary>Tests and the HUD showcase can open or shut the wheel without holding a key.</summary>
        public void SetWheelOpen(bool open, int highlight = -1)
        {
            WheelOpen = open;
            if (highlight >= 0) m_wheelIndex = Wrap(highlight);
            else m_wheelIndex = Index;
            if (open) m_wheelHeld = 1f;
        }

        public void SetIndex(int index, bool playerPicked = true)
        {
            if (Stations.Count == 0) return;
            int n = Stations.Count;
            index = ((index % n) + n) % n;
            if (index == Index && Source.isPlaying) { if (playerPicked) ShowPopup(true); return; }
            Index = index;
            if (playerPicked)
            {
                PlayerPrefs.SetInt(PrefKey, Index);
                if (HostCar != null) HostCar.RadioStation = Index;
            }
            if (Current != null && Current.kind == Kind.User)
                StartCoroutine(EnsureUserTracks());
            SyncToTimeline();
            ShowPopup(true);
        }

        public int DefaultIndexFor(VehicleClass cls)
        {
            for (int i = 0; i < Stations.Count; i++)
            {
                VehicleClass[] d = Stations[i].defaults;
                if (d == null) continue;
                for (int j = 0; j < d.Length; j++)
                    if (d[j] == cls) return i;
            }
            // a pleasant default if the class has no favourite
            for (int i = 0; i < Stations.Count; i++)
                if (Stations[i].id == "palmpop") return i;
            return 1;
        }

        public void EnterCar(Car car)
        {
            if (car == null) return;
            HostCar = car;
            if (car.RadioStation < 0 || car.RadioStation >= Stations.Count)
                car.RadioStation = car.Spec != null ? DefaultIndexFor(car.Spec.cls) : DefaultIndexFor(VehicleClass.Sedan);
            SetIndex(car.RadioStation, false);
        }

        public void LeaveCar(Car car)
        {
            // the radio stays in the car and goes muffled; HostCar is kept
            if (HostCar == car) { /* still that car's radio */ }
        }

        void ShowPopup(bool audible)
        {
            Station s = Current;
            if (s == null) { PopupText = ""; return; }
            string line = s.name;
            if (!string.IsNullOrEmpty(s.frequency)) line += "  " + s.frequency;
            if (s.kind == Kind.Off) line = "Radio Off";
            else if (NowPlaying != null && !string.IsNullOrEmpty(NowPlaying.title))
                line += "\n" + NowPlaying.title + (string.IsNullOrEmpty(NowPlaying.artist) ? "" : "  —  " + NowPlaying.artist);
            else if (!string.IsNullOrEmpty(s.genre)) line += "\n" + s.genre;
            PopupText = line;
            PopupUntil = Time.unscaledTime + 3.2f;
            if (audible && s.kind != Kind.Off)
                Sfx.Play("UI/Click", 0.25f, 0.9f);
        }

        void SyncToTimeline()
        {
            Station s = Current;
            NowPlaying = null;
            if (s == null || s.kind == Kind.Off || s.loopLength <= 0.05f)
            {
                Source.Stop();
                Source.clip = null;
                return;
            }
            if (!FindSegment(s, Timeline(s), out Segment seg, out float offset))
            {
                Source.Stop();
                return;
            }
            PlaySegment(seg, offset);
        }

        void PlaySegment(Segment seg, float offset)
        {
            Track t = seg.track;
            if (t == null || t.clip == null)
            {
                Source.Stop();
                return;
            }
            m_playing = seg;
            NowPlaying = t;
            SegmentTime = offset;
            Source.clip = t.clip;
            Source.time = Mathf.Clamp(offset, 0f, Mathf.Max(0f, t.clip.length - 0.05f));
            Source.Play();
        }

        void Update()
        {
            Game game = Game.Instance;
            PlayerController player = game != null ? game.Player : null;
            Car car = player != null ? player.CurrentCar : null;
            bool inCar = car != null;
            bool paused = game != null && game.Paused;

            if (!paused)
                HandleInput(inCar);

            if (inCar && car != HostCar)
                EnterCar(car);

            UpdateMuffle(player, inCar);

            Station s = Current;
            if (s == null || s.kind == Kind.Off || s.loopLength <= 0.05f)
                return;

            // stay locked to the live timeline: if the clip ran out, or drifted, re-seek
            if (FindSegment(s, Timeline(s), out Segment seg, out float offset))
            {
                bool same = m_playing.track == seg.track && Mathf.Abs(m_playing.start - seg.start) < 0.01f;
                if (!same || !Source.isPlaying)
                    PlaySegment(seg, offset);
                else
                    SegmentTime = offset;
            }
        }

        void HandleInput(bool inCar)
        {
            GameInput.Frame f = GameInput.Current;
            if (f.radioWheelHeld)
            {
                if (!WheelOpen)
                {
                    WheelOpen = true;
                    m_wheelHeld = 0f;
                    m_wheelIndex = Index;
                }
                m_wheelHeld += Time.unscaledDeltaTime;
                if (f.radioNextDown) m_wheelIndex = Wrap(m_wheelIndex + 1);
                if (f.radioPrevDown) m_wheelIndex = Wrap(m_wheelIndex - 1);
            }
            else
            {
                if (WheelOpen)
                {
                    WheelOpen = false;
                    if (m_wheelHeld > 0.15f) SetIndex(m_wheelIndex, true);
                    m_wheelHeld = 0f;
                }
                if (inCar || HostCar != null)
                {
                    if (f.radioNextDown) Next();
                    if (f.radioPrevDown) Prev();
                }
            }
        }

        int Wrap(int i)
        {
            int n = Stations.Count;
            if (n <= 0) return 0;
            return ((i % n) + n) % n;
        }

        void UpdateMuffle(PlayerController player, bool inCar)
        {
            if (Current == null || Current.kind == Kind.Off)
            {
                Source.mute = false;
                Source.volume = 0f;
                return;
            }
            Source.volume = 1f;
            if (inCar && player.CurrentCar == HostCar)
            {
                Source.spatialBlend = 0f;
                Source.mute = false;
                LowPass.cutoffFrequency = 22000f;
                Source.minDistance = 2f;
                Source.maxDistance = 40f;
                return;
            }
            // still coming from the car you left, muffled and in the world
            Source.spatialBlend = 1f;
            Source.rolloffMode = AudioRolloffMode.Linear;
            Source.minDistance = 3f;
            Source.maxDistance = 28f;
            LowPass.cutoffFrequency = 1100f;
            if (HostCar != null)
                transform.position = HostCar.transform.position + Vector3.up * 1.1f;
        }

        // ---------- User Track Player ----------

        public static readonly string[] UserExtensions = { ".m4a", ".mp3", ".ogg", ".wav", ".aac", ".flac" };

        public void EnsureUserFolder()
        {
            try
            {
                string folder = UserTracksFolder;
                if (string.IsNullOrEmpty(folder)) return;
                if (!Directory.Exists(folder))
                    Directory.CreateDirectory(folder);
                string readme = Path.Combine(folder, "README.txt");
                if (!File.Exists(readme))
                {
                    File.WriteAllText(readme,
                        "Palm City — User Track Player\n\n" +
                        "Drop songs you own in this folder (m4a, mp3, ogg, wav or aac).\n" +
                        "Purchased iTunes tracks are DRM-free AAC .m4a and will play.\n" +
                        "Apple Music subscription streams are DRM-protected and will not.\n" +
                        "Nothing in this folder is copied into the game's repository.\n" +
                        "If an .m4a fails to load on macOS, convert it to .mp3, .ogg or .wav.\n");
                }
            }
            catch (System.Exception e)
            {
                LastLoadError = e.Message;
            }
        }

        public IEnumerator EnsureUserTracks()
        {
            if (m_userLoaded && UserTrackCount > 0) yield break;
            EnsureUserFolder();
            yield return ScanUserTracks(UserTracksFolder);
        }

        /// <summary>Reads audio files from a folder into the User Track Player. Used by the game and by the smoke test (which points at a temp folder).</summary>
        public IEnumerator ScanUserTracks(string folder)
        {
            Station user = StationById("user");
            if (user == null) yield break;
            foreach (AudioClip c in m_userOwned)
                if (c != null) Destroy(c);
            m_userOwned.Clear();
            user.songs.Clear();
            user.voice.Clear();
            user.loop.Clear();
            user.loopLength = 0f;
            UserTrackCount = 0;
            LastLoadError = "";
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                LastLoadError = "folder not found: " + folder;
                yield break;
            }
            var files = new List<string>();
            foreach (string ext in UserExtensions)
            {
                string[] found = Directory.GetFiles(folder, "*" + ext);
                for (int i = 0; i < found.Length; i++)
                    files.Add(found[i]);
            }
            files.Sort();
            if (UserShuffle && files.Count > 1)
            {
                var rng = new System.Random(7);
                for (int i = files.Count - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    string tmp = files[i];
                    files[i] = files[j];
                    files[j] = tmp;
                }
            }
            for (int i = 0; i < files.Count; i++)
            {
                string path = files[i];
                yield return LoadUserFile(path, user);
            }
            BuildLoop(user);
            m_userLoaded = true;
            UserTrackCount = user.songs.Count;
            if (Current == user)
                SyncToTimeline();
        }

        IEnumerator LoadUserFile(string path, Station user)
        {
            AudioType type = TypeFor(path, out string hint);
            string url = "file://" + path.Replace("\\", "/");
            // spaces and apostrophes in purchased filenames
            url = new System.Uri(path).AbsoluteUri;
            using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(url, type))
            {
                ((DownloadHandlerAudioClip)req.downloadHandler).streamAudio = false;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    // macOS AAC / .m4a sometimes wants the other enum
                    if (type == AudioType.AUDIOQUEUE)
                    {
                        yield return LoadUserFileAs(path, user, AudioType.ACC);
                        yield break;
                    }
                    LastLoadError = Path.GetFileName(path) + ": " + req.error + hint;
                    yield break;
                }
                AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip == null || clip.length < 0.2f)
                {
                    LastLoadError = Path.GetFileName(path) + ": could not decode" + hint;
                    yield break;
                }
                clip.name = Path.GetFileNameWithoutExtension(path);
                m_userOwned.Add(clip);
                user.songs.Add(new Track
                {
                    title = clip.name, artist = "Your music", license = "user-owned, not redistributed",
                    path = path, clip = clip, duration = clip.length, kind = Kind.User
                });
            }
        }

        IEnumerator LoadUserFileAs(string path, Station user, AudioType type)
        {
            string url = new System.Uri(path).AbsoluteUri;
            using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(url, type))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    LastLoadError = Path.GetFileName(path) + ": " + req.error +
                        " (DRM-protected Apple Music tracks will not play; convert purchased files to wav, ogg or mp3 if this persists)";
                    yield break;
                }
                AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip == null || clip.length < 0.2f)
                {
                    LastLoadError = Path.GetFileName(path) + ": could not decode AAC. Convert it to wav, ogg or mp3.";
                    yield break;
                }
                clip.name = Path.GetFileNameWithoutExtension(path);
                m_userOwned.Add(clip);
                user.songs.Add(new Track
                {
                    title = clip.name, artist = "Your music", license = "user-owned, not redistributed",
                    path = path, clip = clip, duration = clip.length, kind = Kind.User
                });
            }
        }

        static AudioType TypeFor(string path, out string hint)
        {
            hint = "";
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".mp3") return AudioType.MPEG;
            if (ext == ".ogg") return AudioType.OGGVORBIS;
            if (ext == ".wav") return AudioType.WAV;
            if (ext == ".aif" || ext == ".aiff") return AudioType.AIFF;
            if (ext == ".m4a" || ext == ".aac" || ext == ".caf")
            {
                hint = " (trying macOS AudioQueue for AAC/m4a)";
                return AudioType.AUDIOQUEUE;
            }
            return AudioType.UNKNOWN;
        }

        public Station StationById(string id)
        {
            for (int i = 0; i < Stations.Count; i++)
                if (Stations[i].id == id) return Stations[i];
            return null;
        }

        public int MusicStationCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Stations.Count; i++)
                    if (Stations[i].kind == Kind.Music) n++;
                return n;
            }
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            float w = Screen.width, h = Screen.height;
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter,
                wordWrap = true
            };
            var small = new GUIStyle(style) { fontSize = 18, fontStyle = FontStyle.Normal };

            if (Time.unscaledTime < PopupUntil && !string.IsNullOrEmpty(PopupText) && !WheelOpen)
            {
                Shadow(new Rect(w * 0.2f, 80, w * 0.6f, 80), PopupText, style, Color.white);
            }

            if (!WheelOpen) return;
            Shadow(new Rect(0, 70, w, 36), "Radio", style, Color.white);
            Track playing = NowPlaying;
            string track = playing != null
                ? (string.IsNullOrEmpty(playing.artist) ? playing.title : playing.title + "  —  " + playing.artist)
                : (Current != null && Current.kind == Kind.Off ? "Radio off" : "");
            if (!string.IsNullOrEmpty(track))
                Shadow(new Rect(w * 0.1f, 106, w * 0.8f, 28), track, small, new Color(0.85f, 0.9f, 1f));
            float y = string.IsNullOrEmpty(track) ? 120f : 140f;
            for (int i = 0; i < Stations.Count; i++)
            {
                bool sel = i == m_wheelIndex;
                string label = Stations[i].name;
                if (!string.IsNullOrEmpty(Stations[i].frequency)) label += "  " + Stations[i].frequency;
                Shadow(new Rect(0, y, w, 28), (sel ? ">  " : "   ") + label, small, sel ? new Color(1f, 0.85f, 0.2f) : Color.white);
                y += 26f;
            }
        }

        static void Shadow(Rect r, string text, GUIStyle style, Color color)
        {
            var old = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }
    }
}
