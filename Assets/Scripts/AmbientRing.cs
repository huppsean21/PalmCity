using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Where ambient people may appear. San Andreas keeps its pedestrians round the player: at game start, on a
    /// respawn, and after a long teleport or fade, the area is fully populated during the load or fade — including
    /// in view — because nobody sees them appear. Once the first visible frame has been shown, new ones start only
    /// 25-60 m away on the pavements, paths and lawns, only where the camera cannot see them (outside its view, or
    /// behind cover), and are recycled once they are past about 85 m or have been unseen a while. Nobody ever pops
    /// up in view after that; if there is no hidden spot this frame, nobody spawns this frame.
    /// The street crowd (Pedestrians) and the park strollers (ParkLife) both ask here.
    /// </summary>
    public static class AmbientRing
    {
        /// <summary>The camera's view is widened by this much (of its width/height) before a spot counts as out of view.</summary>
        public const float ViewMargin = 0.18f;
        /// <summary>Tests: nobody may pop in inside the view within this distance after the first visible frame.</summary>
        public const float PopInRange = 40f;
        /// <summary>During a concealed fill, people may stand this close (m). Closer would be inside the player.</summary>
        public const float FillMin = 6f;
        /// <summary>A teleport or respawn this far (m) is a new area: fill it before the first visible frame.</summary>
        public const float Relocate = 20f;

        /// <summary>
        /// True while the world is not on screen: loading, a fade to black, or the moment of a long teleport /
        /// respawn before the first visible frame. The ring may fill in view then. Once this is false, only hidden
        /// placements are allowed.
        /// </summary>
        public static bool Concealed { get; private set; }

        /// <summary>Hold the screen as hidden (a fade, a load). Pair with <see cref="Reveal"/>.</summary>
        public static void Conceal() { Concealed = true; }
        /// <summary>The world is on screen again: the hidden-only ring takes over.</summary>
        public static void Reveal() { Concealed = false; }

        /// <summary>
        /// Fill the player's ring now. Call for game start, a respawn, a long teleport, or during a fade: people
        /// may stand in view, because the screen is still black or has not been shown yet. The hidden-only ring
        /// takes over as soon as this returns (unless a fade is already holding Conceal).
        /// </summary>
        public static void PopulateAround(Vector3 centre)
        {
            if (!Density.HostSpawns) return;
            bool held = Concealed;
            Concealed = true;
            try
            {
                if (Pedestrians.Instance != null) Pedestrians.Instance.FillAround(centre);
                if (ParkLife.Instance != null) ParkLife.Instance.FillAround();
            }
            finally
            {
                if (!held) Concealed = false;
            }
        }

        /// <summary>True when this ring centre is the local player (whose camera we hide from).</summary>
        static bool IsLocal(Vector3 centre)
        {
            Game g = Game.Instance;
            if (g == null || g.Player == null) return true;
            Vector3 d = g.Player.transform.position - centre; d.y = 0f;
            return d.sqrMagnitude < 3f * 3f;
        }

        /// <summary>True when the camera is where the player is (not mid-teleport), so a hidden-spot test is meaningful.</summary>
        public static bool CameraCurrent(Vector3 centre)
        {
            Camera cam = Camera.main;
            if (cam == null) return true;
            Vector3 d = cam.transform.position - centre; d.y = 0f;
            return d.sqrMagnitude < 25f * 25f;
        }

        /// <summary>True when this spot is inside the camera's (widened) view.</summary>
        public static bool InsideView(Vector3 at)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 v = cam.WorldToViewportPoint(at + Vector3.up * 1.2f);
            return v.z > 0f && v.x > -ViewMargin && v.x < 1f + ViewMargin && v.y > -ViewMargin && v.y < 1f + ViewMargin;
        }

        /// <summary>True when the camera cannot see this spot: outside its view, or something solid in the way.</summary>
        public static bool Hidden(Vector3 at)
        {
            Camera cam = Camera.main;
            if (cam == null) return true;
            if (!InsideView(at)) return true;
            Vector3 chest = at + Vector3.up * 1.2f;
            Vector3 eye = cam.transform.position;
            Vector3 to = chest - eye;
            float len = to.magnitude;
            if (len < 1f) return false;
            // stop short of the chest so the person's own capsule does not count as cover
            return Physics.Linecast(eye, eye + to * ((len - 0.6f) / len), ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// Whether somebody may appear at this spot for the player at <paramref name="centre"/>. While
        /// <see cref="Concealed"/>, any clear spot from 6 m out to the ring is fine, including in view. Otherwise
        /// they must be hidden, 25-60 m away (15 m when out of the camera's view; 85 m after many failed tries).
        /// </summary>
        public static bool CanSpawn(Vector3 at, Vector3 centre, bool far)
        {
            Vector3 d = at - centre; d.y = 0f;
            float dist = d.magnitude;
            float max = far || Concealed ? Density.PeopleSpawnFar : Density.PeopleSpawnMax;
            float min = Concealed ? FillMin : Density.PeopleSpawnMinBehind;
            if (dist > max || dist < min) return false;
            // a concealed fill may place people in view: the screen is black or has not been shown yet
            if (Concealed) return true;
            // online, another player's ring is out of this camera's sight, so there is nothing to hide from here
            if (!IsLocal(centre)) return true;
            if (!CameraCurrent(centre)) return false;
            bool inside = InsideView(at);
            if (inside && dist < Density.PeopleSpawnMin) return false;
            return Hidden(at);
        }
    }
}
