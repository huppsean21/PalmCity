using UnityEngine;

namespace PalmCity
{
    /// <summary>Sparks at an impact and smoke from a dying engine. Built in code, no borrowed effects.</summary>
    public static class CrashFx
    {
        public static void Sparks(Vector3 point, Vector3 normal, float impact)
        {
            var go = new GameObject("Sparks");
            go.transform.position = point + normal * 0.05f;
            go.transform.rotation = Quaternion.LookRotation(normal);
            var ps = go.AddComponent<ParticleSystem>();
            // a new system starts playing at once; stop it before changing its duration
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.15f;
            main.loop = false;
            main.startLifetime = 0.18f;
            main.startSpeed = Mathf.Clamp(impact * 0.35f, 3f, 12f);
            main.startSize = 0.035f;
            main.startColor = new Color(1f, 0.85f, 0.35f);
            main.gravityModifier = 1.2f;
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(impact * 2f, 8f, 40f)) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 35f;
            var col = go.GetComponent<ParticleSystemRenderer>();
            col.material = Unlit(new Color(1f, 0.8f, 0.3f));
            ps.Play();
            Object.Destroy(go, 1.2f);
        }

        public static void EnsureSmoke(Car car)
        {
            if (car == null || car.GetComponentInChildren<EngineSmoke>() != null) return;
            var go = new GameObject("EngineSmoke");
            go.transform.SetParent(car.transform, false);
            go.transform.localPosition = new Vector3(0f, 1.0f, 0.6f);
            go.AddComponent<EngineSmoke>().Bind(car);
        }

        static Material s_unlit;
        static Material Unlit(Color c)
        {
            if (s_unlit == null)
            {
                Shader s = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
                s_unlit = new Material(s) { color = c };
            }
            return s_unlit;
        }
    }

    public class EngineSmoke : MonoBehaviour
    {
        Car m_car;
        ParticleSystem m_ps;

        public void Bind(Car car)
        {
            m_car = car;
            m_ps = gameObject.AddComponent<ParticleSystem>();
            var main = m_ps.main;
            main.loop = true;
            main.startLifetime = 1.6f;
            main.startSpeed = 0.6f;
            main.startSize = 0.28f;
            main.startColor = new Color(0.18f, 0.18f, 0.18f, 0.7f);
            main.gravityModifier = -0.25f;
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = m_ps.emission;
            em.rateOverTime = 12f;
            var sh = m_ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 18f;
            var r = GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                Shader s = Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
                r.material = new Material(s) { color = new Color(0.2f, 0.2f, 0.2f, 0.65f) };
            }
            m_ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void LateUpdate()
        {
            if (m_car == null || m_ps == null) { Destroy(gameObject); return; }
            bool want = m_car.EngineDead || m_car.Wrecked || (m_car.health < m_car.maxHealth * 0.28f);
            if (want && !m_ps.isPlaying) m_ps.Play();
            if (!want && m_ps.isPlaying) m_ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
