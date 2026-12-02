using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Joggers' feet (PC_ONLY=jog): men and women jogging the pavements at the slow and fast ends of the joggers'
    /// pace, measured with the same planted-foot meter and the same 10% limit as the player's run.
    /// </summary>
    public partial class SmokeTest
    {
        IEnumerator JoggerChecks(Game game, PlayerController player)
        {
            Pedestrians people = game.People;
            bool wasFrozen = people.frozen;
            int oldTarget = people.target;
            people.target = 24;
            people.frozen = false;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return new WaitForSeconds(3f);
            // two men and two women, set jogging at 3.6 and 4.3 m/s (the joggers' range)
            var picked = new List<Pedestrian>();
            var targetSpeed = new List<float>();
            foreach (bool woman in new[] { false, true })
            {
                int n = 0;
                foreach (Pedestrian p in people.All)
                {
                    if (p == null || p.Dead || p.state != Pedestrian.State.Walk || picked.Contains(p)) continue;
                    bool isWoman = p.Variant != null && p.Variant.StartsWith("Woman");
                    if (isWoman != woman) continue;
                    p.MakeJogger(n == 0 ? 3.6f : 4.3f);
                    picked.Add(p); targetSpeed.Add(n == 0 ? 3.6f : 4.3f);
                    if (++n == 2) break;
                }
            }
            var meters = new List<GaitMeter>();
            foreach (Pedestrian p in picked)
            {
                p.FullDetail = true;
                p.HoldPace = true;
                GaitMeter m = p.gameObject.AddComponent<GaitMeter>();
                m.Anim = p.GetComponentInChildren<Animator>(); m.Body = p.transform;
                meters.Add(m);
            }
            yield return new WaitForSeconds(5.5f);   // a jogger reads its planted feet over 1.4 s windows and trims its stride to its own body's clip in about two of them, then holds it for as long as it runs
            foreach (GaitMeter m in meters) m.Restart();
            yield return new WaitForSeconds(3f);
            // a jogger held up at a crossing or a kerb (or not yet up to speed) has nothing to measure: give it up to five more spells running (the limit stays the same)
            for (int again = 0; again < 5; again++)
            {
                bool missing = false;
                for (int i = 0; i < picked.Count; i++)
                {
                    string dd;
                    if (picked[i] != null && (meters[i].Measure(out dd, out _, out _) < 0f || meters[i].PlantedBodySpeed < targetSpeed[i] * 0.8f)) { meters[i].Restart(); missing = true; }
                }
                if (!missing) break;
                yield return new WaitForSeconds(3f);
            }
            // a stills strip: a fast man and a fast woman jogging past a side-on camera, eight frames a tenth of a second apart (feet planted, arms swinging)
            if (picked.Count == 4 && picked[1] != null && picked[3] != null && Camera.main != null)
            {
                const int fw = 360, fh = 400, frames = 8;
                var strip = new Texture2D(fw * frames, fh * 2, TextureFormat.RGB24, false);
                for (int f = 0; f < frames; f++)
                {
                    for (int row = 0; row < 2; row++)
                    {
                        Pedestrian jp = picked[row == 0 ? 1 : 3];
                        if (jp == null) continue;
                        Vector3 pos = jp.transform.position, fwd = jp.transform.forward; fwd.y = 0f; fwd.Normalize();
                        Vector3 sideV = Vector3.Cross(Vector3.up, fwd);
                        Texture2D t = RenderView(Camera.main, pos + sideV * 3.4f + Vector3.up * 0.95f, pos + Vector3.up * 0.9f, 32f, fw, fh);
                        strip.SetPixels(f * fw, (1 - row) * fh, fw, fh, t.GetPixels());
                        Object.Destroy(t);
                    }
                    yield return new WaitForSeconds(0.1f);
                }
                strip.Apply();
                string dir = System.IO.Path.Combine(Application.dataPath, "..", "DevLog", "shots", "body");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "jogger_strip.png"), strip.EncodeToPNG());
                Debug.Log("SMOKE INFO: picture jogger_strip.png (top: a man at the fast end, bottom: a woman, 0.1 s apart)");
                Object.Destroy(strip);
            }
            float worst = picked.Count > 0 ? 0f : -1f;
            string slides = "";
            for (int i = 0; i < picked.Count; i++)
            {
                Pedestrian p = picked[i];
                string detail = "";
                float slide = p != null && p.state == Pedestrian.State.Walk ? meters[i].Measure(out detail, out _, out _) : -1f;
                // a jogger that was held up (stopped, starting again) was not jogging while measured: that is no reading, so it fails as unmeasured
                if (slide >= 0f && meters[i].PlantedBodySpeed < targetSpeed[i] * 0.8f) { detail += $" [not jogging when read: {meters[i].PlantedBodySpeed:F2} m/s of {targetSpeed[i]:F1}]"; slide = -1f; }
                Debug.Log($"SMOKE INFO: gait jogger ({(p != null ? p.Variant : "gone")}, stride factor {(p != null ? p.StrideFactor : 0f):F2}): slide={slide:F2} | {detail}");
                worst = slide < 0f ? 9f : Mathf.Max(worst, slide);
                slides += $"{(p != null ? p.Variant : "gone")}={slide:F2}(trim {(p != null ? p.RunTrim : 0f):F2}) ";
                if (p != null) { p.HoldPace = false; p.FullDetail = false; Destroy(meters[i]); }
            }
            Check("joggers' planted feet do not slide, men and women, slow and fast (under 10%, as the player's run)", picked.Count == 4 && worst >= 0f && worst < 0.10f,
                $"joggers={picked.Count} {slides}");
            people.target = oldTarget;
            people.frozen = wasFrozen;
            if (wasFrozen) people.Clear();
        }
    }
}
