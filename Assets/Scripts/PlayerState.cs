using System;
using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// Everything the game keeps about one player that other players could see or affect:
    /// money, the wanted level (stars and heat) and the counters that go with them.
    ///
    /// Every change goes through the methods in the "authority API" region below, and each
    /// one checks <see cref="HasAuthority"/> first. In single player the local player always
    /// has authority. Online (Netcode for GameObjects, host-authoritative) only the host will:
    /// a client's call is turned down here, and the networking layer sends the request to the
    /// host instead, which runs the same method and syncs the result back. Nothing else in the
    /// game is allowed to write these values, so the host has one place to own them.
    /// </summary>
    public class PlayerState : MonoBehaviour
    {
        public const int StartingMoney = 5000;
        public const int MaxMoney = 999999999;
        public const int MaxStars = 5;
        /// <summary>Busted: the police fine this much for each star (at least one star's worth).</summary>
        public const int BustFinePerStar = 150;

        /// <summary>Every player in the session. Single player has exactly one.</summary>
        public static readonly List<PlayerState> All = new List<PlayerState>();
        /// <summary>The player on this machine: the one the HUD shows and the save file holds.</summary>
        public static PlayerState Local { get; private set; }

        /// <summary>A stable id for this player (0 in single player). Online this becomes the client id.</summary>
        public int playerId;
        /// <summary>False on a client that does not own the game state. Every change is refused then.</summary>
        public bool HasAuthority = true;

        public int Money { get; private set; } = StartingMoney;
        public int Stars { get; private set; }
        /// <summary>
        /// How fresh the current wanted level is, from 1 (police just saw you or you just
        /// committed a crime) down to 0, when one star fades. Out of sight it falls over
        /// <see cref="EvadeSeconds"/>; in sight of the police it snaps back to 1.
        /// </summary>
        public float Heat => Stars <= 0 ? 0f : Mathf.Clamp01(1f - m_unseen / EvadeSeconds);
        /// <summary>Seconds out of police sight before one star fades (same rule as before: 10 + 4 per star).</summary>
        public float EvadeSeconds => 10f + 4f * Stars;
        /// <summary>Seconds this player has been out of police sight.</summary>
        public float Unseen => m_unseen;

        /// <summary>Last place the police saw this player (the centre of the search circle on the radar).</summary>
        public Vector3 SearchOrigin { get; private set; }
        /// <summary>Seconds spent outside the search circle. At <see cref="Wanted.LoseCopsSeconds"/> the stars go.</summary>
        public float OutsideSearch { get; private set; }
        public bool HasSearch { get; private set; }

        public int TimesBusted { get; private set; }
        public int CrimesCommitted { get; private set; }
        public long TotalEarned { get; private set; }
        public long TotalSpent { get; private set; }

        /// <summary>Raised after any value above changes, for the HUD now and network sync later.</summary>
        public event Action<PlayerState> Changed;

        /// <summary>The character this state belongs to, if it has one (a test player may not).</summary>
        public PlayerController Controller { get; private set; }

        readonly Dictionary<string, float> m_lastCrime = new Dictionary<string, float>();
        float m_unseen;

        // police bookkeeping kept per player (not saved)
        internal float bustTimer, speed;
        internal Vector3 lastPosition;
        internal bool hasLastPosition;

        public enum ArrestState { None, Held, Booked }
        /// <summary>Physical arrest: <see cref="ArrestState.Held"/> while an officer has them in sight and close, then Booked.</summary>
        public ArrestState Arrest { get; private set; }

        public void BeginArrest()
        {
            if (!HasAuthority || Arrest == ArrestState.Booked) return;
            Arrest = ArrestState.Held;
        }

        public void CancelArrest()
        {
            if (!HasAuthority || Arrest != ArrestState.Held) return;
            Arrest = ArrestState.None;
        }

        public void FinishBooking()
        {
            if (!HasAuthority) return;
            Arrest = ArrestState.None;
        }

        /// <summary>Gets the state for a character, or null.</summary>
        public static PlayerState Of(PlayerController player) => player != null ? player.GetComponent<PlayerState>() : null;
        /// <summary>The state for whoever drives this car, or null for an empty car.</summary>
        public static PlayerState Of(Car car) => car != null ? Of(car.Driver) : null;

        /// <summary>Makes this the local player (the one this machine shows and saves).</summary>
        public void MakeLocal() { Local = this; }

        void Awake() { Controller = GetComponent<PlayerController>(); }
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable()
        {
            All.Remove(this);
            if (Local == this) Local = null;
        }

        /// <summary>Where the police aim for: the player, or the car the player is in.</summary>
        public Vector3 Position
        {
            get
            {
                if (Controller != null && Controller.CurrentCar != null)
                    return Controller.CurrentCar.transform.position;
                return transform.position;
            }
        }

        // ================= authority API: the only way to change a player =================

        /// <summary>Takes money if the player can afford it. Refuses negative prices and overspending.</summary>
        public bool TrySpend(int amount)
        {
            if (!HasAuthority || amount < 0 || Money < amount)
                return false;
            Money -= amount;
            TotalSpent += amount;
            Notify();
            return true;
        }

        /// <summary>Gives money, capped at <see cref="MaxMoney"/>. Refuses negative amounts (use TrySpend).</summary>
        public bool Earn(int amount)
        {
            if (!HasAuthority || amount < 0)
                return false;
            long value = Math.Min(MaxMoney, (long)Money + amount);
            TotalEarned += value - Money;
            Money = (int)value;
            Notify();
            return true;
        }

        /// <summary>
        /// Reports a crime by this player: adds stars (up to five) and resets the heat.
        /// The same kind of crime only counts once per cooldown. Returns false when it did not count.
        /// </summary>
        public bool AddHeat(string crime, int stars, float cooldown = 6f)
        {
            if (!HasAuthority || stars < 0)
                return false;
            if (m_lastCrime.TryGetValue(crime, out float last) && Time.time - last < cooldown)
                return false;
            m_lastCrime[crime] = Time.time;

            int before = Stars;
            Stars = Mathf.Min(MaxStars, Stars + stars);
            m_unseen = 0f;
            if (Stars > 0) MarkSeen();
            else ClearSearch();
            CrimesCommitted++;
            if (Stars > before && this == Local && Game.Instance != null && Game.Instance.Hud != null)
            {
                Sfx.Play("UI/Error", 0.5f);
                Game.Instance.Hud.Toast(crime + ": wanted level " + Stars);
            }
            Notify();
            return true;
        }

        /// <summary>Sets the wanted level directly (cheats, tests, loading). Heat goes back to full.</summary>
        public bool SetStars(int stars)
        {
            if (!HasAuthority)
                return false;
            Stars = Mathf.Clamp(stars, 0, MaxStars);
            m_unseen = 0f;
            bustTimer = 0f;
            if (Stars <= 0) Arrest = ArrestState.None;
            if (Stars > 0) MarkSeen();
            else ClearSearch();
            Notify();
            return true;
        }

        /// <summary>Drops the wanted level to nothing (respray, cheat, new game).</summary>
        public bool ClearWanted(string message = null)
        {
            if (!HasAuthority)
                return false;
            if (Stars > 0 && !string.IsNullOrEmpty(message) && this == Local && Game.Instance != null && Game.Instance.Hud != null)
                Game.Instance.Hud.Toast(message);
            Stars = 0;
            m_unseen = 0f;
            bustTimer = 0f;
            Arrest = ArrestState.None;
            ClearSearch();
            Notify();
            return true;
        }

        /// <summary>The fine a bust would cost right now: $150 a star, never more than the player has.</summary>
        public int BustFine => Mathf.Min(Money, BustFinePerStar * Mathf.Max(1, Stars));

        /// <summary>
        /// The police caught this player: pays the fine, clears the wanted level and counts the bust.
        /// Returns the fine paid, or -1 when refused. Moving the player back to the start is the caller's job.
        /// </summary>
        public int Bust()
        {
            if (!HasAuthority)
                return -1;
            int fine = BustFine;
            Money -= fine;
            TotalSpent += fine;
            TimesBusted++;
            Stars = 0;
            m_unseen = 0f;
            bustTimer = 0f;
            Arrest = ArrestState.Booked;
            ClearSearch();
            Notify();
            return fine;
        }

        /// <summary>
        /// Wanted level fading, run once a frame by the police: out of sight long enough and one
        /// star fades; seen and the clock starts again. Returns true when a star faded.
        /// </summary>
        public bool TickWanted(float dt, bool seenByPolice)
        {
            if (!HasAuthority || Stars <= 0)
                return false;
            if (seenByPolice)
            {
                m_unseen = 0f;
                return false;
            }
            m_unseen += dt;
            if (m_unseen <= EvadeSeconds)
                return false;
            m_unseen = 0f;
            Stars--;
            Notify();
            return true;
        }

        /// <summary>A brand new player: starting money, no wanted level, no history.</summary>
        public bool ResetToNew()
        {
            if (!HasAuthority)
                return false;
            Money = StartingMoney;
            Stars = 0;
            m_unseen = 0f;
            bustTimer = 0f;
            Arrest = ArrestState.None;
            ClearSearch();
            TimesBusted = CrimesCommitted = 0;
            TotalEarned = TotalSpent = 0;
            m_lastCrime.Clear();
            Notify();
            return true;
        }

        /// <summary>Puts back saved values, clamped to what the game allows. Heat is 0-1 (see <see cref="Heat"/>).</summary>
        public bool Restore(int money, int stars, float heat, int timesBusted)
        {
            if (!HasAuthority)
                return false;
            Money = Mathf.Clamp(money, 0, MaxMoney);
            Stars = Mathf.Clamp(stars, 0, MaxStars);
            m_unseen = Stars > 0 ? (1f - Mathf.Clamp01(heat)) * EvadeSeconds : 0f;
            bustTimer = 0f;
            Arrest = ArrestState.None;
            TimesBusted = Mathf.Max(0, timesBusted);
            if (Stars > 0) MarkSeen();
            else ClearSearch();
            Notify();
            return true;
        }

        /// <summary>The police just saw this player: the search circle jumps to them.</summary>
        public void MarkSeen()
        {
            SearchOrigin = Position;
            OutsideSearch = 0f;
            HasSearch = Stars > 0;
        }

        void ClearSearch()
        {
            HasSearch = false;
            OutsideSearch = 0f;
        }

        /// <summary>
        /// Search-circle escape: stay outside the last-seen area for <see cref="Wanted.LoseCopsSeconds"/>
        /// and the wanted level is cleared. Being seen, or stepping back inside, restarts the clock.
        /// Returns true when the player just got away.
        /// </summary>
        public bool TickSearch(float dt, float radius, bool seenByPolice)
        {
            if (!HasAuthority || Stars <= 0)
            {
                ClearSearch();
                return false;
            }
            if (!HasSearch) MarkSeen();
            if (seenByPolice)
            {
                MarkSeen();
                return false;
            }
            Vector3 d = Position - SearchOrigin;
            d.y = 0f;
            if (d.magnitude > radius) OutsideSearch += dt;
            else OutsideSearch = 0f;
            if (OutsideSearch < Wanted.LoseCopsSeconds)
                return false;
            ClearWanted("You lost the police");
            return true;
        }

        void Notify() { Changed?.Invoke(this); }
    }
}
