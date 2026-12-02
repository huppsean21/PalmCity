using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>The player's top-level state: what has control of the body right now.</summary>
    public enum PlayerMode { OnFoot, Combat, Swimming, VehicleTransition, InVehicle, Ragdoll, Held, Wasted, Busted }

    /// <summary>
    /// Gameplay events that must happen at most once (a death, an arrest, a fine, a hit). Every one carries an
    /// ID; a second attempt with the same ID is refused and counted, so tests can prove nothing is processed twice.
    /// </summary>
    public static class GameEvents
    {
        static readonly HashSet<string> s_done = new HashSet<string>();
        /// <summary>Attempts refused because the same event ID was already processed.</summary>
        public static int Duplicates { get; private set; }
        public static int Processed { get; private set; }

        public static bool TryProcess(string id)
        {
            if (string.IsNullOrEmpty(id)) return true;
            if (!s_done.Add(id)) { Duplicates++; return false; }
            Processed++;
            if (s_done.Count > 4096) s_done.Clear();   // IDs carry a serial; old ones never come back
            return true;
        }
    }

    /// <summary>
    /// The player's state machine (Phase 1, single player). It owns the terminal transitions: Wasted, Busted and
    /// "fell off the world" all go through <see cref="TryTerminal"/>, exactly one per life, with an event ID.
    /// Every frame it also reads which system has the body (car, swimmer, fists, ragdoll, arrest) and records the
    /// transition; a transition that is not in the allowed table is counted as unauthorized (tests require zero).
    /// Not yet: the movement, swim and car code still take and give back control themselves; moving those behind
    /// Request() is the next step (see Docs/IntegrationNotes.md).
    /// </summary>
    public class PlayerFlow : MonoBehaviour
    {
        public PlayerMode Mode { get; private set; } = PlayerMode.OnFoot;
        public PlayerMode Previous { get; private set; } = PlayerMode.OnFoot;
        /// <summary>Counts lives: a new one starts at every respawn. Terminal event IDs carry it.</summary>
        public int Life { get; private set; } = 1;
        public int Terminals { get; private set; }
        public int RefusedTerminals { get; private set; }
        public string LastTerminal { get; private set; } = "";
        public int Unauthorized { get; private set; }
        public string LastUnauthorized { get; private set; } = "";
        public int Transitions { get; private set; }
        /// <summary>Recent transitions, oldest first ("OnFoot>InVehicle" ...), for tests and the failure log.</summary>
        public readonly List<string> History = new List<string>();
        /// <summary>Every death this session: its cause in plain words and the damage behind it.</summary>
        public readonly List<string> Deaths = new List<string>();
        public string LastDeathCause { get; private set; } = "";
        /// <summary>Deaths with nothing known behind them (no damage recorded, or an unknown source).</summary>
        public int UnexplainedDeaths { get; private set; }

        /// <summary>Logs why this life ended (Game calls it right after a Wasted terminal).</summary>
        public void RecordDeath(string cause, string detail)
        {
            LastDeathCause = cause;
            if (cause == "unexplained") UnexplainedDeaths++;
            string line = $"life {Life} t={Time.time:F1}: {cause} | {detail} | modes {string.Join(" ", History)}";
            Deaths.Add(line);
            if (Deaths.Count > 32) Deaths.RemoveAt(0);
            Debug.Log("PLAYER DEATH: " + line);
        }

        PlayerController m_player;
        PlayerState m_state;
        int m_terminalFrame = -1;
        static int s_nextId;
        readonly int m_id = ++s_nextId;

        /// <summary>True when a terminal outcome would be accepted now (nothing decided yet in this life).</summary>
        public bool CanTerminal => Mode != PlayerMode.Wasted && Mode != PlayerMode.Busted && m_terminalFrame != Time.frameCount;

        public static PlayerFlow Of(PlayerController player)
        {
            if (player == null) return null;
            PlayerFlow f = player.GetComponent<PlayerFlow>();
            return f != null ? f : player.gameObject.AddComponent<PlayerFlow>();
        }

        void Awake()
        {
            m_player = GetComponent<PlayerController>();
            m_state = GetComponent<PlayerState>();
        }

        /// <summary>
        /// The one door to Wasted, Busted or a respawn: true for the first terminal of this life, false for any
        /// other (a second outcome in the same life, or a repeated event ID). The caller applies the outcome only on true.
        /// </summary>
        public bool TryTerminal(PlayerMode kind, string reason)
        {
            if (Mode == PlayerMode.Wasted || Mode == PlayerMode.Busted || m_terminalFrame == Time.frameCount
                || !GameEvents.TryProcess("terminal:" + m_id + ":" + Life))
            {
                RefusedTerminals++;
                Debug.Log($"PLAYERFLOW: refused second terminal {kind} ({reason}) in life {Life}; already {LastTerminal}");
                return false;
            }
            m_terminalFrame = Time.frameCount;
            Terminals++;
            LastTerminal = kind + ":" + reason;
            Set(kind);
            ClearWantedOnTerminal(kind);
            return true;
        }

        /// <summary>
        /// San Andreas: Wasted and Busted both end the wanted level, and the units after this player stand down.
        /// Done once per terminal event (its own event ID, so a repeated call is a no-op) and only where this player's
        /// state is authoritative (the host/server in multiplayer).
        /// </summary>
        void ClearWantedOnTerminal(PlayerMode kind)
        {
            if (m_state == null) m_state = GetComponent<PlayerState>();
            if (m_state == null || !m_state.HasAuthority)
                return;
            if (!GameEvents.TryProcess("clearwanted:" + m_id + ":" + Life))
                return;
            m_state.ClearWanted();
            if (Wanted.Instance != null) Wanted.Instance.Dismiss(m_state);
            Debug.Log($"PLAYERFLOW: {kind} cleared the wanted level of player {m_id} (life {Life})");
        }

        /// <summary>Called by Game.Respawn once the player is back on their feet: a new life begins.</summary>
        public void Respawned()
        {
            Life++;
            Set(PlayerMode.OnFoot);
        }

        PlayerMode Observe()
        {
            if (Mode == PlayerMode.Wasted || Mode == PlayerMode.Busted)
                return Mode;   // only Respawned() leaves a terminal state
            if (m_player == null) return PlayerMode.OnFoot;
            if (m_state == null) m_state = GetComponent<PlayerState>();
            if (m_state != null && m_state.Arrest == PlayerState.ArrestState.Held) return PlayerMode.Held;
            Animator anim = m_player.Body != null ? m_player.Body.Anim : null;
            if (anim != null && anim.GetComponent<Ragdoll>() != null) return PlayerMode.Ragdoll;
            if (m_player.Busy) return PlayerMode.VehicleTransition;
            if (m_player.CurrentCar != null) return PlayerMode.InVehicle;
            if (m_player.Swim != null && m_player.Swim.Swimming) return PlayerMode.Swimming;
            if (m_player.Fists != null && m_player.Fists.Attacking) return PlayerMode.Combat;
            return PlayerMode.OnFoot;
        }

        /// <summary>Transitions no system may make on its own.</summary>
        public static bool Allowed(PlayerMode from, PlayerMode to)
        {
            if (from == to) return true;
            if (to == PlayerMode.Wasted || to == PlayerMode.Busted) return false;   // only through TryTerminal
            if (from == PlayerMode.Wasted || from == PlayerMode.Busted) return false; // only through Respawned
            if (from == PlayerMode.Swimming && (to == PlayerMode.InVehicle || to == PlayerMode.VehicleTransition)) return false;
            if (from == PlayerMode.InVehicle && to == PlayerMode.Combat) return false;
            return true;
        }

        void LateUpdate()
        {
            PlayerMode seen = Observe();
            if (seen == Mode) return;
            if (!Allowed(Mode, seen))
            {
                Unauthorized++;
                LastUnauthorized = Mode + ">" + seen;
                Debug.LogWarning("PLAYERFLOW: unauthorized transition " + LastUnauthorized);
            }
            Set(seen);
        }

        void Set(PlayerMode to)
        {
            if (to == Mode) return;
            Previous = Mode;
            Mode = to;
            Transitions++;
            History.Add(Previous + ">" + to);
            if (History.Count > 64) History.RemoveAt(0);
        }
    }
}
