using System;
using System.Collections.Generic;
using NUnit.Framework;
using static LiarsDen.Core.Tests.TestUtil;

namespace LiarsDen.Core.Tests
{
    /// <summary>Poker hand rankings (engine.js evalAny / bestHand / handName).</summary>
    public class HandEvaluatorTests
    {
        static HandScore Best(string cards) => HandEvaluator.BestHand(Cards(cards));

        [Test]
        public void Categories_RankInStandardOrder()
        {
            var hands = new[]
            {
                ("9h Th Jh Qh Kh", HandCategory.StraightFlush),
                ("7c 7d 7h 7s 2c", HandCategory.FourOfAKind),
                ("5c 5d 5h 9s 9c", HandCategory.FullHouse),
                ("2d 6d 9d Jd Kd", HandCategory.Flush),
                ("4c 5d 6h 7s 8c", HandCategory.Straight),
                ("Qc Qd Qh 3s 8c", HandCategory.ThreeOfAKind),
                ("Jc Jd 4h 4s Ac", HandCategory.TwoPair),
                ("Tc Td 2h 6s 9c", HandCategory.Pair),
                ("Ac Kd 9h 6s 3c", HandCategory.HighCard),
            };
            HandScore prev = default;
            for (int i = 0; i < hands.Length; i++)
            {
                var s = Best(hands[i].Item1);
                Assert.AreEqual(hands[i].Item2, s.Category, hands[i].Item1);
                if (i > 0) Assert.Less(s.Value, prev.Value, $"{hands[i].Item1} should rank below {hands[i - 1].Item1}");
                prev = s;
            }
        }

        [Test]
        public void Wheel_A2345_IsAStraightToTheFive()
        {
            var wheel = Best("Ah 2c 3d 4s 5h");
            Assert.AreEqual(HandCategory.Straight, wheel.Category);
            Assert.AreEqual(5, wheel[0], "Ace plays low");
            Assert.AreEqual("a straight to the 5", HandEvaluator.HandName(wheel));
            Assert.Less(wheel.Value, Best("2c 3d 4s 5h 6c").Value, "the wheel is the lowest straight");
            Assert.Greater(wheel.Value, Best("Ac Ad Ah 4s 5h").Value, "but still beats trips");

            var steelWheel = Best("Ah 2h 3h 4h 5h");
            Assert.AreEqual(HandCategory.StraightFlush, steelWheel.Category);
            Assert.AreEqual(5, steelWheel[0]);
            Assert.Less(steelWheel.Value, Best("2h 3h 4h 5h 6h").Value);

            var sevenCardWheel = Best("Ah Kd 2c 3d 4s 5h 9c");
            Assert.AreEqual(HandCategory.Straight, sevenCardWheel.Category);
            Assert.AreEqual(5, sevenCardWheel[0]);
        }

        [Test]
        public void AceHighStraight_AndNoWrapAround()
        {
            var broadway = Best("Th Jc Qd Ks Ah");
            Assert.AreEqual(HandCategory.Straight, broadway.Category);
            Assert.AreEqual(14, broadway[0]);
            Assert.AreEqual("a straight to the Ace", HandEvaluator.HandName(broadway));

            var wrap = Best("Jh Qc Kd As 2h");
            Assert.AreEqual(HandCategory.HighCard, wrap.Category, "J-Q-K-A-2 is not a straight");
            Assert.AreEqual("Ace high", HandEvaluator.HandName(wrap));
        }

        [Test]
        public void Kickers_BreakTies()
        {
            Assert.Greater(Best("Kc Kd Ah 7s 2c").Value, Best("Kh Ks Qh 7d 2d").Value, "pair of Kings, Ace kicker wins");
            Assert.Greater(Best("Jc Jd 4h 4s Ac").Value, Best("Jh Js 4c 4d Kc").Value, "two pair, kicker decides");
            Assert.Greater(Best("Ac Kd 9h 6s 4c").Value, Best("Ah Kc 9d 6c 3c").Value, "high card down to the fifth card");
            Assert.AreEqual(Best("Ac Kd 9h 6s 4c"), Best("Ad Kh 9c 6d 4h"), "same ranks, different suits: a tie");
            Assert.Greater(Best("2d 3d 4d 5d 7d").Value, Best("Ac Kc Qc Jc 9s").Value, "any flush beats a high card");
        }

