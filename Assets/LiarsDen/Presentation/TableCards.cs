using System.Collections.Generic;
using LiarsDen.Core;
using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Physical cards always show their backs. Public counts drive the deal, fan reflow and throw
    /// animations; no private face data enters this component.
    /// </summary>
    public sealed class TableCards : MonoBehaviour
    {
        const float CardScale = 0.21f;
        const int MaxPile = 16;
        const float FlightDuration = 0.48f, LandDuration = 0.16f;
        Vector3[] seatSpots;
        CharacterView[] holders;
        readonly int[] selectedCounts = new int[4];
        Vector3 pileSpot;
        readonly List<SeatCard>[] seatCards = { new List<SeatCard>(), new List<SeatCard>(), new List<SeatCard>(), new List<SeatCard>() };
        readonly List<SpriteRenderer> pile = new List<SpriteRenderer>();
        readonly List<Flyer> flyers = new List<Flyer>();
        readonly List<SpriteRenderer> spareFlyers = new List<SpriteRenderer>();
        readonly int[] seatCount = new int[4];
        readonly int[] laidOutCount = { -1, -1, -1, -1 };
        int pileCount, lastPile, lastDealEvent = -1, selectionLimit = 3;
        bool seatMotion;
        int artRevision = -1;
        float impactTime = 1, danger, impactWeight = 1;

        sealed class SeatCard
        {
            public SpriteRenderer Card;
            public Vector3 From, To;
            public Quaternion FromRot, ToRot;
            public float T = 1, Delay, Lift;
            public bool Dealing;
        }
        sealed class Flyer
        {
            public SpriteRenderer Card;
            public Vector3 From, To, Side;
            public float T, Delay, Spin, Anticipation, Danger;
            public Quaternion FromRot, ToRot;
            public bool Landed;
        }

        public void Init(Vector3[] seatTableSpots, Vector3 pileCenter, CharacterView[] actors = null)
        {
            seatSpots = seatTableSpots;
            pileSpot = pileCenter;
            holders = actors;
        }

        /// <summary>Cosmetic intent only: the count of raised backs, never card identities.</summary>
        public void SetSelectedCount(int seat, int count)
        {
            if (seat < 0 || seat >= selectedCounts.Length) return;
            selectedCounts[seat] = Mathf.Clamp(count, 0, Mathf.Min(selectionLimit, seatCount[seat]));
        }

        public int SelectedCount(int seat) => seat >= 0 && seat < 4 ? selectedCounts[seat] : 0;

        public void Clear()
        {
            ClearFlyers();
            for (int i = 0; i < 4; i++)
            {
                seatCount[i] = 0;
                laidOutCount[i] = -1;
                selectedCounts[i] = 0;
                foreach (var card in seatCards[i]) card.Card.gameObject.SetActive(false);
            }
            pileCount = lastPile = 0;
            selectionLimit = 3;
            lastDealEvent = -1;
            impactTime = 1;
            danger = 0;
            seatMotion = false;
            LayoutPile();
        }

        public void Render(GameView v)
        {
            if (seatSpots == null) return;
            selectionLimit = v.Mode == GameMode.Deck ? TableReveal.PlayLimit(v) : 1;
            if (v.Mode == GameMode.Deck && v.Deck != null && v.Deck.FinalClaim >= 0) selectionLimit = 0;
            danger = PublicStakes.Danger(v);
            bool freshDeal = v.Fx != null && v.Fx.Kind == FxKind.Deal && v.Fx.N != lastDealEvent
                && (v.Mode == GameMode.Deck || v.Poker != null && v.Poker.Stage == 0);
            if (freshDeal) lastDealEvent = v.Fx.N;
            int target = v.Mode == GameMode.Deck && v.Deck != null ? v.Deck.Pile : 0;
            if (target < lastPile || freshDeal) ClearFlyers();
            if (target > lastPile && v.Deck?.Last != null)
            {
                int from = v.Deck.Last.Pid;
                int count = target - lastPile;
                if (from >= 0 && from < seatSpots.Length)
                    for (int k = 0; k < count; k++)
                    {
                        int oldCount = Mathf.Max(seatCount[from], count);
                        int slot = Mathf.Max(0, oldCount - count + k);
                        var held = slot < seatCards[from].Count ? seatCards[from][slot].Card : null;
                        Launch(held && held.gameObject.activeSelf ? held.transform.position : SeatSlot(from, slot, oldCount),
                            held ? held.transform.rotation : SeatRotation(from, slot, oldCount), lastPile + k, k * 0.07f);
                    }
            }
            lastPile = pileCount = target;
            for (int i = 0; i < 4; i++)
            {
                var p = i < v.Players.Length ? v.Players[i] : null;
                bool mucked = v.Mode == GameMode.Poker && p != null && p.Folded;
                seatCount[i] = p != null && p.Participating && p.Alive && !mucked ? p.Cards : 0;
                if (freshDeal || v.Phase != Phase.Turn || v.Turn != i || v.Over || seatCount[i] == 0 ||
                    v.Mode == GameMode.Deck && v.Deck != null && v.Deck.FinalClaim >= 0) selectedCounts[i] = 0;
                else selectedCounts[i] = Mathf.Min(selectedCounts[i], Mathf.Min(selectionLimit, seatCount[i]));
            }
            LayoutSeats(freshDeal);
            LayoutPile();
        }

        void Launch(Vector3 from, Quaternion fromRotation, int slot, float delay)
        {
            SpriteRenderer card;
            if (spareFlyers.Count > 0)
            {
                int index = spareFlyers.Count - 1;
                card = spareFlyers[index];
                spareFlyers.RemoveAt(index);
                card.gameObject.SetActive(true);
            }
            else card = MakeCard("Flying card");
            Vector3 direction = pileSpot - from;
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized * (Hash(slot + 18) - 0.5f) * 0.18f;
            var f = new Flyer
            {
                Card = card,
                From = from + Vector3.up * 0.012f,
                To = PileSlot(Mathf.Min(slot, MaxPile - 1)),
                Side = side,
                Delay = delay,
                FromRot = fromRotation,
                ToRot = PileRotation(Mathf.Min(slot, MaxPile - 1)),
                Spin = (Hash(slot + 25) - 0.5f) * Mathf.Lerp(70f, 45f, danger),
                Anticipation = Mathf.Lerp(.07f, .13f, danger),
                Danger = danger,
            };
            card.transform.localScale = Vector3.one * CardScale;
            card.transform.SetPositionAndRotation(f.From, f.FromRot);
            flyers.Add(f);
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (artRevision != CardArtwork.Revision)
            {
                artRevision = CardArtwork.Revision;
                var back = CardArtwork.Back;
                foreach (var list in seatCards) foreach (var card in list) card.Card.sprite = back;
                foreach (var card in pile) card.sprite = back;
                foreach (var flyer in flyers) flyer.Card.sprite = back;
                foreach (var card in spareFlyers) card.sprite = back;
            }
            if (seatMotion || holders != null) AnimateSeats(dt);
            for (int i = flyers.Count - 1; i >= 0; i--)
            {
                var f = flyers[i];
                if (f.Delay > 0) { f.Delay -= dt; continue; }
                f.T += dt;
                float t = Mathf.Clamp01(f.T / FlightDuration);
                // A tiny draw-back lives inside the existing flight duration; committed plays and
                // phone selection never wait on an extra animation timer.
                float release = Mathf.InverseLerp(f.Anticipation, 1, t);
                float travel = 1 - (1 - release) * (1 - release);
                float arc = Mathf.Sin(release * Mathf.PI);
                var position = Vector3.Lerp(f.From, f.To, travel) + Vector3.up * arc * Mathf.Lerp(.28f, .23f, f.Danger) + f.Side * arc;
                if (t < f.Anticipation)
                {
                    float drawBack = Mathf.Sin(t / f.Anticipation * Mathf.PI);
                    position = f.From + (f.From - f.To).normalized * drawBack * .022f - Vector3.up * drawBack * .006f;
                }
                var rotation = Quaternion.AngleAxis(f.Spin * arc, Vector3.up) * Quaternion.Slerp(f.FromRot, f.ToRot, travel);
                rotation *= Quaternion.Euler(arc * 11f, 0, arc * 6f);
                if (t >= 1)
                {
                    if (!f.Landed) { f.Landed = true; impactTime = 0; impactWeight = Mathf.Lerp(.7f, 1f, f.Danger); }
                    float land = Mathf.Clamp01((f.T - FlightDuration) / LandDuration);
                    float bounce = Mathf.Sin(land * Mathf.PI) * (1 - land);
                    position = f.To + Vector3.up * bounce * Mathf.Lerp(.020f, .014f, f.Danger);
                    rotation = f.ToRot * Quaternion.Euler(bounce * 4, 0, 0);
                }
                f.Card.transform.SetPositionAndRotation(position, rotation);
                if (f.T >= FlightDuration + LandDuration)
                {
                    Recycle(f.Card);
                    flyers.RemoveAt(i);
                    LayoutPile();
                }
            }
            if (impactTime < 1)
            {
                impactTime = Mathf.Min(1, impactTime + dt / 0.30f);
                PosePile();
            }
        }

        void LayoutSeats(bool freshDeal)
        {
            for (int s = 0; s < 4; s++)
            {
                var list = seatCards[s];
                int n = seatCount[s];
                bool fanChanged = laidOutCount[s] != n;
                laidOutCount[s] = n;
                bool held = holders != null && s < holders.Length && holders[s];
                while (list.Count < n)
                {
                    var card = MakeCard("Seat " + s + " card");
                    if (holders != null) card.sortingOrder = 3 + list.Count;
                    card.gameObject.SetActive(false);
                    list.Add(new SeatCard { Card = card });
                }
                for (int k = 0; k < list.Count; k++)
                {
                    var card = list[k];
                    bool on = k < n;
                    bool arrived = card.Card.gameObject.activeSelf;
                    card.Card.gameObject.SetActive(on);
                    if (!on) continue;
                    Vector3 target = SeatSlot(s, k, n);
                    Quaternion rotation = SeatRotation(s, k, n);
                    if (!arrived || freshDeal)
                    {
                        card.From = pileSpot + Vector3.up * 0.025f;
                        card.FromRot = Quaternion.Euler(90f, Hash(k + s * 7) * 35 - 17, 0);
                        card.To = target; card.ToRot = rotation;
                        card.Delay = (k * 4 + s) * 0.025f;
                        card.T = 0; card.Dealing = true;
                        card.Lift = 0;
                        card.Card.transform.SetPositionAndRotation(card.From, card.FromRot);
                        card.Card.color = new Color(1, 1, 1, 0);
                        seatMotion = true;
                    }
                    // AnimateSeats already follows a held card's moving hand and selection lift.
                    // Repaints must not mistake that motion for a new fan and cancel a queued deal.
                    else if (fanChanged || !held && ((card.To - target).sqrMagnitude > 0.000001f || Quaternion.Angle(card.ToRot, rotation) > 0.1f))
                    {
                        card.From = card.Card.transform.position;
                        card.FromRot = card.Card.transform.rotation;
                        card.To = target; card.ToRot = rotation;
                        card.Delay = 0; card.T = 0; card.Dealing = false;
                        card.Card.color = Color.white;
                        seatMotion = true;
                    }
                }
            }
        }

        void AnimateSeats(float dt)
        {
            seatMotion = false;
            for (int seat = 0; seat < seatCards.Length; seat++)
                for (int k = 0; k < seatCards[seat].Count; k++)
                {
                    var card = seatCards[seat][k];
                    if (!card.Card.gameObject.activeSelf) continue;
                    bool held = holders != null && seat < holders.Length && holders[seat];
                    if (held)
                    {
                        bool chosen = k >= seatCount[seat] - selectedCounts[seat];
                        card.Lift = Mathf.Lerp(card.Lift, chosen ? .15f : 0, 1 - Mathf.Exp(-dt * 5));
                        card.To = SeatSlot(seat, k, seatCount[seat]) + Vector3.up * card.Lift;
                        card.ToRot = SeatRotation(seat, k, seatCount[seat]) * Quaternion.Euler(-card.Lift * 35, 0, 0);
                    }
                    if (card.T >= 1)
                    {
                        if (held) card.Card.transform.SetPositionAndRotation(card.To, card.ToRot);
                        continue;
                    }
                    seatMotion = true;
                    if (card.Delay > 0) { card.Delay -= dt; continue; }
                    card.T = Mathf.Min(1, card.T + dt / (card.Dealing ? 0.43f : 0.22f));
                    float t = card.T, ease = 1 - Mathf.Pow(1 - t, 3);
                    float arc = card.Dealing ? Mathf.Sin(t * Mathf.PI) * 0.14f : 0;
                    var position = Vector3.Lerp(card.From, card.To, ease) + Vector3.up * arc;
                    var rotation = Quaternion.Slerp(card.FromRot, card.ToRot, ease);
                    card.Card.transform.SetPositionAndRotation(position, rotation);
                    if (card.Dealing) card.Card.color = new Color(1, 1, 1, Mathf.Clamp01(t * 8));
                }
        }

        void LayoutPile()
        {
            int shown = Mathf.Clamp(pileCount - flyers.Count, 0, MaxPile);
            while (pile.Count < shown) pile.Add(MakeCard("Pile card"));
            for (int k = 0; k < pile.Count; k++) pile[k].gameObject.SetActive(k < shown);
            PosePile();
        }

        void PosePile()
        {
            int shown = Mathf.Clamp(pileCount - flyers.Count, 0, MaxPile);
            float response = impactTime >= 1 ? 0 : Mathf.Sin(impactTime * Mathf.PI * 2) * Mathf.Pow(1 - impactTime, 2) * impactWeight;
            for (int k = 0; k < shown; k++)
            {
                float strength = Mathf.Clamp01(1 - (shown - 1 - k) * 0.30f);
                var position = PileSlot(k) + Vector3.up * (Mathf.Abs(response) * 0.012f * strength);
                pile[k].transform.SetPositionAndRotation(position, PileRotation(k) * Quaternion.Euler(0, response * 2 * strength, 0));
            }
        }

        Vector3 SeatSlot(int seat, int k, int n)
        {
            float center = k - (n - 1) * 0.5f;
            if (holders != null && seat < holders.Length && holders[seat])
            {
                var actor = holders[seat];
                return actor.HandPosition + actor.transform.right * (center * .087f)
                    + actor.transform.up * (-Mathf.Abs(center) * .018f)
                    - actor.transform.forward * (k * .004f);
            }
            Vector3 outward = seatSpots[seat] - pileSpot;
            outward.y = 0; outward.Normalize();
            Vector3 sideways = Vector3.Cross(Vector3.up, outward);
            return seatSpots[seat] + sideways * (center * 0.085f) + outward * (Mathf.Abs(center) * 0.012f)
                + Vector3.up * (0.002f + k * 0.0015f);
        }
        Quaternion SeatRotation(int seat, int k, int n)
        {
            if (holders != null && seat < holders.Length && holders[seat])
                return holders[seat].transform.rotation * Quaternion.Euler(-10, 0, -(k - (n - 1) * .5f) * 10);
            Vector3 outward = seatSpots[seat] - pileSpot;
            float angle = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg;
            return Quaternion.Euler(90, angle + (k - (n - 1) * 0.5f) * 9, 0);
        }
        Vector3 PileSlot(int k) => pileSpot + new Vector3(Hash(k + 7) * 0.08f - 0.04f, 0.002f + k * 0.0025f, Hash(k + 3) * 0.06f - 0.03f);
        static Quaternion PileRotation(int k) => Quaternion.Euler(90, Hash(k) * 50 - 25, 0);
        static float Hash(int k) => Mathf.Repeat(Mathf.Sin(k * 12.9898f) * 43758.5453f, 1f);

        void ClearFlyers()
        {
            foreach (var flyer in flyers) Recycle(flyer.Card);
            flyers.Clear();
        }
        void Recycle(SpriteRenderer card)
        {
            card.gameObject.SetActive(false);
            spareFlyers.Add(card);
        }
        SpriteRenderer MakeCard(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * CardScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = CardArtwork.Back;
            return sr;
        }
    }
}
