using System;
using LiarsDen.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Readable cream cards with the original cast portraits, lifted selection and tactile hover feedback.</summary>
    public sealed class CardWidget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerMoveHandler
    {
        RectTransform body;
        Image bg, back, ring, castPortrait, classicFace;
        Outline paperEdge;
        Shadow paperShadow;
        RectTransform pipRoot;
        readonly Text[] pips = new Text[10];
        static readonly Sprite[] castFaces = new Sprite[4];
        static readonly Color Paper = PlaceholderArt.Hex("f4e7cc"), TealInk = PlaceholderArt.Hex("28584f"), BerryInk = PlaceholderArt.Hex("9f4d65");
        Text rank, oppositeRank, big, word;
        Image readableIndex;
        Text indexLabel;
        CardSuitGraphic indexSuit, acePip;
        bool readableIndexEnabled;
        CardFaceGraphic portrait;
        CanvasGroup opacity;
        Button button;
        const float FlipDuration = 0.30f, DealDuration = 0.46f;
        float lift, liftTarget, liftVelocity, hover, pointerLean;
        float flipTime = FlipDuration, flipDelay, dealTime = DealDuration, dealDelay;
        float restLean, dealLean, selectionTime = 1;
        bool hovered, pressed, requestedFaceKnown, pendingFace, displayingFace;
        Card requestedFace, displayedFace;
        int artworkRevision = -1;

        public static CardWidget Create(Transform parent, float width)
        {
            var rt = Ui.Rect("Card", parent);
            rt.sizeDelta = new Vector2(width, width * CardArtwork.HeightPerWidth);
            var w = rt.gameObject.AddComponent<CardWidget>();
            w.body = Ui.Rect("Body", rt);
            w.body.Fill();
            w.opacity = w.body.gameObject.AddComponent<CanvasGroup>();
            w.ring = Ui.Panel(w.body, "Ring", Color.clear, false);
            w.ring.sprite = CardArtwork.Silhouette;
            w.ring.rectTransform.Fill(-2.5f);
            w.bg = Ui.Panel(w.body, "Face", Paper, false);
            w.bg.sprite = CardArtwork.Silhouette;
            w.bg.rectTransform.Fill();
            w.bg.raycastTarget = true;
            var edge = w.paperEdge = w.bg.gameObject.AddComponent<Outline>();
            edge.effectColor = PlaceholderArt.Hex("69504f");
            edge.effectDistance = new Vector2(.5f, -.5f);
            var shadow = w.paperShadow = w.bg.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.08f, 0.04f, 0.05f, 0.38f);
            shadow.effectDistance = new Vector2(1.2f, -1.5f);

            w.rank = Ui.Label(w.body, "Rank", "", Mathf.RoundToInt(width * 0.26f), PlaceholderArt.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            w.rank.rectTransform.Fill(width * 0.08f);
            w.oppositeRank = Ui.Label(w.body, "Opposite Rank", "", Mathf.RoundToInt(width * 0.19f), PlaceholderArt.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            w.oppositeRank.rectTransform.Fill(width * 0.07f);
            w.oppositeRank.rectTransform.localEulerAngles = new Vector3(0, 0, 180);
            w.big = Ui.Label(w.body, "Big", "", Mathf.RoundToInt(width * 0.57f), PlaceholderArt.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            w.big.rectTransform.Fill();
            w.word = Ui.Label(w.body, "Word", "", Mathf.RoundToInt(width * 0.11f), PlaceholderArt.Ink, TextAnchor.LowerCenter, FontStyle.Bold);
            w.word.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, width * 0.17f), new Vector2(width * 0.8f, width * 0.15f));
            var face = Ui.Rect("Portrait", w.body);
            face.anchorMin = new Vector2(0.08f, 0.23f);
            face.anchorMax = new Vector2(0.92f, 0.79f);
            face.offsetMin = face.offsetMax = Vector2.zero;
            w.portrait = face.gameObject.AddComponent<CardFaceGraphic>();
            w.portrait.raycastTarget = false;
            var cast = Ui.Rect("Cast Portrait", w.body);
            cast.anchorMin = new Vector2(0.14f, 0.22f);
            cast.anchorMax = new Vector2(0.86f, 0.83f);
            cast.offsetMin = cast.offsetMax = Vector2.zero;
            w.castPortrait = cast.gameObject.AddComponent<Image>();
            w.castPortrait.preserveAspect = true;
            w.castPortrait.raycastTarget = false;
            w.castPortrait.enabled = false;
            w.pipRoot = Ui.Rect("Classic Pips", w.body);
            w.pipRoot.Fill();
            var classic = Ui.Rect("Classic Face", w.body);
            classic.Fill();
            w.classicFace = classic.gameObject.AddComponent<Image>();
            w.classicFace.preserveAspect = true;
            w.classicFace.raycastTarget = false;
            w.classicFace.enabled = false;
            AddArtShadow(w.classicFace);
            // The licensed Classic Ace has a very small center pip. A standard vector suit at
            // a readable size preserves its complete face, corners and conventional appearance.
            var ace = Ui.Rect("Readable Ace", w.body);
            ace.Place(Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(width * .46f, width * .54f));
            w.acePip = ace.gameObject.AddComponent<CardSuitGraphic>();
            w.acePip.raycastTarget = false; w.acePip.enabled = false;
            var backRt = Ui.Rect("Back", w.body);
            backRt.Fill();
            w.back = backRt.gameObject.AddComponent<Image>();
            w.back.sprite = CardArtwork.Back;
            w.back.preserveAspect = true;
            w.back.raycastTarget = false;
            AddArtShadow(w.back);
            w.readableIndex = Ui.Panel(w.body, "Readable Index", Paper, false);
            w.readableIndex.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(width * .045f, -width * .045f), new Vector2(width * .31f, width * .55f));
            w.indexLabel = Ui.Label(w.readableIndex.transform, "Value", "", Mathf.RoundToInt(width * .30f),
                PlaceholderArt.Ink, TextAnchor.UpperCenter, FontStyle.Normal);
            w.indexLabel.rectTransform.Fill();
            w.indexLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            w.indexLabel.lineSpacing = .78f;
            var suitRect = Ui.Rect("Suit", w.readableIndex.transform);
            suitRect.Place(new Vector2(.5f, 1), new Vector2(.5f, 1),
                new Vector2(0, -width * .30f), new Vector2(width * .22f, width * .22f));
            w.indexSuit = suitRect.gameObject.AddComponent<CardSuitGraphic>();
            w.indexSuit.raycastTarget = false;
            w.readableIndex.gameObject.SetActive(false);
            w.artworkRevision = CardArtwork.Revision;
            w.ShowBack();
            return w;
        }

        /// <summary>Large live type for small UI cards; hidden backs and pending flips never expose it.</summary>
        public void SetReadableIndex(bool enabled)
        {
            readableIndexEnabled = enabled;
            if (displayingFace && !back.enabled) RefreshReadableIndex(displayedFace);
            else readableIndex.gameObject.SetActive(false);
        }

        void RefreshReadableIndex(Card card)
        {
            readableIndex.gameObject.SetActive(readableIndexEnabled);
            if (!readableIndexEnabled) return;
            bool red = !card.IsDeckCard && (card.Suit == 1 || card.Suit == 2);
            indexLabel.color = red ? PlaceholderArt.Hex("a31624") : PlaceholderArt.Hex("17191b");
            string value = card.IsJoker ? "J" : Names.RankLabel(card.Rank);
            indexLabel.text = value;
            indexSuit.gameObject.SetActive(!card.IsJoker);
            indexSuit.SetSuit(card.IsDeckCard ? 3 : card.Suit);
            indexSuit.color = indexLabel.color;
            // Match the traditional packs' paper without tinting their complete illustrations.
            // Match the stock in each bundled texture, so the enlarged index reads as ink on the card.
            readableIndex.color = CardArtwork.CurrentStyle == CardStyle.Gilded ? PlaceholderArt.Hex("efe3cd")
                : CardArtwork.CurrentStyle == CardStyle.Moonshine ? PlaceholderArt.Hex("e8edf0")
                : CardArtwork.CurrentStyle == CardStyle.Classic ? PlaceholderArt.Hex("f8f2e6") : Paper;
        }

        static void AddArtShadow(Image image)
        {
            var shadow = image.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.04f, .025f, .025f, .32f);
            shadow.effectDistance = new Vector2(1.2f, -1.5f);
        }

        void PaperSurface(bool visible)
        {
            // A complete face/back already contains its paper edge; never put a second rounded frame under it.
            bg.color = visible ? Paper : Color.clear;
            paperEdge.enabled = paperShadow.enabled = visible;
        }

        static Sprite CastFace(Card card)
        {
            int index = card.IsJoker || card.Rank == 11 ? 3 : card.Rank == 13 ? 0 : card.Rank == 12 ? 1 : 2;
            if (castFaces[index]) return castFaces[index];
            string id = index == 0 ? "LuckyLou" : index == 1 ? "MadameVex" : index == 2 ? "Rook" : "Devil";
            var source = DirectionalCharacterArt.Frame(id, 0, "smug");
            if (!source) return null;
            var rect = source.rect;
            var crop = new Rect(rect.x + rect.width * .16f, rect.y + rect.height * .33f, rect.width * .68f, rect.height * .65f);
            var result = Sprite.Create(source.texture, crop, new Vector2(.5f, .5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            result.name = source.name + " card portrait";
            castFaces[index] = result;
            return result;
        }

        public void ShowFace(Card c)
        {
            RefreshArtwork();
            if (requestedFaceKnown && requestedFace == c) return;
            requestedFace = c;
            requestedFaceKnown = pendingFace = true;
            flipTime = 0;
            flipDelay = dealTime < DealDuration ? dealDelay + 0.10f : 0;
        }

        // The pending face is only installed at the edge of the flip, never during its first half.
        void ApplyFace(Card c)
        {
            displayedFace = c;
            displayingFace = true;
            back.enabled = false;
            RefreshReadableIndex(c);
            classicFace.enabled = false;
            acePip.enabled = false;
            HidePips();
            if (CardArtwork.IsTraditional)
            {
                ApplyClassic(c);
                return;
            }
            PaperSurface(true);
            big.fontSize = Mathf.RoundToInt(((RectTransform)transform).rect.width * .57f);
            rank.enabled = oppositeRank.enabled = word.enabled = true;
            var art = c.IsDeckCard || c.Rank >= 11 ? CastFace(c) : null;
            castPortrait.sprite = art;
            castPortrait.enabled = art != null;
            portrait.enabled = c.IsDeckCard && !art;
            big.enabled = !c.IsDeckCard && !art;
            if (c.IsDeckCard)
            {
                Color ink = c.IsJoker || c.Rank == 12 ? BerryInk : TealInk;
                rank.text = oppositeRank.text = c.IsJoker ? "★" : c.Code;
                word.text = c.IsJoker ? "" : Names.DeckSingular(c).ToUpperInvariant();
                rank.color = oppositeRank.color = word.color = ink;
                bg.color = Paper;
                portrait.SetCard(c.Rank);
            }
            else
            {
                var ink = c.Suit == 1 || c.Suit == 2 ? BerryInk : TealInk;
                string suit = c.Suit >= 0 && c.Suit < 4 ? Card.SuitSymbols[c.Suit] : "?";
                rank.text = oppositeRank.text = Names.RankLabel(c.Rank) + "\n<size=" + Mathf.RoundToInt(rank.fontSize * .65f) + ">" + suit + "</size>";
                big.text = suit;
                word.text = "";
                rank.color = oppositeRank.color = big.color = ink;
                bg.color = Paper;
            }
        }

        public void ShowBack()
        {
            back.sprite = CardArtwork.Back;
            back.enabled = true;
            readableIndex.gameObject.SetActive(false);
            rank.enabled = oppositeRank.enabled = big.enabled = word.enabled = portrait.enabled = castPortrait.enabled = classicFace.enabled = false;
            acePip.enabled = false;
            HidePips();
            displayingFace = false;
            requestedFaceKnown = pendingFace = false;
            flipTime = FlipDuration;
            flipDelay = 0;
            PaperSurface(false);
        }

        void RefreshArtwork()
        {
            if (artworkRevision == CardArtwork.Revision) return;
            artworkRevision = CardArtwork.Revision;
            back.sprite = CardArtwork.Back;
            // Repaint only what was already visible. A queued replacement still waits for its flip.
            if (displayingFace && !back.enabled) ApplyFace(displayedFace);
            else PaperSurface(false);
        }

        void ApplyClassic(Card c)
        {
            portrait.enabled = castPortrait.enabled = false;
            var artwork = CardArtwork.Face(c);
            PaperSurface(!artwork);
            classicFace.sprite = artwork;
            classicFace.enabled = artwork != null;
            acePip.enabled = artwork && c.Rank == 14 && !c.IsJoker && CardArtwork.CurrentStyle == CardStyle.Classic;
            if (acePip.enabled)
            {
                acePip.SetSuit(c.IsDeckCard ? 3 : c.Suit);
                acePip.color = !c.IsDeckCard && (c.Suit == 1 || c.Suit == 2) ? PlaceholderArt.Hex("a31624") : Color.black;
            }
            rank.text = oppositeRank.text = c.IsDeckCard ? (c.IsJoker ? "JOKER" : c.Code) : Names.RankLabel(c.Rank);
            rank.enabled = oppositeRank.enabled = big.enabled = word.enabled = false;
            if (artwork) return;

            // Ordinary rank/suit pips are the only fallback: Classic never displays cast art.
            bool red = !c.IsDeckCard && (c.Suit == 1 || c.Suit == 2);
            Color ink = red ? PlaceholderArt.Hex("b21e2b") : PlaceholderArt.Hex("19191b");
            string suit = c.IsDeckCard ? "♠" : c.Suit >= 0 && c.Suit < 4 ? Card.SuitSymbols[c.Suit] : "♠";
            rank.enabled = oppositeRank.enabled = true;
            rank.color = oppositeRank.color = big.color = ink;
            if (c.IsJoker)
            {
                rank.text = oppositeRank.text = "J";
                big.enabled = true;
                big.text = "JOKER";
                big.fontSize = Mathf.RoundToInt(((RectTransform)transform).rect.width * .20f);
                return;
            }
            string label = Names.RankLabel(c.Rank) + "\n<size=" + Mathf.RoundToInt(rank.fontSize * .65f) + ">" + suit + "</size>";
            rank.text = oppositeRank.text = label;
            float width = ((RectTransform)transform).rect.width;
            big.fontSize = Mathf.RoundToInt(width * .57f);
            if (c.Rank >= 11)
            {
                big.enabled = true;
                big.text = c.Rank == 14 ? suit : Names.RankLabel(c.Rank);
                return;
            }
            int count = Mathf.Clamp(c.Rank, 2, 10);
            int rows = count >= 9 ? 4 : count >= 6 ? 3 : 2;
            int paired = rows * 2;
            for (int i = 0; i < count; i++)
            {
                Vector2 position;
                if (count <= 3) position = new Vector2(.5f, Mathf.Lerp(.76f,.24f,i/(float)(count-1)));
                else if (i < paired) position = new Vector2(i%2==0?.35f:.65f,Mathf.Lerp(.76f,.24f,(i/2)/(float)(rows-1)));
                else position = new Vector2(.5f,count-paired==2?(i==paired?.65f:.35f):.5f);
                if (!pips[i])
                {
                    pips[i] = Ui.Label(pipRoot,"Pip " + i,suit,Mathf.RoundToInt(width*.23f),ink,TextAnchor.MiddleCenter);
                    pips[i].rectTransform.sizeDelta = new Vector2(width*.25f,width*.30f);
                }
                var pip = pips[i];
                pip.text = suit; pip.color = ink; pip.enabled = true;
                pip.rectTransform.anchorMin = pip.rectTransform.anchorMax = position;
                pip.rectTransform.anchoredPosition = Vector2.zero;
                pip.rectTransform.localRotation = Quaternion.Euler(0,0,position.y<.5f?180:0);
            }
        }

        void HidePips()
        {
            foreach (var pip in pips) if (pip) pip.enabled = false;
        }

        /// <summary>Restart a hand card's short arrival, with no previous face visible during the delay.</summary>
        public void Deal(float delay, float lean = 0)
        {
            ShowBack();
            dealTime = 0;
            dealDelay = Mathf.Max(0, delay);
            dealLean = lean;
            lift = liftTarget = liftVelocity = hover = 0;
            opacity.alpha = 0;
            opacity.blocksRaycasts = false;
            body.anchoredPosition = new Vector2(-18, -40);
        }

        public void SetHandPosition(int index, int count)
            => restLean = count <= 1 ? 0 : Mathf.Lerp(1.2f, -1.2f, index / (float)(count - 1));

        public void SetRing(Color c) => ring.color = c;
        public void SetDim(bool dim)
        {
            // Keep overlapping paper layers opaque: fading them individually makes
            // the rank patch brighter than the face, which looks like a selection.
            if (button) button.interactable = !dim;
        }
        public void SetLift(float pixels)
        {
            if (pixels > liftTarget) selectionTime = 0;
            liftTarget = pixels;
        }
        public void SetClick(Action onClick)
        {
            if (!button)
            {
                button = gameObject.AddComponent<Button>();
                button.targetGraphic = bg;
                button.transition = Selectable.Transition.None;
            }
            button.onClick.RemoveAllListeners();
            if (onClick != null) button.onClick.AddListener(() => onClick());
            button.interactable = onClick != null;
        }
        void OnDisable() { hovered = pressed = false; }
        void Update()
        {
            if (!body) return;
            RefreshArtwork();
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool canHover = button && button.IsInteractable() && hovered;
            hover = Mathf.Lerp(hover, canHover ? 1 : 0, 1 - Mathf.Exp(-18 * dt));
            lift = Mathf.SmoothDamp(lift, liftTarget + hover * (liftTarget > 0 ? 2 : 8), ref liftVelocity, 0.08f, 800, dt);
            selectionTime = Mathf.Min(1, selectionTime + dt / 0.24f);

            if (dealDelay > 0) dealDelay = Mathf.Max(0, dealDelay - dt);
            else dealTime = Mathf.Min(DealDuration, dealTime + dt);
            if (flipDelay > 0) flipDelay = Mathf.Max(0, flipDelay - dt);
            else if (flipTime < FlipDuration)
            {
                flipTime = Mathf.Min(FlipDuration, flipTime + dt);
                if (pendingFace && flipTime >= FlipDuration * 0.5f)
                {
                    ApplyFace(requestedFace);
                    pendingFace = false;
                }
            }

            float arrival = dealTime / DealDuration;
            float arriveEase = 1 - Mathf.Pow(1 - arrival, 3);
            float settle = Mathf.Sin(arrival * Mathf.PI * 2) * (1 - arrival) * 4;
            float pick = Mathf.Sin(selectionTime * Mathf.PI) * 3;
            var position = new Vector2(-18 * (1 - arriveEase), lift - 40 * (1 - arriveEase) + settle + pick);
            float flipScale = Mathf.Max(0.025f, Mathf.Abs(Mathf.Cos(flipTime / FlipDuration * Mathf.PI)));
            float scale = (pressed && canHover ? 0.975f : 1 + hover * 0.025f) * Mathf.Lerp(0.96f, 1, arriveEase);
            var size = new Vector3(flipScale * scale, scale, 1);
            var rotation = Quaternion.Euler(0, 0, restLean + hover * pointerLean + dealLean * (1 - arriveEase));
            float alpha = Mathf.Clamp01(arrival * 6);
            if ((body.anchoredPosition - position).sqrMagnitude > 0.0001f) body.anchoredPosition = position;
            if ((body.localScale - size).sqrMagnitude > 0.000001f) body.localScale = size;
            if (Quaternion.Angle(body.localRotation, rotation) > 0.01f) body.localRotation = rotation;
            if (Mathf.Abs(opacity.alpha - alpha) > 0.001f) opacity.alpha = alpha;
            opacity.blocksRaycasts = dealDelay <= 0 && arrival > 0.12f;
        }
        public void OnPointerEnter(PointerEventData data) { hovered = true; OnPointerMove(data); }
        public void OnPointerMove(PointerEventData data)
        {
            var rt = (RectTransform)transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, data.position, data.enterEventCamera, out var point))
                pointerLean = Mathf.Clamp(point.x / Mathf.Max(1, rt.rect.width * 0.5f), -1, 1) * -2.2f;
        }
        public void OnPointerExit(PointerEventData data) { hovered = false; pressed = false; }
        public void OnPointerDown(PointerEventData data) { if (data.button == PointerEventData.InputButton.Left) pressed = true; }
        public void OnPointerUp(PointerEventData data) => pressed = false;
    }

    /// <summary>Original, resolution-independent casino faces. Geometric ink shapes keep the cards readable at small sizes.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CardFaceGraphic : MaskableGraphic
    {
        int rank = -1;
        VertexHelper mesh;
        Rect bounds;
        static readonly Color Ink = PlaceholderArt.Hex("2a2228"), Paper = PlaceholderArt.Hex("fff6da"),
            Gold = PlaceholderArt.Hex("eab844"), Coral = PlaceholderArt.Hex("e16058"), Teal = PlaceholderArt.Hex("24766b");
        public void SetCard(int value) { if (rank == value) return; rank = value; SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); mesh = vh; bounds = GetPixelAdjustedRect();
            if (rank == 14) Ace(); else if (rank == 13) King(); else if (rank == 12) Queen(); else Devil();
        }
        Vector3 Point(Vector2 v) => new Vector3(bounds.xMin + bounds.width * v.x, bounds.yMin + bounds.height * v.y, 0);
        void Poly(Color tint, params Vector2[] points)
        {
            int start = mesh.currentVertCount;
            foreach (var p in points) mesh.AddVert(Point(p), tint * color, Vector4.zero);
            for (int i = 1; i < points.Length - 1; i++) mesh.AddTriangle(start, start + i, start + i + 1);
        }
        void Oval(float x, float y, float rx, float ry, Color tint, int steps = 32)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(Point(new Vector2(x, y)), tint * color, Vector4.zero);
            for (int i = 0; i <= steps; i++)
            {
                float a = i * Mathf.PI * 2 / steps;
                mesh.AddVert(Point(new Vector2(x + Mathf.Cos(a) * rx, y + Mathf.Sin(a) * ry)), tint * color, Vector4.zero);
                if (i > 0) mesh.AddTriangle(start, start + i, start + i + 1);
            }
        }
        void Disc(float x, float y, float rx, float ry, Color tint)
        { Oval(x, y, rx, ry, Ink); Oval(x, y, rx - 0.022f, ry - 0.022f, tint); }
        void Stroke(float ax, float ay, float bx, float by, float width, Color tint)
        {
            var a = new Vector2(ax, ay); var b = new Vector2(bx, by);
            var n = new Vector2(-(b - a).y, (b - a).x).normalized * width * 0.5f;
            Poly(tint, a - n, b - n, b + n, a + n);
        }
        void Eye(float x, float y, float radius, bool lookRight)
        {
            Disc(x, y, radius, radius * 1.13f, Paper);
            Oval(x + (lookRight ? 0.018f : -0.016f), y - 0.006f, radius * 0.36f, radius * 0.57f, Ink);
        }
        void Crown(float y, Color fill)
        {
            Poly(Ink, new Vector2(.20f,y),new Vector2(.16f,y+.29f),new Vector2(.33f,y+.20f),new Vector2(.48f,y+.36f),new Vector2(.64f,y+.18f),new Vector2(.85f,y+.31f),new Vector2(.78f,y));
            Poly(fill, new Vector2(.24f,y+.03f),new Vector2(.21f,y+.22f),new Vector2(.34f,y+.15f),new Vector2(.48f,y+.29f),new Vector2(.63f,y+.13f),new Vector2(.80f,y+.24f),new Vector2(.75f,y+.03f));
            Stroke(.25f,y+.07f,.74f,y+.07f,.026f,Ink);
            Oval(.47f,y+.12f,.043f,.052f,Coral);
        }
        void King()
        {
            Disc(.50f,.17f,.36f,.22f,Teal);
            Poly(Paper,new Vector2(.35f,.35f),new Vector2(.48f,.14f),new Vector2(.60f,.35f));
            Disc(.22f,.49f,.11f,.13f,Gold); Disc(.79f,.51f,.10f,.12f,Gold);
            Disc(.5f,.48f,.30f,.32f,Gold);
            Oval(.50f,.35f,.22f,.13f,Paper);
            Eye(.37f,.54f,.07f,true); Eye(.65f,.54f,.07f,true);
            Stroke(.29f,.65f,.43f,.62f,.034f,Ink); Stroke(.59f,.62f,.74f,.68f,.034f,Ink);
            Disc(.51f,.44f,.09f,.063f,Coral);
            Oval(.41f,.35f,.12f,.045f,Ink); Oval(.61f,.36f,.12f,.047f,Ink);
            Stroke(.45f,.27f,.59f,.28f,.025f,Ink);
            Crown(.68f,Gold);
        }
        void Queen()
        {
            Disc(.50f,.17f,.36f,.21f,Coral);
            Disc(.23f,.53f,.12f,.17f,Coral); Disc(.79f,.54f,.12f,.17f,Coral);
            Disc(.5f,.48f,.29f,.31f,PlaceholderArt.Hex("f3c2ad"));
            Eye(.37f,.55f,.075f,false); Eye(.64f,.55f,.075f,false);
            Stroke(.28f,.66f,.45f,.64f,.03f,Ink); Stroke(.57f,.64f,.72f,.69f,.03f,Ink);
            Stroke(.29f,.59f,.24f,.65f,.025f,Ink); Stroke(.71f,.60f,.76f,.66f,.025f,Ink);
            Oval(.30f,.41f,.067f,.035f,Coral); Oval(.71f,.41f,.067f,.035f,Coral);
            Disc(.51f,.43f,.10f,.074f,Coral);
            Oval(.47f,.43f,.017f,.025f,Ink); Oval(.55f,.43f,.017f,.025f,Ink);
            Stroke(.44f,.29f,.59f,.32f,.029f,Ink);
            Disc(.17f,.38f,.045f,.07f,Gold); Disc(.83f,.38f,.045f,.07f,Gold);
            Crown(.71f,Gold);
        }
        void Devil()
        {
            Poly(Ink,new Vector2(.20f,.62f),new Vector2(.08f,.99f),new Vector2(.39f,.76f));
            Poly(Ink,new Vector2(.61f,.76f),new Vector2(.94f,.99f),new Vector2(.79f,.62f));
            Poly(Gold,new Vector2(.23f,.68f),new Vector2(.14f,.91f),new Vector2(.35f,.76f));
            Poly(Gold,new Vector2(.67f,.76f),new Vector2(.88f,.91f),new Vector2(.76f,.68f));
            Disc(.5f,.47f,.36f,.39f,Coral);
            Eye(.35f,.58f,.105f,true); Eye(.65f,.55f,.09f,true);
            Stroke(.23f,.72f,.44f,.67f,.042f,Ink); Stroke(.58f,.65f,.77f,.73f,.042f,Ink);
            Disc(.51f,.44f,.075f,.04f,Gold);
            Disc(.51f,.28f,.24f,.115f,Paper);
            Stroke(.34f,.29f,.68f,.28f,.018f,Ink);
            Stroke(.46f,.37f,.46f,.20f,.019f,Ink); Stroke(.59f,.37f,.59f,.20f,.019f,Ink);
            Poly(Ink,new Vector2(.43f,.10f),new Vector2(.52f,-.005f),new Vector2(.60f,.10f));
        }
        void Ace()
        {
            // The spade has a raised eyebrow: the quietest liar in the deck.
            Oval(.34f,.48f,.22f,.24f,Ink); Oval(.66f,.48f,.22f,.24f,Ink);
            Poly(Ink,new Vector2(.13f,.52f),new Vector2(.50f,.98f),new Vector2(.87f,.52f));
            Poly(Ink,new Vector2(.43f,.35f),new Vector2(.36f,.03f),new Vector2(.66f,.03f),new Vector2(.57f,.35f));
            Oval(.34f,.48f,.185f,.20f,Teal); Oval(.66f,.48f,.185f,.20f,Teal);
            Poly(Teal,new Vector2(.19f,.54f),new Vector2(.50f,.91f),new Vector2(.81f,.54f));
            Eye(.37f,.55f,.085f,false); Eye(.65f,.54f,.075f,false);
            Stroke(.28f,.69f,.45f,.73f,.032f,Gold); Stroke(.58f,.66f,.74f,.64f,.032f,Gold);
            Stroke(.44f,.33f,.64f,.36f,.027f,Paper);
            Oval(.55f,.29f,.055f,.035f,Coral);
        }
    }
}
