using System;
using System.Collections.Generic;
using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Procedural placeholder art: palette, UI sprites, card backs and cartoon character portraits.
    /// Everything here is generated at runtime so the project has no art assets yet. Replace with the
    /// artist's sprites (docs/ART_DIRECTION.md) when they exist.
    /// </summary>
    public static class PlaceholderArt
    {
        // Prototype palette (docs/ART_DIRECTION.md section 3).
        public static readonly Color Oxblood = Hex("3a1016");
        public static readonly Color Felt = Hex("1f6a4c");
        public static readonly Color FeltDark = Hex("134733");
        public static readonly Color Brass = Hex("f2b632");
        public static readonly Color Bone = Hex("fff3dc");
        public static readonly Color HellRed = Hex("e0342b");
        public static readonly Color Wood = Hex("5a2a17");
        public static readonly Color Ink = Hex("1b0b0e");
        public static readonly Color Good = Hex("3ccf7a");
        public static readonly Color Panel = new Color(0.11f, 0.04f, 0.05f, 0.92f);

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }

        static Sprite rounded, circle, cardBack, classicCardBack;
        static readonly Dictionary<string, Sprite> characters = new Dictionary<string, Sprite>();

        /// <summary>White rounded rectangle, 9-sliced, for UI panels, buttons and cards (tint with Image.color).</summary>
        public static Sprite Rounded
        {
            get
            {
                if (rounded) return rounded;
                const int s = 64, r = 16;
                var p = new Painter(s, s);
                p.Fill(q => SdRoundBox(q, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), r / (float)s), Color.white);
                rounded = p.ToSprite(new Vector2(0.5f, 0.5f), 100, new Vector4(r, r, r, r));
                return rounded;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (circle) return circle;
                var p = new Painter(64, 64);
                p.Fill(q => SdCircle(q, new Vector2(0.5f, 0.5f), 0.5f), Color.white);
                circle = p.ToSprite(new Vector2(0.5f, 0.5f), 100, Vector4.zero);
                return circle;
            }
        }

        /// <summary>The currently selected pack's back, retained for existing physical card users.</summary>
        public static Sprite CardBack => CardArtwork.Back;

        /// <summary>Quiet teal linen, a worn cream rim and the House's raspberry diamond.</summary>
        public static Sprite HouseCardBack
        {
            get
            {
                if (cardBack) return cardBack;
                const int w = 128, h = 180;
                var p = new Painter(w, h);
                float cx = w / (float)h / 2f;
                var c = new Vector2(cx, .5f);
                var paper = Hex("dfcba6");
                var teal = Hex("214f49");
                var berry = Hex("985365");
                p.Fill(q => SdRoundBox(q,c,new Vector2(cx,.5f),.045f),paper);
                p.Fill(q => SdRoundBox(q,c,new Vector2(cx-.018f,.482f),.035f),teal);
                p.Fill(q => SdRoundBox(q,c,new Vector2(cx-.046f,.454f),.022f),new Color(paper.r,paper.g,paper.b,.45f));
                p.Fill(q => SdRoundBox(q,c,new Vector2(cx-.051f,.449f),.020f),teal);
                // Subtle print flecks, far quieter than the old gold lattice.
                p.Fill(q => Mathf.Max(SdRoundBox(q,c,new Vector2(cx-.055f,.445f),.02f),
                    (Frac(Mathf.Sin(q.x*913.7f+q.y*1737.1f)*43758.5f)-.035f)*.012f),new Color(paper.r,paper.g,paper.b,.075f));
                p.Fill(q => (Mathf.Abs(q.x-cx)/.14f+Mathf.Abs(q.y-.5f)/.205f-1f)*.1f,berry,.006f,paper);
                p.Fill(q => (Mathf.Abs(q.x-cx)/.073f+Mathf.Abs(q.y-.5f)/.112f-1f)*.06f,paper);
                p.Fill(q => SdCircle(q,new Vector2(cx,.79f),.012f),paper);
                p.Fill(q => SdCircle(q,new Vector2(cx,.21f),.012f),paper);
                cardBack=p.ToSprite(new Vector2(.5f,.5f),100,Vector4.zero);
                return cardBack;
            }
        }

        /// <summary>A conventional blue and white geometric back if no licensed back is available.</summary>
        public static Sprite ClassicCardBack
        {
            get
            {
                if (classicCardBack) return classicCardBack;
                const int w = 128, h = 180;
                var p = new Painter(w,h);
                float cx = w/(float)h/2f;
                var c = new Vector2(cx,.5f);
                var paper = Hex("faf9f5");
                var blue = Hex("244c83");
                p.Fill(q => SdRoundBox(q,c,new Vector2(cx,.5f),.045f),paper);
                p.Fill(q => SdRoundBox(q,c,new Vector2(cx-.035f,.465f),.025f),blue);
                p.Fill(q => SdRoundBox(q,c,new Vector2(cx-.052f,.448f),.018f),paper);
                p.Fill(q => SdRoundBox(q,c,new Vector2(cx-.06f,.44f),.014f),blue);
                p.Fill(q =>
                {
                    float inside=SdRoundBox(q,c,new Vector2(cx-.065f,.435f),.01f);
                    float a=Mathf.Abs(Frac((q.x+q.y)*22)-.5f)-.075f;
                    float b=Mathf.Abs(Frac((q.x-q.y)*22)-.5f)-.075f;
                    return Mathf.Max(inside,Mathf.Min(a,b)/22f);
                },new Color(paper.r,paper.g,paper.b,.55f));
                classicCardBack=p.ToSprite(new Vector2(.5f,.5f),100,Vector4.zero);
                return classicCardBack;
            }
        }

        // ---------- characters ----------

        enum Species { Raccoon, Rat, Snake, Pig, Fox, Frog, Bear, Generic }

        static Species SpeciesFor(string emoji)
        {
            switch (emoji)
            {
                case "🦝": return Species.Raccoon;
                case "🐀": return Species.Rat;
                case "🐍": return Species.Snake;
                case "🐷": return Species.Pig;
                case "🦊": return Species.Fox;
                case "🐸": return Species.Frog;
                case "🐻": return Species.Bear;
                default: return Species.Generic;
            }
        }

        /// <summary>
        /// A cartoon upper-body portrait for a seat's emoji (bottom-centre pivot, 1.6 world units tall).
        /// Rat, snake, pig and raccoon match the cast; other avatars get a generic animal.
        /// </summary>
        public static Sprite Character(string emoji)
        {
            emoji = emoji ?? "";
            if (characters.TryGetValue(emoji, out var cached) && cached) return cached;
            const int w = 256, h = 320;
            const float ol = .011f;
            var p = new Painter(w, h);
            var sp = SpeciesFor(emoji);
            var ink = Hex("2a2228"); var paper = Hex("fff3dc");
            Color fur, suit, accent;
            switch (sp)
            {
                case Species.Rat: fur = Hex("a3a2b0"); suit = Hex("343951"); accent = Hex("e994a3"); break;
                case Species.Snake: fur = Hex("71ae68"); suit = Hex("75496b"); accent = Hex("e9b94f"); break;
                case Species.Pig: fur = Hex("efa0a0"); suit = Hex("304b48"); accent = Hex("cd6577"); break;
                case Species.Raccoon: fur = Hex("99948a"); suit = Hex("a84e49"); accent = Hex("353b3d"); break;
                case Species.Fox: fur = Hex("df8a44"); suit = Hex("367768"); accent = paper; break;
                case Species.Frog: fur = Hex("8db467"); suit = Hex("745069"); accent = Hex("d9df9b"); break;
                case Species.Bear: fur = Hex("a87751"); suit = Hex("456778"); accent = Hex("e1b889"); break;
                default:
                    float hue = (Mathf.Abs(emoji.GetHashCode()) % 360) / 360f;
                    fur = Color.HSVToRGB(hue, .4f, .8f);
                    suit = Color.HSVToRGB((hue + .5f) % 1f, .5f, .38f);
                    accent = paper; break;
            }
            void Oval(float x, float y, float rx, float ry, Color color, float border = 0f)
                => p.Fill(q => SdEllipse(q, new Vector2(x, y), new Vector2(rx, ry)), color, border, ink);
            void Line(float x1, float y1, float x2, float y2, float width, Color color)
            {
                var a = new Vector2(x1, y1); var b = new Vector2(x2, y2); var ab = b - a;
                p.Fill(q => (q - a - ab * Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude)).magnitude - width, color);
            }
            void Poly(Color color, float border, params float[] xy)
            {
                var points = new Vector2[xy.Length / 2];
                for (int i = 0; i < points.Length; i++) points[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
                p.Fill(q => CharacterPolygonDistance(q, points), color, border, ink);
            }
            void Eye(float x, float y, float rx, float ry, float lid, Color surround, bool slit = false)
            {
                var c = new Vector2(x, y); var r = new Vector2(rx, ry);
                Oval(x,y,rx,ry,slit ? Hex("f2d36f") : paper,.005f);
                Oval(x+.008f,y-.004f,slit ? .006f : .012f,slit ? .027f : .019f,ink);
                if (!slit) Oval(x+.011f,y+.004f,.003f,.005f,paper);
                float cut = y + ry * (1f-lid);
                p.Fill(q => Mathf.Max(SdEllipse(q,c,r),cut-q.y),surround);
                Line(x-rx*.9f,cut,x+rx*.9f,cut-.004f,.004f,ink);
            }

            // Crooked ears are distinct even when the seat is seen from across the room.
            if (sp == Species.Fox)
            {
                Poly(fur,ol,.185f,.735f,.15f,.96f,.345f,.80f);
                Poly(fur,ol,.47f,.81f,.65f,.935f,.63f,.715f);
                Poly(ink,0,.194f,.82f,.182f,.915f,.285f,.82f);
                Poly(ink,0,.535f,.82f,.617f,.897f,.605f,.79f);
            }
            else if (sp == Species.Rat)
            {
                Oval(.225f,.79f,.108f,.105f,fur,ol); Oval(.225f,.79f,.07f,.07f,accent);
                Oval(.57f,.835f,.091f,.103f,fur,ol); Oval(.57f,.835f,.057f,.07f,accent);
                Line(.196f,.77f,.24f,.808f,.005f,ink);
            }
            else if (sp == Species.Pig)
            {
                Poly(fur,ol,.225f,.735f,.145f,.865f,.295f,.835f,.34f,.735f);
                Poly(fur,ol,.485f,.80f,.65f,.83f,.584f,.697f);
                Poly(accent,0,.205f,.82f,.277f,.798f,.28f,.75f);
                Poly(accent,0,.535f,.785f,.608f,.798f,.575f,.742f);
            }
            else if (sp == Species.Raccoon)
            {
                Poly(fur,ol,.19f,.71f,.19f,.895f,.34f,.805f);
                Poly(fur,ol,.47f,.805f,.62f,.865f,.61f,.70f);
                Poly(accent,0,.224f,.77f,.222f,.842f,.285f,.802f);
                Poly(accent,0,.53f,.795f,.585f,.827f,.58f,.755f);
            }
            else if (sp == Species.Bear || sp == Species.Generic)
            {
                Oval(.23f,.79f,.077f,.078f,fur,ol); Oval(.23f,.79f,.04f,.042f,accent);
                Oval(.567f,.81f,.065f,.072f,fur,ol); Oval(.567f,.81f,.032f,.038f,accent);
            }

            // Tailoring and a too-loose tie bring the silhouettes into the casino palette.
            float broad = sp == Species.Pig || sp == Species.Bear ? .34f : .29f;
            Poly(suit,ol,.4f-broad,.02f,.4f-broad+.014f,.245f,.255f,.38f,.52f,.385f,.4f+broad-.025f,.245f,.4f+broad,.02f);
            if (sp == Species.Rat)
                for (int i=0;i<7;i++) { float x=.16f+i*.074f; Line(x,.025f,x+.022f,.235f,.002f,Hex("777b8e")); }
            Poly(paper,.006f,.325f,.385f,.48f,.38f,.43f,.105f);
            Poly(Color.Lerp(suit,paper,.18f),.006f,.266f,.345f,.329f,.385f,.395f,.12f,.27f,.26f,.30f,.29f);
            Poly(Color.Lerp(suit,ink,.1f),.006f,.48f,.38f,.55f,.335f,.50f,.285f,.535f,.265f,.433f,.11f);
            var tie = sp == Species.Snake ? accent : Hex("d96959");
            Poly(tie,.005f,.389f,.323f,.432f,.337f,.444f,.298f,.41f,.279f);
            Poly(tie,.005f,.411f,.282f,.443f,.298f,.474f,.16f,.444f,.125f,.419f,.156f);
            Line(.555f,.17f,.65f,.187f,.006f,ink);
            Poly(paper,.003f,.57f,.18f,.57f,.217f,.60f,.204f,.62f,.23f,.642f,.19f);
            Oval(.405f,.075f,.012f,.012f,accent,.004f);

            // Angular cheek tufts, lop-sided snouts, and species-specific head proportions.
            if (sp == Species.Fox)
            {
                Poly(fur,ol,.23f,.80f,.42f,.84f,.59f,.78f,.64f,.65f,.69f,.59f,.59f,.60f,.60f,.55f,.42f,.427f,.24f,.53f,.18f,.53f,.19f,.60f,.12f,.61f,.20f,.69f);
                Poly(paper,0,.175f,.60f,.28f,.65f,.39f,.54f,.52f,.65f,.625f,.60f,.548f,.51f,.42f,.445f,.27f,.53f);
            }
            else if (sp == Species.Raccoon)
            {
                Poly(fur,ol,.23f,.785f,.41f,.83f,.575f,.765f,.62f,.66f,.685f,.60f,.615f,.60f,.655f,.55f,.56f,.535f,.485f,.455f,.32f,.45f,.22f,.51f,.145f,.53f,.18f,.59f,.12f,.60f,.18f,.68f);
                Poly(paper,0,.175f,.60f,.292f,.57f,.40f,.60f,.57f,.57f,.61f,.545f,.48f,.475f,.33f,.475f,.225f,.53f);
                Poly(accent,0,.19f,.694f,.33f,.727f,.407f,.675f,.48f,.721f,.604f,.673f,.58f,.597f,.47f,.58f,.404f,.637f,.33f,.585f,.208f,.62f);
                Line(.35f,.787f,.375f,.742f,.009f,ink); Line(.41f,.795f,.428f,.748f,.009f,ink);
            }
            else if (sp == Species.Rat)
            {
                Poly(fur,ol,.26f,.79f,.43f,.83f,.57f,.76f,.61f,.64f,.55f,.53f,.43f,.45f,.30f,.455f,.22f,.52f,.18f,.61f,.20f,.72f);
                Oval(.35f,.54f,.155f,.083f,Color.Lerp(fur,paper,.48f));
                Poly(fur,0,.295f,.80f,.31f,.863f,.35f,.828f,.39f,.862f,.395f,.80f);
            }
            else if (sp == Species.Snake)
            {
                Oval(.404f,.555f,.12f,.19f,fur,ol); Oval(.405f,.68f,.19f,.145f,fur,ol);
                Oval(.404f,.48f,.075f,.08f,Hex("c6cc80"));
                Line(.35f,.50f,.458f,.49f,.003f,Hex("7a9655")); Line(.354f,.47f,.454f,.46f,.003f,Hex("7a9655"));
                Oval(.397f,.815f,.209f,.091f,suit,ol);
                Line(.25f,.825f,.47f,.763f,.006f,accent); Line(.33f,.886f,.48f,.793f,.006f,accent);
                Oval(.505f,.82f,.037f,.043f,accent,.006f);
                Poly(Hex("d96a6f"),.004f,.505f,.849f,.523f,.822f,.503f,.791f,.486f,.818f);
                Oval(.572f,.605f,.024f,.038f,accent,.004f); Oval(.572f,.605f,.011f,.023f,fur);
            }
            else if (sp == Species.Frog)
            {
                Oval(.402f,.625f,.235f,.17f,fur,ol);
                Oval(.287f,.774f,.083f,.09f,fur,ol); Oval(.52f,.754f,.077f,.085f,fur,ol);
                Oval(.405f,.535f,.16f,.067f,accent);
                Oval(.205f,.64f,.023f,.016f,Hex("779555")); Oval(.595f,.62f,.027f,.016f,Hex("779555"));
            }
            else
            {
                Oval(.405f,.635f,sp == Species.Pig ? .23f : .214f,sp == Species.Pig ? .207f : .20f,fur,ol);
                if (sp == Species.Bear) Oval(.413f,.535f,.131f,.083f,accent);
                if (sp == Species.Generic) Oval(.405f,.537f,.113f,.071f,accent);
            }

            float leftY = sp == Species.Frog ? .775f : .675f;
            float rightY = sp == Species.Frog ? .752f : .661f;
            Color lids = sp == Species.Raccoon ? accent : fur;
            Eye(.31f,leftY,.042f,.046f,sp == Species.Pig ? .9f : .5f,lids,sp == Species.Snake);
            Eye(.497f,rightY,.043f,.039f,sp == Species.Rat ? .65f : .95f,lids,sp == Species.Snake);
            Line(.267f,leftY+.065f,.346f,leftY+.052f,.011f,ink);
            Line(.46f,rightY+.047f,.534f,rightY+.068f,.010f,ink);
            if (sp == Species.Snake)
            {
                Line(.268f,.68f,.246f,.696f,.004f,ink); Line(.535f,.662f,.558f,.677f,.004f,ink);
                Poly(ink,0,.293f,.584f,.49f,.555f,.43f,.525f,.345f,.537f);
                Poly(paper,0,.335f,.576f,.355f,.573f,.344f,.548f);
                Line(.42f,.536f,.435f,.491f,.006f,HellRed);
                Line(.435f,.491f,.455f,.478f,.004f,HellRed); Line(.435f,.491f,.427f,.474f,.004f,HellRed);
            }
            else if (sp == Species.Pig)
            {
                Oval(.42f,.566f,.117f,.077f,accent,.007f);
                Oval(.378f,.573f,.018f,.025f,ink); Oval(.467f,.565f,.02f,.023f,ink);
                Line(.327f,.476f,.485f,.467f,.008f,ink);
                Poly(paper,.003f,.463f,.475f,.486f,.479f,.485f,.457f,.467f,.456f);
                Line(.242f,.56f,.258f,.547f,.004f,ink); Line(.55f,.529f,.565f,.548f,.004f,ink);
            }
            else if (sp == Species.Frog)
            {
                Oval(.365f,.641f,.008f,.011f,ink); Oval(.444f,.634f,.008f,.011f,ink);
                Poly(ink,0,.23f,.575f,.40f,.544f,.587f,.579f,.54f,.516f,.398f,.499f,.29f,.529f);
                Poly(paper,0,.27f,.563f,.401f,.544f,.548f,.566f,.523f,.546f,.402f,.527f,.293f,.545f);
                Line(.228f,.57f,.218f,.586f,.006f,ink); Line(.586f,.577f,.594f,.597f,.006f,ink);
            }
            else
            {
                float noseX = sp == Species.Rat ? .322f : .413f;
                Oval(noseX,.585f,sp == Species.Bear ? .053f : .04f,.029f,sp == Species.Rat ? accent : ink,.004f);
                Oval(noseX-.012f,.596f,.012f,.006f,sp == Species.Rat ? paper : Hex("77717a"));
                Poly(ink,0,.315f,.516f,.48f,.519f,.535f,.551f,.501f,.48f,.42f,.467f,.354f,.48f);
                Poly(paper,0,.35f,.51f,.479f,.511f,.51f,.531f,.482f,.495f,.379f,.493f);
                if (sp == Species.Rat)
                {
                    Poly(paper,.003f,.342f,.51f,.378f,.508f,.378f,.468f,.345f,.468f);
                    Line(.36f,.507f,.361f,.473f,.002f,ink);
                    Line(.48f,.485f,.645f,.51f,.004f,Hex("d4ae6e"));
                    Line(.24f,.574f,.134f,.59f,.002f,ink); Line(.24f,.556f,.138f,.545f,.002f,ink);
                }
                if (sp == Species.Fox || sp == Species.Raccoon)
                {
                    Line(.245f,.572f,.212f,.583f,.003f,ink); Line(.255f,.551f,.223f,.552f,.003f,ink);
                    Line(.553f,.565f,.584f,.575f,.003f,ink);
                }
                if (sp == Species.Bear)
                {
                    Poly(paper,.003f,.541f,.586f,.568f,.594f,.587f,.551f,.562f,.543f);
                    Line(.553f,.574f,.575f,.563f,.002f,fur);
                }
            }
            var sprite = p.ToSprite(new Vector2(.5f,0f),200,Vector4.zero);
            sprite.name = "Character " + sp;
            characters[emoji] = sprite;
            return sprite;
        }

        // Closed silhouettes support concave cheek tufts without extra sprite assets.
        static float CharacterPolygonDistance(Vector2 q, Vector2[] vertices)
        {
            float distance = float.MaxValue;
            bool inside = false;
            for (int i=0,j=vertices.Length-1;i<vertices.Length;j=i++)
            {
                Vector2 a=vertices[j],b=vertices[i],edge=b-a;
                Vector2 closest=a+edge*Mathf.Clamp01(Vector2.Dot(q-a,edge)/Mathf.Max(edge.sqrMagnitude,.000001f));
                distance=Mathf.Min(distance,(q-closest).sqrMagnitude);
                if ((a.y>q.y)!=(b.y>q.y) && q.x<(b.x-a.x)*(q.y-a.y)/(b.y-a.y)+a.x) inside=!inside;
            }
            return Mathf.Sqrt(distance)*(inside ? -1f : 1f);
        }

        // ---------- signed distance helpers (units: fractions of the texture height) ----------

        static float Frac(float x) => x - Mathf.Floor(x);
        static float SdCircle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        static float SdEllipse(Vector2 p, Vector2 c, Vector2 r)
        {
            var d = p - c;
            float k = new Vector2(d.x / r.x, d.y / r.y).magnitude;
            return (k - 1f) * Mathf.Min(r.x, r.y);
        }

        static float SdRoundBox(Vector2 p, Vector2 c, Vector2 half, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + new Vector2(r, r);
            return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
        }

        /// <summary>Tiny anti-aliased shape painter.</summary>
        sealed class Painter
        {
            readonly int w, h;
            readonly Color[] px;

            public Painter(int width, int height)
            {
                w = width;
                h = height;
                px = new Color[w * h];
            }

            public void Fill(Func<Vector2, float> sdf, Color color, float outline = 0f, Color outlineColor = default)
            {
                if (outline > 0f) Paint(q => sdf(q) - outline, outlineColor);
                Paint(sdf, color);
            }

            void Paint(Func<Vector2, float> sdf, Color c)
            {
                float pxSize = 1f / h;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var q = new Vector2((x + 0.5f) / h, (y + 0.5f) / h);
                        float cov = Mathf.Clamp01(0.5f - sdf(q) / pxSize) * c.a;
                        if (cov <= 0f) continue;
                        int i = y * w + x;
                        var d = px[i];
                        float outA = cov + d.a * (1f - cov);
                        px[i] = outA <= 0f
                            ? Color.clear
                            : new Color(
                                (c.r * cov + d.r * d.a * (1f - cov)) / outA,
                                (c.g * cov + d.g * d.a * (1f - cov)) / outA,
                                (c.b * cov + d.b * d.a * (1f - cov)) / outA,
                                outA);
                    }
            }

            public Sprite ToSprite(Vector2 pivot, float pixelsPerUnit, Vector4 border)
            {
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
                tex.SetPixels(px);
                tex.Apply(false, true);
                return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
            }
        }
    }
}
