using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Steam.Tests
{
    public sealed class QuickMatchPolicyTests
    {
        static LobbySummary Room(ulong id, int members, GameMode mode = GameMode.Deck, string punishment = "moonshine")
            => new LobbySummary(id, "Guest", "ABCD", mode, punishment, members, true);
        [Test]
        public void PreferFullerCompatibleTables_ExcludeFullWrongRulesAndDuplicates()
        {
            var rooms = QuickMatchPolicy.Candidates(new[] { Room(8,1), Room(4,3), Room(2,2), Room(4,3),
                Room(9,4), Room(10,0), Room(11,2,GameMode.Poker), Room(12,2,GameMode.Deck,"revolver"), Room(0,2), null },
                GameMode.Deck, "moonshine");
            Assert.That(rooms.ConvertAll(r=>r.Id), Is.EqualTo(new ulong[]{4,2,8}));
        }
        [Test]
        public void QuietTableWaitsTwentySecondsBeforeExplicitBotFill()
        {
            var wait = new QuickMatchCountdown(); wait.Begin(100);
            Assert.That(wait.Update(1,119.99), Is.False);
            Assert.That(wait.Remaining(119), Is.EqualTo(1));
            Assert.That(wait.Update(1,120), Is.True);
            Assert.That(wait.Update(1,130), Is.False, "Auto-start happens once.");
        }
        [Test]
        public void FullTableStartsAfterArrivalSettles_AndLateArrivalExtendsDeadline()
        {
            var wait = new QuickMatchCountdown(); wait.Begin(0);
            Assert.That(wait.Update(4,3), Is.False);
            Assert.That(wait.Update(4,4.99), Is.False);
            Assert.That(wait.Update(4,5), Is.True);
            wait.Begin(10);
            Assert.That(wait.Update(2,29.9), Is.False);
            Assert.That(wait.Update(2,30), Is.False);
            Assert.That(wait.Update(2,31.9), Is.True);
        }
        [Test]
        public void CancellationAndNoConnectedHostCannotStart()
        {
            var wait = new QuickMatchCountdown(); wait.Begin(0); wait.Cancel();
            Assert.That(wait.Update(4,100), Is.False);
            wait.Begin(0);
            Assert.That(wait.Update(0,100), Is.False);
            Assert.That(wait.Update(0,105), Is.False);
        }

        [Test]
        public void SteamArrivalBeforeDeadlineWaitsForRelayHello_ThenSettlesTheConfirmedSeat()
        {
            var wait = new QuickMatchCountdown(); wait.Begin(0);
            Assert.That(wait.Update(1,1,1,19), Is.False);
            Assert.That(wait.Update(1,2,2,19.9), Is.False, "Steam membership arrives before the private session hello.");
            Assert.That(wait.Update(1,2,2,20), Is.False);
            Assert.That(wait.Remaining(20), Is.EqualTo(8));
            Assert.That(wait.Update(2,2,2,21), Is.False, "The joined player gets a brief settled lobby.");
            Assert.That(wait.Update(2,2,2,22.99), Is.False);
            Assert.That(wait.Update(2,2,2,23), Is.True);
        }

        [Test]
        public void SilentOrChurningSteamMembersCannotExtendTheSearchForever()
        {
            var wait = new QuickMatchCountdown(); wait.Begin(0);
            Assert.That(wait.Update(1,2,1,19.9), Is.False);
            Assert.That(wait.Update(1,2,1,27.8), Is.False);
            Assert.That(wait.Update(1,2,2,27.9), Is.False, "Even a different member cannot restart an unlimited grace.");
            Assert.That(wait.Update(1,2,3,28), Is.True);
            wait.Begin(100);
            Assert.That(wait.Update(1,2,4,119.9), Is.False);
            Assert.That(wait.Update(1,1,5,120), Is.True, "A departed pending member no longer delays the table.");
        }

        [Test]
        public void CancelThenNewSearchDropsThePriorPendingMemberDeadline()
        {
            var wait = new QuickMatchCountdown(); wait.Begin(0);
            wait.Update(1,2,1,19.9); wait.Cancel();
            Assert.That(wait.Update(2,2,2,30), Is.False);
            wait.Begin(40);
            Assert.That(wait.Update(1,1,3,59.99), Is.False);
            Assert.That(wait.Update(1,1,3,60), Is.True);
        }
    }
}
