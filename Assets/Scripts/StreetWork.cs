using System.Collections;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// A player job: offer services for money. The client is always an adult. The player must lead them
    /// out of public view (an alley or similarly secluded spot, with a line-of-sight and witness check).
    /// Business always fades to black with suggestive audio and no hurt sounds — never a sex act on screen.
    /// Risks: an undercover cop, a robbery, or a rival worker. Gated by Mature nudity.
    /// </summary>
    public static class StreetWork
    {
        public enum Result { None, Paid, Cop, Robbery, Rival }

        public static bool Soliciting
        {
            get => s_soliciting && PedMature.Enabled;
            set => s_soliciting = value && PedMature.Enabled;
        }

        public static bool Busy => s_client != null;
        public static Pedestrian Client => s_client;
        public static Result LastResult { get; private set; }
        public static int Jobs, Paid, Busts, Robberies, Rivals, BlockedPublic;
        public static int LastPay { get; private set; }
        public static string Prompt { get; private set; }

        static bool s_soliciting;
        static Pedestrian s_client;
        static bool s_undercover, s_willRob, s_rival;
        static bool? s_testSecluded;
        static Result? s_force;

        /// <summary>Tests may pin seclusion or the outcome without walking the city.</summary>
        public static void SetTestSecluded(bool? secluded) { s_testSecluded = secluded; }
        public static void ForceNext(Result result) { s_force = result == Result.None ? (Result?)null : result; }
        public static void ResetJob()
        {
            s_client = null;
            Prompt = null;
            s_undercover = s_willRob = s_rival = false;
        }

        public static int Quote(Lifestyle life)
        {
            if (life == null) return 40;
            float pay = 35f + life.Appeal * 1.15f + life.Muscle * 0.35f + life.Strength * 0.25f - life.Fat * 0.35f;
            return Mathf.Clamp(Mathf.RoundToInt(pay), 15, 250);
        }

        public static bool IsAdultClient(Pedestrian p)
        {
            if (p == null || p.Dead || p.state == Pedestrian.State.Attack) return false;
            PedLife life = p.GetComponent<PedLife>();
            if (life != null && (!life.IsAdult || life.Look == PedLook.Cop || life.Look == PedLook.Elderly))
                return false;
            // every current pedestrian archetype is an adult; cops and the elderly are not clients
            return life == null || life.IsAdult;
        }

        public static Pedestrian Target(PlayerController player)
        {
            Pedestrians people = Pedestrians.Instance;
            if (people == null || player == null) return null;
            Pedestrian best = people.InFront(player.transform.position, player.transform.forward, 2.6f);
            if (best == null || !IsAdultClient(best)) return null;
            return best;
        }

        public static bool OnRoad(Vector3 p)
        {
            for (int i = 0; i <= CityBuilder.Blocks; i++)
            {
                float c = CityBuilder.RoadCentre(i);
                float half = CityBuilder.RoadWidth * 0.5f + 0.5f;
                if (Mathf.Abs(p.x - c) < half || Mathf.Abs(p.z - c) < half) return true;
            }
            return false;
        }

        public static int Witnesses(Vector3 at, Pedestrian exclude)
        {
            int n = 0;
            Pedestrians crowd = Pedestrians.Instance;
            if (crowd == null) return 0;
            Vector3 a = at + Vector3.up * 1.5f;
            foreach (Pedestrian p in crowd.All)
            {
                if (p == null || p == exclude || p.Dead) continue;
                if (Vector3.Distance(p.transform.position, at) > 20f) continue;
                Vector3 b = p.transform.position + Vector3.up * 1.5f;
                if (Physics.Linecast(a, b, ~0, QueryTriggerInteraction.Ignore)) continue;
                n++;
            }
            return n;
        }

        public static bool IsSecluded(Vector3 at, Pedestrian client)
        {
            if (s_testSecluded.HasValue) return s_testSecluded.Value;
            if (OnRoad(at)) return false;
            // an alley or courtyard: not on the carriageway, and walls or buildings close on enough sides
            int walls = 0;
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                if (Physics.Raycast(at + Vector3.up * 1.2f, dir, 7f, ~0, QueryTriggerInteraction.Ignore))
                    walls++;
            }
            if (walls < 3) return false;
            return Witnesses(at, client) == 0;
        }

        public static bool Offer(Pedestrian p)
        {
            if (!PedMature.Enabled || !Soliciting || p == null || !IsAdultClient(p)) return false;
            if (s_client != null) return false;
            Game game = Game.Instance;
            if (game == null || game.Life == null || game.Life.InDate) return false;
            s_client = p;
            Result forced = s_force ?? Result.None;
            s_force = null;
            s_undercover = forced == Result.Cop || (forced == Result.None && Random.value < 0.08f);
            s_willRob = forced == Result.Robbery || (forced == Result.None && !s_undercover && Random.value < 0.10f);
            s_rival = forced == Result.Rival || (forced == Result.None && !s_undercover && !s_willRob && Random.value < 0.06f);
            p.Say("Voice/Chatter");
            if (game.Hud != null)
                game.Hud.Toast("Lead them out of sight. An alley will do.");
            return true;
        }

        /// <summary>Returns true when this consumed the use button this frame.</summary>
        public static bool Tick(Lifestyle life, PlayerController player)
        {
            Prompt = null;
            if (life == null || player == null) return false;
            if (!PedMature.Enabled)
            {
                if (s_client != null) ResetJob();
                return false;
            }

            if (s_client != null && (s_client.Dead || s_client == null))
            {
                ResetJob();
                return false;
            }

            if (s_client != null)
            {
                // walk the client with you
                Vector3 behind = player.transform.position - player.transform.forward * 1.15f;
                behind.y = s_client.transform.position.y;
                s_client.transform.position = Vector3.MoveTowards(s_client.transform.position, behind, 3.2f * Time.deltaTime);
                Vector3 face = player.transform.position - s_client.transform.position; face.y = 0f;
                if (face.sqrMagnitude > 0.01f) s_client.transform.rotation = Quaternion.LookRotation(face.normalized);
                s_client.Hold(0.3f);

                if (s_rival)
                {
                    s_rival = false;
                    Rivals++;
                    LastResult = Result.Rival;
                    PedLife life2 = s_client.GetComponent<PedLife>();
                    // a nearby thug starts a fight instead of a fade
                    Pedestrian rival = FindRival(player.transform.position, s_client);
                    if (rival != null)
                    {
                        PedLife.TriggerGangHostile(rival, player);
                        if (Game.Instance != null && Game.Instance.Hud != null)
                            Game.Instance.Hud.Toast("A rival wants this corner.");
                    }
                    ResetJob();
                    return false;
                }

                bool hidden = IsSecluded(player.transform.position, s_client);
                if (!hidden)
                {
                    Prompt = "Lead them out of public view (an alley, no witnesses).";
                    if (GameInput.UseDown)
                    {
                        BlockedPublic++;
                        if (Game.Instance != null && Game.Instance.Hud != null)
                            Game.Instance.Hud.Toast("Too many eyes. Find an alley.");
                        return true;
                    }
                    return false;
                }

                Prompt = "Press " + (GameInput.PadConnected ? "X" : "E") + " to handle business (fade to black).";
                if (GameInput.UseDown)
                {
                    life.StartCoroutine(RunJob(life, player, s_client));
                    return true;
                }
                return false;
            }

            if (!Soliciting || life.InDate || player.CurrentCar != null) return false;
            Pedestrian t = Target(player);
            if (t == null) return false;
            Prompt = "Press " + (GameInput.PadConnected ? "X" : "E") + " to offer services  ($" + Quote(life) + ")";
            if (GameInput.UseDown)
            {
                Offer(t);
                return true;
            }
            return false;
        }

        static Pedestrian FindRival(Vector3 at, Pedestrian exclude)
        {
            Pedestrians crowd = Pedestrians.Instance;
            if (crowd == null) return null;
            foreach (Pedestrian p in crowd.All)
            {
                if (p == null || p == exclude || p.Dead) continue;
                PedLife l = p.GetComponent<PedLife>();
                if (l != null && (l.Temper == PedTemper.Thug || l.Gang) && Vector3.Distance(p.transform.position, at) < 25f)
                    return p;
            }
            foreach (Pedestrian p in crowd.All)
                if (p != null && p != exclude && !p.Dead) return p;
            return null;
        }

        static IEnumerator RunJob(Lifestyle life, PlayerController player, Pedestrian client)
        {
            Jobs++;
            s_client = client;
            bool cop = s_undercover;
            bool rob = s_willRob;
            player.Frozen = true;
            // HARD RULE: the act is never shown. The screen goes black, then suggestive audio only.
            for (float t = 0f; t < 1f; t += Time.deltaTime * 1.5f) { life.SetFade(t); yield return null; }
            life.SetFade(1f);

            if (cop)
            {
                // bust: no scene, no pay
                Busts++;
                LastResult = Result.Cop;
                if (Game.Instance != null && Game.Instance.Me != null)
                    Game.Instance.Me.AddHeat("Soliciting", 2, 20f);
                if (client != null) client.Say("Voice/Cop");
            }
            else
            {
                if (client != null) client.gameObject.SetActive(false);
                IntimateScene scene = IntimateScene.Play(player.transform.position, false, 10f, 1f);
                life.NoteScene(scene);
                while (scene != null && !scene.Finished) yield return null;
                if (client != null)
                {
                    client.gameObject.SetActive(true);
                    if (Pedestrians.Instance != null) Pedestrians.Instance.Place(client, player.transform.position);
                }
                if (rob)
                {
                    Robberies++;
                    LastResult = Result.Robbery;
                    int take = Mathf.Min(Game.Instance.Me.Money, Mathf.Max(20, Quote(life) / 2));
                    Game.Instance.Me.TrySpend(take);
                    if (client != null)
                    {
                        client.mood = Pedestrian.Mood.Aggressive;
                        client.StartAttack(6f);
                    }
                    if (Game.Instance.Hud != null)
                        Game.Instance.Hud.Toast("They took $" + take + " and ran.");
                }
                else
                {
                    int pay = Quote(life);
                    Game.Instance.Me.Earn(pay);
                    LastPay = pay;
                    Paid++;
                    LastResult = Result.Paid;
                    if (Game.Instance.Hud != null)
                        Game.Instance.Hud.Toast("You made $" + pay + ".");
                }
            }

            for (float t = 1f; t > 0f; t -= Time.deltaTime * 1.5f) { life.SetFade(t); yield return null; }
            life.SetFade(0f);
            player.Frozen = false;
            ResetJob();
        }

        /// <summary>Tests start the fade job at the current position without needing a use-press.</summary>
        public static IEnumerator PlayForTest(Lifestyle life, PlayerController player, Pedestrian client, Result forced)
        {
            ForceNext(forced);
            s_client = client;
            s_undercover = forced == Result.Cop;
            s_willRob = forced == Result.Robbery;
            s_rival = forced == Result.Rival;
            return RunJob(life, player, client);
        }

        public static readonly string[] WrittenLines =
        {
            "Lead them out of sight. An alley will do.",
            "Too many eyes. Find an alley.",
            "A rival wants this corner.",
            "You just got paid.",
            "It was a cop.",
            "They took your money and ran.",
        };
    }
}
