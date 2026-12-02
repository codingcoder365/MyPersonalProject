using System.Collections.Generic;
using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>Eight actual Blender renders. Front is 0, then 45-degree steps toward the character's right.</summary>
    public static class DirectionalCharacterArt
    {
        public enum Role { Player, House, Retired }

        public sealed class Guest
        {
            public readonly string Id, Emoji, Name, Tagline, Description;
            public readonly float Tempo, Swagger;
            public readonly bool Playable;
            /// <summary>Lineup rap sheet. Players: what they're known for and their (unreliable) tell. House: how the bot really plays.</summary>
            public readonly string KnownFor, Tell;
            public readonly string[] Quotes;
            public readonly Role Kind;
            public readonly Color Accent;

            public Guest(string id,string emoji,string name,string tagline,string description,float tempo,float swagger,bool playable=false)
                : this(id, emoji, name, tagline, description, tempo, swagger, playable ? Role.Player : Role.Retired, "", "", new string[0], "f2b632") {}

            public Guest(string id, string emoji, string name, string tagline, string description, float tempo, float swagger,
                Role kind, string knownFor, string tell, string[] quotes, string accent)
            {
                Id = id; Emoji = emoji; Name = name; Tagline = tagline; Description = description; Tempo = tempo; Swagger = swagger;
                Kind = kind; Playable = kind == Role.Player; KnownFor = knownFor; Tell = tell; Quotes = quotes; Accent = PlaceholderArt.Hex(accent);
            }
        }

        // Eight players you can be, three House regulars who fill empty seats, and the Devil.
        // Retired renders stay on disk and still resolve (older phones or saves may carry their emoji).
        public static readonly Guest[] Guests = {
            new Guest("Rook","🦝","Rook","THAT WATCH LOOKS FAMILIAR.","Quick hands. Quicker excuses.\nDefinitely paid for the waistcoat.",1.15f,1f,
                Role.Player,"Quick hands. Quicker excuses.","Adjusts the cap. Then adjusts it back.",
                new[]{"Finders keepers.","I was holding it for you.","Relax. It's a loan."},"c9564f"),
            new Guest("Fox","🦊","Velvet","A COMPLIMENT WITH TEETH.","Never raises a voice. Only the stakes.\nEvery smile has small print.",.85f,1.1f,
                Role.Player,"Raising the stakes. Never the voice.","The smile gets wider. Much wider.",
                new[]{"Darling, I would never.","What a brave little bet.","Shall we make it interesting?"},"e07a3a"),
            new Guest("Frog","🐸","Pockets","KEEPS RECEIPTS. AND GRUDGES.","Counts the chips twice.\nCounts everyone else's three times.",1.05f,.75f,
                Role.Player,"Counting your pile. Twice.","Croaks. Just once.",
                new[]{"I'm writing this down.","That's going in the ledger.","Ribbit. Allegedly."},"7fb24a"),
            new Guest("Owl","🦉","Professor Plumage","HAS DONE THE MATH. ALLEGEDLY.","Remembers every card.\nForgets every losing hand.",.7f,.65f,
                Role.Player,"Remembering every card. Forgetting every loss.","Polishes the spectacles.",
                new[]{"Statistically, you're lying.","I've run the numbers.","Who? Who indeed."},"c7a265"),
            new Guest("Octopus","🐙","Eight-Ball","TOO MANY HANDS TO TRUST.","Lounge singer. Card collector.\nAlways has something up a sleeve.",.82f,1.1f,
                Role.Player,"Lounge singing between rounds.","Changes color. Obviously.",
                new[]{"Nothing up my sleeves. Any of them.","Eight arms. Zero alibis.","Outlook: shady."},"a678c9"),
            new Guest("Rooster","🐔","Rudy","EVERY ENTRANCE IS AN ENCORE.","Has never made a quiet bet.\nWould like you to admire the feathers.",1.25f,1.25f,
                Role.Player,"Never once making a quiet bet.","Puffs up. Way up.",
                new[]{"Hold your applause.","Cock-a-doodle-DOUBT.","Was that a lie? It was spectacular."},"e5483b"),
            new Guest("Ruby","🐱","Ruby","EVERY HEART HAS A COVER CHARGE.","A velvet voice in a satin dress.\nMakes a bad hand sound like an invitation.",.76f,1.06f,
                Role.Player,"An encore. And an unpaid tab.","Tilts her chin. Lets the room wait.",
                new[]{"Darling, that was your opening act.","Eyes up. The bluff's over here.","One more hand? You asked so nicely."},"c56475"),
            new Guest("Dorian","🐺","Dorian","GOOD TAILOR. BAD INTENTIONS.","Smiles like he knows your secrets.\nHis tailor is the only honest man he knows.",.82f,1.02f,
                Role.Player,"Taking your chips. Remembering your name.","Smooths a lapel. Holds the gaze.",
                new[]{"After you. I insist.","Careful. I remember compliments.","The suit is rented. The confidence isn't."},"7ca8b9"),

            new Guest("LuckyLou","🐀","Lucky Lou","RAT. GAMBLER. TERRIBLE ALIBI.","A borrowed suit. A loaded grin.\nLuck is a personality, apparently.",1.25f,.9f,
                Role.House,"Bluffs often. Believes almost anyone.","Keeps a straight face when the honest cards run out.",
                new[]{"Easy money.","Trust me, pal.","Can't kill a rat."},"8fa36f"),
            new Guest("MadameVex","🐍","Madame Vex","THE SPIRITS SAY YOU'RE LYING.","Knows your future. Charges for the details.\nBeing wrong is beneath her.",.68f,1.1f,
                Role.House,"Calls LIAR more than anyone at the table.","Rarely lies herself.",
                new[]{"As foretold.","Darling, you're lying.","The spirits favor me."},"3fa58c"),
            new Guest("BigTony","🐷","Big Tony","BIG SUIT. BIGGER FEELINGS.","Takes every bluff personally.\nInsists the suit still fits.",.72f,1.35f,
                Role.House,"Bluffs the most. Calls the least.","Bluffs bigger when his honest cards run out.",
                new[]{"Tony don't lie.","You're lyin' to Tony?!","Ha! Bulletproof."},"e48aa0"),
            new Guest("Devil","😈","The House","DELIGHTED BY YOUR BAD DECISIONS.","Excellent manners. Terrible odds.\nThe House always enjoys the show.",.85f,1.2f,
                Role.House,"Running the table. Pouring the drinks.","Delighted by every bad decision.",
                new[]{"The House always collects.","Place your lies, sinners.","I love a good liar. I love a bad one more."},"e0342b"),

            new Guest("Bear","🐻","Honey","SMALL TALK. ENORMOUS BETS.","The friendliest high roller in the room.\nUntil somebody touches the honey.",.65f,1.25f),
            new Guest("Unicorn","🦄","Pearl","EXCELLENT TASTE. QUESTIONABLE LUCK.","Sparkles through every accusation.\nCalls a loss an exclusive experience.",.8f,.95f),
            new Guest("Wolf","🐺","Graves","THE QUIET ONE IS COUNTING.","A cardsharp with very sharp cuffs.\nSmiles only when it costs you.",.9f,.8f),
            new Guest("Monkey","🐵","Moxie","A PERFECTLY REASONABLE SCHEME.","Sold the House its own chips.\nWould happily do it again.",1.3f,1.15f),
        };
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, ResourceRequest> pending = new Dictionary<string, ResourceRequest>();
        static readonly HashSet<string> missing = new HashSet<string>();
        static readonly List<string> completed = new List<string>(2);
        static readonly string[] poses = { "angle", "blink", "worried", "shocked", "smug" };
        internal const int AsyncRequestLimit = 2;
        internal static int PendingRequestCount => pending.Count;
        internal static int AsyncRequestsStarted { get; private set; }
        internal static int SynchronousLoads { get; private set; }
        public static readonly string[] DirectionNames = { "FRONT", "FRONT / RIGHT", "RIGHT", "BACK / RIGHT", "BACK", "BACK / LEFT", "LEFT", "FRONT / LEFT" };

        /// <summary>Who you can be, in lineup order.</summary>
        public static Guest[] Players => Of(Role.Player);
        /// <summary>The bots who fill empty seats, then the Devil.</summary>
        public static Guest[] House => Of(Role.House);

        static Guest[] Of(Role kind)
        {
            var list = new List<Guest>();
            foreach (var guest in Guests) if (guest.Kind == kind) list.Add(guest);
            return list.ToArray();
        }

        public static Sprite LuckyLou(int direction, string expression = "angle")
            => Frame("LuckyLou",direction,expression);

        public static Guest ForEmoji(string emoji)
        {
            // Active roles take priority over legacy renders that share an emoji (Dorian / retired Graves).
            foreach(var guest in Guests)if(guest.Emoji==emoji&&guest.Kind!=Role.Retired)return guest;
            foreach(var guest in Guests)if(guest.Emoji==emoji)return guest;
            return ById(emoji=="🐭"?"LuckyLou":"Rook");
        }

        public static Guest ById(string id)
        {
            foreach (var guest in Guests) if (guest.Id == id) return guest;
            return Guests[0];
        }

        public static Sprite Frame(string character,int direction,string expression="angle")
        {
            direction = ((direction % 8) + 8) % 8;
            var sprite = Load("Characters/" + character + "/" + expression + direction);
            return sprite ? sprite : expression != "angle" ? Load("Characters/" + character + "/angle" + direction) : null;
        }

        /// <summary>
        /// Non-blocking request admission for moving actors. Does not call Resources.Load;
        /// keep the previous frame until true. Resources GPU uploads can still require main-thread work.
        /// </summary>
        public static bool TryFrame(string character, int direction, string expression, out Sprite sprite)
        {
            DrainCompleted();
            direction = ((direction % 8) + 8) % 8;
            string path = "Characters/" + character + "/" + expression + direction;
            if (Ready(path, out sprite)) return true;
            if (!missing.Contains(path)) { Request(path); return false; }
            if (expression != "angle")
            {
                string neutral = "Characters/" + character + "/angle" + direction;
                if (Ready(neutral, out sprite)) return true;
                Request(neutral);
            }
            return false;
        }

        /// <summary>Incrementally prepare only this actor's five poses in its current direction.</summary>
        public static bool WarmDirection(string character, int direction)
        {
            DrainCompleted();
            direction = ((direction % 8) + 8) % 8;
            string prefix = "Characters/" + character + "/";
            bool ready = true;
            foreach (string pose in poses)
            {
                string path = prefix + pose + direction;
                if (Ready(path, out _) || missing.Contains(path)) continue;
                ready = false; Request(path);
            }
            return ready;
        }

        static bool Ready(string path, out Sprite sprite) => cache.TryGetValue(path, out sprite) && sprite;

        static void Request(string path)
        {
            if (Ready(path, out _) || missing.Contains(path) || pending.ContainsKey(path) || pending.Count >= AsyncRequestLimit) return;
            // No waiting queue: callers retry admission. Abandoned poses cannot build an unbounded backlog.
            pending.Add(path, Resources.LoadAsync<Texture2D>(path));
            AsyncRequestsStarted++;
        }

        static void DrainCompleted()
        {
            completed.Clear();
            foreach (var item in pending)
            {
                if (!item.Value.isDone) continue;
                // A synchronous menu caller may already have installed the same frame meanwhile.
                if (!Ready(item.Key, out _)) Store(item.Key, item.Value.asset as Texture2D);
                completed.Add(item.Key);
            }
            foreach (string path in completed) pending.Remove(path);
        }

        static Sprite Store(string path, Texture2D texture)
        {
            if (!texture) { missing.Add(path); return null; }
            // These are flat transparent portraits, not colliders. Four fixed vertices avoid runtime
            // alpha-outline tessellation and physics-shape generation on an expression change.
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.05f), texture.height / 1.85f, 0, SpriteMeshType.FullRect, Vector4.zero, false);
            sprite.name = path; cache[path] = sprite; missing.Remove(path);
            return sprite;
        }

        static Sprite Load(string path)
        {
            DrainCompleted();
            if (Ready(path, out var sprite)) return sprite;
            if (missing.Contains(path)) return null;
            SynchronousLoads++;
            return Store(path, Resources.Load<Texture2D>(path));
        }
        public static int Direction(float relativeDegrees) => Mathf.FloorToInt(Mathf.Repeat(relativeDegrees + 22.5f, 360f) / 45f) % 8;
    }
}
