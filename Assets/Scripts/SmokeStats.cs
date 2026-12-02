using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Body stats (PC_ONLY=stats): the weights build muscle and strength and the real fists hit harder for it (twice
    /// as hard fully built and trained), the stats screen's sprint and lung figures are the ones the game really uses,
    /// hunger grows by the hour, going hungry burns fat before muscle, starving drains health and eating ends it,
    /// strength and hunger save and load (old saves still load), and I opens and closes the stats screen (picture).
    /// </summary>
    public partial class SmokeTest
    {
        IEnumerator StatsChecks(Game game, PlayerController player)
        {
            Lifestyle life = game.Life;
            Pedestrians people = game.People;
            Camera cam = Camera.main;
            game.Me.Earn(500);
            player.health = player.maxHealth = 100f;
            player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            yield return null;

            // ---- weights build muscle and strength ----
            life.SetBody(0f, 0f, 0f, 0f, 20f, false);
            float meleeWeak = life.MeleeFactor;
            // the same training as before the port (a 6-rep session, then the 4 measured reps); the 6 were on the
            // bench, which comes with the bench-press PR, so here they are on the weights
            life.Begin(life.Find(Lifestyle.Kind.Weights));
            yield return StartCoroutine(Workout(life, 6));
            life.End();
            life.Begin(life.Find(Lifestyle.Kind.Weights));
            float m0 = life.Muscle, s0 = life.Strength;
            yield return StartCoroutine(Workout(life, 4));
            life.End();
            Check("weights build muscle and strength", life.Muscle > m0 + 2f && life.Strength > s0 + 2.5f, $"muscle {m0:F1}->{life.Muscle:F1} strength {s0:F1}->{life.Strength:F1}");
            Check("training raises punch power", life.MeleeFactor > meleeWeak + 0.08f, $"x{meleeWeak:F2}->x{life.MeleeFactor:F2}");

            // ---- the real fists (Melee): a jab untrained and fully trained ----
            {
                Melee fists = player.Fists;
                game.Arms.SetAmmo(null);
                bool wasCalm = game.Heat.calm;
                game.Heat.calm = true;
                people.frozen = false;
                float wait = Time.time;
                while (people.All.Count < 3 && Time.time - wait < 12f) yield return null;
                people.frozen = true;
                Pedestrian dummy = people.All.Find(p => p != null && !p.Dead);
                float[] hurt = { -1f, -1f };
                if (fists != null && dummy != null)
                {
                    dummy.FullDetail = true;
                    for (int k = 0; k < 2; k++)
                    {
                        life.SetBody(k == 0 ? 0f : 100f, 0f, 0f, k == 0 ? 0f : 100f, 20f, false);
                        Vector3 me = player.transform.position, fwd = Flat(player.transform.forward).normalized;
                        Place(dummy, me + fwd * 1.15f, me);
                        yield return new WaitForSeconds(0.4f);
                        int hits = fists.HitsLanded;
                        bool swung = fists.Attack() && fists.Current == Melee.Move.Jab;
                        float t0 = Time.time;
                        while (fists.HitsLanded == hits && Time.time - t0 < 1.2f) yield return null;
                        hurt[k] = swung && fists.HitsLanded > hits ? fists.LastDamage : 0f;
                        yield return new WaitForSeconds(0.8f);
                    }
                }
                Check("the fists hit twice as hard fully built and trained (a jab: 9 untrained, 18 trained)",
                    Mathf.Abs(hurt[0] - 9f) < 0.01f && Mathf.Abs(hurt[1] - 18f) < 0.01f, $"untrained={hurt[0]:F2} trained={hurt[1]:F2}");
                game.Me.ClearWanted();
                game.Heat.DismissAll();
                game.Heat.calm = wasCalm;
                people.frozen = false;
                player.health = player.maxHealth;
                player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            }

            // ---- the stats screen's sprint and lung figures are the game's own ----
            {
                life.SetBody(0f, 0f, 0f, 0f, 20f, false);
                float weakShown = life.SprintSeconds;
                player.RestoreBreath();
                GameInput.overrideEnabled = true;
                GameInput.overrideMove = new Vector2(0f, 1f);
                GameInput.overrideSprint = true;
                yield return new WaitForSeconds(0.3f);
                float b0 = player.Breath, t0 = Time.time;
                yield return new WaitForSeconds(2f);
                float weakRate = (b0 - player.Breath) / (Time.time - t0);
                life.SetBody(0f, 0f, 100f, 0f, 20f, false);
                float fitShown = life.SprintSeconds;
                player.RestoreBreath();
                yield return new WaitForSeconds(0.3f);
                b0 = player.Breath; t0 = Time.time;
                yield return new WaitForSeconds(2f);
                float fitRate = (b0 - player.Breath) / (Time.time - t0);
                GameInput.overrideMove = Vector2.zero;
                GameInput.overrideSprint = false;
                player.RestoreBreath();
                float weakReal = weakRate > 0f ? 1f / weakRate : 0f, fitReal = fitRate > 0f ? 1f / fitRate : 0f;
                Swimmer swim = player.Swim;
                Check("the stats screen's sprint time is the real one (held sprint until winded, weak and fit)",
                    weakReal > 0f && Mathf.Abs(weakShown - weakReal) < weakReal * 0.12f && Mathf.Abs(fitShown - fitReal) < fitReal * 0.12f && fitShown > weakShown * 2f,
                    $"shown {weakShown:F1}s/{fitShown:F1}s measured {weakReal:F1}s/{fitReal:F1}s");
                Check("the stats screen's lung capacity is the swimmer's", swim == null || Mathf.Abs(life.BreathSeconds - swim.LungSeconds) < 0.01f,
                    $"shown={life.BreathSeconds:F1} swimmer={(swim != null ? swim.LungSeconds : -1f):F1}");
                player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            }

            // ---- hunger, starvation and drift ----
            Lifestyle.Place chicken = life.Places.Find(p => p.menu == Lifestyle.ChickenMenu);
            life.SetBody(50f, 30f, 40f, 50f, 20f, false);
            player.health = 100f;
            life.Advance(10f);
            Check("hunger grows by the hour", Mathf.Abs(life.Hunger - (20f + 100f / Lifestyle.HoursToStarve * 10f)) < 0.5f, $"hunger={life.Hunger:F1}");
            Check("muscle, strength and stamina drift down slowly", life.Muscle < 50f && life.Muscle > 49f && life.Strength < 50f && life.Stamina < 40f,
                $"muscle={life.Muscle:F2} strength={life.Strength:F2} stamina={life.Stamina:F2}");
            float fatBefore = life.Fat;
            life.Advance(15f);
            Check("going hungry burns fat before muscle", life.Fat < fatBefore - 3f && life.Muscle > 49f && !life.Starving, $"fat {fatBefore:F1}->{life.Fat:F1} muscle={life.Muscle:F1}");
            life.Advance(14f);
            player.health = 100f;
            float h0 = player.health;
            life.Advance(5f);
            Check("starving drains health", life.Starving && life.Hunger >= 99.9f && player.health < h0 - 15f, $"health {h0:F0}->{player.health:F0}");
            life.Begin(chicken);
            life.Eat(2);
            life.End();
            Check("eating ends starvation", !life.Starving && life.Hunger < 20f, $"hunger={life.Hunger:F0}");
            player.health = player.maxHealth;

            // ---- strength and hunger save and load; a version 2 save still loads ----
            {
                string path = Game.SavePath;
                string backup = File.Exists(path) ? File.ReadAllText(path) : null;
                life.SetBody(30f, 15f, 25f, 22f, 55f, false);
                game.Save();
                life.SetBody(0f, 80f, 0f, 0f, 0f, false);
                bool loaded = game.Load();
                Check("strength and hunger are saved (with muscle, fat and stamina)", loaded && Mathf.Abs(life.Strength - 22f) < 0.5f && Mathf.Abs(life.Hunger - 55f) < 0.5f
                    && Mathf.Abs(life.Muscle - 30f) < 0.5f && Mathf.Abs(life.Fat - 15f) < 0.5f && Mathf.Abs(life.Stamina - 25f) < 0.5f,
                    $"strength={life.Strength:F1} hunger={life.Hunger:F1}");
                // an old (version 2) save: no strength or hunger in it
                string v3 = File.ReadAllText(path);
                // the save is pretty-printed JSON: set the version to 2 and take the strength and hunger fields out
                string v2 = System.Text.RegularExpressions.Regex.Replace(v3, "\"version\"\\s*:\\s*3", "\"version\": 2");
                v2 = System.Text.RegularExpressions.Regex.Replace(v2, ",\\s*\"(strength|hunger)\"\\s*:\\s*[-0-9.eE]+", "");
                File.WriteAllText(path, v2);
                life.SetBody(0f, 80f, 0f, 0f, 0f, false);
                bool oldLoaded = game.Load();
                Check("an old save (no strength or hunger) still loads: strength follows muscle, hunger starts low",
                    oldLoaded && !v2.Contains("strength") && Mathf.Abs(life.Strength - 30f) < 0.5f && Mathf.Abs(life.Hunger - 20f) < 0.5f && Mathf.Abs(life.Muscle - 30f) < 0.5f,
                    $"loaded={oldLoaded} strength={life.Strength:F1} hunger={life.Hunger:F1}");
                if (backup != null) File.WriteAllText(path, backup); else if (File.Exists(path)) File.Delete(path);
                player.Teleport(game.City.PlayerSpawn, Quaternion.identity);
            }

            // ---- the stats screen: I opens and closes it; it shows the six stats; picture ----
            {
                Debug.Log($"SMOKE INFO: stats screen block starts: timeScale={Time.timeScale} paused={game.Paused} frame={Time.frameCount}");
                if (game.Paused) game.SetPaused(false);
                Time.timeScale = 1f;
                var rows = life.StatRows();
                var names = new List<string>();
                foreach (var r in rows) names.Add(r.name);
                life.StatsOpen = false;
                GameInput.overrideEnabled = true;
                GameInput.overrideStats = true;
                yield return null;
                GameInput.overrideStats = false;
                yield return null;
                bool opened = life.StatsOpen;
                Debug.Log($"SMOKE INFO: stats screen opened={opened} timeScale={Time.timeScale}");
                life.SetBody(62f, 18f, 55f, 48f, 35f, false);
                yield return new WaitForSecondsRealtime(0.2f);
                yield return new WaitForEndOfFrame();
                Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
                Debug.Log("SMOKE INFO: stats screen picture taken");
                SaveBodyShot(shot, "stats_screen.png");
                Object.Destroy(shot);
                GameInput.overrideStats = true;
                yield return null;
                GameInput.overrideStats = false;
                yield return null;
                bool closed = !life.StatsOpen;
                Check("I opens and closes the stats screen: fat, stamina, muscle, strength, hunger and sex appeal",
                    opened && closed && string.Join(",", names) == "Fat,Stamina,Muscle,Strength,Hunger,Sex appeal", $"opened={opened} closed={closed} rows={string.Join(",", names)}");
            }
        }
    }
}
