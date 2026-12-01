using System.Collections;
using System.Collections.Generic;
using LiarsDen.Core;
using LiarsDen.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    public sealed class RoomLeaderboardTests
    {
        static ScoreEntry[] Scores(int secondWins = 0) => new[] {
            new ScoreEntry(20, "<b>Friend</b>", "🦊", secondWins, true),
            new ScoreEntry(10, "Rook", "🦝", 0, true) };
        static GameObject CanvasRoot() => new GameObject("Leaderboard test", typeof(RectTransform), typeof(Canvas));
        static RectTransform Row(RoomLeaderboard board, int id) => (RectTransform)board.Rect.Find("Row " + id);

        [UnityTest]
        public IEnumerator StableIdentityRowsMoveAndUnchangedMetadataCannotRestartTheAward()
        {
            var owner = CanvasRoot();
            try
            {
                var board = RoomLeaderboard.Create((RectTransform)owner.transform, "Board", 440);
                board.SetScores(Scores(), 0);
                var first = Row(board, 10); var second = Row(board, 20);
                float high = first.anchoredPosition.y, low = second.anchoredPosition.y;
                Assert.That(high, Is.GreaterThan(low), "Equal wins use stable opaque ID ordering.");
                Assert.That(board.IsAnimating, Is.False, "Initial snapshots do not invent a victory.");
                var name = second.Find("Name").GetComponent<Text>();
                Assert.That(name.text, Is.EqualTo("<b>Friend</b>")); Assert.That(name.supportRichText, Is.False);

                board.SetScores(Scores(1), 1);
                Assert.That(Row(board, 20), Is.SameAs(second));
                Assert.That(second.anchoredPosition.y, Is.EqualTo(low));
                Assert.That(board.IsAnimating, Is.True);
                Assert.That(board.AnimationRevision, Is.EqualTo(1));
                for (int i = 0; i < 3; i++) board.SetScores(Scores(1), 1);
                Assert.That(board.AnimationRevision, Is.EqualTo(1));
                yield return new WaitForSecondsRealtime(.20f);
                Assert.That(second.anchoredPosition.y, Is.InRange(low, high));
                board.SetScores(Scores(1), 2); // Caption-only metadata update.
                Assert.That(board.AnimationRevision, Is.EqualTo(1));
                yield return new WaitForSecondsRealtime(.55f);
                Assert.That(board.IsAnimating, Is.False);
                Assert.That(second.anchoredPosition.y, Is.EqualTo(high).Within(.001f));
                Assert.That(first.anchoredPosition.y, Is.EqualTo(low).Within(.001f));
                Assert.That(second.Find("Gain").GetComponent<Text>().color.a, Is.Zero);
                Assert.That(second.localScale, Is.EqualTo(Vector3.one));
                foreach (var graphic in board.GetComponentsInChildren<Graphic>()) Assert.That(graphic.raycastTarget, Is.False);
            }
            finally { Object.Destroy(owner); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator HiddenBaselineWaitsForVisibility_AndClearMakesLateJoinSnap()
        {
            var owner = CanvasRoot();
            try
            {
                var board = RoomLeaderboard.Create((RectTransform)owner.transform, "Board", 420);
                board.gameObject.SetActive(false);
                board.SetScores(Scores(), 0);
                float oldY = Row(board, 20).anchoredPosition.y;
                board.SetScores(Scores(1), 1);
                yield return new WaitForSecondsRealtime(.10f);
                Assert.That(Row(board, 20).anchoredPosition.y, Is.EqualTo(oldY));
                Assert.That(board.IsAnimating, Is.True);
                board.gameObject.SetActive(true);
                yield return new WaitForSecondsRealtime(.75f);
                Assert.That(Row(board, 20).anchoredPosition.y, Is.GreaterThan(oldY));
                board.Clear();
                Assert.That(board.Count, Is.Zero); Assert.That(board.IsAnimating, Is.False);
                yield return null;
                board.SetScores(Scores(4), 4);
                Assert.That(board.AnimationRevision, Is.Zero);
                Assert.That(board.IsAnimating, Is.False, "Joining after a result does not manufacture a new +1.");
                Assert.That(Row(board, 20).Find("Gain").GetComponent<Text>().text, Is.Empty);
            }
            finally { Object.Destroy(owner); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator RowsAreBoundedAndBoardHeightIsAvailableImmediately()
        {
            var owner = CanvasRoot();
            try
            {
                var board = RoomLeaderboard.Create((RectTransform)owner.transform, "Board", 440, 8);
                var scores = new List<ScoreEntry>();
                for (int id = 12; id >= 1; --id) scores.Add(new ScoreEntry(id, "Guest " + id, "🦝", 0, true));
                scores.Add(scores[0]); scores.Add(null);
                board.SetScores(scores, 0);
                Assert.That(board.Count, Is.EqualTo(8));
                Assert.That(Row(board, 1), Is.Not.Null); Assert.That(Row(board, 9), Is.Null);
                Assert.That(board.Rect.rect.height, Is.EqualTo(528).Within(.001f));
                Assert.That(board.GetComponent<LayoutElement>().preferredHeight, Is.EqualTo(528));
                board.SetScores(new[] { new ScoreEntry(12, "Guest 12", "🦝", 1, true) }, 1);
                Assert.That(board.Count, Is.EqualTo(1));
                Assert.That(board.GetComponent<LayoutElement>().preferredHeight, Is.EqualTo(94));
                yield return null;
                Assert.That(Row(board, 1), Is.Null);
            }
            finally { Object.Destroy(owner); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ResultMetadataUpdatesLeaderboardWithoutRecreatingButtonsOrResultEntrance()
        {
            var owner = CanvasRoot();
            try
            {
                var root = (RectTransform)owner.transform;
                var overlay = owner.AddComponent<Overlay>(); overlay.Build(root);
                overlay.SetRoomScore(Scores(), 0);
                var view = new GameView { Over = true, Phase = Phase.Over, Me = -1, Players = new PlayerView[0],
                    Result = new GameResult { Winner = 0, Name = "Friend", Emoji = "🦊" } };
                overlay.Render(view);
                var again = root.Find("Overlay/Panel/Buttons/Again");
                var board = root.Find("Overlay/Panel/Room Score").GetComponent<RoomLeaderboard>();
                Assert.That(board.gameObject.activeSelf, Is.False);
                overlay.SetRoomScore(Scores(1), 1);
                Assert.That(board.gameObject.activeSelf, Is.True);
                Assert.That(board.IsAnimating, Is.True);
                yield return new WaitForSecondsRealtime(.22f);
                var panel = root.Find("Overlay/Panel").GetComponent<CanvasGroup>();
                float alpha = panel.alpha;
                overlay.SetRoomScore(Scores(1), 2); overlay.Render(view);
                Assert.That(root.Find("Overlay/Panel/Buttons/Again"), Is.SameAs(again));
                Assert.That(board.AnimationRevision, Is.EqualTo(1));
                Assert.That(panel.alpha, Is.EqualTo(alpha));
                Assert.That(board.Matches, Is.EqualTo(2));
                overlay.Hide();
                Assert.That(board.Count, Is.EqualTo(2), "Hiding for the lobby retains the previous standings.");
                Assert.That(board.gameObject.activeSelf, Is.False);
                overlay.SetRoomScore(null, 0);
                Assert.That(board.Count, Is.Zero, "Leaving the room explicitly discards its baseline.");
            }
            finally { Object.Destroy(owner); }
            yield return null;
        }
    }
}
