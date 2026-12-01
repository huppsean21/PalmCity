using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace PalmCity
{
    /// <summary>
    /// Sound: every audio event resolves to real recordings, the mixer has its five groups and routes each
    /// kind of sound to the right one, voices duck the street bed, engines climb in pitch with road speed for
    /// every class, thunder follows lightning by the speed of sound, doors open/close/slam, footsteps follow
    /// the ground, the ambience follows the district and the hour, and the fade-to-black scene stays
    /// suggestive (its own banks only, never a pain sound).
    /// </summary>
    public partial class SmokeTest
    {
        IEnumerator SoundChecks(Game game, PlayerController player)
        {
            // ---- every event resolves to real clips ----
            var missing = new List<string>();
            int clips = 0;
            foreach (string id in Sfx.Events)
            {
                AudioClip[] bank = Sfx.Clips(id);
                bool ok = bank != null && bank.Length > 0;
                if (ok)
                    foreach (AudioClip c in bank)
                        if (c == null || c.samples < 512 || c.length < 0.02f) ok = false; else clips++;
                if (!ok) missing.Add(id);
            }
            foreach (string set in Sfx.EngineSets)
                foreach (string layer in Sfx.EngineLayers)
                {
                    string id = "Vehicles/Engine/" + set + "/" + layer;
                    AudioClip[] bank = Sfx.Clips(id);
                    if (bank == null || bank.Length == 0 || bank[0] == null || bank[0].samples < 4096) missing.Add(id);
                    else clips += bank.Length;
                }
            Check("every sound event has real recordings", Sfx.Events.Length >= 90 && missing.Count == 0,
                $"events={Sfx.Events.Length} clips={clips} missing={string.Join(",", missing)}");
            Check("no event plays a missing clip", Sfx.Play("UI/Click", 0.01f) != null && Sfx.PlayAt("Weapons/Pistol", Vector3.zero, 0.01f) != null
                && Sfx.Pick("Nope/NotAnEvent") == null);

            // ---- mixer: groups, exposed volumes, routing ----
            AudioMixer mixer = Sfx.Mixer;
            var groupNames = new List<string>();
            bool groupsOk = mixer != null;
            foreach (Sfx.Group g in System.Enum.GetValues(typeof(Sfx.Group)))
            {
                AudioMixerGroup mg = Sfx.MixerGroup(g);
                if (mg == null) { groupsOk = false; groupNames.Add(g + "=null"); continue; }
                groupNames.Add(mg.name);
                if (mg.name != (g == Sfx.Group.Sfx ? "SFX" : g.ToString())) groupsOk = false;
            }
            bool paramsOk = mixer != null;
            foreach (string p in new[] { "SFXVol", "AmbienceVol", "VehiclesVol", "VoiceVol", "MusicVol" })
                if (mixer == null || !mixer.GetFloat(p, out _)) paramsOk = false;
            Check("audio mixer has SFX, Ambience, Vehicles, Voice and Music groups", groupsOk && paramsOk, string.Join(",", groupNames));

            var route = new List<string>();
            bool routed = true;
            void Expect(string what, AudioSource src, Sfx.Group g)
            {
                AudioMixerGroup got = src != null ? src.outputAudioMixerGroup : null;
                route.Add(what + "->" + (got != null ? got.name : "none"));
                if (got == null || got != Sfx.MixerGroup(g)) routed = false;
            }
            Sfx.Play("UI/Confirm", 0.01f); Expect("ui", Sfx.LastSource, Sfx.Group.Sfx);
            Sfx.PlayAt("Weapons/Shotgun", player.transform.position + Vector3.right * 30f, 0.01f); Expect("gun", Sfx.LastSource, Sfx.Group.Sfx);
            Sfx.PlayAt("Voice/Chatter", player.transform.position + Vector3.right * 30f, 0.01f); Expect("voice", Sfx.LastSource, Sfx.Group.Voice);
            Sfx.PlayAt("Police/Dispatch", player.transform.position, 0.01f); Expect("dispatch", Sfx.LastSource, Sfx.Group.Voice);
            Sfx.PlayAt("Vehicles/HornCar", player.transform.position + Vector3.right * 30f, 0.01f); Expect("horn", Sfx.LastSource, Sfx.Group.Vehicles);
            Ambience amb = Ambience.Instance;
            Expect("street bed", amb != null ? amb.Source("Ambience/Downtown") : null, Sfx.Group.Ambience);
            Expect("rain", amb != null ? amb.Source("Weather/Rain") : null, Sfx.Group.Ambience);
            var engineHost = new GameObject("Smoke Engine");
            engineHost.transform.position = player.transform.position + Vector3.right * 400f;
            EngineSound eng = engineHost.AddComponent<EngineSound>();
            eng.Setup("Sedan", 32f, 1f);
            Expect("engine", eng.Layer(0), Sfx.Group.Vehicles);
            Check("mixer routes each kind of sound to its group", routed, string.Join(" ", route));
            Check("sounds are 3D in the world and flat in menus", Sfx.PlayAt("Weapons/Ricochet", player.transform.position + Vector3.right * 30f, 0.01f) != null
                && Sfx.LastSource.spatialBlend == 1f && Sfx.Play("UI/Back", 0.01f) != null && Sfx.LastSource.spatialBlend == 0f
                && eng.Layer(0).spatialBlend == 1f);

            // ---- ducking: a voice pulls the street bed and music down, then lets them back ----
            yield return new WaitForSeconds(1.5f);
            float before = Sfx.MixerVolumeDb("AmbienceVol");
            Sfx.Duck(0.3f, 1.2f);
            yield return new WaitForSeconds(0.5f);
            float ducked = Sfx.MixerVolumeDb("AmbienceVol"), musicDucked = Sfx.MixerVolumeDb("MusicVol");
            yield return new WaitForSeconds(2.5f);
            float after = Sfx.MixerVolumeDb("AmbienceVol");
            Check("voices duck the ambience and music, then release", ducked < -8f && musicDucked < -8f && after > ducked + 3f,
                $"before={before:F1}dB ducked={ducked:F1}dB music={musicDucked:F1}dB after={after:F1}dB");

            // ---- engines: pitch and revs climb with road speed for every class, with gear changes ----
            var engineDetail = new List<string>();
            bool climbs = true;
            eng.StartEngine(false);
            foreach (string set in Sfx.EngineSets)
            {
                eng.Setup(set, 30f, 1f);
                eng.StartEngine(false);
                for (int i = 0; i < 30; i++) eng.Simulate(0f, 0f, 0.05f);
                float idlePitch = eng.LoudestLayerPitch, idleRpm = eng.Rpm, idleNote = eng.NotePitch;
                int shifts = eng.Shifts;
                // hold a steady speed at each step up the range: in each gear the revs must rise with speed and track the road
                float lastRpm = 0f, midNote = 0f, worstTrack = 0f;
                int lastGear = eng.Gear, dips = 0;
                for (float v = 2f; v <= 28f; v += 2f)
                {
                    for (int i = 0; i < 40; i++) eng.Simulate(v, 0.6f, 0.05f);
                    // (below 3 m/s the engine free-revs at a standstill, so the climb is judged from 4 m/s up)
                    if (v >= 6f && eng.Gear == lastGear && eng.Rpm < lastRpm - 1f) dips++;
                    if (v >= 4f) worstTrack = Mathf.Max(worstTrack, Mathf.Abs(eng.Rpm - Mathf.Min(eng.RoadRpm(v, eng.Gear) + 150f, eng.redline * 1.02f)));
                    if (v == 12f) midNote = eng.NotePitch;
                    lastRpm = eng.Rpm; lastGear = eng.Gear;
                }
                float topRpm = eng.Rpm;
                int gears = eng.Shifts - shifts;
                bool ok = Mathf.Abs(idleRpm - EngineSound.IdleRpm) < 120f && midNote > idleNote * 1.3f && topRpm > idleRpm * 2.2f && worstTrack < 60f
                    && dips == 0 && (set == "Scooter" ? gears == 0 : gears >= 2) && eng.LoudestLayerPitch >= 0.4f && eng.LoudestLayerPitch <= 2.6f;
                if (!ok) climbs = false;
                engineDetail.Add($"{set}:idle={idleRpm:F0}rpm/{idlePitch:F2} 12m/s={midNote:F2} top={topRpm:F0}rpm shifts={gears} dips={dips} track={worstTrack:F0}");
            }
            Check("engine pitch rises with speed in every vehicle class", climbs, string.Join(" ", engineDetail));
            eng.StopEngine(false);
            Destroy(engineHost);

            // ---- thunder follows lightning at the speed of sound ----
            float timeScale = Time.timeScale;
            Time.timeScale = 1f;
            Vector3 ear = Sfx.Ear;
            int thunders = WeatherAudio.ThundersPlayed;
            float nearDelay = WeatherAudio.Lightning(ear + new Vector3(300f, 120f, 0f));
            bool silentAtFlash = WeatherAudio.ThundersPlayed == thunders;
            float waited = 0f;
            while (WeatherAudio.ThundersPlayed == thunders && waited < 4f) { waited += Time.deltaTime; yield return null; }
            float nearGap = WeatherAudio.LastThunderTime - WeatherAudio.LastFlashTime;
            string nearEvent = WeatherAudio.LastThunderEvent;
            float expectNear = Vector3.Distance(ear, ear + new Vector3(300f, 120f, 0f)) / WeatherAudio.SpeedOfSound;

            thunders = WeatherAudio.ThundersPlayed;
            Vector3 far = ear + new Vector3(-1500f, 300f, 900f);
            float farDelay = WeatherAudio.Lightning(far);
            waited = 0f;
            while (WeatherAudio.ThundersPlayed == thunders && waited < 9f) { waited += Time.deltaTime; yield return null; }
            float farGap = WeatherAudio.LastThunderTime - WeatherAudio.LastFlashTime;
            Time.timeScale = timeScale;
            Check("thunder follows lightning by the speed of sound", silentAtFlash && Mathf.Abs(nearDelay - expectNear) < 0.02f
                && nearGap >= nearDelay - 0.02f && nearGap < nearDelay + 0.2f && nearEvent == "Weather/ThunderNear"
                && farGap >= farDelay - 0.02f && farGap < farDelay + 0.2f && farDelay > 4.5f && WeatherAudio.LastThunderEvent == "Weather/ThunderFar",
                $"near: delay={nearDelay:F2}s heard after {nearGap:F2}s ({nearEvent}); far: delay={farDelay:F2}s heard after {farGap:F2}s ({WeatherAudio.LastThunderEvent})");

            // ---- rain and ambience by district and hour ----
            if (amb != null)
            {
                float half = CityBuilder.CitySize * 0.5f;
                amb.probe = new Vector3(0f, 0f, 0f); amb.hourOverride = 13f;
                yield return null;
                float dtDay = amb.Level("Ambience/Downtown"), dtNightAtDay = amb.Level("Ambience/DowntownNight"), dtZone = 0f;
                string zoneDown = amb.Zone;
                amb.hourOverride = 1f;
                yield return null;
                float dtNight = amb.Level("Ambience/DowntownNight"), dtDayAtNight = amb.Level("Ambience/Downtown");
                amb.probe = new Vector3(half + CityBuilder.BeachWidth * 0.6f, 0f, 0f); amb.hourOverride = 13f;
                yield return null;
                float beach = amb.Level("Ambience/Beach"), beachDowntown = amb.Level("Ambience/Downtown");
                string zoneBeach = amb.Zone;
                amb.probe = new Vector3(half * 0.8f, 0f, half * 0.2f); amb.hourOverride = 1f;
                yield return null;
                float crickets = amb.Level("Ambience/Crickets");
                string zoneSub = amb.Zone;
                WeatherAudio.RainAmount = 1f;
                yield return null;
                float rain = amb.Level("Weather/Rain"), cricketsInRain = amb.Level("Ambience/Crickets");
                WeatherAudio.RainAmount = 0f;
                amb.probe = null; amb.hourOverride = null;
                Check("ambience follows the district and the hour", zoneDown == "Downtown" && dtDay > 0.3f && dtNightAtDay < 0.05f && dtNight > 0.3f
                    && dtDayAtNight < 0.05f && zoneBeach == "Beach" && beach > 0.4f && beachDowntown < 0.05f && zoneSub == "Suburb" && crickets > 0.15f,
                    $"downtown day={dtDay:F2} night={dtNight:F2}; beach={beach:F2}; suburb crickets={crickets:F2}");
                Check("rain sound comes with rain", rain > 0.5f && cricketsInRain < 0.01f, $"rain={rain:F2}");
            }
            else
                Check("ambience follows the district and the hour", false, "no ambience");

            // ---- footsteps follow the ground ----
            int mid = CityBuilder.Blocks / 2;
            GameObject park = GameObject.Find($"Block {mid},{mid}");
            int grass = 0;
            var parkSteps = new List<string>();
            if (park != null)
                foreach (Vector3 o in new[] { new Vector3(12f, 0f, 14f), new Vector3(-14f, 0f, 12f), new Vector3(16f, 0f, -18f), new Vector3(-20f, 0f, -10f), new Vector3(8f, 0f, -22f) })
                {
                    string ev = Sfx.StepEvent(park.transform.position + o + Vector3.up * CityBuilder.CurbHeight);
                    parkSteps.Add(ev.Replace("Footsteps/", ""));
                    if (ev == "Footsteps/Grass") grass++;
                }
            float halfCity = CityBuilder.CitySize * 0.5f;
            string sand = Sfx.StepEvent(new Vector3(halfCity + CityBuilder.BeachWidth * 0.5f, -0.05f, 3f));
            string road = Sfx.StepEvent(new Vector3(-20f, 0.02f, CityBuilder.RoadCentre(mid) + 2.5f));
            string sea = Sfx.StepEvent(new Vector3(halfCity + CityBuilder.BeachWidth + 40f, -0.8f, 0f));
            Check("footsteps follow the ground (grass, sand, road, water)", grass >= 3 && sand == "Footsteps/Sand" && road == "Footsteps/Concrete" && sea == "Footsteps/Water",
                $"park={string.Join("/", parkSteps)} beach={sand} road={road} sea={sea} heard={Sfx.LastStep}");

            // ---- doors: open, close, slam ----
            Car doorCar = Car.Spawn(CarType.Sedan, new Vector3(60f, 0.1f, CityBuilder.RoadCentre(mid) - 2.5f), Quaternion.Euler(0f, 90f, 0f), 0);
            yield return new WaitForSeconds(0.6f);
            if (doorCar.HasDoor)
            {
                doorCar.SetDoor(true);
                string opened = doorCar.LastDoorSound;
                yield return new WaitForSeconds(1.2f);
                doorCar.SetDoor(false);
                yield return new WaitForSeconds(1.5f);
                string closed = doorCar.LastDoorSound;
                doorCar.SetDoor(true);
                yield return new WaitForSeconds(1.2f);
                doorCar.SlamDoor(Car.DriverSide);
                yield return new WaitForSeconds(1.2f);
                string slammed = doorCar.LastDoorSound;
                Check("car doors sound as they open, close and slam", opened == "Vehicles/DoorOpen" && closed == "Vehicles/DoorClose" && slammed == "Vehicles/DoorSlam"
                    && Sfx.Heard.Contains("Vehicles/DoorSlam"), $"open={opened} close={closed} slam={slammed}");
            }
            else
                Check("car doors sound as they open, close and slam", false, "sedan has no door");
            Destroy(doorCar.gameObject);

            // ---- what the earlier play-through made heard: carjacks, police, fights, crashes ----
            string[] expect = { "Vehicles/EngineStart", "Vehicles/DoorOpen", "Voice/Jacker", "Vehicles/Struggle", "Police/Dispatch", "Melee/Whoosh", "Melee/Hit", "UI/Cheat" };
            var notHeard = new List<string>();
            foreach (string id in expect) if (!Sfx.Heard.Contains(id)) notHeard.Add(id);
            bool anyStep = false;
            foreach (string id in Sfx.Heard) if (id.StartsWith("Footsteps/") && id != "Footsteps/Land") anyStep = true;
            if (!anyStep) notHeard.Add("Footsteps/*");
            Check("the play-through made its sounds (steps, engine, doors, carjack, police radio, fists, cheats)", notHeard.Count == 0,
                $"heard {Sfx.Heard.Count} events; missing={string.Join(",", notHeard)}");
            Check("police sirens wail in a chase, and the radio calls it in", PoliceCar.SirensStarted > 0 && Wanted.Instance != null && Wanted.Instance.ScannerLines > 0,
                $"sirens={PoliceCar.SirensStarted} radio={(Wanted.Instance != null ? Wanted.Instance.ScannerLines : -1)}");

            // ---- traffic hums as it passes ----
            Traffic roads = game.Roads;
            TrafficCar passing = roads != null && roads.Cars.Count > 0 ? roads.Cars[0] : null;
            if (passing != null)
            {
                player.Teleport(passing.transform.position + passing.transform.right * 9f, Quaternion.identity);
                yield return new WaitForSeconds(1f);
            }
            int hum = TrafficCar.EnginesRunning;
            bool passingHums = passing != null && passing.EngineAudio != null && passing.EngineAudio.Running;
            float nearestTraffic = passing != null ? Vector3.Distance(Sfx.Ear, passing.transform.position) : -1f;
            Check("nearby traffic has engine sound", passingHums && hum > 0 && hum <= 6, $"engines={hum} nearest={nearestTraffic:F0}m");
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(0.5f);

            // ---- fade-to-black scene: suggestive, never pain ----
            IntimateScene scene = IntimateScene.Play(player.transform.position + Vector3.forward * 3f, true, 12f, 4f);
            waited = 0f;
            while (scene != null && !scene.Finished && waited < 8f) { waited += Time.deltaTime; yield return null; }
            bool onlyIntimate = scene != null && scene.Played.Count > 0;
            int kisses = 0, creaks = 0, lines = 0;
            if (scene != null)
                foreach (string id in scene.Played)
                {
                    if (System.Array.IndexOf(IntimateScene.Allowed, id) < 0 || id.Contains("Pain") || id.Contains("Scream") || id.Contains("Grunt") || id.Contains("Hit"))
                        onlyIntimate = false;
                    if (id == "Intimate/Kiss") kisses++;
                    if (id == "Intimate/Creak") creaks++;
                    if (id == "Intimate/Line" || id == "Intimate/Giggle") lines++;
                }
            Check("fade-to-black scene: rocking, creaks, kisses and playful lines, no pain sounds",
                scene != null && scene.Finished && onlyIntimate && kisses >= 2 && creaks >= 3 && lines >= 3 && scene.Played.Contains("Intimate/Rock"),
                scene != null ? $"events={scene.Played.Count} kisses={kisses} creaks={creaks} lines={lines}" : "no scene");

            // ---- gym and swimming hooks ----
            int gymBefore = GymAudio.Played;
            GymAudio.Lift(player.transform.position);
            GymAudio.BagHit(player.transform.position);
            int strokes = SwimAudio.Strokes;
            SwimAudio.Stroke(player.transform.position);
            Check("gym and swimming sounds play", GymAudio.Played == gymBefore + 2 && SwimAudio.Strokes == strokes + 1 && Sfx.Heard.Contains("Gym/Weights")
                && Sfx.Heard.Contains("Gym/Bag") && Sfx.Heard.Contains("Water/Swim"));
        }
    }
}
