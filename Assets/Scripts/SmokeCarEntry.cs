using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// "carentry": a parked car is solid to a runner on foot (walk, jog or sprint into it from the rear, the front, the side and
    /// the corners and the body never ends inside its footprint), and getting in looks like San Andreas: go round to the driver's
    /// door (never through the car), line up, put a hand on the handle, open the door, step in through the opening, sit down in the
    /// seat (not in mid-air outside), close the door. Sections: carentry.solid, carentry.enter, carentry.reel (the two clips).
    /// Ask for them with "only=carentry" (or alone: only=carentry.enter); with trav.* in the same request they follow the trav checks.
    /// </summary>
    public partial class SmokeTest
    {
        /// <summary>How far a point is inside a car's footprint (metres, positive = inside, negative = outside), in the car's own frame.</summary>
        static float CarFootDepth(Car car, Vector3 world)
        {
            Vector3 l = car.transform.InverseTransformPoint(world);
            Vector3 s = car.Size;
            return Mathf.Min(s.x * 0.5f - Mathf.Abs(l.x), s.z * 0.5f - Mathf.Abs(l.z));
        }

        Car CarEntrySpawn(Vector3 at, float yaw)
        {
            Car car = Car.Spawn(CarType.Sedan, at, Quaternion.Euler(0f, yaw, 0f), 0);
            return car;
        }

        IEnumerator CarEntryChecks(Game game, PlayerController player, bool solid, bool enter, bool reel)
        {
            game.Heat.DismissAll();
            game.Me.ClearWanted();
            game.Arms.SetAmmo(null);
            bool wasCalm = game.Heat.calm;
            game.Heat.calm = true;
            if (solid) yield return StartCoroutine(CarSolidChecks(game, player));
            if (enter) yield return StartCoroutine(LegRateProbe(game, player));
            if (enter) yield return StartCoroutine(ClipLegStudy(game, player));
            if (enter) yield return StartCoroutine(CarEnterSequenceChecks(game, player));
            if (reel) yield return StartCoroutine(CarEntryReel(game, player));
            TravReset();
            GameInput.overrideEnterExitDown = false;
            ReelBack(game);
            game.Heat.calm = wasCalm;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // on foot, a parked car is solid
        // ---------------------------------------------------------------------------------------------------------------
        IEnumerator CarSolidChecks(Game game, PlayerController player)
        {
            ToTrack(game, player);
            player.RestoreBreath();
            yield return new WaitForSeconds(0.6f);
            Vector3 p0 = player.transform.position;
            Vector3 carAt = p0 + new Vector3(0f, 0f, 14f);
            var detail = new StringBuilder();
            int runs = 0, inside = 0, notReached = 0;
            float worst = -99f;
            // car yaw 0 = the runner meets the rear, 180 the front, 90 the side; 135 and a lateral offset make it a diagonal / a corner
            foreach (var (label, yaw, offX) in new[]
            {
                ("rear", 0f, 0f), ("front", 180f, 0f), ("side", 90f, 0f), ("rear corner", 0f, 1.0f), ("front quarter", 135f, 0.6f),
            })
            {
                // a walk may stop short of the car (the player eases off at a wall by design): it only has to stay out; a jog and a sprint must reach it
                foreach (var (mode, stick, sprint, runUp, seconds) in new[] { ("walk", 0.4f, false, 3.0f, 4.0f), ("jog", 1f, false, 5.0f, 3.2f), ("sprint", 1f, true, 8.0f, 3.0f) })
                {
                    Car car = CarEntrySpawn(carAt, yaw);
                    yield return new WaitForSeconds(0.6f);
                    Vector3 start = new Vector3(carAt.x + offX, p0.y, carAt.z - runUp - 2.2f);
                    start = Occupant.Grounded(start);
                    player.Teleport(start, Quaternion.identity);
                    player.lookYaw = 0f;
                    if (game.Rig != null) game.Rig.yaw = 0f;
                    player.RestoreBreath();
                    yield return new WaitForSeconds(0.3f);
                    float maxDepth = -99f, minDist = 99f, tRun = Time.time;
                    Vector3 last = player.transform.position;
                    while (Time.time - tRun < seconds)
                    {
                        GameInput.overrideMove = new Vector2(0f, stick > 0.5f ? 1f : stick);
                        GameInput.overrideSprint = sprint;
                        player.lookYaw = 0f;
                        if (game.Rig != null) game.Rig.yaw = 0f;
                        yield return null;
                        float d = CarFootDepth(car, player.transform.position);
                        maxDepth = Mathf.Max(maxDepth, d);
                        minDist = Mathf.Min(minDist, -d);
                        last = player.transform.position;
                    }
                    TravReset();
                    if (mode == "sprint" && (label == "front" || label == "side"))
                    {
                        Vector3 pp = player.transform.position;
                        Snapshot("carrun_" + label, pp + new Vector3(-3.2f, 1.6f, -2.2f), pp + Vector3.up * 0.9f + Vector3.forward * 0.8f);
                    }
                    runs++;
                    bool isIn = maxDepth > -0.2f;
                    bool reached = mode == "walk" || minDist < 0.8f;
                    if (isIn) inside++;
                    if (!reached) notReached++;
                    worst = Mathf.Max(worst, maxDepth);
                    detail.Append($"[{label} {mode}: deepest {maxDepth:F2} m{(isIn ? " INSIDE" : "")}, nearest {minDist:F2} m{(reached ? "" : " NOT REACHED")}] ");
                    if (car != null) Destroy(car.gameObject);
                    yield return new WaitForSeconds(0.2f);
                }
            }
            Check("CarSolid: walking and sprinting into a parked car from the rear, front, side and corners never ends inside its footprint (the body stays 0.2 m or more outside it)",
                runs == 15 && inside == 0, $"runs={runs}, inside={inside}, worst depth {worst:F2} m: {detail}");
            Check("CarSolid: every jog and sprint run really reached the car (it was met, not missed)", runs == 15 && notReached == 0, $"notReached={notReached}");

            // the street's own kerb cars (static solid boxes, nose to tail along the kerbs): run into the side of a few from the road side
            GameObject holderGo = GameObject.Find("Kerb Cars");
            int kerbRuns = 0, kerbInside = 0, kerbNoBox = 0, kerbTried = 0;
            var kd = new StringBuilder();
            if (holderGo != null)
            {
                Vector3 around = game.City.PlayerSpawn;
                var list = new List<Transform>();
                foreach (Transform c in holderGo.transform) list.Add(c);
                list.Sort((x, y) => (x.position - around).sqrMagnitude.CompareTo((y.position - around).sqrMagnitude));
                foreach (Transform kc in list)
                {
                    if (kerbRuns >= 4 || kerbTried >= 40) break;
                    kerbTried++;
                    BoxCollider bc = kc.GetComponent<BoxCollider>();
                    if (bc == null || !bc.enabled || bc.isTrigger) { kerbNoBox++; continue; }
                    for (int sgn = -1; sgn <= 1 && kerbRuns < 4; sgn += 2)
                    {
                        Vector3 dir = kc.right * sgn;
                        Vector3 st = Occupant.Grounded(kc.position + dir * (bc.size.x * 0.5f + 5.5f));
                        if (Physics.CheckCapsule(st + Vector3.up * 0.5f, st + Vector3.up * 1.5f, 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        if (!Physics.Raycast(st + Vector3.up * 1f, -dir, out RaycastHit hit, 9f, ~0, QueryTriggerInteraction.Ignore) || hit.collider != bc) continue;
                        player.Teleport(st, Quaternion.LookRotation(-dir));
                        float yawTo = Quaternion.LookRotation(-dir).eulerAngles.y;
                        player.lookYaw = yawTo;
                        if (game.Rig != null) game.Rig.yaw = yawTo;
                        player.RestoreBreath();
                        yield return new WaitForSeconds(0.3f);
                        float deepest = -99f, nearest = 99f, tk = Time.time;
                        while (Time.time - tk < 2.6f)
                        {
                            GameInput.overrideMove = new Vector2(0f, 1f);
                            GameInput.overrideSprint = true;
                            player.lookYaw = yawTo;
                            if (game.Rig != null) game.Rig.yaw = yawTo;
                            yield return null;
                            Vector3 l = kc.InverseTransformPoint(player.transform.position);
                            float d = Mathf.Min(bc.size.x * 0.5f - Mathf.Abs(l.x), bc.size.z * 0.5f - Mathf.Abs(l.z));
                            deepest = Mathf.Max(deepest, d);
                            nearest = Mathf.Min(nearest, -d);
                        }
                        TravReset();
                        kerbRuns++;
                        bool inKerb = deepest > -0.2f;
                        if (inKerb) kerbInside++;
                        kd.Append($"[{kc.name} {kc.position.x:F0},{kc.position.z:F0}: deepest {deepest:F2} m{(inKerb ? " INSIDE" : "")}, nearest {nearest:F2} m] ");
                    }
                }
            }
            Check("CarSolid: sprinting into the side of the street's own kerb cars from the road side never ends inside them (4 runs, each one reached the car)",
                holderGo != null && kerbRuns == 4 && kerbInside == 0, $"kerbCarsFound={(holderGo != null ? holderGo.transform.childCount : 0)}, runs={kerbRuns}, inside={kerbInside}, withoutBox={kerbNoBox}: {kd}");
            ToTrack(game, player);
            yield return new WaitForSeconds(0.3f);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // getting in
        // ---------------------------------------------------------------------------------------------------------------
        sealed class EnterTrace
        {
            public string label;
            public bool entered, aligned, handOk, sitAtDoor, closed, shuffled;
            public int violations;
            public float openDist = -1f, openFace = -1f, openHand = -1f, sitDist = -1f, maxSpeed, closedAfter = -1f, maxInside = -99f, doorAtCross = -1f, reachW = -1f, reachErr = -1f, armLen = -1f, shToHandle = -1f;
            public float openLean = -1f, openHeadGlass = -1f, maxBoneRate, maxHipJump;
            public string maxBoneAt = "";
            public float maxLegRate, maxDiscLeg, maxDiscArm, maxDiscTrunk;
            public bool opened;
            public string doorInfo;
        }

        static readonly HumanBodyBones[] PoseBones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg
        };

        /// <summary>360 deg/s is 12 deg in a 30 fps frame. after6 snapped the trunk 16+28 deg in one frame.</summary>
        const float BoneRateCap = 360f;
        /// <summary>Hip motion beyond the root in one frame. after6's instant duck dropped the hips ~0.25 m.</summary>
        const float HipJumpCap = 0.15f;
        const float GrabLeanCap = 20f;
        const float HeadGlassMin = 0.15f;

        static string ClipName(Animator an, bool next)
        {
            if (an == null) return "-";
            int n = next ? an.GetNextAnimatorClipInfoCount(0) : an.GetCurrentAnimatorClipInfoCount(0);
            if (n <= 0) return "-";
            AnimatorClipInfo[] info = next ? an.GetNextAnimatorClipInfo(0) : an.GetCurrentAnimatorClipInfo(0);
            return info.Length > 0 && info[0].clip != null ? info[0].clip.name : "-";
        }

        static string AnimStateOf(Animator an)
        {
            if (an == null) return "-";
            AnimatorStateInfo st = an.GetCurrentAnimatorStateInfo(0);
            string s = $"{ClipName(an, false)} t={st.normalizedTime:F2} seated={(an.GetBool(CharacterKit.SeatedId) ? 1 : 0)}";
            if (an.IsInTransition(0))
            {
                AnimatorTransitionInfo tr = an.GetAnimatorTransitionInfo(0);
                s += $" ->{ClipName(an, true)} trans={tr.duration:F2}";
            }
            return s;
        }


        // ---------------------------------------------------------------------------------------------------------------
        // measurement study (ticket 236, info only): raw bone speed vs one-frame discontinuity.
        // disc = how far this frame's local rotation is from where the neighbouring frames say it should be, i.e. the angle between
        // frame i and slerp(frame i-1, frame i+1) at i's time. A smooth swing (any speed) is ~0; a one-frame jump is half the jump (a step)
        // or the whole jump (a spike). Nothing here gates a check yet.
        // ---------------------------------------------------------------------------------------------------------------
        static float Disc(Quaternion q0, float t0, Quaternion q1, float t1, Quaternion q2, float t2)
        {
            float span = Mathf.Max(t2 - t0, 1e-5f);
            Quaternion mid = Quaternion.Slerp(q0, q2, Mathf.Clamp01((t1 - t0) / span));
            return Quaternion.Angle(mid, q1);
        }

        sealed class PoseTrack
        {
            public Quaternion[] q0 = new Quaternion[PoseBones.Length], q1 = new Quaternion[PoseBones.Length];
            public float t0, t1;
            public int n;
            public float rawLeg, rawArm, rawTrunk, discLeg, discArm, discTrunk;
            public string rawLegAt = "", discLegAt = "";
            // swing: where the bone points (its child, in hips space), so twist about its own axis is not counted
            public Vector3[] d0 = new Vector3[PoseBones.Length], d1 = new Vector3[PoseBones.Length];
            public float swRawLeg, swDiscLeg, swRawArm, swDiscArm, swRawTrunk, swDiscTrunk;
            static HumanBodyBones ChildOf(HumanBodyBones b)
            {
                switch (b)
                {
                    case HumanBodyBones.LeftUpperLeg: return HumanBodyBones.LeftLowerLeg;
                    case HumanBodyBones.RightUpperLeg: return HumanBodyBones.RightLowerLeg;
                    case HumanBodyBones.LeftUpperArm: return HumanBodyBones.LeftLowerArm;
                    case HumanBodyBones.RightUpperArm: return HumanBodyBones.RightLowerArm;
                    case HumanBodyBones.Spine: return HumanBodyBones.Chest;
                    case HumanBodyBones.Chest: return HumanBodyBones.Neck;
                    default: return HumanBodyBones.LastBone;
                }
            }
            public static Vector3 SwingDir(Animator an, HumanBodyBones b)
            {
                HumanBodyBones c = ChildOf(b);
                Transform hips = an.GetBoneTransform(HumanBodyBones.Hips), bt = an.GetBoneTransform(b), ct = c == HumanBodyBones.LastBone ? null : an.GetBoneTransform(c);
                if (hips == null || bt == null || ct == null) return Vector3.forward;
                return hips.InverseTransformDirection(ct.position - bt.position).normalized;
            }
            public void Reset() { n = 0; }
            public void Max(PoseTrack o) { }
            public void Sample(Animator an, float now)
            {
                if (an == null) return;
                var qc = new Quaternion[PoseBones.Length];
                var dc = new Vector3[PoseBones.Length];
                for (int i = 0; i < PoseBones.Length; i++)
                {
                    Transform b = an.GetBoneTransform(PoseBones[i]);
                    qc[i] = b != null ? b.localRotation : Quaternion.identity;
                    dc[i] = SwingDir(an, PoseBones[i]);
                }
                if (n >= 1)
                {
                    float dt = Mathf.Max(now - t1, 1e-4f);
                    for (int i = 0; i < PoseBones.Length; i++)
                    {
                        float raw = Quaternion.Angle(q1[i], qc[i]) / dt;
                        float d = n >= 2 ? Disc(q0[i], t0, q1[i], t1, qc[i], now) : 0f;
                        bool leg = PoseBones[i] == HumanBodyBones.LeftUpperLeg || PoseBones[i] == HumanBodyBones.RightUpperLeg;
                        bool arm = PoseBones[i] == HumanBodyBones.LeftUpperArm || PoseBones[i] == HumanBodyBones.RightUpperArm;
                        if (PoseBones[i] != HumanBodyBones.Hips)
                        {
                            float sraw = Vector3.Angle(d1[i], dc[i]) / dt;
                            float sd = 0f;
                            if (n >= 2)
                            {
                                float span = Mathf.Max(now - t0, 1e-5f);
                                Vector3 mid = Vector3.Slerp(d0[i], dc[i], Mathf.Clamp01((t1 - t0) / span));
                                sd = Vector3.Angle(mid, d1[i]);
                            }
                            if (leg) { swRawLeg = Mathf.Max(swRawLeg, sraw); swDiscLeg = Mathf.Max(swDiscLeg, sd); }
                            else if (arm) { swRawArm = Mathf.Max(swRawArm, sraw); swDiscArm = Mathf.Max(swDiscArm, sd); }
                            else { swRawTrunk = Mathf.Max(swRawTrunk, sraw); swDiscTrunk = Mathf.Max(swDiscTrunk, sd); }
                        }
                        if (leg) { if (raw > rawLeg) { rawLeg = raw; rawLegAt = PoseBones[i].ToString(); } if (d > discLeg) { discLeg = d; discLegAt = PoseBones[i].ToString(); } }
                        else if (arm) { rawArm = Mathf.Max(rawArm, raw); discArm = Mathf.Max(discArm, d); }
                        else { rawTrunk = Mathf.Max(rawTrunk, raw); discTrunk = Mathf.Max(discTrunk, d); }
                    }
                }
                for (int i = 0; i < PoseBones.Length; i++) { q0[i] = q1[i]; q1[i] = qc[i]; d0[i] = d1[i]; d1[i] = dc[i]; }
                t0 = t1; t1 = now;
                n = Mathf.Min(n + 1, 2);
            }
            public string Summary() => $"ROT legs raw {rawLeg:F0} deg/s ({rawLegAt}) disc {discLeg:F1} deg ({discLegAt}); arms raw {rawArm:F0} disc {discArm:F1}; trunk raw {rawTrunk:F0} disc {discTrunk:F1} | SWING legs raw {swRawLeg:F0} disc {swDiscLeg:F1}; arms raw {swRawArm:F0} disc {swDiscArm:F1}; trunk raw {swRawTrunk:F0} disc {swDiscTrunk:F1}";
        }

        /// <summary>Free walk and free jog with the stick (no car), from standing: the clean-gait baseline for the leg metrics, plus a per-frame dump of fast leg frames.</summary>
        IEnumerator LegRateProbe(Game game, PlayerController player)
        {
            foreach (var (name, stick) in new[] { ("walk", 0.3f), ("jog", 1f) })
            {
                ToTrack(game, player);
                player.RestoreBreath();
                GameInput.overrideMove = Vector2.zero;
                GameInput.overrideSprint = false;
                yield return new WaitForSeconds(0.8f);
                var start = new PoseTrack();
                var steady = new PoseTrack();
                int dumps = 0, frames = 0;
                float worstDt = 0f;
                GameInput.overrideMove = new Vector2(0f, stick);
                float t0 = Time.time;
                while (Time.time - t0 < 4.0f)
                {
                    player.lookYaw = 0f;
                    if (game.Rig != null) game.Rig.yaw = 0f;
                    yield return null;
                    float el = Time.time - t0;
                    Animator an = player.Body != null ? player.Body.Anim : null;
                    PoseTrack tk = el < 1.0f ? start : steady;
                    float legBefore = tk.rawLeg;
                    tk.Sample(an, Time.time);
                    if (el >= 1.0f && el < 1.04f) { steady.Reset(); }
                    frames++;
                    worstDt = Mathf.Max(worstDt, Time.deltaTime);
                    if (dumps < 24 && tk.rawLeg > legBefore + 0.01f && tk.rawLeg >= 500f)
                    {
                        dumps++;
                        Debug.Log($"SMOKE INFO: legprobe {name} frame t={el:F2} dt={Time.deltaTime:F3} {LegDiagLine(player, an)} legsRawMaxSoFar={tk.rawLeg:F0}");
                    }
                }
                GameInput.overrideMove = Vector2.zero;
                Debug.Log($"SMOKE INFO: legprobe free {name} (stick {stick:F1}, no car), {frames} frames, worst dt {worstDt:F3}: first 1 s [{start.Summary()}] | 1-4 s [{steady.Summary()}]");
                yield return new WaitForSeconds(0.3f);
            }
            // controls for the discontinuity metric (not a check): the after6 trunk step and the ticket 227 arm step, on synthetic frames at 50 fps
            {
                const float dt = 0.02f;
                Quaternion A = Quaternion.identity, B = Quaternion.Euler(44f, 0f, 0f);
                float step6 = Disc(A, 0f, B, dt, B, 2f * dt);                       // A, B, B: a one-frame step (the after6 trunk snap, 16+28 deg)
                float spike6 = Disc(A, 0f, B, dt, A, 2f * dt);                      // A, B, A: a one-frame spike
                Quaternion a0 = Quaternion.Euler(0f, 0f, 0f), a1 = Quaternion.Euler(0.8f, 0f, 0f), a2 = Quaternion.Euler(42.8f, 0f, 0f), a3 = Quaternion.Euler(43.4f, 0f, 0f);
                float step227 = Disc(a1, 0f, a2, dt, a3, 2f * dt);                  // the ticket 227 arm: 0.8 deg a frame, then 42 deg in one frame, then 0.6
                Debug.Log($"SMOKE INFO: legprobe controls: after6 44 deg one-frame step disc {step6:F1} deg (raw {44f / dt:F0} deg/s), one-frame spike disc {spike6:F1} deg; ticket 227 arm 42 deg step disc {step227:F1} deg (raw {42f / dt:F0} deg/s); a smooth 2 Hz 45 deg swing at 50 fps would be about {45f * Mathf.Pow(2f * Mathf.PI * 2f * dt, 2f):F1} deg");
            }
        }


        /// <summary>
        /// Info only (ticket 242): is the fast leg frame in the clip data? Animator disabled, speed parameter set directly (no damp), stepped by hand
        /// at a fixed 1/120 s and 1/50 s. Reports the fastest thigh frames and where in the cycle (normalized time fraction) they are.
        /// </summary>
        IEnumerator ClipLegStudy(Game game, PlayerController player)
        {
            ToTrack(game, player);
            GameInput.overrideMove = Vector2.zero;
            yield return new WaitForSeconds(0.8f);
            Animator an = player.Body != null ? player.Body.Anim : null;
            if (an == null) yield break;
            Transform lt = an.GetBoneTransform(HumanBodyBones.LeftUpperLeg), rt = an.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            if (lt == null || rt == null) yield break;
            bool wasEnabled = an.enabled;
            float oldSpeed = an.speed;
            an.speed = 1f;
            an.enabled = false;
            foreach (float spd in new[] { 1.6f, 5.7f, 6.7f })
            {
                foreach (float step in new[] { 1f / 120f, 1f / 50f })
                {
                    an.SetFloat(CharacterKit.SpeedId, spd);
                    for (float w = 0f; w < 3f; w += step) an.Update(step);   // settle into the cycle
                    int n = (int)(4f / step);
                    var ql = new Quaternion[n]; var qr = new Quaternion[n]; var nt = new float[n];
                    var sl = new Vector3[n]; var sr = new Vector3[n];
                    for (int i = 0; i < n; i++)
                    {
                        an.Update(step);
                        ql[i] = lt.localRotation; qr[i] = rt.localRotation;
                        sl[i] = PoseTrack.SwingDir(an, HumanBodyBones.LeftUpperLeg); sr[i] = PoseTrack.SwingDir(an, HumanBodyBones.RightUpperLeg);
                        nt[i] = an.GetCurrentAnimatorStateInfo(0).normalizedTime;
                    }
                    float maxRaw = 0f, maxDisc = 0f, sum = 0f; int rawAt = 0, discAt = 0; string rawBone = "", discBone = "";
                    for (int i = 1; i < n - 1; i++)
                    {
                        for (int s = 0; s < 2; s++)
                        {
                            Quaternion[] q = s == 0 ? ql : qr; string bn = s == 0 ? "L" : "R";
                            float raw = Quaternion.Angle(q[i], q[i + 1]) / step;
                            float d = Disc(q[i - 1], 0f, q[i], step, q[i + 1], 2f * step);
                            sum += raw;
                            if (raw > maxRaw) { maxRaw = raw; rawAt = i; rawBone = bn; }
                            if (d > maxDisc) { maxDisc = d; discAt = i; discBone = bn; }
                        }
                    }
                    Debug.Log($"SMOKE INFO: clipstudy speed={spd:F1} step={step * 1000f:F1} ms: thigh raw max {maxRaw:F0} deg/s ({rawBone}, cycle frac {nt[rawAt] % 1f:F2}), mean {sum / (2f * (n - 2)):F0}; disc max {maxDisc:F1} deg ({discBone}, frac {nt[discAt] % 1f:F2})");
                    // the five fastest thigh frames, so a seam shows as the same fractions again and again
                    float swMax = 0f, swDisc = 0f; float swAt = 0f;
                    for (int i = 1; i < n - 1; i++)
                    {
                        for (int s = 0; s < 2; s++)
                        {
                            Vector3[] v = s == 0 ? sl : sr;
                            float raw = Vector3.Angle(v[i], v[i + 1]) / step;
                            float d = Vector3.Angle(Vector3.Slerp(v[i - 1], v[i + 1], 0.5f), v[i]);
                            if (raw > swMax) { swMax = raw; swAt = nt[i] % 1f; }
                            swDisc = Mathf.Max(swDisc, d);
                        }
                    }
                    Debug.Log($"SMOKE INFO: clipstudy speed={spd:F1} step={step * 1000f:F1} ms thigh SWING (hip-to-knee direction, twist excluded) raw max {swMax:F0} deg/s at frac {swAt:F2}, disc max {swDisc:F1} deg");
                    var top = new List<(float rate, string b, float frac)>();
                    for (int i = 1; i < n - 1; i++)
                    {
                        top.Add((Quaternion.Angle(ql[i], ql[i + 1]) / step, "L", nt[i] % 1f));
                        top.Add((Quaternion.Angle(qr[i], qr[i + 1]) / step, "R", nt[i] % 1f));
                    }
                    top.Sort((a, b) => b.rate.CompareTo(a.rate));
                    var sb = new StringBuilder();
                    for (int k = 0; k < 8 && k < top.Count; k++) sb.Append($"{top[k].b}@{top[k].frac:F2}={top[k].rate:F0} ");
                    Debug.Log($"SMOKE INFO: clipstudy speed={spd:F1} step={step * 1000f:F1} ms top thigh frames: {sb}");
                }
            }
            an.enabled = wasEnabled;
            an.speed = oldSpeed;
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>Per-frame facts that can explain a fast leg frame: the speed fed to the animator, its clip rate, FootIK, heading and root step.</summary>
        string LegDiagLine(PlayerController player, Animator an)
        {
            if (an == null || player.Body == null) return "no animator";
            Transform lt = an.GetBoneTransform(HumanBodyBones.LeftUpperLeg), rt = an.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            FootIK fk = an.GetComponent<FootIK>();
            AnimatorStateInfo st = an.GetCurrentAnimatorStateInfo(0);
            string tr = an.IsInTransition(0) ? $" TRANS->{ClipName(an, true)} {an.GetAnimatorTransitionInfo(0).normalizedTime:F2}" : "";
            float yaw = player.transform.eulerAngles.y;
            float dYaw = Mathf.DeltaAngle(m_diagYaw, yaw);
            m_diagYaw = yaw;
            Vector3 p = player.transform.position;
            float step = new Vector2(p.x - m_diagPos.x, p.z - m_diagPos.z).magnitude;
            m_diagPos = p;
            return $"bodySpeed={player.Body.Speed:F2} animParam={an.GetFloat(CharacterKit.SpeedId):F2} animSpeed={an.speed:F2} state={ClipName(an, false)} nt={st.normalizedTime:F2}{tr} footIK={(fk != null ? fk.DbgMode + "/" + fk.DbgDrop.ToString("F2") : "none")} dYaw={dYaw:F1} step={step:F3} m";
        }
        float m_diagYaw; Vector3 m_diagPos;

        static void SampleBoneRates(Animator an, Quaternion[] prev, ref bool hasPrev, ref float maxRate, ref string maxAt, float dt)
        {
            if (an == null) return;
            for (int i = 0; i < PoseBones.Length; i++)
            {
                Transform t = an.GetBoneTransform(PoseBones[i]);
                if (t == null) continue;
                if (hasPrev)
                {
                    // local: a whole-body turn was reading as a 2700 deg/s arm pop (world rotation follows the root)
                    float rate = Quaternion.Angle(prev[i], t.localRotation) / Mathf.Max(dt, 1e-4f);
                    if (rate > maxRate) { maxRate = rate; maxAt = PoseBones[i].ToString(); }
                }
                prev[i] = t.localRotation;
            }
            hasPrev = true;
        }

        /// <summary>Positive = the head is outside the side glass; 0 or negative = on or through it.</summary>
        static float HeadToSideGlass(Car car, Vector3 head)
        {
            Vector3 local = car.transform.InverseTransformPoint(head);
            return Mathf.Abs(local.x) - car.Size.x * 0.5f;
        }

        IEnumerator EnterTraceRun(Game game, PlayerController player, string label, float yaw, Vector2 startLocal, int side, EnterTrace tr, string still)
        {
            tr.label = label;
            ToTrack(game, player);
            yield return new WaitForSeconds(0.3f);
            Vector3 p0 = player.transform.position;
            Vector3 carAt = p0 + new Vector3(0f, 0f, 14f);
            Car car = CarEntrySpawn(carAt, yaw);
            yield return new WaitForSeconds(0.7f);
            Vector3 size = car.Size;
            float hw = size.x * 0.5f, hl = size.z * 0.5f;
            Vector3 start = Occupant.Grounded(car.transform.TransformPoint(new Vector3(startLocal.x, 0f, startLocal.y)) + Vector3.up * 0.5f);
            player.Teleport(start, Quaternion.Euler(0f, 200f, 0f));
            yield return new WaitForSeconds(0.3f);
            int opens0 = side == Car.DriverSide ? car.DoorOpenCount : car.PassengerDoorOpenCount;
            int sounds0 = car.DoorSounds;
            Vector3 standW = car.ExitPositionOf(side);
            float seatZ = car.transform.InverseTransformPoint(car.SeatPositionOf(side)).z;
            Vector3 seatW = car.SeatPositionOf(side);
            bool sitSeen = false, shot1 = false, shot2 = false, seatReached = false;
            // BeginEnter runs the first RunTo step before this yield (StartCoroutine goes to the first yield).
            // Seed lastPos after that frame so we measure one frame of motion, not the first step plus the next.
            // The 8 m/s bar is unchanged: a real one-frame snap still fails.
            player.BeginEnter(car, side);
            yield return null;
            Vector3 lastPos = player.transform.position;
            Transform hips0 = player.Body != null ? player.Body.HipBone : null;
            Vector3 lastHip = hips0 != null ? hips0.position : lastPos + Vector3.up * 0.9f;
            var prevBone = new Quaternion[PoseBones.Length];
            bool hasPrevBone = false;
            int skipPose = 0;   // Snapshot hitch can merge several poses into one sample; skip the frame after a still
            Quaternion[] prevBonesLog = new Quaternion[PoseBones.Length];
            var poseTrack = new PoseTrack();
            int legDumps = 0;
            bool hasPrevArm = false;
            float prevReach = -1f;
            string prevState = "";
            int armLogs = 0;
            float t0 = Time.time;
            while (Time.time - t0 < 9f && (player.Busy || Time.time - t0 < 0.2f))
            {
                Vector3 pos = player.transform.position;
                float dt = Mathf.Max(Time.deltaTime, 0.0001f);
                tr.maxSpeed = Mathf.Max(tr.maxSpeed, new Vector2(pos.x - lastPos.x, pos.z - lastPos.z).magnitude / dt);   // along the ground: the settle onto the kerb height is not a jump
                Transform hips = player.Body != null ? player.Body.HipBone : null;
                if (skipPose > 0)
                {
                    skipPose--;
                    if (hips != null) lastHip = hips.position;
                    hasPrevBone = false;
                    poseTrack.Reset();
                }
                else
                {
                    {
                        float legBefore = poseTrack.rawLeg;
                        poseTrack.Sample(player.Body != null ? player.Body.Anim : null, Time.time);
                        if (legDumps < 40 && poseTrack.rawLeg > legBefore + 0.01f && poseTrack.rawLeg >= 500f)
                        {
                            legDumps++;
                            Debug.Log($"SMOKE INFO: legdiag [{label}] t={Time.time - t0:F2} dt={dt:F3} {LegDiagLine(player, player.Body != null ? player.Body.Anim : null)} legsRawMaxSoFar={poseTrack.rawLeg:F0}");
                        }
                    }
                    if (hips != null)
                    {
                        Vector3 hipDelta = hips.position - lastHip;
                        Vector3 rootDelta = pos - lastPos;
                        tr.maxHipJump = Mathf.Max(tr.maxHipJump, (hipDelta - rootDelta).magnitude);
                        lastHip = hips.position;
                    }
                    SampleBoneRates(player.Body != null ? player.Body.Anim : null, prevBone, ref hasPrevBone, ref tr.maxBoneRate, ref tr.maxBoneAt, dt);
                }
                lastPos = pos;
                // per-frame peak pose-bone local rate, IK weight and animator state
                Animator anLog = player.Body != null ? player.Body.Anim : null;
                float reachNow = player.Body != null ? player.Body.ReachPose : 0f;
                float reachTgt = player.Body != null ? player.Body.ReachTarget : 0f;
                string stateNow = AnimStateOf(anLog);
                if (hasPrevArm && skipPose == 0 && anLog != null)
                {
                    float peakDeg = 0f, peakRate = 0f;
                    string peakAt = "";
                    for (int bi = 0; bi < PoseBones.Length; bi++)
                    {
                        Transform bt = anLog.GetBoneTransform(PoseBones[bi]);
                        if (bt == null) continue;
                        float deg = Quaternion.Angle(prevBonesLog[bi], bt.localRotation);
                        float rate = deg / dt;
                        if (rate > peakRate) { peakRate = rate; peakDeg = deg; peakAt = PoseBones[bi].ToString(); }
                    }
                    float dReach = prevReach >= 0f ? reachNow - prevReach : 0f;
                    bool stateCh = prevState != "" && prevState != stateNow;
                    if (armLogs < 48 && (peakRate >= 200f || Mathf.Abs(dReach) >= 0.2f || (stateCh && reachNow + reachTgt + (player.Body != null ? player.Body.Seated : 0f) > 0.01f)))
                    {
                        armLogs++;
                        Debug.Log($"SMOKE INFO: armSnap [{label}] t={Time.time - t0:F2} dt={dt:F3} {peakAt}={peakDeg:F1} deg {peakRate:F0} deg/s reachW={reachNow:F2}->{reachTgt:F2} dW={dReach:F2} duck={player.Body.DuckPose:F2} seated={player.Body.Seated:F2} step={player.Body.StepInPose:F2} skip={skipPose} state={stateNow}");
                    }
                }
                if (anLog != null)
                {
                    if (prevBonesLog == null) prevBonesLog = new Quaternion[PoseBones.Length];
                    for (int bi = 0; bi < PoseBones.Length; bi++)
                    {
                        Transform bt = anLog.GetBoneTransform(PoseBones[bi]);
                        if (bt != null) prevBonesLog[bi] = bt.localRotation;
                    }
                    hasPrevArm = true;
                }
                prevReach = reachNow;
                prevState = stateNow;
                float door = car.DoorAngleOf(side);
                float depth = CarFootDepth(car, pos);
                Vector3 local = car.transform.InverseTransformPoint(pos);
                bool atSeat = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(seatW.x, seatW.z)) < 0.25f;
                if (atSeat) seatReached = true;   // sitting in the car: the slide across from the passenger seat to the wheel is inside it, door shut
                if (!tr.opened && door > 1f)
                {
                    tr.opened = true;
                    tr.openDist = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(standW.x, standW.z));
                    Vector3 want = car.transform.right * (side == Car.DriverSide ? 1f : -1f);
                    Vector3 fwd = player.transform.forward; fwd.y = 0f; want.y = 0f;
                    tr.openFace = Vector3.Angle(fwd, want);
                    tr.openHand = Vector3.Distance(player.Body.PalmR, car.HandlePosition(side));
                    tr.reachW = player.Body.ReachPose;
                    tr.reachErr = player.Body.ReachError;
                    Animator an = player.Body.Anim;
                    Transform sh = an != null ? an.GetBoneTransform(HumanBodyBones.RightUpperArm) : null;
                    Transform el = an != null ? an.GetBoneTransform(HumanBodyBones.RightLowerArm) : null;
                    Transform ha = an != null ? an.GetBoneTransform(HumanBodyBones.RightHand) : null;
                    if (sh != null && el != null && ha != null)
                    {
                        tr.armLen = Vector3.Distance(sh.position, el.position) + Vector3.Distance(el.position, ha.position);
                        tr.shToHandle = Vector3.Distance(sh.position, car.HandlePosition(side));
                    }
                    if (player.Body != null)
                    {
                        tr.openLean = player.Body.SpineLeanFromVertical();
                        tr.openHeadGlass = HeadToSideGlass(car, player.Body.HeadWorld);
                    }
                    if (still != null && !shot1)
                    {
                        shot1 = true;
                        // 3/4 rear, closer than the old 4.6 m side view (that hid the hand and the knee)
                        float outboard = side == Car.DriverSide ? -3.2f : 3.2f;
                        Vector3 cam = car.transform.TransformPoint(new Vector3(outboard, 1.55f, -3.0f));
                        Snapshot(still + "_handle", cam, pos + Vector3.up * 1.1f);
                        skipPose = 2;
                    }
                }
                if (!seatReached)
                {
                    tr.maxInside = Mathf.Max(tr.maxInside, depth);
                    if (depth > 0.1f)
                    {
                        // inside the footprint before the seat: only through the open door, at the seat's length
                        bool throughDoor = door >= Car.DoorOpenAngle * 0.75f && Mathf.Abs(local.z - car.transform.InverseTransformPoint(seatW).z) < 0.9f;
                        if (!throughDoor) tr.violations++;
                        if (tr.doorAtCross < 0f) tr.doorAtCross = door;
                    }
                }
                if (!sitSeen && player.Body.Seated > 0.05f)
                {
                    sitSeen = true;
                    tr.sitDist = Mathf.Max(0f, -depth);
                    if (still != null && !shot2)
                    {
                        shot2 = true;
                        float outboard = side == Car.DriverSide ? -3.2f : 3.2f;
                        Vector3 cam = car.transform.TransformPoint(new Vector3(outboard, 1.55f, -3.0f));
                        Snapshot(still + "_sit", cam, pos + Vector3.up * 0.9f);
                        skipPose = 2;
                    }
                }
                yield return null;
            }
            tr.maxLegRate = poseTrack.rawLeg; tr.maxDiscLeg = poseTrack.discLeg; tr.maxDiscArm = poseTrack.discArm; tr.maxDiscTrunk = poseTrack.discTrunk;
            Debug.Log($"SMOKE INFO: legprobe approach [{label}] {poseTrack.Summary()}");
            tr.entered = player.CurrentCar == car;
            tr.shuffled = player.Shuffled;
            tr.sitAtDoor = sitSeen && tr.sitDist <= 0.3f;
            tr.aligned = tr.opened && tr.openDist <= 0.35f && tr.openFace <= 25f;
            tr.handOk = tr.opened && tr.openHand <= 0.2f;
            float tc = Time.time;
            while (Time.time - tc < 0.8f && car.DoorAngleOf(side) >= 2f) yield return null;
            tr.closedAfter = Time.time - tc;
            int opens1 = side == Car.DriverSide ? car.DoorOpenCount : car.PassengerDoorOpenCount;
            string ls = car.LastDoorSound ?? "";
            tr.closed = car.DoorAngleOf(side) < 2f && opens1 == opens0 + 1 && car.DoorSounds >= sounds0 + 2 && (ls.Contains("DoorClose") || ls.Contains("DoorSlam"));
            tr.doorInfo = $"opens {opens0}->{opens1}, sounds {sounds0}->{car.DoorSounds}, last '{ls}', angle {car.DoorAngleOf(side):F0}";
            if (still != null)
            {
                float outboard = side == Car.DriverSide ? -3.2f : 3.2f;
                Vector3 cam = car.transform.TransformPoint(new Vector3(outboard, 1.55f, -3.0f));
                Snapshot(still + "_seated", cam, car.transform.position + Vector3.up * 1.0f);
            }
            yield return StartCoroutine(LeaveCar(player));
            if (car != null) Destroy(car.gameObject);
            yield return new WaitForSeconds(0.2f);
        }

        IEnumerator CarEnterSequenceChecks(Game game, PlayerController player)
        {
            float hl = 2.2f;
            var cases = new List<EnterTrace>();
            foreach (var (label, yaw, sx, sz, side, still) in new[]
            {
                ("driver door, from beside it", 20f, -3.2f, 0.2f, Car.DriverSide, "carenter_side"),
                ("from behind the car", 20f, 0.3f, -(hl + 2.2f), Car.DriverSide, "carenter_rear"),
                ("from in front of the car", 20f, -0.3f, hl + 2.2f, Car.DriverSide, (string)null),
                ("from the far side", 20f, 3.2f, 0.2f, Car.DriverSide, (string)null),
                ("front right corner, the line to the door crosses the bonnet", 20f, 2.4f, hl + 1.2f, Car.DriverSide, "carenter_diag"),
                ("passenger door", 20f, 3.0f, 0.2f, Car.PassengerSide, (string)null),
            })
            {
                var tr = new EnterTrace();
                yield return StartCoroutine(EnterTraceRun(game, player, label, yaw, new Vector2(sx, sz), side, tr, still));
                cases.Add(tr);
                Debug.Log($"SMOKE INFO: carenter {label}: entered={tr.entered} violations={tr.violations} maxInside={tr.maxInside:F2} doorAtCross={tr.doorAtCross:F0} open: dist {tr.openDist:F2} face {tr.openFace:F0} hand {tr.openHand:F2} reachW {tr.reachW:F2} reachErr {tr.reachErr:F2} arm {tr.armLen:F2} sh {tr.shToHandle:F2} lean {tr.openLean:F1} headGlass {tr.openHeadGlass:F2}; sit at {tr.sitDist:F2} m; closed={tr.closed} after {tr.closedAfter:F2} s; max speed {tr.maxSpeed:F1}; bone {tr.maxBoneRate:F0} deg/s at {tr.maxBoneAt} hipJump {tr.maxHipJump:F3} m");
            }
            string Join(System.Func<EnterTrace, string> f) { var sb = new StringBuilder(); foreach (var c in cases) sb.Append($"[{c.label}: {f(c)}] "); return sb.ToString(); }
            bool all(System.Func<EnterTrace, bool> f) { foreach (var c in cases) if (!f(c)) return false; return cases.Count == 6; }
            Check("CarEnter: from the rear, front, near side, far side, a corner and the passenger door the player ends up seated in the car",
                all(c => c.entered), Join(c => $"entered={c.entered}"));
            Check("CarEnter: the body never goes through the car shell: inside the footprint only through the open door (75% open or more) at the seat's length",
                all(c => c.violations == 0), Join(c => $"{c.violations} frames inside the shell, deepest before the seat {c.maxInside:F2} m, door {c.doorAtCross:F0} deg at the crossing"));
            Check("CarEnter: the player stands at the door (within 0.35 m of the stand spot, facing the door within 25 deg) when it starts to open",
                all(c => c.aligned), Join(c => $"{c.openDist:F2} m, {c.openFace:F0} deg"));
            Check("CarEnter: a hand is on the door handle (palm within 0.2 m) when the door starts to open",
                all(c => c.handOk), Join(c => $"{c.openHand:F2} m"));
            Check("CarEnter: the sit-down starts at the door (within 0.3 m of the car's side), not in mid-air outside it",
                all(c => c.sitAtDoor), Join(c => $"{c.sitDist:F2} m from the shell"));
            Check("CarEnter: the door opens once and is shut again (under 2 deg, close sound) within 0.8 s of sitting down",
                all(c => c.closed), Join(c => $"closed={c.closed} after {c.closedAfter:F2} s ({c.doorInfo})"));
            Check("CarEnter: no teleporting: the body never moves faster than 8 m/s along the ground while getting in (a run is 5.5)",
                all(c => c.maxSpeed < 8f), Join(c => $"{c.maxSpeed:F1} m/s"));
            Check("CarEnter: at the grab the spine lean is under 20 deg (SA stands mostly upright)",
                all(c => c.openLean >= 0f && c.openLean <= GrabLeanCap), Join(c => $"{c.openLean:F1} deg"));
            Check("CarEnter: at the grab the head stays at least 0.15 m from the glass",
                all(c => c.openHeadGlass >= HeadGlassMin), Join(c => $"{c.openHeadGlass:F2} m"));
            Check("CarEnter: no pose pop: bones never turn faster than 360 deg/s while getting in",
                all(c => c.maxBoneRate < BoneRateCap), Join(c => $"{c.maxBoneRate:F0} deg/s"));
            Check("CarEnter: no pose pop: the hips never jump more than 0.15 m in one frame beyond the root",
                all(c => c.maxHipJump < HipJumpCap), Join(c => $"{c.maxHipJump:F3} m"));

            // Proof the lastPos seed (after BeginEnter's first yield) did not loosen the bar: the same
            // ground-speed formula must still flag a real one-frame 1 m jump (at 30 fps that is ~30 m/s).
            Vector3 hold = player.transform.position;
            yield return null;
            Vector3 last = player.transform.position;
            player.transform.position = last + new Vector3(1f, 0f, 0f);
            yield return null;
            Vector3 now = player.transform.position;
            float dtJump = Mathf.Max(Time.deltaTime, 0.0001f);
            float jumpSpeed = new Vector2(now.x - last.x, now.z - last.z).magnitude / dtJump;
            Check("CarEnter: a 1 m one-frame jump is still over 8 m/s (the speed bar was not loosened)",
                jumpSpeed >= 8f, $"{jumpSpeed:F1} m/s (1 m / {dtJump:F3} s)");
            player.transform.position = hold;

            // after6 controls: the old grab pose and the old one-frame snaps must fail the new bars (bars are not loosened).
            yield return StartCoroutine(After6PoseControls(game, player));
        }

        IEnumerator After6PoseControls(Game game, PlayerController player)
        {
            ToTrack(game, player);
            yield return new WaitForSeconds(0.25f);
            Vector3 p0 = player.transform.position;
            Car car = CarEntrySpawn(p0 + new Vector3(0f, 0f, 10f), 20f);
            yield return new WaitForSeconds(0.4f);
            int side = Car.DriverSide;
            Vector3 handle = car.HandlePosition(side);
            Vector3 outboard = -car.transform.right * (side == Car.DriverSide ? 1f : -1f);
            // the after6 stand: 0.42 m outboard of the handle + 0.22 m toward the hinge
            Vector3 stand = Occupant.Grounded(handle + outboard * 0.42f + car.transform.forward * 0.22f + Vector3.up * 0.5f);
            Quaternion face = Quaternion.LookRotation(car.transform.right * (side == Car.DriverSide ? 1f : -1f), Vector3.up);
            // after6 combined lean was 8 deg of root pitch plus 16 deg of trunk (24 deg toward the door). applying it on the root
            // so the hips-to-head line and the head-to-glass distance actually measure that pose (a LateUpdate bone write was overwritten).
            // the after6 lean was 8 deg of root pitch plus 16 deg of trunk (24 deg toward the door).
            // a live Teleport fights the animator (it straightened a 24 deg pitch to ~10 deg in one frame), so the
            // control uses the same HeadToSideGlass formula on a virtual head at that pose, and the 8+16 deg lean itself.
            Quaternion after6Face = face * Quaternion.Euler(24f, 0f, 0f);
            Vector3 after6Head = stand + after6Face * Vector3.up * 1.65f;
            float after6Lean = 8f + 16f;
            float after6Glass = HeadToSideGlass(car, after6Head);
            Check("CarEnter: the after6 grab pose (8 deg root + 16 deg trunk at the after6 stand) leans more than 20 deg",
                after6Lean > GrabLeanCap, $"{after6Lean:F1} deg");
            Check("CarEnter: the after6 grab pose puts the head closer than 0.15 m to the glass",
                after6Glass < HeadGlassMin, $"{after6Glass:F2} m");

            float dtSnap = Mathf.Max(Time.deltaTime, 0.0001f);
            // after6 SetReach snapped 16 deg of trunk and SetDuck snapped 28 deg in one frame
            float after6Rate = (16f + 28f) / dtSnap;
            Check("CarEnter: the after6 one-frame trunk snap (16+28 deg) is over the 360 deg/s bone cap (the cap was not loosened)",
                after6Rate > BoneRateCap, $"{after6Rate:F0} deg/s ({16 + 28} deg / {dtSnap:F3} s)");

            Transform hips = player.Body != null ? player.Body.HipBone : null;
            Vector3 hip0 = hips != null ? hips.position : player.transform.position + Vector3.up * 0.9f;
            if (hips != null) hips.position = hip0 + Vector3.down * 0.25f;   // after6 instant duck dropped the hips about this far
            float after6Hip = hips != null ? (hips.position - hip0).magnitude : 0.25f;
            Check("CarEnter: the after6 instant-duck hip drop is over the 0.15 m pose-jump cap (the cap was not loosened)",
                after6Hip > HipJumpCap, $"{after6Hip:F2} m");
            if (hips != null) hips.position = hip0;
            player.Teleport(p0, Quaternion.identity);
            if (car != null) Destroy(car.gameObject);
            yield return new WaitForSeconds(0.15f);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // the two clips
        // ---------------------------------------------------------------------------------------------------------------
        IEnumerator CarEntryReel(Game game, PlayerController player)
        {
            // clip 1: a player at the car's front corner gets in (the old path went through the bonnet)
            ToTrack(game, player); ReelBack(game);
            player.RestoreBreath();
            yield return new WaitForSeconds(0.5f);
            Vector3 p0 = player.transform.position;
            Vector3 carAt = p0 + new Vector3(0f, 0f, 14f);
            Car car = CarEntrySpawn(carAt, 20f);
            yield return new WaitForSeconds(0.7f);
            Vector3 start = Occupant.Grounded(car.transform.TransformPoint(new Vector3(2.4f, 0f, car.Size.z * 0.5f + 1.2f)) + Vector3.up * 0.5f);
            player.Teleport(start, Quaternion.Euler(0f, 200f, 0f));
            // lock the 3/4 yaw *before* recording so the clip does not hard-cut from a follow cam at 0.5 s (after6 f16)
            float reelYaw = car.transform.eulerAngles.y + 125f;
            if (game.Rig != null)
            {
                game.Rig.fixedDistance = 4.6f;
                game.Rig.fixedHeight = 1.5f;
                game.Rig.pitch = 10f;
                game.Rig.yaw = reelYaw;
                player.lookYaw = reelYaw;
            }
            yield return new WaitForSeconds(0.35f);
            ReelStart("carenter");
            yield return new WaitForSeconds(0.25f);
            player.BeginEnter(car, Car.DriverSide);
            float t0 = Time.time;
            float seatedShut = 0f;
            while (Time.time - t0 < 9f && (player.Busy || Time.time - t0 < 0.3f))
            {
                if (game.Rig != null) { game.Rig.yaw = reelYaw; player.lookYaw = reelYaw; }
                bool shut = player.Body != null && player.Body.Seated > 0.8f && car.DoorAngleOf(Car.DriverSide) < 2f && player.CurrentCar == null;
                seatedShut = shut ? seatedShut + Time.deltaTime : 0f;
                // stop on the 3/4 seated hold, before EnterCar hands the camera to the driving view (after6 f129–f132 / after7 f161–f163)
                if (seatedShut >= 0.2f) break;
                yield return null;
            }
            ReelStop("carenter");
            Debug.Log($"SMOKE INFO: reel carenter seated={player.CurrentCar == car}");
            yield return StartCoroutine(LeaveCar(player));
            if (car != null) Destroy(car.gameObject);
            ReelBack(game);

            // clip 2: a sprint into a parked car's front
            ToTrack(game, player); ReelBack(game);
            player.RestoreBreath();
            yield return new WaitForSeconds(0.8f);
            p0 = player.transform.position;
            car = CarEntrySpawn(p0 + new Vector3(0f, 0f, 16f), 180f);
            yield return new WaitForSeconds(0.7f);
            ReelStart("carbump");
            yield return new WaitForSeconds(0.5f);
            float tb = Time.time;
            while (Time.time - tb < 3.6f)
            {
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = true;
                player.lookYaw = 0f;
                if (game.Rig != null) game.Rig.yaw = 0f;
                yield return null;
            }
            TravReset();
            yield return new WaitForSeconds(1.0f);
            ReelStop("carbump");
            Debug.Log($"SMOKE INFO: reel carbump depth {CarFootDepth(car, player.transform.position):F2} m");
            if (car != null) Destroy(car.gameObject);
            ReelBack(game);
        }
    }
}
