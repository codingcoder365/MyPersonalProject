using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// "The Lineup": the cast screen. The playable regulars stand in a police lineup; the pick steps into the
    /// spotlight and delivers a line while everyone else turns to stare. A rap sheet carries each one's habit and
    /// (unreliable) tell. The House tab shows the three bots who fill empty seats, with how they really play.
    /// Looks only: every avatar plays by the same rules.
    /// </summary>
    public sealed class CharacterPreview : MonoBehaviour
    {
        public Action OnClose;
        public Action<string> OnChoose;

        /// <summary>The highlighted character's id.</summary>
        public string SelectedId => lineup != null && lineup.Length > 0 ? lineup[index].Id : "";
        public bool ShowingHouse => house;
        public IReadOnlyList<DirectionalCharacterArt.Guest> Lineup => lineup;

        const float Baseline = -110f;       // where the feet stand, relative to screen centre (1920x1080 reference)
        const float FigureSize = 330f;

        sealed class Slot
        {
            public DirectionalCharacterArt.Guest Guest;
            public RectTransform Root, Figure;
            public Image Art;
            public Text Plate;
            public float Size;
            public float Seed, Scale = 1f, Light = 1f, Hop = 1f, TurnAt;
            public int Facing;
            public string Face = "angle";
            public float FaceUntil, BlinkAt, BlinkUntil;
        }

        RectTransform root, stage, bubble, spotlight, pool;
        Image spotImage, poolImage;
        Text title, subtitle, sheetNumber, sheetName, sheetTag, knownLabel, knownText, tellLabel, tellText, sheetNote, seatStamp, bubbleText;
        Button choose, back, playersTab, houseTab;
        RectTransform sheet;
        readonly List<Slot> slots = new List<Slot>();
        DirectionalCharacterArt.Guest[] lineup;
        int index, quote;
        bool house;
        float quoteAt, bubblePop, spotPulse, sheetPop;
        string seatedEmoji = "🦝";
        Sfx sfx;
        static Sprite cone, softDot;

        public void Build(RectTransform canvas)
        {
            var background = Ui.Panel(canvas, "Character Preview", PlaceholderArt.Hex("0e1716"), false);
            background.raycastTarget = true;
            root = background.rectTransform.Fill();

            // The lineup wall: painted boards with height marks, the floor below the baseline stays dark.
            var wall = Ui.Panel(root, "Lineup Wall", PlaceholderArt.Hex("1e302d"), false);
            var wallRt = wall.rectTransform.Fill();
            wallRt.offsetMin = new Vector2(0, 540 + Baseline);
            for (int i = 1; i <= 8; i++)
            {
                float y = Baseline + i * 66f;
                var line = Ui.Panel(root, "Height " + i, new Color(1f, .95f, .85f, i % 2 == 0 ? .16f : .08f), false);
                line.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, y), new Vector2(1920, i % 2 == 0 ? 3 : 2));
                if (i % 2 != 0) continue;
                for (int side = -1; side <= 1; side += 2)
                {
                    var mark = Ui.Label(root, "Feet", i / 2 + 2 + " FT", 18, new Color(1f, .95f, .85f, .32f), side < 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, FontStyle.Bold);
                    mark.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(side * 890, y + 16), new Vector2(120, 26));
                }
            }
            var kick = Ui.Panel(root, "Baseboard", PlaceholderArt.Hex("2b1c14"), false);
            kick.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, 1f), new Vector2(0, Baseline + 2), new Vector2(1920, 14));

            // Spotlight: a soft cone from the rafters and a pool of light on the floor, both follow the pick.
            spotImage = Ui.Panel(root, "Spotlight", new Color(1f, .87f, .62f, .5f), false);
            spotImage.sprite = Cone;
            spotlight = spotImage.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, 0f), new Vector2(0, Baseline - 30), new Vector2(520, 700));
            poolImage = Ui.Panel(root, "Light Pool", new Color(1f, .85f, .55f, .55f), false);
            poolImage.sprite = SoftDot;
            pool = poolImage.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, Baseline - 4), new Vector2(330, 74));

            stage = Ui.Rect("Stage", root);
            stage.Fill();

            title = Ui.Label(root, "Title", "THE LINEUP", 76, PlaceholderArt.Bone, TextAnchor.UpperLeft, FontStyle.Normal, true);
            title.font = Ui.DisplayFont;
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(66, -28), new Vector2(900, 100));
            title.rectTransform.localEulerAngles = new Vector3(0, 0, 1.5f);
            subtitle = Ui.Label(root, "Subtitle", "", 26, PlaceholderArt.Brass, TextAnchor.UpperLeft, FontStyle.Italic, true);
            subtitle.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(72, -126), new Vector2(1000, 38));

            playersTab = Ui.Button(root, "PlayersTab", "THE PLAYERS", PlaceholderArt.Brass, PlaceholderArt.Ink, () => { Tap(); ShowHouse(false); }, 21);
            ((RectTransform)playersTab.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-284, -92), new Vector2(230, 52));
            houseTab = Ui.Button(root, "HouseTab", "THE HOUSE", PlaceholderArt.Brass, PlaceholderArt.Ink, () => { Tap(); ShowHouse(true); }, 21);
            ((RectTransform)houseTab.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -92), new Vector2(230, 52));

            // Speech bubble with a little tail.
            var bubbleBg = Ui.Panel(root, "Quote Bubble", PlaceholderArt.Bone);
            bubble = bubbleBg.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(.5f, 0f), Vector2.zero, new Vector2(440, 72));
            var tail = Ui.Panel(bubble, "Tail", PlaceholderArt.Bone, false);
            tail.rectTransform.Place(new Vector2(.5f, 0f), new Vector2(.5f, .5f), new Vector2(-40, 0), new Vector2(22, 22));
            tail.rectTransform.localEulerAngles = new Vector3(0, 0, 45);
            bubbleText = Ui.Label(bubble, "Text", "", 25, PlaceholderArt.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            bubbleText.rectTransform.Fill(10);
            bubbleText.resizeTextForBestFit = true; bubbleText.resizeTextMinSize = 15; bubbleText.resizeTextMaxSize = 25;
            bubbleText.verticalOverflow = VerticalWrapMode.Truncate;

            BuildSheet();

            choose = Ui.Button(root, "Choose", "", PlaceholderArt.Brass, PlaceholderArt.Ink, Choose, 30);
            ((RectTransform)choose.transform).Place(new Vector2(.5f, 0f), new Vector2(.5f, .5f), new Vector2(700, 196), new Vector2(410, 86));
            back = Ui.Button(root, "Back", "Back", new Color(1, 1, 1, .1f), PlaceholderArt.Bone, Back, 23);
            ((RectTransform)back.transform).Place(new Vector2(.5f, 0f), new Vector2(.5f, .5f), new Vector2(700, 96), new Vector2(410, 56));
            var keys = Ui.Label(root, "Keys", "← →  browse   ·   Enter  sit   ·   Tab  the House   ·   Esc  back", 15, new Color(1, 1, 1, .4f), TextAnchor.MiddleCenter);
            keys.rectTransform.Place(new Vector2(.5f, 0f), new Vector2(.5f, .5f), new Vector2(700, 40), new Vector2(560, 24));
            Hide();
        }

        void BuildSheet()
        {
            var paper = Ui.Panel(root, "Rap Sheet", PlaceholderArt.Bone);
            sheet = paper.rectTransform.Place(new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(-190, 30), new Vector2(1200, 262));
            sheet.localEulerAngles = new Vector3(0, 0, -.8f);
            var shadow = paper.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .55f);
            shadow.effectDistance = new Vector2(10, -12);

            sheetNumber = SheetLabel("Number", 20, PlaceholderArt.HellRed, 30, -18, 420, 28, FontStyle.Bold);
            sheetName = SheetLabel("Name", 58, PlaceholderArt.Ink, 28, -46, 440, 84, FontStyle.Normal);
            sheetName.font = Ui.DisplayFont;
            sheetName.resizeTextForBestFit = true; sheetName.resizeTextMinSize = 26; sheetName.resizeTextMaxSize = 58;
            sheetName.verticalOverflow = VerticalWrapMode.Truncate;   // best fit only shrinks text that would otherwise spill
            sheetName.alignment = TextAnchor.MiddleLeft;
            sheetTag = SheetLabel("Tagline", 20, PlaceholderArt.HellRed, 30, -136, 430, 60, FontStyle.Bold);
            var rule = Ui.Panel(sheet, "Divider", new Color(PlaceholderArt.Ink.r, PlaceholderArt.Ink.g, PlaceholderArt.Ink.b, .22f), false);
            rule.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(482, -24), new Vector2(3, 214));

            var labelInk = PlaceholderArt.Hex("8a6a1c");
            knownLabel = SheetLabel("KnownLabel", 17, labelInk, 512, -24, 660, 24, FontStyle.Bold);
            knownText = SheetLabel("Known", 27, PlaceholderArt.Ink, 512, -48, 660, 40, FontStyle.Normal);
            tellLabel = SheetLabel("TellLabel", 17, labelInk, 512, -100, 660, 24, FontStyle.Bold);
            tellText = SheetLabel("Tell", 27, PlaceholderArt.Ink, 512, -124, 660, 40, FontStyle.Normal);
            sheetNote = SheetLabel("Note", 17, new Color(PlaceholderArt.Ink.r, PlaceholderArt.Ink.g, PlaceholderArt.Ink.b, .55f), 512, -192, 660, 50, FontStyle.Italic);

            seatStamp = Ui.Label(sheet, "Your Seat", "YOUR SEAT", 28, PlaceholderArt.HellRed, TextAnchor.MiddleCenter, FontStyle.Bold);
            seatStamp.font = Ui.DisplayFont;
            seatStamp.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, -14), new Vector2(230, 50));
            seatStamp.rectTransform.localEulerAngles = new Vector3(0, 0, 9);
            var ring = seatStamp.gameObject.AddComponent<Outline>();
            ring.effectColor = new Color(PlaceholderArt.HellRed.r, PlaceholderArt.HellRed.g, PlaceholderArt.HellRed.b, .35f);
            ring.effectDistance = new Vector2(2, -2);
        }

        Text SheetLabel(string name, int size, Color color, float x, float y, float w, float h, FontStyle style)
        {
            var t = Ui.Label(sheet, name, "", size, color, TextAnchor.UpperLeft, style);
            t.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(w, h));
            return t;
        }

        // ---------- public controls ----------

        public void Open()
        {
            root.gameObject.SetActive(true);
            house = false;
            Populate(DirectionalCharacterArt.Players);
            int seat = Array.FindIndex(lineup, g => g.Emoji == seatedEmoji);
            Select(seat < 0 ? 0 : seat, true);
        }

        public void Hide() { if (root) root.gameObject.SetActive(false); }

        /// <summary>Switch between the players you can be and the House regulars you play against.</summary>
        public void ShowHouse(bool on)
        {
            if (lineup != null && on == house) return;
            house = on;
            Populate(on ? DirectionalCharacterArt.House : DirectionalCharacterArt.Players);
            int seat = on ? -1 : Array.FindIndex(lineup, g => g.Emoji == seatedEmoji);
            Select(seat < 0 ? 0 : seat, true);
        }

        public void SelectGuest(int step) => Select(((index + step) % lineup.Length + lineup.Length) % lineup.Length, false);

        public void Select(int i, bool instant = false)
        {
            if (lineup == null || lineup.Length == 0) return;
            int previous = index;
            index = Mathf.Clamp(i, 0, lineup.Length - 1);
            float now = Time.unscaledTime;
            for (int s = 0; s < slots.Count; s++)
            {
                var slot = slots[s];
                bool picked = s == index;
                slot.Facing = picked ? 0 : s < index ? 7 : 1;   // everyone turns to stare at the pick
                slot.TurnAt = instant ? now : now + Mathf.Abs(s - index) * .07f;
                if (picked)
                {
                    slot.Hop = instant ? 1f : 0f;
                    slot.Face = "shocked"; slot.FaceUntil = now + .24f;
                }
                else if (s == previous && !instant && previous != index) { slot.Face = "worried"; slot.FaceUntil = now + .7f; }
            }
            quote = 0;
            quoteAt = now + 3.6f;
            bubblePop = sheetPop = spotPulse = 1f;
            Render();
            if (instant) spotlight.anchoredPosition = new Vector2(slots[index].Root.anchoredPosition.x, Baseline - 30);
            else Tap();
        }

        public void Choose()
        {
            var guest = lineup[index];
            if (!guest.Playable) return;
            Tap();
            seatedEmoji = guest.Emoji;
            OnChoose?.Invoke(guest.Emoji);
            Hide();
            OnClose?.Invoke();
        }

        void Back() { Tap(); Hide(); OnClose?.Invoke(); }

        void Tap()
        {
            if (!sfx) sfx = FindAnyObjectByType<Sfx>();
            if (sfx) sfx.Tap();
        }

        // ---------- building the row ----------

        void Populate(DirectionalCharacterArt.Guest[] guests)
        {
            lineup = guests;
            foreach (var slot in slots) if (slot.Root) Destroy(slot.Root.gameObject);
            slots.Clear();
            // Keep all eight choices, including their selected pop, within the 1920-wide design frame.
            float spacing = guests.Length > 6 ? 220f : guests.Length > 4 ? 270f : 340f;
            float figureSize = guests.Length > 6 ? 290f : FigureSize;
            for (int i = 0; i < guests.Length; i++)
            {
                var guest = guests[i];
                var slotRoot = Ui.Rect("Slot " + guest.Id, stage);
                slotRoot.Place(new Vector2(.5f, .5f), new Vector2(.5f, 0f), new Vector2((i - (guests.Length - 1) * .5f) * spacing, Baseline), new Vector2(spacing - 10, figureSize));

                var figure = Ui.Rect("Figure", slotRoot);
                figure.Place(new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(0, -figureSize * .06f), new Vector2(figureSize, figureSize));
                var art = figure.gameObject.AddComponent<Image>();
                art.preserveAspect = true;
                art.raycastTarget = true;
                int pick = i;
                var hit = figure.gameObject.AddComponent<Button>();
                hit.targetGraphic = art;
                var colors = hit.colors; colors.highlightedColor = Color.white; colors.pressedColor = Color.white; hit.colors = colors;
                hit.transition = Selectable.Transition.None;
                hit.onClick.AddListener(() => { if (index != pick) Select(pick); });

                var plate = Ui.Panel(slotRoot, "Placard", PlaceholderArt.Hex("121212"));
                plate.rectTransform.Place(new Vector2(.5f, 0f), new Vector2(.5f, 1f), new Vector2(0, -18), new Vector2(Mathf.Min(220, spacing - 40), 52));
                var plateText = Ui.Label(plate.transform, "Text", "", 19, PlaceholderArt.Bone, TextAnchor.MiddleCenter, FontStyle.Bold);
                plateText.rectTransform.Fill(4);
                plateText.text = (i + 1) + "  ·  " + guest.Name.ToUpperInvariant();
                plateText.resizeTextForBestFit = true; plateText.resizeTextMinSize = 12; plateText.resizeTextMaxSize = 19;
                plateText.verticalOverflow = VerticalWrapMode.Truncate;

                slots.Add(new Slot
                {
                    Guest = guest, Root = slotRoot, Figure = figure, Art = art, Plate = plateText, Size = figureSize,
                    Seed = i * 1.7f + guest.Tempo, BlinkAt = Time.unscaledTime + 1f + i * .53f,
                });
            }
            Ui.SetButton(playersTab, null, true);
            Ui.SetButton(houseTab, null, true);
            Tab(playersTab, !house);
            Tab(houseTab, house);
            subtitle.text = house
                ? "Your opponents. They fill every empty seat, and these are their real habits."
                : "Pick your sinner. Everyone here is guilty of something.";
        }

        static void Tab(Button b, bool on)
        {
            b.targetGraphic.color = on ? PlaceholderArt.Brass : new Color(1, 1, 1, .1f);
            var label = b.GetComponentInChildren<Text>();
            if (label) label.color = on ? PlaceholderArt.Ink : PlaceholderArt.Bone;
        }

        void Render()
        {
            var guest = lineup[index];
            sheetNumber.text = (house ? "HOUSE REGULAR  No. " : "No. ") + (index + 1);
            sheetName.text = guest.Name.ToUpperInvariant();
            sheetTag.text = guest.Tagline;
            knownLabel.text = house ? "PLAYS LIKE" : "KNOWN FOR";
            knownText.text = guest.KnownFor;
            tellLabel.text = house ? "WATCH FOR" : "THE TELL (UNRELIABLE)";
            tellText.text = guest.Tell;
            sheetNote.text = house
                ? (guest.Id == "Devil" ? "Hosts every table. Never plays. Never needs to." : "Bot. Takes any seat a human leaves empty.")
                : "Looks only. Everyone plays by the same rules.";
            seatStamp.gameObject.SetActive(!house && guest.Emoji == seatedEmoji);
            Ui.SetButton(choose, guest.Playable ? "Sit as " + guest.Name + "  ›" : "House only", guest.Playable);
            SetQuote();
        }

        void SetQuote()
        {
            var guest = lineup[index];
            bubbleText.text = guest.Quotes.Length == 0 ? "…" : "“" + guest.Quotes[quote % guest.Quotes.Length] + "”";
            bubblePop = 1f;
        }

        // ---------- motion ----------

        void Update()
        {
            if (!root || !root.gameObject.activeSelf || lineup == null || slots.Count == 0) return;
            float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            HandleKeys();

            for (int s = 0; s < slots.Count; s++)
            {
                var slot = slots[s];
                bool picked = s == index;
                slot.Scale = Mathf.Lerp(slot.Scale, picked ? 1.2f : .92f, 1f - Mathf.Exp(-dt * 10f));
                slot.Light = Mathf.Lerp(slot.Light, picked ? 1f : 0f, 1f - Mathf.Exp(-dt * 8f));
                slot.Hop = Mathf.Min(1f, slot.Hop + dt / .38f);
                float bob = Mathf.Sin((now + slot.Seed) * 1.9f * slot.Guest.Tempo) * 4f * slot.Guest.Swagger;
                float hop = Mathf.Sin(slot.Hop * Mathf.PI) * 30f;
                slot.Figure.localScale = new Vector3(1f, 1f, 1f) * slot.Scale;
                slot.Figure.anchoredPosition = new Vector2(Mathf.Sin((now + slot.Seed) * 1.1f) * 2f * slot.Guest.Swagger, -slot.Size * .06f + bob + hop);
                var shade = new Color(.3f, .34f, .37f);
                slot.Art.color = Color.Lerp(shade, Color.white, slot.Light);
                slot.Plate.color = Color.Lerp(new Color(1, 1, 1, .5f), PlaceholderArt.Brass, slot.Light);

                // Expressions: a startled hop into the light, then the character's best smug; blinks for everyone.
                string face = slot.Face;
                if (now >= slot.FaceUntil) face = slot.Face = picked ? "smug" : "angle";
                if (now >= slot.BlinkAt) { slot.BlinkUntil = now + .13f; slot.BlinkAt = now + 2.4f + Mathf.Repeat(slot.Seed * 7.3f + now * .41f, 2.6f) / slot.Guest.Tempo; }
                if (now < slot.BlinkUntil && (face == "angle" || face == "smug")) face = "blink";
                int facing = now >= slot.TurnAt ? slot.Facing : 0;
                var sprite = DirectionalCharacterArt.Frame(slot.Guest.Id, facing, face);
                if (!sprite) sprite = PlaceholderArt.Character(slot.Guest.Emoji);
                if (slot.Art.sprite != sprite) slot.Art.sprite = sprite;
            }

            var pick = slots[index];
            float x = pick.Root.anchoredPosition.x;
            spotPulse = Mathf.Max(0f, spotPulse - dt * 2.2f);
            spotlight.anchoredPosition = new Vector2(Mathf.Lerp(spotlight.anchoredPosition.x, x, 1f - Mathf.Exp(-dt * 12f)), Baseline - 30);
            pool.anchoredPosition = new Vector2(spotlight.anchoredPosition.x, Baseline - 4);
            float flicker = Mathf.PerlinNoise(now * 2.1f, .3f) * .08f;
            spotImage.color = new Color(1f, .87f, .62f, .42f + flicker + spotPulse * .25f);
            poolImage.color = new Color(1f, .85f, .55f, .45f + flicker + spotPulse * .2f);

            if (now >= quoteAt) { quote++; quoteAt = now + 3.6f; SetQuote(); }
            bubblePop = Mathf.Max(0f, bubblePop - dt * 4f);
            float headTop = Baseline - pick.Size * .06f + pick.Size * pick.Scale * .9f;
            bubble.anchoredPosition = new Vector2(Mathf.Clamp(x + 40f, -720f, 720f), headTop + 22f + Mathf.Sin(now * 2.4f) * 3f);
            bubble.localScale = Vector3.one * (1f + Mathf.Sin(bubblePop * Mathf.PI) * .08f);
            sheetPop = Mathf.Max(0f, sheetPop - dt * 3.5f);
            sheet.localScale = Vector3.one * (1f + Mathf.Sin(sheetPop * Mathf.PI) * .015f);
        }

        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) SelectGuest(-1);
            else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) SelectGuest(1);
            else if (kb.tabKey.wasPressedThisFrame) { Tap(); ShowHouse(!house); }
            else if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && lineup[index].Playable) Choose();
            else if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) Back();
        }

        // ---------- procedural light sprites ----------

        static Sprite Cone
        {
            get
            {
                if (cone) return cone;
                const int w = 128, h = 256;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Lineup spotlight", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    float v = y / (h - 1f);                        // 0 = floor, 1 = rafters
                    float half = Mathf.Lerp(.5f, .1f, v);           // the beam narrows toward the lamp
                    float body = Mathf.Lerp(.75f, .12f, v);
                    for (int x = 0; x < w; x++)
                    {
                        float u = Mathf.Abs(x / (w - 1f) - .5f);
                        float edge = Mathf.Clamp01((half - u) / (half * .45f));
                        px[y * w + x] = new Color32(255, 255, 255, (byte)(255 * edge * edge * body));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                cone = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, 0f), 100f);
                return cone;
            }
        }

        static Sprite SoftDot
        {
            get
            {
                if (softDot) return softDot;
                const int s = 64;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "Lineup light pool", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[s * s];
                for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float r = new Vector2(x + .5f - s * .5f, y + .5f - s * .5f).magnitude / (s * .5f);
                    float a = Mathf.Clamp01(1f - r);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(255 * a * a));
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                softDot = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 100f);
                return softDot;
            }
        }
    }
}
