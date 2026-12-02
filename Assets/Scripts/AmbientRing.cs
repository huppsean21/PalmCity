using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Where ambient people may appear. San Andreas keeps its pedestrians round the player: new ones start 25-60 m
    /// away on the pavements, paths and lawns, only where the camera cannot see them (outside its view, or behind
    /// cover), and are recycled once they are past about 85 m or have been unseen a while. Nobody ever pops up in
    /// view; if there is no hidden spot this frame, nobody spawns this frame.
    /// The street crowd (Pedestrians) and the park strollers (ParkLife) both ask here.
    /// </summary>
    public static class AmbientRing
    {
        /// <summary>The camera's view is widened by this much (of its width/height) before a spot counts as out of view.</summary>
        public const float ViewMargin = 0.18f;
        /// <summary>Tests: nobody may pop in inside the view within this distance.</summary>
        public const float PopInRange = 40f;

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
        /// Whether somebody may appear at this spot for the player at <paramref name="centre"/>: inside the ring and
        /// hidden. Further out (<paramref name="far"/>) the ring widens to 85 m, still hidden. Out of the camera's
        /// view the ring starts at 15 m.
        /// </summary>
        public static bool CanSpawn(Vector3 at, Vector3 centre, bool far)
        {
            Vector3 d = at - centre; d.y = 0f;
            float dist = d.magnitude;
            float max = far ? Density.PeopleSpawnFar : Density.PeopleSpawnMax;
            if (dist > max) return false;
            if (dist < Density.PeopleSpawnMinBehind) return false;
            // online, another player's ring is out of this camera's sight, so there is nothing to hide from here
            if (!IsLocal(centre)) return true;
            if (!CameraCurrent(centre)) return false;
            bool inside = InsideView(at);
            if (inside && dist < Density.PeopleSpawnMin) return false;
            return Hidden(at);
        }
    }
}
