using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Presentation.Tests
{
    public sealed class MusicTableRotationTests
    {
        [TestCase(GameMode.Deck)] [TestCase(GameMode.Poker)]
        public void ActualPreDealSnapshotDoesNotConsumeTheFirstHand(GameMode mode)
        {
            var game = GameEngine.Create(mode, new[] { new HumanSeat { Name = "Listener", Key = "local" } }, 0, new System.Random(57));
            var rotation = new MusicTableRotation();
            rotation.Observe(GameEngine.View(game, -1));
            Assert.That(rotation.HandsObserved, Is.Zero, "The initial public shuffling wait is not a played hand.");
            GameEngine.Tick(game, game.Wait.At);
            var dealt = GameEngine.View(game, -1); rotation.Observe(dealt); rotation.Observe(dealt);
            Assert.That(rotation.HandsObserved, Is.EqualTo(1)); Assert.That(rotation.Alternate, Is.False);
        }

        [TestCase(GameMode.Deck)] [TestCase(GameMode.Poker)]
        public void TwoHandBlocksUseDistinctPublicDeals_AndRepeatedSnapshotsDoNotAdvance(GameMode mode)
        {
            var rotation = new MusicTableRotation();
            var view = View(mode, 1, FxKind.Deal);
            Assert.That(rotation.Observe(view), Is.True);
            for (int hand = 1; hand <= 6; hand++)
            {
                view.Version = hand * 10; view.Fx.N = hand * 10;
                if (hand == 1) view.Fx.N = 1;
                rotation.Observe(view);
                for (int copy = 0; copy < 10; copy++) rotation.Observe(view);
                Assert.That(rotation.HandsObserved, Is.EqualTo(hand));
                Assert.That(rotation.Alternate, Is.EqualTo(hand == 3 || hand == 4));
                if (mode == GameMode.Poker)
                {
                    view.Poker.Stage = 1; view.Fx.N = hand * 10 + 1; rotation.Observe(view);
                    view.Poker.Stage = 2; view.Fx.N++; rotation.Observe(view);
                    view.Poker.Stage = 0;
                    Assert.That(rotation.HandsObserved, Is.EqualTo(hand), "Community cards are not new hands.");
                }
            }
        }

        [Test]
        public void LateJoinCountsFutureHandsOnly_AndMenuModeRollbackOrRematchReset()
        {
            var rotation = new MusicTableRotation(); var view = View(GameMode.Deck, 84, FxKind.Card);
            view.Version = 100; rotation.Observe(view);
            Assert.That(rotation.HandsObserved, Is.EqualTo(1)); Assert.That(rotation.Alternate, Is.False);
            view.Fx = new FxEvent { N = 85, Kind = FxKind.Deal }; rotation.Observe(view);
            view.Fx = new FxEvent { N = 86, Kind = FxKind.Deal }; rotation.Observe(view);
            Assert.That(rotation.Alternate, Is.True);
            view.Fx = new FxEvent { N = 85, Kind = FxKind.Deal }; rotation.Observe(view);
            Assert.That(rotation.HandsObserved, Is.EqualTo(3), "A stale deal cannot replay a hand boundary.");
            view.Over = true; rotation.Observe(view); view.Over = false;
            Assert.That(rotation.Observe(view), Is.True); Assert.That(rotation.HandsObserved, Is.EqualTo(1));
            view.Mode = GameMode.Poker; Assert.That(rotation.Observe(view), Is.True);
            view.Version = 0; Assert.That(rotation.Observe(view), Is.True);
            Assert.That(rotation.Observe(null), Is.True); Assert.That(rotation.Observe(null), Is.False);
            Assert.That(rotation.HandsObserved, Is.Zero); Assert.That(rotation.Alternate, Is.False);
        }

        static GameView View(GameMode mode, int fx, FxKind kind) => new GameView
        { Mode = mode, Version = 1, Fx = new FxEvent { N = fx, Kind = kind }, Deck = mode == GameMode.Deck ? new DeckView() : null,
            Poker = mode == GameMode.Poker ? new PokerView { Stage = 0 } : null };
    }
}
