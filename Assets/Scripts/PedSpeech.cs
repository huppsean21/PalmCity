using System;
using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    public enum SpeechFeel { Med, High }

    /// <summary>
    /// Original street speech: situations (bump, dodge, crash, carjack, fear, curse, insult,
    /// greetings, two-person chat), medium and high intensity, and a picker that will not
    /// repeat a line until the pool has been used. Hood in-group banter is tagged
    /// (Black speaker, Black-majority district, in-group addressee only).
    /// </summary>
    public static class PedSpeech
    {
        public enum Situation
        {
            Bump, Dodge, Crash, Carjacked, GunPlead, ArmedCalm, Fight, Flee,
            Shock, Fear, Curse, Insult, Provoke, ShoveBack, WonArgument, Blocked,
            Hello, Bye, Thanks, HowsGoing, Whatever, ChatOpen, ChatReply, Rant,
            Threaten, Apology, Cover, PointOut, Duck, Flirt, Diss, Turf, Snub, Thug,
            LookOut, HelpCall, ComeHere, Cheer, Taunt, Laugh, Pain, Knocked, GetUp,
            FollowMe, WaitUp, Lost, Weather, TrafficTalk, HandsUp, BackOff, KeepMoving,
            NiceRide, NiceOutfit, Jeer, Relieved, Startled, Trip, Late, WorkTalk,
            Party, Sleepy, Hungover, CrowdPart, HornYell,
            HoodBanter
        }

        public class Line
        {
            public Situation sit;
            public SpeechFeel feel;
            public string bank;          // Voice/... folder
            public string text;
            public bool female;
            public PedHeritage speaker;  // required ethnicity, or Mixed = any
            public bool inGroupOnly;
            public bool vernacularNigga;
            public string context;       // friendly, banter, casual-anger, ...
        }

        static readonly List<Line> s_lines = Build();
        static readonly Dictionary<string, int> s_last = new Dictionary<string, int>();
        static readonly Dictionary<string, HashSet<int>> s_used = new Dictionary<string, HashSet<int>>();

        public static IReadOnlyList<Line> All => s_lines;
        public static int SituationCount
        {
            get
            {
                var s = new HashSet<Situation>();
                foreach (Line l in s_lines) s.Add(l.sit);
                return s.Count;
            }
        }

        public static int Count(Situation sit, SpeechFeel feel)
        {
            int n = 0;
            foreach (Line l in s_lines)
                if (l.sit == sit && l.feel == feel) n++;
            return n;
        }

        public static bool HasChatPairs()
        {
            int a = 0, b = 0;
            foreach (Line l in s_lines)
            {
                if (l.sit == Situation.ChatOpen) a++;
                if (l.sit == Situation.ChatReply) b++;
            }
            return a >= 4 && b >= 4;
        }

        /// <summary>Black speaker, Black-majority district, and (if talking to the player) a Black player.</summary>
        public static bool CanHoodVernacular(Pedestrian speaker, bool toPlayer)
        {
            if (speaker == null) return false;
            PedLife life = speaker.GetComponent<PedLife>();
            if (life == null || life.Heritage != PedHeritage.Black) return false;
            if (!PedAttitude.Current.IsMajority(life.District, PedHeritage.Black)) return false;
            if (toPlayer && PedAttitude.PlayerHeritage() != PedHeritage.Black) return false;
            return true;
        }

        public static string BankFor(Pedestrian p, Situation sit, SpeechFeel feel, bool toPlayer)
        {
            bool female = p != null && p.female;
            if (sit == Situation.HoodBanter || (sit == Situation.ChatOpen || sit == Situation.ChatReply) && CanHoodVernacular(p, toPlayer) && UnityEngine.Random.value < 0.45f)
            {
                if (CanHoodVernacular(p, toPlayer))
                    return female ? "Voice/HoodInF" : "Voice/HoodIn";
            }
            string fallback = FallbackBank(sit, female);
            return PickUnused(fallback);
        }

        static string FallbackBank(Situation sit, bool female)
        {
            string F(string b) => female && b != "Voice/Jacker" && b != "Voice/Cop" && b != "Voice/Panic" && b != "Voice/Grunt" ? b + "F" : b;
            switch (sit)
            {
                case Situation.Bump: case Situation.Dodge: case Situation.Blocked: case Situation.ShoveBack: return F("Voice/Bump");
                case Situation.Crash: case Situation.Provoke: return F("Voice/NearMiss");
                case Situation.Carjacked: return F("Voice/Victim");
                case Situation.GunPlead: case Situation.Fear: case Situation.Flee: return F("Voice/Flee");
                case Situation.Shock: return F("Voice/Hey");
                case Situation.Curse: case Situation.Insult: case Situation.Threaten: case Situation.Rant: case Situation.Fight:
                    return F("Voice/Insult");
                case Situation.ArmedCalm: return "Voice/Cop";
                case Situation.Hello: case Situation.HowsGoing: case Situation.Thanks: case Situation.Bye:
                    return F("Voice/Nice");
                case Situation.Whatever: case Situation.ChatOpen: case Situation.ChatReply: return F("Voice/Chatter");
                case Situation.WonArgument: return F("Voice/Attitude");
                case Situation.Apology: return F("Voice/Hey");
                case Situation.Cover: case Situation.PointOut: case Situation.Duck: return F("Voice/Point");
                case Situation.Flirt: return female ? "Voice/FlirtyF" : "Voice/Compliment";
                case Situation.Diss: return F("Voice/Diss");
                case Situation.Turf: return F("Voice/Turf");
                case Situation.Snub: return F("Voice/Snub");
                case Situation.Thug: return F("Voice/Thug");
                case Situation.LookOut: return F("Voice/Point");
                case Situation.HelpCall: case Situation.HandsUp: case Situation.Pain: case Situation.Knocked: return F("Voice/Flee");
                case Situation.ComeHere: case Situation.WaitUp: case Situation.FollowMe: case Situation.GetUp: case Situation.CrowdPart: return F("Voice/Hey");
                case Situation.Cheer: case Situation.Laugh: case Situation.Weather: case Situation.TrafficTalk:
                case Situation.WorkTalk: case Situation.Party: case Situation.Sleepy: case Situation.Hungover:
                case Situation.Late: case Situation.Lost: return F("Voice/Chatter");
                case Situation.Taunt: case Situation.Jeer: case Situation.BackOff: return F("Voice/Insult");
                case Situation.NiceRide: case Situation.NiceOutfit: return female ? "Voice/ComplimentF" : "Voice/Compliment";
                case Situation.Relieved: return F("Voice/Nice");
                case Situation.Startled: case Situation.Trip: case Situation.KeepMoving: return F("Voice/Hey");
                case Situation.HornYell: return F("Voice/NearMiss");
                case Situation.HoodBanter: return female ? "Voice/HoodInF" : "Voice/HoodIn";
                default: return F("Voice/Chatter");
            }
        }

        /// <summary>Picks a clip bank and remembers it so the same file is not chosen again until the pool turns over.</summary>
        public static string PickUnused(string bank)
        {
            AudioClip[] clips = Sfx.Clips(bank);
            if (clips == null || clips.Length == 0) return bank;
            string key = bank;
            if (!s_used.TryGetValue(key, out HashSet<int> used) || used == null)
                s_used[key] = used = new HashSet<int>();
            if (used.Count >= clips.Length)
                used.Clear();
            s_last.TryGetValue(key, out int last);
            int pick = -1;
            int start = UnityEngine.Random.Range(0, clips.Length);
            for (int k = 0; k < clips.Length; k++)
            {
                int i = (start + k) % clips.Length;
                if (used.Contains(i)) continue;
                if (clips.Length > 1 && i == last && used.Count < clips.Length - 1) continue;
                pick = i;
                break;
            }
            if (pick < 0)
            {
                used.Clear();
                pick = clips.Length == 1 ? 0 : (last + 1) % clips.Length;
            }
            used.Add(pick);
            s_last[key] = pick;
            return bank;
        }

        /// <summary>For tests: a sequence of picks from one bank never repeats until every clip has been used.</summary>
        public static bool NoRepeatUntilExhausted(string bank)
        {
            AudioClip[] clips = Sfx.Clips(bank);
            if (clips == null || clips.Length < 2) return clips != null && clips.Length >= 1;
            s_last.Remove(bank);
            s_used.Remove(bank);
            var seen = new HashSet<int>();
            int last = -1;
            for (int n = 0; n < clips.Length; n++)
            {
                s_last.TryGetValue(bank, out int prev);
                PickUnused(bank);
                s_last.TryGetValue(bank, out int i);
                if (seen.Contains(i)) return false;
                if (last == i && clips.Length > 1) return false;
                seen.Add(i);
                last = i;
            }
            return seen.Count == clips.Length;
        }

        public static bool TryStreetChat(Pedestrian a, Pedestrian b)
        {
            if (a == null || b == null || a.Dead || b.Dead) return false;
            if (Vector3.Distance(a.transform.position, b.transform.position) > 4.5f) return false;
            bool hood = CanHoodVernacular(a, false) && CanHoodVernacular(b, false);
            a.Say(hood ? (a.female ? "Voice/HoodInF" : "Voice/HoodIn") : "Voice/Chatter");
            b.Say(hood ? (b.female ? "Voice/HoodInF" : "Voice/HoodIn") : "Voice/Chatter");
            return true;
        }

        public static string ScanSlurs()
        {
            string[] banned =
            {
                "nigger", "spic", "wetback", "chink", "gook", "kike", "paki", "towelhead",
                "raghead", "beaner", "cracker", "honky", "redskin", "squaw", "tranny"
            };
            var hits = new List<string>();
            foreach (Line l in s_lines)
            {
                string t = " " + (l.text ?? "").ToLowerInvariant() + " ";
                foreach (string w in banned)
                    if (t.Contains(" " + w + " ") || t.Contains(" " + w + "s ") || t.Contains(" " + w + "."))
                        hits.Add(w + " in: " + l.text);
                if (t.Contains(" nigga "))
                {
                    bool ok = l.vernacularNigga && l.inGroupOnly && l.speaker == PedHeritage.Black
                              && (l.context == "friendly" || l.context == "banter" || l.context == "casual-anger")
                              && l.sit != Situation.Turf && l.sit != Situation.Snub && l.sit != Situation.Diss;
                    if (!ok) hits.Add("untagged or out-group nigga in: " + l.text);
                }
            }
            var extra = new System.Collections.Generic.List<string>();
            extra.AddRange(PedLife.WrittenAttitudeLines);
            extra.AddRange(PedMature.WrittenLines);
            extra.AddRange(StreetWork.WrittenLines);
            foreach (string raw in extra)
            {
                string t = " " + raw.ToLowerInvariant() + " ";
                foreach (string w in banned)
                    if (t.Contains(" " + w + " ") || t.Contains(" " + w + "s "))
                        hits.Add(w + " in attitude: " + raw);
                if (t.Contains(" nigga "))
                    hits.Add("untagged nigga in attitude: " + raw);
            }
            return string.Join(" | ", hits);
        }

        static List<Line> Build()
        {
            var L = new List<Line>();
            void Add(Situation s, SpeechFeel f, string bank, bool fem, string text,
                PedHeritage who = PedHeritage.Mixed, bool inn = false, bool nigga = false, string ctx = "")
            {
                L.Add(new Line { sit = s, feel = f, bank = bank, female = fem, text = text,
                    speaker = who, inGroupOnly = inn, vernacularNigga = nigga, context = ctx });
            }

            // --- everyday street (original, short) ---
            Add(Situation.Bump, SpeechFeel.Med, "Voice/Bump", false, "Hey, watch it.");
            Add(Situation.Bump, SpeechFeel.High, "Voice/Bump", false, "The hell was that?");
            Add(Situation.Bump, SpeechFeel.Med, "Voice/BumpF", true, "Excuse you.");
            Add(Situation.Bump, SpeechFeel.High, "Voice/BumpF", true, "Hey! You hit me!");
            Add(Situation.Dodge, SpeechFeel.Med, "Voice/Hey", false, "Whoa, easy!");
            Add(Situation.Dodge, SpeechFeel.High, "Voice/Hey", false, "You almost clipped me!");
            Add(Situation.Dodge, SpeechFeel.Med, "Voice/HeyF", true, "Watch the road!");
            Add(Situation.Dodge, SpeechFeel.High, "Voice/HeyF", true, "Are you trying to kill me?");
            Add(Situation.Crash, SpeechFeel.Med, "Voice/NearMiss", false, "Slow down, maniac!");
            Add(Situation.Crash, SpeechFeel.High, "Voice/NearMiss", false, "You wrecked it, you idiot!");
            Add(Situation.Crash, SpeechFeel.Med, "Voice/NearMissF", true, "You almost hit me!");
            Add(Situation.Crash, SpeechFeel.High, "Voice/NearMissF", true, "You almost killed me, you jerk!");
            Add(Situation.Carjacked, SpeechFeel.Med, "Voice/Victim", false, "Hey! That's my car!");
            Add(Situation.Carjacked, SpeechFeel.High, "Voice/Victim", false, "That's my ride, you bastard!");
            Add(Situation.Carjacked, SpeechFeel.Med, "Voice/VictimF", true, "Get outta my car!");
            Add(Situation.Carjacked, SpeechFeel.High, "Voice/VictimF", true, "Help! He took my car!");
            Add(Situation.GunPlead, SpeechFeel.Med, "Voice/Flee", false, "Don't shoot! Don't shoot!");
            Add(Situation.GunPlead, SpeechFeel.High, "Voice/Flee", false, "Please, I don't want any trouble!");
            Add(Situation.GunPlead, SpeechFeel.Med, "Voice/FleeF", true, "Please, don't hurt me!");
            Add(Situation.GunPlead, SpeechFeel.High, "Voice/FleeF", true, "Oh God, put it down!");
            Add(Situation.ArmedCalm, SpeechFeel.Med, "Voice/Cop", false, "Keep your hands where I can see them.");
            Add(Situation.ArmedCalm, SpeechFeel.High, "Voice/Cop", false, "On the ground. Now.");
            Add(Situation.Fight, SpeechFeel.Med, "Voice/Insult", false, "You wanna go?");
            Add(Situation.Fight, SpeechFeel.High, "Voice/Insult", false, "Come on then. Let's go.");
            Add(Situation.Fight, SpeechFeel.Med, "Voice/InsultF", true, "You want a problem? I got one.");
            Add(Situation.Fight, SpeechFeel.High, "Voice/InsultF", true, "I'll wipe that look off your face.");
            Add(Situation.Flee, SpeechFeel.Med, "Voice/Flee", false, "I'm getting out of here!");
            Add(Situation.Flee, SpeechFeel.High, "Voice/Flee", false, "Run! Everybody run!");
            Add(Situation.Flee, SpeechFeel.Med, "Voice/FleeF", true, "I'm out of here!");
            Add(Situation.Flee, SpeechFeel.High, "Voice/FleeF", true, "Oh my God! Run!");
            Add(Situation.Shock, SpeechFeel.Med, "Voice/Hey", false, "What the hell?");
            Add(Situation.Shock, SpeechFeel.High, "Voice/Hey", false, "Oh shit!");
            Add(Situation.Shock, SpeechFeel.Med, "Voice/HeyF", true, "Oh my God.");
            Add(Situation.Shock, SpeechFeel.High, "Voice/HeyF", true, "What is happening?!");
            Add(Situation.Fear, SpeechFeel.Med, "Voice/Flee", false, "Stay back!");
            Add(Situation.Fear, SpeechFeel.High, "Voice/Flee", false, "Holy shit, get down!");
            Add(Situation.Fear, SpeechFeel.Med, "Voice/FleeF", true, "Get away from me!");
            Add(Situation.Fear, SpeechFeel.High, "Voice/FleeF", true, "Oh God, oh God, go!");
            Add(Situation.Curse, SpeechFeel.Med, "Voice/Insult", false, "Damn it.");
            Add(Situation.Curse, SpeechFeel.High, "Voice/Insult", false, "Ah, fuck!");
            Add(Situation.Curse, SpeechFeel.Med, "Voice/InsultF", true, "Damn.");
            Add(Situation.Curse, SpeechFeel.High, "Voice/InsultF", true, "Are you out of your damn mind?");
            Add(Situation.Insult, SpeechFeel.Med, "Voice/Insult", false, "Get the hell outta here!");
            Add(Situation.Insult, SpeechFeel.High, "Voice/Insult", false, "Hey buddy, you wanna die?");
            Add(Situation.Insult, SpeechFeel.Med, "Voice/InsultF", true, "Screw you, jerk!");
            Add(Situation.Insult, SpeechFeel.High, "Voice/InsultF", true, "Oh, hell no. Back off!");
            Add(Situation.Provoke, SpeechFeel.Med, "Voice/Thug", false, "You staring at me?");
            Add(Situation.Provoke, SpeechFeel.High, "Voice/Thug", false, "Say something. I dare you.");
            Add(Situation.Provoke, SpeechFeel.Med, "Voice/ThugF", true, "The hell are you looking at?");
            Add(Situation.Provoke, SpeechFeel.High, "Voice/ThugF", true, "Keep staring and see what happens.");
            Add(Situation.ShoveBack, SpeechFeel.Med, "Voice/Bump", false, "You trying to start something?");
            Add(Situation.ShoveBack, SpeechFeel.High, "Voice/Insult", false, "Keep walking before I drop you.");
            Add(Situation.WonArgument, SpeechFeel.Med, "Voice/AttitudeF", true, "I said what I said.");
            Add(Situation.WonArgument, SpeechFeel.High, "Voice/AttitudeF", true, "And what?");
            Add(Situation.Blocked, SpeechFeel.Med, "Voice/Hey", false, "Move it, pal.");
            Add(Situation.Blocked, SpeechFeel.High, "Voice/Hey", false, "Get out of the way!");
            Add(Situation.Hello, SpeechFeel.Med, "Voice/Nice", false, "Morning. You have a good one.");
            Add(Situation.Hello, SpeechFeel.Med, "Voice/NiceF", true, "Hi there. Cute day, huh?");
            Add(Situation.Bye, SpeechFeel.Med, "Voice/Nice", false, "Take care now.");
            Add(Situation.Bye, SpeechFeel.Med, "Voice/NiceF", true, "You have a good one, okay?");
            Add(Situation.Thanks, SpeechFeel.Med, "Voice/Nice", false, "Appreciate it.");
            Add(Situation.Thanks, SpeechFeel.Med, "Voice/NiceF", true, "Thanks, I needed that.");
            Add(Situation.HowsGoing, SpeechFeel.Med, "Voice/Nice", false, "Hey, how's it going?");
            Add(Situation.HowsGoing, SpeechFeel.Med, "Voice/NiceF", true, "Hey, I like your energy.");
            Add(Situation.Whatever, SpeechFeel.Med, "Voice/Chatter", false, "Yeah, I hear you.");
            Add(Situation.Whatever, SpeechFeel.Med, "Voice/ChatterF", true, "Whatever, man.");
            Add(Situation.ChatOpen, SpeechFeel.Med, "Voice/Chatter", false, "Man, this city never sleeps.");
            Add(Situation.ChatOpen, SpeechFeel.Med, "Voice/Chatter", false, "You see the game last night?");
            Add(Situation.ChatOpen, SpeechFeel.Med, "Voice/ChatterF", true, "Did you see that?");
            Add(Situation.ChatOpen, SpeechFeel.Med, "Voice/ChatterF", true, "I am so done with this week.");
            Add(Situation.ChatReply, SpeechFeel.Med, "Voice/Chatter", false, "Yeah, I hear you.");
            Add(Situation.ChatReply, SpeechFeel.Med, "Voice/Chatter", false, "Tell me about it.");
            Add(Situation.ChatReply, SpeechFeel.Med, "Voice/ChatterF", true, "I know, right?");
            Add(Situation.ChatReply, SpeechFeel.Med, "Voice/ChatterF", true, "Don't even get me started.");
            Add(Situation.Rant, SpeechFeel.Med, "Voice/Chatter", false, "Traffic's a nightmare today.");
            Add(Situation.Rant, SpeechFeel.High, "Voice/Insult", false, "I've had just about enough of you.");
            Add(Situation.Threaten, SpeechFeel.Med, "Voice/Thug", false, "You picked the wrong day, asshole.");
            Add(Situation.Threaten, SpeechFeel.High, "Voice/Thug", false, "I'll knock your teeth out.");
            Add(Situation.Apology, SpeechFeel.Med, "Voice/Hey", false, "Easy, pal.");
            Add(Situation.Apology, SpeechFeel.Med, "Voice/HeyF", true, "Do you mind?");
            Add(Situation.Cover, SpeechFeel.Med, "Voice/Flee", false, "Get down!");
            Add(Situation.PointOut, SpeechFeel.Med, "Voice/Point", false, "That's the guy. Right there.");
            Add(Situation.PointOut, SpeechFeel.Med, "Voice/PointF", true, "That's him. That's the guy.");
            Add(Situation.Duck, SpeechFeel.High, "Voice/Flee", false, "Holy shit, get down!");
            Add(Situation.Flirt, SpeechFeel.Med, "Voice/FlirtyF", true, "You keep looking. I don't mind.");
            Add(Situation.Flirt, SpeechFeel.High, "Voice/FlirtyF", true, "Careful. I bite.");
            Add(Situation.Diss, SpeechFeel.Med, "Voice/DissF", true, "Ew. Keep walking.");
            Add(Situation.Diss, SpeechFeel.High, "Voice/DissF", true, "Not even if you paid me.");
            Add(Situation.Turf, SpeechFeel.Med, "Voice/Turf", false, "You don't belong on this block.");
            Add(Situation.Turf, SpeechFeel.High, "Voice/Turf", false, "Get the hell off our turf.");
            Add(Situation.Turf, SpeechFeel.Med, "Voice/TurfF", true, "You don't belong here.");
            Add(Situation.Snub, SpeechFeel.Med, "Voice/Snub", false, "This is a business district, not a playground.");
            Add(Situation.Snub, SpeechFeel.High, "Voice/Snub", false, "You look like you crawled out of an alley.");
            Add(Situation.Thug, SpeechFeel.Med, "Voice/Thug", false, "The fuck you looking at?");
            Add(Situation.Thug, SpeechFeel.High, "Voice/Thug", false, "Come on then. Let's go.");


            Add(Situation.LookOut, SpeechFeel.Med, "Voice/Point", false, "Look out!");
            Add(Situation.LookOut, SpeechFeel.High, "Voice/Point", false, "Look out! Get back!");
            Add(Situation.HelpCall, SpeechFeel.High, "Voice/Flee", false, "Help! Somebody help!");
            Add(Situation.HelpCall, SpeechFeel.High, "Voice/FleeF", true, "Help! Please, help me!");
            Add(Situation.ComeHere, SpeechFeel.Med, "Voice/Hey", false, "Hey, come here a second.");
            Add(Situation.Cheer, SpeechFeel.Med, "Voice/Chatter", false, "Yeah! That's what I'm talking about!");
            Add(Situation.Taunt, SpeechFeel.Med, "Voice/Insult", false, "Is that all you got?");
            Add(Situation.Taunt, SpeechFeel.High, "Voice/Insult", false, "Come back here, coward!");
            Add(Situation.Laugh, SpeechFeel.Med, "Voice/Chatter", false, "Ha, you serious?");
            Add(Situation.Pain, SpeechFeel.Med, "Voice/Insult", false, "Ah, damn it.");
            Add(Situation.Pain, SpeechFeel.High, "Voice/Insult", false, "Ah, fuck!");
            Add(Situation.Knocked, SpeechFeel.High, "Voice/Flee", false, "I'm down, I'm down!");
            Add(Situation.GetUp, SpeechFeel.Med, "Voice/Hey", false, "I'm good. I'm good.");
            Add(Situation.FollowMe, SpeechFeel.Med, "Voice/Hey", false, "This way. Stay close.");
            Add(Situation.WaitUp, SpeechFeel.Med, "Voice/Hey", false, "Hey, wait up!");
            Add(Situation.Lost, SpeechFeel.Med, "Voice/ChatterF", true, "I think we're lost.");
            Add(Situation.Weather, SpeechFeel.Med, "Voice/Chatter", false, "Hot as hell out here.");
            Add(Situation.Weather, SpeechFeel.Med, "Voice/ChatterF", true, "At least it's not raining.");
            Add(Situation.TrafficTalk, SpeechFeel.Med, "Voice/Chatter", false, "Traffic's a nightmare today.");
            Add(Situation.HandsUp, SpeechFeel.High, "Voice/Flee", false, "Don't shoot! Don't shoot!");
            Add(Situation.BackOff, SpeechFeel.Med, "Voice/Insult", false, "Back off, pal.");
            Add(Situation.BackOff, SpeechFeel.High, "Voice/Insult", false, "I said back off!");
            Add(Situation.KeepMoving, SpeechFeel.Med, "Voice/Hey", false, "Keep moving. Nothing to see.");
            Add(Situation.NiceRide, SpeechFeel.Med, "Voice/Compliment", false, "Nice ride.");
            Add(Situation.NiceOutfit, SpeechFeel.Med, "Voice/ComplimentF", true, "Okay, I see you.");
            Add(Situation.Jeer, SpeechFeel.Med, "Voice/Diss", false, "Get a job, pal.");
            Add(Situation.Relieved, SpeechFeel.Med, "Voice/Nice", false, "Whew. That was close.");
            Add(Situation.Startled, SpeechFeel.Med, "Voice/Hey", false, "What the hell?");
            Add(Situation.Startled, SpeechFeel.High, "Voice/Hey", false, "Oh shit!");
            Add(Situation.Trip, SpeechFeel.Med, "Voice/Hey", false, "Whoa, easy!");
            Add(Situation.Late, SpeechFeel.Med, "Voice/Chatter", false, "I'm late, I'm late.");
            Add(Situation.WorkTalk, SpeechFeel.Med, "Voice/Chatter", false, "Another long day, huh?");
            Add(Situation.Party, SpeechFeel.Med, "Voice/ChatterF", true, "You going out later?");
            Add(Situation.Sleepy, SpeechFeel.Med, "Voice/Chatter", false, "I need coffee or a nap.");
            Add(Situation.Hungover, SpeechFeel.Med, "Voice/Chatter", false, "Last night was a mistake.");
            Add(Situation.CrowdPart, SpeechFeel.Med, "Voice/Hey", false, "Coming through.");
            Add(Situation.HornYell, SpeechFeel.High, "Voice/NearMiss", false, "Hey! I'm walking here!");

            // --- hood in-group banter: Black speakers, Black-majority district, in-group only ---
            void Hood(Situation s, string ctx, bool fem, string bank, string text)
            {
                Add(s, SpeechFeel.Med, bank, fem, text, PedHeritage.Black, true, text.ToLowerInvariant().Contains("nigga"), ctx);
            }
            Hood(Situation.HoodBanter, "friendly", false, "Voice/HoodIn", "What's up, nigga?");
            Hood(Situation.HoodBanter, "friendly", false, "Voice/HoodIn", "You good, nigga?");
            Hood(Situation.HoodBanter, "friendly", false, "Voice/HoodIn", "Aight, nigga, I got you.");
            Hood(Situation.HoodBanter, "friendly", false, "Voice/HoodIn", "Where you been, nigga?");
            Hood(Situation.HoodBanter, "banter", false, "Voice/HoodIn", "Nigga, please.");
            Hood(Situation.HoodBanter, "banter", false, "Voice/HoodIn", "Shut yo black ass up, nigga.");
            Hood(Situation.HoodBanter, "banter", false, "Voice/HoodIn", "Nigga, you wild for that.");
            Hood(Situation.HoodBanter, "banter", false, "Voice/HoodIn", "Boy, sit yo ass down.");
            Hood(Situation.HoodBanter, "banter", false, "Voice/HoodIn", "Nigga, you funny as hell.");
            Hood(Situation.HoodBanter, "casual-anger", false, "Voice/HoodIn", "Nigga, what you doing?");
            Hood(Situation.ChatOpen, "friendly", false, "Voice/HoodIn", "What's up, nigga?");
            Hood(Situation.ChatReply, "banter", false, "Voice/HoodIn", "Nigga, please.");
            Hood(Situation.HoodBanter, "banter", true, "Voice/HoodInF", "Nigga, please, don't start.");
            Hood(Situation.HoodBanter, "friendly", true, "Voice/HoodInF", "What's good, nigga?");
            Hood(Situation.HoodBanter, "banter", true, "Voice/HoodInF", "Boy, shut yo ass up.");
            Hood(Situation.HoodBanter, "casual-anger", true, "Voice/HoodInF", "Nigga, I know you heard me.");
            Hood(Situation.HoodBanter, "friendly", true, "Voice/HoodInF", "Come here, nigga.");
            Hood(Situation.HoodBanter, "banter", true, "Voice/HoodInF", "Nigga, you ain't slick.");
            Hood(Situation.HoodBanter, "friendly", true, "Voice/HoodInF", "You good, nigga?");
            Hood(Situation.HoodBanter, "banter", true, "Voice/HoodInF", "Shut up, nigga, you so crazy.");
            Hood(Situation.ChatOpen, "friendly", true, "Voice/HoodInF", "What's good, nigga?");
            Hood(Situation.ChatReply, "banter", true, "Voice/HoodInF", "Nigga, please, don't start.");
            return L;
        }
    }
}
