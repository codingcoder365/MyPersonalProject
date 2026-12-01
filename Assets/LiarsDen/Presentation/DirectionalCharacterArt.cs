using System.Collections.Generic;
using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>Eight actual Blender renders. Front is 0, then 45-degree steps toward the character's right.</summary>
    public static class DirectionalCharacterArt
    {
        public sealed class Guest
        {
            public readonly string Id, Emoji, Name, Tagline, Description;
            public readonly float Tempo, Swagger;
            public readonly bool Playable;
            public Guest(string id,string emoji,string name,string tagline,string description,float tempo,float swagger,bool playable=false)
            {Id=id;Emoji=emoji;Name=name;Tagline=tagline;Description=description;Tempo=tempo;Swagger=swagger;Playable=playable;}
        }
        public static readonly Guest[] Guests = {
            new Guest("LuckyLou","🐀","Lucky Lou","RAT. GAMBLER. TERRIBLE ALIBI.","A borrowed suit. A loaded grin.\nLuck is a personality, apparently.",1.25f,.9f),
            new Guest("MadameVex","🐍","Madame Vex","THE SPIRITS SAY YOU'RE LYING.","Knows your future. Charges for the details.\nBeing wrong is beneath her.",.68f,1.1f),
            new Guest("BigTony","🐷","Big Tony","BIG SUIT. BIGGER FEELINGS.","Takes every bluff personally.\nInsists the suit still fits.",.72f,1.35f),
            new Guest("Rook","🦝","Rook","THAT WATCH LOOKS FAMILIAR.","Quick hands. Quicker excuses.\nDefinitely paid for the waistcoat.",1.15f,1f,true),
            new Guest("Fox","🦊","Velvet","A COMPLIMENT WITH TEETH.","Never raises a voice. Only the stakes.\nEvery smile has small print.",.85f,1.1f,true),
            new Guest("Frog","🐸","Pockets","KEEPS RECEIPTS. AND GRUDGES.","Counts the chips twice.\nCounts everyone else's three times.",1.05f,.75f,true),
            new Guest("Owl","🦉","Professor Plumage","HAS DONE THE MATH. ALLEGEDLY.","Remembers every card.\nForgets every losing hand.",.7f,.65f,true),
            new Guest("Bear","🐻","Honey","SMALL TALK. ENORMOUS BETS.","The friendliest high roller in the room.\nUntil somebody touches the honey.",.65f,1.25f,true),
            new Guest("Octopus","🐙","Eight-Ball","TOO MANY HANDS TO TRUST.","Lounge singer. Card collector.\nAlways has something up a sleeve.",.82f,1.1f,true),
            new Guest("Rooster","🐔","Rudy","EVERY ENTRANCE IS AN ENCORE.","Has never made a quiet bet.\nWould like you to admire the feathers.",1.25f,1.25f,true),
            new Guest("Unicorn","🦄","Pearl","EXCELLENT TASTE. QUESTIONABLE LUCK.","Sparkles through every accusation.\nCalls a loss an exclusive experience.",.8f,.95f,true),
            new Guest("Wolf","🐺","Graves","THE QUIET ONE IS COUNTING.","A cardsharp with very sharp cuffs.\nSmiles only when it costs you.",.9f,.8f,true),
            new Guest("Monkey","🐵","Moxie","A PERFECTLY REASONABLE SCHEME.","Sold the House its own chips.\nWould happily do it again.",1.3f,1.15f,true),
            new Guest("Devil","😈","The House","DELIGHTED BY YOUR BAD DECISIONS.","Excellent manners. Terrible odds.\nThe House always enjoys the show.",.85f,1.2f)
        };
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        public static readonly string[] DirectionNames = { "FRONT", "FRONT / RIGHT", "RIGHT", "BACK / RIGHT", "BACK", "BACK / LEFT", "LEFT", "FRONT / LEFT" };

        public static Sprite LuckyLou(int direction, string expression = "angle")
            => Frame("LuckyLou",direction,expression);

        public static Guest ForEmoji(string emoji)
        {
            foreach(var guest in Guests)if(guest.Emoji==emoji)return guest;
            return emoji=="🐭"?Guests[0]:Guests[3];
        }

        public static Sprite Frame(string character,int direction,string expression="angle")
        {
            direction = ((direction % 8) + 8) % 8;
            var sprite = Load("Characters/" + character + "/" + expression + direction);
            return sprite ? sprite : expression != "angle" ? Load("Characters/" + character + "/angle" + direction) : null;
        }

        static Sprite Load(string path)
        {
            if (cache.TryGetValue(path, out var sprite) && sprite) return sprite;
            var texture = Resources.Load<Texture2D>(path);
            if (!texture) return null;
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.05f), texture.height / 1.85f);
            sprite.name = path;
            cache[path] = sprite;
            return sprite;
        }

        public static int Direction(float relativeDegrees) => Mathf.FloorToInt(Mathf.Repeat(relativeDegrees + 22.5f, 360f) / 45f) % 8;
    }
}