        [Test]
        public void SevenCards_PickTheBestFive()
        {
            var twoPairThreePairs = Best("Ks Kh 9c 9d 4s 4h 2c");
            Assert.AreEqual(HandEvaluator.EvalAny(Cards("Ks Kh 9c 9d 4s")), twoPairThreePairs, "third pair becomes the kicker");

            var twoTrips = Best("Ks Kh Kd 9c 9d 9s 2c");
            Assert.AreEqual(HandCategory.FullHouse, twoTrips.Category);
            Assert.AreEqual("Kings full of 9s", HandEvaluator.HandName(twoTrips));

            var sixHearts = Best("Ah 9h 7h 4h 2h Kh Qs");
            Assert.AreEqual(HandEvaluator.EvalAny(Cards("Ah Kh 9h 7h 4h")), sixHearts, "flush uses the top five of the suit");

            var straightOverTrips = Best("5c 5d 5h 6s 7c 8d 9h");
            Assert.AreEqual(HandCategory.Straight, straightOverTrips.Category);
            Assert.AreEqual(9, straightOverTrips[0]);

            var quadsKicker = Best("7c 7d 7h 7s Kc Kd 2c");
            Assert.AreEqual(HandEvaluator.EvalAny(Cards("7c 7d 7h 7s Kc")), quadsKicker);

            var flushOverStraight = Best("4h 5h 6h 7c 8h Kh 2d");
            Assert.AreEqual(HandCategory.Flush, flushOverStraight.Category);
        }

        [Test]
        public void FewerThanFiveCards_ScoreAsIs()
        {
            Assert.AreEqual("a pair of Aces", HandEvaluator.HandName(Best("As Ah")));
            Assert.AreEqual("Ace high", HandEvaluator.HandName(Best("As Kd")));
            Assert.AreEqual(HandCategory.HighCard, Best("As Ks Qs Js").Category, "no straight or flush with four cards");
            Assert.AreEqual("three 7s", HandEvaluator.HandName(Best("7s 7h 7d")));
            Assert.AreEqual(default(HandScore), HandEvaluator.BestHand(new List<Card>()));
        }

        [Test]
        public void HandNames_MatchTheWebPrototype()
        {
            Assert.AreEqual("a pair of Kings", HandEvaluator.HandName(Best("Kc Kd 2h 7s 9c")));
            Assert.AreEqual("Kings and 10s", HandEvaluator.HandName(Best("Kc Kd Th Ts 9c")));
            Assert.AreEqual("three 7s", HandEvaluator.HandName(Best("7c 7d 7h Ks 9c")));
            Assert.AreEqual("a straight to the 9", HandEvaluator.HandName(Best("5c 6d 7h 8s 9c")));
            Assert.AreEqual("a flush", HandEvaluator.HandName(Best("2d 6d 9d Jd Kd")));
            Assert.AreEqual("Kings full of 2s", HandEvaluator.HandName(Best("Kc Kd Kh 2s 2c")));
            Assert.AreEqual("four Aces", HandEvaluator.HandName(Best("Ac Ad Ah As 9c")));
            Assert.AreEqual("a straight flush", HandEvaluator.HandName(Best("9h Th Jh Qh Kh")));
            Assert.AreEqual("Jack high", HandEvaluator.HandName(Best("Jc 9d 7h 4s 2c")));
        }

        /// <summary>
        /// The fast 6/7-card evaluator must agree exactly with the line-for-line port of engine.js's
        /// try-every-5-card-subset bestHand. Uses a full deck plus "dense" decks that force lots of
        /// quads, full houses, wheels, flushes and straight flushes.
        /// </summary>
        [Test]
        public void FastEvaluator_MatchesExhaustivePortOfEngineJs()
        {
            var rng = new Random(2024);
            var full = new List<Card>();
            for (int s = 0; s < 4; s++) for (int r = 2; r <= 14; r++) full.Add(new Card(r, s));
            var lowRanks = full.FindAll(c => c.Rank <= 6 || c.Rank == 14);               // wheels, quads, boats
            var twoSuits = full.FindAll(c => c.Suit <= 1);                                // flushes, straight flushes
            var mixed = full.FindAll(c => c.Suit == 0 || (c.Rank >= 9 && c.Suit == 1));  // flush vs straight vs pairs

            var counts = new int[9];
            int checkedHands = 0;
            foreach (var deck in new[] { full, lowRanks, twoSuits, mixed })
                foreach (int n in new[] { 5, 6, 7 })
                    for (int t = 0; t < 4000; t++)
                    {
                        var cards = new List<Card>(deck);
                        for (int i = 0; i < n; i++)
                        {
                            int j = i + rng.Next(cards.Count - i);
                            var x = cards[i]; cards[i] = cards[j]; cards[j] = x;
                        }
                        var hand = cards.GetRange(0, n);
                        var fast = HandEvaluator.BestHand(hand);
                        var slow = HandEvaluator.BestHandExhaustive(hand);
                        if (fast != slow) Assert.Fail($"{string.Join(" ", hand)}: fast {fast} vs engine.js port {slow}");
                        counts[(int)fast.Category]++;
                        checkedHands++;
                    }
            TestContext.WriteLine($"{checkedHands} hands checked; by category: {string.Join(", ", counts)}");
            foreach (int c in counts) Assert.Greater(c, 0, "every category should have been exercised");
        }
    }
}
