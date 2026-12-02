using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Bench press and the hug on main's Humanoid rig (PC_ONLY=poses): flat on the back on the bench with the feet on
    /// the floor and the bar in both palms, pressed from the chest to arms' length with a lift's rhythm; a woman says no
    /// to an unfit player and yes to a fit one, his palms on her back behind her spine with the elbows under her arms and
    /// her arms round his shoulders, again with a 1.50 m woman (he bends his knees, feet planted), and a passer-by steps
    /// round the couple. Adults only; a hug and a kiss are the most shown. Pictures of each.
    /// </summary>
    public partial class SmokeTest
    {
        IEnumerator BenchHugChecks(Game game, PlayerController player)
        {
            Lifestyle life = game.Life;
            Pedestrians people = game.People;
            Camera cam = Camera.main;
            Transform gymT = GameObject.Find("Gym").transform;

            // ---- lying bench press ----
            life.SetBody(30f, 5f, 40f, 30f, 20f, false);
            bool onBench = life.Begin(life.Find(Lifestyle.Kind.Bench));
            yield return new WaitForSeconds(0.8f);
            yield return null;   // (WaitForEndOfFrame never resumes in -batchmode, it hung posesport2) a coroutine resumes before the animator runs, so the bones still hold last frame's finished pose
            yield return null;
            {
                CharacterAnimator body = player.Body;
                Transform hipsB = body.Hips, headB = body.Anim.GetBoneTransform(HumanBodyBones.Head);
                Transform pad = life.BenchPad;
                float along = headB != null && pad != null ? Vector3.Angle(headB.position - hipsB.position, pad.forward) : 180f;
                bool faceUp = Vector3.Dot(body.transform.forward, Vector3.up) > 0.9f;
                float barLow = life.BenchBar.position.y;
                Vector3 between = (body.PalmL + body.PalmR) * 0.5f;
                // the bar and the palms read at the end of the frame, after the pose has been applied (a coroutine resumes before it, a frame behind)
                var late = player.gameObject.AddComponent<BenchLateSampler>(); late.bar = life.BenchBar; late.body = body;
                yield return null; yield return null;
                float inPalms = late.dist >= 0f ? late.dist : Vector3.Distance(life.BenchBar.position, between);
                Object.Destroy(late);
                Check("lying bench press: flat on the back along the bench, hips on the pad, feet on the floor, the bar in both palms",
                    onBench && player.Frozen && body.Lying > 0.98f && along < 20f && faceUp && body.LieHipError < 0.05f && body.LieFootError < 0.06f
                    && body.LieHandError < 0.05f && inPalms < 0.04f,
                    $"lying={body.Lying:F2} head-hips vs bench={along:F0} deg faceUp={faceUp} hip miss={body.LieHipError:F3} feet miss={body.LieFootError:F3} hands miss={body.LieHandError:F3} bar-palms={inPalms:F3}");
                Texture2D t = RenderView(cam, gymT.TransformPoint(new Vector3(0.6f, 1.7f, -0.6f)), gymT.TransformPoint(new Vector3(-1.9f, 0.7f, -2.3f)), 50f, 1280, 720);
                SaveBodyShot(t, "bench_press_bottom.png");
                Object.Destroy(t);
                life.Rep();
                float barHigh = barLow;
                for (float tt = 0f; tt < 1f; tt += Time.deltaTime) { barHigh = Mathf.Max(barHigh, life.BenchBar.position.y); yield return null; }
                Check("the press goes from the chest to arms' length", barHigh - barLow > 0.3f, $"bar {barLow:F2}->{barHigh:F2} top share of arm={body.LieBarHeight:F2}");
            }
            {
                life.Rep();
                // take the lockout stills during the hold, not mid-press: wait until the arms are clearly at length
                float until = Time.time + 2.0f;
                while (Time.time < until && player.Body.LieBarHeight < 0.85f) yield return null;
                yield return new WaitForSeconds(0.12f);
                Texture2D t = RenderView(cam, gymT.TransformPoint(new Vector3(0.6f, 1.7f, -0.6f)), gymT.TransformPoint(new Vector3(-1.9f, 0.7f, -2.3f)), 50f, 1280, 720);
                SaveBodyShot(t, "bench_press.png");
                Object.Destroy(t);
                t = RenderView(cam, gymT.TransformPoint(new Vector3(-0.2f, 1.2f, -2.3f)), gymT.TransformPoint(new Vector3(-1.9f, 0.7f, -2.3f)), 55f, 1280, 720);
                SaveBodyShot(t, "bench_press_side.png");
                Object.Destroy(t);
                // bar fixed before any result: both hands visibly closed on the bar (a relaxed curl is ~25 deg, a full grip >110)
                float curlL = CharacterKit.FingerCurl(player.Body.Anim, true), curlR = CharacterKit.FingerCurl(player.Body.Anim, false);
                Check("both hands are closed on the bar during the press",
                    curlL >= 80f && curlR >= 80f && player.Body.LieHandError < 0.05f,
                    $"curl L={curlL:F0} R={curlR:F0} hands miss={player.Body.LieHandError:F3} bar height={player.Body.LieBarHeight:F2}");
            }
            {
                // the bar moves like a lift, measured off the bar itself over one rep: a firm press, a hold at lockout, a
                // slower lowering than the press, eased starts and stops (no jolt), and the whole rep at least 1.4 s
                yield return new WaitForSeconds(2f);
                float y0 = life.BenchBar.position.y;
                var ts = new List<float>(); var ys = new List<float>();
                life.Rep();
                for (float tt = 0f; tt < 2.3f; tt += Time.deltaTime) { ts.Add(tt); ys.Add(life.BenchBar.position.y - y0); yield return null; }
                float top = 0f; foreach (float y in ys) top = Mathf.Max(top, y);
                float tStart = -1f, tUp = -1f, tHold = -1f, tEnd = -1f, peakV = 0f;
                for (int i = 0; i < ys.Count; i++)
                {
                    if (tStart < 0f && ys[i] > 0.01f) tStart = ts[i];
                    if (tUp < 0f && ys[i] > top - 0.01f) tUp = ts[i];
                    if (ys[i] > top - 0.01f) tHold = ts[i];
                    if (tHold >= 0f && tEnd < 0f && ts[i] > tHold && ys[i] <= 0.01f) tEnd = ts[i];
                    if (i > 0) peakV = Mathf.Max(peakV, Mathf.Abs(ys[i] - ys[i - 1]) / Mathf.Max(1e-4f, ts[i] - ts[i - 1]));
                }
                float vIn = 0f, vOut = 0f;
                for (int i = 1; i < ys.Count; i++)
                {
                    float v = Mathf.Abs(ys[i] - ys[i - 1]) / Mathf.Max(1e-4f, ts[i] - ts[i - 1]);
                    if (tStart >= 0f && ts[i] >= tStart && ts[i] < tStart + 0.06f) vIn = Mathf.Max(vIn, v);
                    if (tEnd >= 0f && ts[i] > tEnd - 0.06f && ts[i] <= tEnd) vOut = Mathf.Max(vOut, v);
                }
                float press = tUp - tStart, hold = tHold - tUp, lower = tEnd - tHold;
                Check("the bench-press bar moves like a lift (firm press, hold at lockout, slower lowering, eased ends, 1.4 s+)",
                    tStart >= 0f && tEnd > 0f && top > 0.3f && hold >= 0.08f && lower > press * 1.2f && tEnd - tStart >= 1.4f
                    && vIn < 0.5f * peakV && vOut < 0.5f * peakV,
                    $"press={press:F2}s hold={hold:F2}s lower={lower:F2}s rep={tEnd - tStart:F2}s travel={top:F2} m peak={peakV:F2} m/s start={vIn:F2} end={vOut:F2}");
            }
            life.End();
            yield return new WaitForSeconds(0.4f);
            Check("getting off the bench stands the body back up", player.Body.Lying < 0.02f && Vector3.Angle(player.Body.transform.up, Vector3.up) < 2f && !player.Frozen,
                $"lying={player.Body.Lying:F2} tilt={Vector3.Angle(player.Body.transform.up, Vector3.up):F1}");

            // ---- the hug ----
            int oldTarget = people.target;
            people.target = 24;
            people.frozen = false;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            float wait = Time.time;
            Pedestrian her = null;
            while (her == null && Time.time - wait < 20f)
            {
                // any woman walking anywhere in the crowd (the player then goes to her pavement, as when walking up to someone)
                foreach (Pedestrian p in people.All)
                    if (p != null && p.female && !p.Dead && p.state == Pedestrian.State.Walk && !p.Jogger) { her = p; break; }
                yield return null;
            }
            if (her == null) { Check("found a woman to talk to", false, $"crowd={people.All.Count}"); people.target = oldTarget; yield break; }
            her.HoldPace = true;

            // stand in front of her on her pavement
            void InFrontOf(Pedestrian p)
            {
                Vector3 f = p.transform.forward; f.y = 0f; f.Normalize();
                player.Teleport(p.transform.position + f * 1.2f, Quaternion.LookRotation(-f));
            }
            // an unfit player is turned down
            life.SetBody(0f, 95f, 0f, 0f, 20f, false);
            InFrontOf(her);
            yield return null;
            bool no = life.Flirt(her, 0.5f);
            Check("an unfit player gets turned down", !no && !life.InHug && her.LastLine != null && her.LastLine.Contains("RefuseF"), her.LastLine);

            // a fit player gets a yes: the hug
            float hugGap = 0f, hugSh = 0f;
            IEnumerator HugAndMeasure(string shot, float[] r)
            {
                life.SetBody(90f, 5f, 90f, 90f, 20f, false);
                InFrontOf(her);
                yield return null;
                r[0] = life.Flirt(her, 0f) ? 1f : 0f;
                yield return new WaitForSeconds(0.9f);
                CharacterAnimator body = player.Body;
                r[1] = body.HugHandError; r[2] = body.HugBehindSpine; r[3] = body.HugElbowBelow; r[4] = body.HugKneeDrop; r[5] = body.HugFootSlide;
                r[6] = her.HugHandError;
                Vector3 gap = her.transform.position - player.transform.position; gap.y = 0f;
                r[7] = gap.magnitude;
                r[8] = Mathf.Abs(her.transform.position.y - player.transform.position.y);
                r[9] = body.Hugging; hugGap = life.HugGap; hugSh = body.HugShoulderDiff; r[10] = body.HugHandHeight; r[11] = body.HugHeadTurn; r[12] = her.HugHeadTurn;
                Vector3 mid = (her.transform.position + player.transform.position) * 0.5f;
                Vector3 side = Vector3.Cross(Vector3.up, gap.normalized);
                Texture2D t = RenderView(cam, mid + side * 2.2f + Vector3.up * 1.5f, mid + Vector3.up * 1.2f, 45f, 1280, 720);
                SaveBodyShot(t, shot);
                Object.Destroy(t);
                t = RenderView(cam, mid + side * 1.4f - gap.normalized * 1.6f + Vector3.up * 1.6f, mid + Vector3.up * 1.25f, 45f, 1280, 720);
                SaveBodyShot(t, shot.Replace(".png", "_back.png"));
                Object.Destroy(t);
                // from behind her: his palms on her back over the shoulder blades, both heads turned a little
                Vector3 herBackDir = -her.transform.forward; herBackDir.y = 0f;
                t = RenderView(cam, her.transform.position + herBackDir.normalized * 1.25f + Vector3.Cross(Vector3.up, herBackDir.normalized) * 0.55f + Vector3.up * 1.5f, her.transform.position + Vector3.up * 1.3f - herBackDir.normalized * 0.15f, 40f, 1280, 720);
                SaveBodyShot(t, shot.Replace(".png", "_hands.png"));
                Object.Destroy(t);
            }
            float[] hr = new float[13];
            yield return StartCoroutine(HugAndMeasure("hug.png", hr));
            Check("a fit player gets a yes and a hug on screen: his palms on her back over the shoulder blades behind her spine, elbows under her arms, her arms round his shoulders, both heads turned a little",
                hr[0] > 0f && life.InHug && her.Embracing && hr[9] > 0.9f && hr[10] > 0.65f && hr[10] < 0.97f && hr[11] > 8f && hr[12] > 8f && hr[1] < 0.06f && hr[2] > 0.02f && hr[3] > 0f && hr[6] < 0.08f && hr[7] < 0.6f && hr[8] < 0.1f
                && her.LastLine != null && her.LastLine.Contains("AcceptF"),
                $"yes={hr[0] > 0f} hug={hr[9]:F2} his hands miss={hr[1]:F3} behind spine={hr[2]:F3} elbows below her shoulders={hr[3]:F3} her hands miss={hr[6]:F3} gap={hr[7]:F2} ground diff={hr[8]:F2} line={her.LastLine} [stood {hugGap:F2} m apart, his shoulders {hugSh:F2} m over hers] hands at {hr[10]:F2} of the way up her back, head turns his {hr[11]:F0} deg hers {hr[12]:F0} deg");

            // a passer-by walking straight at the couple steps round them
            {
                Pedestrian other = null; float best = 1e9f;
                foreach (Pedestrian p in people.All)
                    if (p != null && p != her && !p.Dead && p.state == Pedestrian.State.Walk && !p.Embracing)
                    {
                        float d = (p.transform.position - her.transform.position).sqrMagnitude;
                        if (d < best) { best = d; other = p; }
                    }
                float closest = 99f, travelled = 0f;
                if (other != null)
                {
                    other.HoldPace = true;
                    Vector3 mid = (her.transform.position + player.transform.position) * 0.5f;
                    yield return null;
                    Vector3 f = other.transform.forward; f.y = 0f; f.Normalize();
                    Vector3 start = mid - f * 3f; start.y = other.transform.position.y;
                    other.transform.position = start;
                    for (float tt = 0f; tt < 2.2f && life.InHug; tt += Time.deltaTime)
                    {
                        Vector3 d = other.transform.position - mid; d.y = 0f;
                        closest = Mathf.Min(closest, d.magnitude);
                        yield return null;
                    }
                    travelled = Vector3.Distance(other.transform.position, start);
                    other.HoldPace = false;
                }
                Check("a passer-by walking at the couple steps round them, not through them", other != null && closest > 0.5f && travelled > 1.5f,
                    $"closest={closest:F2} m travelled={travelled:F2} m");
            }
            float endBy = Time.time + 5f;
            while (life.InHug && Time.time < endBy) yield return null;
            endBy = Time.time + 2f;   // letting go blends out over a quarter of a second
            while (player.Body.Hugging >= 0.05f && Time.time < endBy) yield return null;
            Check("the hug ends: both free to move again", !life.InHug && !her.Embracing && !player.Frozen && player.Body.Hugging < 0.05f, $"inHug={life.InHug} embracing={her.Embracing} frozen={player.Frozen} hugging={player.Body.Hugging:F2}");

            // the same hug with a very short woman (1.50 m): he bends his knees with his feet planted
            {
                Vector3 scale0 = her.transform.localScale;
                Transform hHead = her.Anim.GetBoneTransform(HumanBodyBones.Head);
                float tall = hHead != null ? hHead.position.y + 0.11f - her.transform.position.y : 1.7f;
                her.transform.localScale = scale0 * (1.50f / Mathf.Max(1.2f, tall));
                yield return null;
                float[] sr = new float[13];
                yield return StartCoroutine(HugAndMeasure("hug_short_partner.png", sr));
                Check("the hug also works with a very short woman (1.50 m): hands on her back, elbows under her arms, he bends his knees, feet planted",
                    sr[0] > 0f && sr[9] > 0.9f && sr[10] > 0.65f && sr[10] < 0.97f && sr[1] < 0.06f && sr[2] > 0.02f && sr[3] > 0f && sr[4] > 0.02f && sr[5] < 0.03f && sr[6] < 0.1f,
                    $"his hands miss={sr[1]:F3} behind spine={sr[2]:F3} elbows below={sr[3]:F3} knee drop={sr[4]:F3} feet slid={sr[5]:F3} her hands miss={sr[6]:F3} hug={sr[9]:F2} yes={sr[0]} [stood {hugGap:F2} m apart, his shoulders {hugSh:F2} m over hers]");
                endBy = Time.time + 5f;
                while (life.InHug && Time.time < endBy) yield return null;
                endBy = Time.time + 2f;
                while (player.Body.Hugging >= 0.05f && Time.time < endBy) yield return null;
                her.transform.localScale = scale0;
            }
            her.HoldPace = false;
            people.target = oldTarget;
            life.SetBody(0f, 0f, 0f, 0f, 20f, false);
        }
    }
}

namespace PalmCity
{
    /// <summary>Test helper: measures how far the bench bar is from the middle of the palms at the very end of the frame, after the pose was applied.</summary>
    [DefaultExecutionOrder(32000)]
    public class BenchLateSampler : MonoBehaviour
    {
        public Transform bar;
        public CharacterAnimator body;
        public float dist = -1f;
        void LateUpdate()
        {
            if (bar != null && body != null) dist = Vector3.Distance(bar.position, (body.PalmL + body.PalmR) * 0.5f);
        }
    }
}
