using System.Collections;
using LiarsDen.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    /// <summary>TV standings show placement points first, with wins and awards under each name.</summary>
    public sealed class RoomLeaderboardPointsTests
    {
        static Text Label(RoomLeaderboard board, int id, string name) => board.Rect.Find("Row " + id + "/" + name).GetComponent<Text>();

        [UnityTest]
        public IEnumerator MultipleAwardsRotateLegiblyWithoutKeepaliveReset()
        {
            var owner = new GameObject("Awards board test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var board = RoomLeaderboard.Create((RectTransform)owner.transform, "Board", 440);
                var scores = new[] { new ScoreEntry(1, "Winner", "🦝", 1, true, 3,
                    new[] { "Smooth Talker ×3", "Eagle Eye ×2", "Nine Lives ×4" }) };
                board.SetScores(scores, 1, false);
                Assert.That(Label(board, 1, "Detail").text, Does.Contain("Smooth Talker ×3 (1/3)"));
                for (int i = 0; i < 7; i++) { yield return new WaitForSecondsRealtime(.5f); board.SetScores(scores, 1); }
                Assert.That(Label(board, 1, "Detail").text, Does.Contain("Eagle Eye ×2 (2/3)"));
                Assert.That(Label(board, 1, "Detail").text, Does.Not.Contain("Smooth Talker"));
                Assert.That(board.AnimationRevision, Is.Zero, "award cycling must not replay rank/gain animation");
            }
            finally { Object.Destroy(owner); }
        }

        [UnityTest]
        public IEnumerator PointsRankFirst_WinsAndAwardsShowUnderTheName_AndWinsOnlyHostsStillWork()
        {
            var owner = new GameObject("Points board test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var board = RoomLeaderboard.Create((RectTransform)owner.transform, "Board", 440);
                board.SetScores(new[] {
                    new ScoreEntry(20, "Dad", "🦊", 2, true, 4, null),
                    new ScoreEntry(10, "Mom", "🦝", 1, true, 5, new[] { "Eagle Eye ×2" }) }, 2, false);
                Assert.That(board.Rect.Find("Row 10").GetComponent<RectTransform>().anchoredPosition.y,
                    Is.GreaterThan(board.Rect.Find("Row 20").GetComponent<RectTransform>().anchoredPosition.y), "more points ranks higher");
                Assert.That(Label(board, 10, "Wins").text, Is.EqualTo("5"));
                Assert.That(Label(board, 10, "Wins label").text, Is.EqualTo("pts"));
                Assert.That(Label(board, 10, "Detail").text, Is.EqualTo("1 win  ·  Eagle Eye ×2"));
                Assert.That(Label(board, 20, "Detail").text, Is.EqualTo("2 wins"));
                Assert.That(Label(board, 10, "Detail").supportRichText, Is.False);

                board.SetScores(new[] {
                    new ScoreEntry(20, "Dad", "🦊", 2, true, 4, null),
                    new ScoreEntry(10, "Mom", "🦝", 2, true, 8, null) }, 3);
                Assert.That(board.IsAnimating, Is.True, "a points gain celebrates");
                Assert.That(board.Rect.Find("Row 10/Gain").GetComponent<Text>().text, Is.EqualTo("+3"));

                board.Clear();
                board.SetScores(new[] { new ScoreEntry(1, "Old host", "🦝", 2, true) }, 2, false);
                Assert.That(Label(board, 1, "Wins").text, Is.EqualTo("2"));
                Assert.That(Label(board, 1, "Wins label").text, Is.EqualTo("wins"), "hosts without points still show wins");
                Assert.That(Label(board, 1, "Detail").enabled, Is.False);
            }
            finally { Object.Destroy(owner); }
            yield return null;
        }
    }
}
