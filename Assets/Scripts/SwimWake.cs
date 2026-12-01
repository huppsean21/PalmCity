using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// White water round a swimmer at the surface, as San Andreas shows it: the hands throw up spray as they break the
    /// surface on each stroke and a little foam trails off the shoulders while moving. Watches the body's own bones,
    /// so it works on the player and on beach swimmers alike.
    /// </summary>
    public class SwimWake : MonoBehaviour
    {
        public Animator anim;
        /// <summary>Particles thrown so far (tests).</summary>
        public int Emitted { get; private set; }
        /// <summary>Foam particles alive now (tests: none once under).</summary>
        public int Alive => m_ps != null ? m_ps.particleCount : 0;
        Swimmer m_swimmer;
        int m_surfaced;
        float m_dripUntil, m_drip;
        /// <summary>Splash rings thrown when the head came up (tests).</summary>
        public int Rings { get; private set; }

        ParticleSystem m_ps;
        Transform m_plane;
        Vector3 m_last, m_lastL, m_lastR;
        float m_speed, m_trail;
        static Material s_mat;

        void Start()
        {
            if (anim == null) anim = GetComponentInChildren<Animator>();
            m_swimmer = GetComponent<Swimmer>();
            var go = new GameObject("Wake");
            go.transform.SetParent(transform, false);
            m_ps = go.AddComponent<ParticleSystem>();
            m_ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = m_ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            main.maxParticles = 400;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.26f);
            main.startColor = new Color(0.95f, 0.98f, 1f, 0.8f);
            main.gravityModifier = 0.9f;
            main.startSpeed = 0f;
            var emission = m_ps.emission; emission.rateOverTime = 0f; emission.enabled = false;   // only hand-placed Emit()
            var shape = m_ps.shape; shape.enabled = false;
            var col = m_ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = m_ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
            // spray falls back and dies where it meets the water (left alone it sank metres under the surface and
            // hung round divers as white blobs): an infinite collision plane kept at the surface under this swimmer
            m_plane = new GameObject("Wake Surface").transform;
            m_plane.SetParent(go.transform, false);
            var coll = m_ps.collision; coll.enabled = true; coll.type = ParticleSystemCollisionType.Planes;
            coll.SetPlane(0, m_plane); coll.lifetimeLoss = 1f; coll.bounce = 0f; coll.dampen = 1f; coll.radiusScale = 0.1f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mat();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            m_ps.Play();
            m_last = transform.position;
        }

        static Material Mat()
        {
            if (s_mat != null) return s_mat;
            Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent");
            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { name = "Foam", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d * d) * 0.9f));
                }
            tex.Apply();
            s_mat = new Material(sh) { name = "Foam", mainTexture = tex };
            return s_mat;
        }

        void LateUpdate()
        {
            if (m_ps == null || anim == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 p = transform.position;
            Vector3 d = p - m_last; d.y = 0f; m_last = p;
            m_speed = Mathf.Lerp(m_speed, d.magnitude / dt, 1f - Mathf.Exp(-dt * 6f));
            float? s = Water.Surface(p);
            if (s.HasValue && m_plane != null) m_plane.SetPositionAndRotation(new Vector3(p.x, s.Value - 0.02f, p.z), Quaternion.identity);
            if (s.HasValue) Sink(s.Value);
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            // the head breaking the surface: a ring of white water round it, then water running off the head and
            // shoulders for a second
            if (m_swimmer != null && m_swimmer.Surfaced != m_surfaced && s.HasValue && head != null)
            {
                m_surfaced = m_swimmer.Surfaced;
                Rings++;
                for (int i = 0; i < 36; i++)
                {
                    float a = i * Mathf.PI * 2f / 36f;
                    Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Emit(new Vector3(head.position.x, s.Value + 0.03f, head.position.z) + o * 0.25f, o * Random.Range(1.0f, 1.8f) + Vector3.up * Random.Range(0.9f, 1.8f), 1.1f);
                }
                m_dripUntil = Time.time + 1.2f;
            }
            if (Time.time < m_dripUntil && head != null && s.HasValue && head.position.y > s.Value)
            {
                m_drip += dt * 40f;
                while (m_drip >= 1f)
                {
                    m_drip -= 1f;
                    Vector3 at = head.position + new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.15f, 0.05f), Random.Range(-0.12f, 0.12f));
                    Emit(at, new Vector3(0f, -0.3f, 0f), 0.35f);
                }
            }
            // only at the surface with the head out (not diving or under, where white water would hang in the murk)
            bool surfaceSwim = m_swimmer == null || m_swimmer.Current == Swimmer.Mode.Surface;
            if (!surfaceSwim || !s.HasValue || head == null || head.position.y < s.Value - 0.05f || head.position.y > s.Value + 0.7f)
            {
                if (m_ps.particleCount > 0 && (!surfaceSwim || (s.HasValue && head != null && head.position.y < s.Value - 0.3f))) m_ps.Clear();
                m_lastL = m_lastR = Vector3.zero;
                return;
            }
            float surface = s.Value;
            // the hands breaking the surface (coming up or going in) throw spray
            Hand(HumanBodyBones.LeftHand, ref m_lastL, surface, dt);
            Hand(HumanBodyBones.RightHand, ref m_lastR, surface, dt);
            // foam off the shoulders while moving
            if (m_speed > 0.4f)
            {
                m_trail += dt * Mathf.Lerp(8f, 30f, Mathf.InverseLerp(0.4f, 3.4f, m_speed));
                Vector3 back = -transform.forward;
                while (m_trail >= 1f)
                {
                    m_trail -= 1f;
                    Vector3 at = new Vector3(head.position.x, surface + 0.02f, head.position.z) + back * Random.Range(0.1f, 0.6f)
                        + transform.right * Random.Range(-0.3f, 0.3f);
                    Emit(at, new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.1f, 0.5f), Random.Range(-0.2f, 0.2f)), 0.6f);
                }
            }
        }

        ParticleSystem.Particle[] m_buf;
        /// <summary>Particles under the surface now (tests: spray must not sink and hang in the murk).</summary>
        public int Sunk { get; private set; }

        /// <summary>Spray that has fallen back into the water is gone: it never hangs under the surface.</summary>
        void Sink(float surface)
        {
            int n = m_ps.particleCount;
            if (n == 0) { Sunk = 0; return; }
            if (m_buf == null || m_buf.Length < m_ps.main.maxParticles) m_buf = new ParticleSystem.Particle[m_ps.main.maxParticles];
            n = m_ps.GetParticles(m_buf);
            int sunk = 0;
            for (int i = 0; i < n; i++)
                if (m_buf[i].position.y < surface - 0.02f && m_buf[i].remainingLifetime > 0f) { m_buf[i].remainingLifetime = 0f; sunk++; }
            if (sunk > 0) m_ps.SetParticles(m_buf, n);
            Sunk = sunk;
        }

        void Hand(HumanBodyBones bone, ref Vector3 last, float surface, float dt)
        {
            Transform h = anim.GetBoneTransform(bone);
            if (h == null) return;
            Vector3 now = h.position;
            if (last == Vector3.zero) { last = now; return; }
            bool crossed = (last.y - surface) * (now.y - surface) < 0f || Mathf.Abs(now.y - surface) < 0.06f && (now - last).magnitude / dt > 1.2f;
            if (crossed)
            {
                Vector3 v = (now - last) / dt;
                Vector3 at = new Vector3(now.x, surface + 0.03f, now.z);
                for (int i = 0; i < 6; i++)
                    Emit(at + Random.insideUnitSphere * 0.08f, new Vector3(v.x * 0.15f, Random.Range(0.6f, 1.4f), v.z * 0.15f) + Random.insideUnitSphere * 0.3f, 1f);
            }
            last = now;
        }

        void Emit(Vector3 at, Vector3 vel, float size)
        {
            var e = new ParticleSystem.EmitParams { position = at, velocity = vel, applyShapeToPosition = false };
            e.startSize = Random.Range(0.08f, 0.24f) * size;
            m_ps.Emit(e, 1);
            Emitted++;
        }
    }
}
