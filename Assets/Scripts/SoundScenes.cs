using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// The sound under a fade-to-black intimate scene, done the San Andreas way: the screen is black and you
    /// only hear it through the car body or the wall. The car rocks and creaks, there are muffled voices, kisses,
    /// giggles and playful lines. Suggestive, never explicit, and never a pain or hurt sound: only the
    /// Intimate/* banks are ever used here.
    /// </summary>
    public class IntimateScene : MonoBehaviour
    {
        /// <summary>The banks this scene may use. Anything else (pain, screams, grunts) is refused.</summary>
        public static readonly string[] Allowed =
            { "Intimate/Creak", "Intimate/Kiss", "Intimate/Giggle", "Intimate/Line", "Intimate/Murmur", "Intimate/Rock" };

        /// <summary>Every event this scene played, in order (for tests).</summary>
        public readonly List<string> Played = new List<string>();
        public bool Finished { get; private set; }
        public bool InCar { get; private set; }
        public float speed = 1f;

        AudioSource m_rock, m_murmur;

        /// <summary>Starts the scene's sound at a car (rocking suspension) or a bed (creaks). Destroys itself when done.</summary>
        public static IntimateScene Play(Vector3 at, bool inCar, float seconds = 12f, float speed = 1f)
        {
            var go = new GameObject("Intimate Scene Sound");
            go.transform.position = at;
            var scene = go.AddComponent<IntimateScene>();
            scene.InCar = inCar;
            scene.speed = speed;
            scene.StartCoroutine(scene.Run(seconds));
            return scene;
        }

        void Emit(string id, float volume, float pitch = 1f)
        {
            if (System.Array.IndexOf(Allowed, id) < 0)
            {
                Debug.LogError("IntimateScene refused " + id);
                return;
            }
            Played.Add(id);
            Sfx.PlayAt(id, transform.position + Random.insideUnitSphere * 0.4f + Vector3.up, volume, pitch);
        }

        IEnumerator Run(float seconds)
        {
            // the world goes quiet while the screen is black
            Sfx.Duck(0.35f, seconds / speed);
            m_murmur = Sfx.AddLoop(gameObject, "Intimate/Murmur", true, 0.35f);
            m_murmur.minDistance = 4f;
            m_murmur.Play();
            Played.Add("Intimate/Murmur");
            m_rock = Sfx.AddLoop(gameObject, InCar ? "Intimate/Rock" : "Intimate/Creak", true, 0f);
            m_rock.minDistance = 4f;
            Played.Add(InCar ? "Intimate/Rock" : "Intimate/Creak");

            Emit("Intimate/Line", 0.8f);
            yield return Wait(1.4f);
            Emit("Intimate/Giggle", 0.7f);
            yield return Wait(0.9f);
            Emit("Intimate/Kiss", 0.6f);
            yield return Wait(0.7f);
            Emit("Intimate/Kiss", 0.55f);
            yield return Wait(0.8f);

            // the rocking builds and settles, with a creak on each sway and the odd line or giggle
            m_rock.Play();
            float t = 0f, length = Mathf.Max(3f, seconds - 6f), nextCreak = 0f, nextVoice = 1.5f;
            while (t < length)
            {
                float swell = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / length));
                m_rock.volume = 0.25f + 0.45f * swell;
                m_rock.pitch = 0.9f + 0.15f * swell;
                if (t >= nextCreak)
                {
                    nextCreak = t + Mathf.Lerp(0.95f, 0.55f, swell);
                    Emit("Intimate/Creak", 0.35f + 0.35f * swell, InCar ? 0.8f : 1f);
                }
                if (t >= nextVoice)
                {
                    nextVoice = t + Random.Range(2.2f, 3.6f);
                    Emit(Random.value < 0.5f ? "Intimate/Giggle" : Random.value < 0.5f ? "Intimate/Kiss" : "Intimate/Line", 0.55f);
                }
                t += Time.deltaTime * speed;
                yield return null;
            }
            m_rock.Stop();
            yield return Wait(0.6f);
            Emit("Intimate/Giggle", 0.7f);
            yield return Wait(1.0f);
            Emit("Intimate/Line", 0.75f);
            yield return Wait(1.6f);
            m_murmur.Stop();
            Finished = true;
            Destroy(gameObject, 3f);
        }

        IEnumerator Wait(float s)
        {
            for (float t = 0f; t < s; t += Time.deltaTime * speed)
                yield return null;
        }
    }

    /// <summary>Gym sound hooks: plates, racks, treadmill belt, punch bag, effort grunts and the odd pep talk.</summary>
    public static class GymAudio
    {
        public static int Played { get; private set; }

        public static void Lift(Vector3 at)
        {
            Played++;
            Sfx.PlayAt("Gym/Weights", at, 0.6f);
            if (Random.value < 0.6f) Sfx.PlayAt("Gym/Effort", at + Vector3.up * 1.5f, 0.6f);
            if (Random.value < 0.12f) Sfx.PlayAt("Gym/Line", at + Vector3.up * 1.5f, 0.6f);
        }

        public static void Rack(Vector3 at) { Played++; Sfx.PlayAt("Gym/Rack", at, 0.6f); }
        public static void BagHit(Vector3 at) { Played++; Sfx.PlayAt("Gym/Bag", at, 0.8f); }

        /// <summary>A looping treadmill belt on the machine; set its volume from the belt speed.</summary>
        public static AudioSource Treadmill(GameObject machine)
        {
            Played++;
            AudioSource s = Sfx.AddLoop(machine, "Gym/Treadmill", true, 0f);
            s.minDistance = 3f;
            s.Play();
            return s;
        }
    }
}

namespace PalmCity
{
    /// <summary>Swimming sound hooks: diving in, strokes, and the muffled world under water.</summary>
    public static class SwimAudio
    {
        public static int Strokes { get; private set; }

        public static void Enter(Vector3 at, bool big) => Sfx.PlayAt(big ? "Water/SplashBig" : "Water/Splash", at, big ? 1f : 0.7f);

        public static void Stroke(Vector3 at)
        {
            Strokes++;
            Sfx.PlayAt("Water/Swim", at, 0.55f);
        }

        /// <summary>A looping under-water bed, 2D, on the listener while the camera is below the surface.</summary>
        public static AudioSource Underwater(GameObject host)
        {
            AudioSource s = Sfx.AddLoop(host, "Water/Underwater", false, 0.6f);
            s.Play();
            return s;
        }
    }
}
