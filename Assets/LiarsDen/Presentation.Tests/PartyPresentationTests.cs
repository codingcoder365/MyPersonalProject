using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LiarsDen.Core;
using LiarsDen.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    public sealed class PartyPresentationTests
    {
        [Test]
        public void SignatureGesturesAreDistinctBoundedAndReturnExactlyToRest()
        {
            var poses = new HashSet<string>();
            for (int turn = 0; turn < 6; turn++)
                Assert.That(CharacterMannerisms.StartDelay(turn) + .15f, Is.LessThan(Timing.ThinkMin / 1000f),
                    "A visible part of each tell must precede even the fastest bot action without changing Core timing.");
            foreach (string id in new[] { "Rook", "LuckyLou", "MadameVex", "BigTony", "Fox", "Frog", "Owl", "Octopus", "Rooster" })
            {
                foreach (float endpoint in new[] { 0f, 1f })
                {
                    var rest = CharacterMannerisms.Sample(id, endpoint, 1);
                    Assert.That(rest.Offset, Is.EqualTo(Vector3.zero));
                    Assert.That(rest.Roll, Is.Zero); Assert.That(rest.Width, Is.Zero); Assert.That(rest.Height, Is.Zero);
                    Assert.That(rest.Expression, Is.Null);
                }
                for (int frame = 0; frame <= 100; frame++)
                {
                    var pose = CharacterMannerisms.Sample(id, frame / 100f, 1);
                    Assert.That(pose.Offset.magnitude, Is.LessThan(.04f));
                    Assert.That(Mathf.Abs(pose.Roll), Is.LessThan(4));
                    Assert.That(Mathf.Abs(pose.Width), Is.LessThan(.03f));
                    Assert.That(Mathf.Abs(pose.Height), Is.LessThan(.03f));
                }
                var sample = CharacterMannerisms.Sample(id, .31f, 1);
                poses.Add(sample.Offset + ":" + sample.Roll + ":" + sample.Width + ":" + sample.Height);
            }
            Assert.That(poses.Count, Is.EqualTo(9), "Each core actor has an authored signature, not a shared generic wobble.");
        }

        [UnityTest]
        public IEnumerator PublicTurnGesturesIgnorePrivateCards_StopForScenes_AndVictoryAnnouncesOnce()
        {
            var owner = new GameObject("Party cast test");
            try
            {
                var actors = new CharacterView[4];
                string[] emojis = { "🦝", "🐀", "🐍", "🐷" };
                var view = new GameView { Mode = GameMode.Deck, Me = 0, Phase = Phase.Turn, Turn = 0,
                    Players = new PlayerView[4], Bubbles = new Bubble[4], Hand = new List<Card> { Card.King } };
                for (int i = 0; i < 4; i++)
                {
                    actors[i] = CharacterView.Create(owner.transform, new Vector3(i, .8f, 0));
                    actors[i].Setup(emojis[i]);
                    view.Players[i] = new PlayerView { Pid = i, Emoji = emojis[i], Participating = i < 3, Alive = i < 3, Cards = i < 3 ? 1 : 0 };
                }
                var place = new Vector3(1, 0, -1); var spot = new Vector3(1, .8f, -.5f);
                actors[0].PlaceSeat(place, spot); actors[0].Setup(emojis[0]);
                Assert.That(actors[0].transform.position, Is.EqualTo(place));
                Assert.That(actors[0].TableSpot, Is.EqualTo(spot), "Avatar setup cannot undo a2/3-player seat layout.");
                var reactions = new CastReactions(actors);
                int victories = 0; string line = null;
                reactions.OnWinner += (seat, text) => { victories++; Assert.That(seat, Is.EqualTo(1)); line = text; };
                reactions.Apply(view);
                double deadline = Time.realtimeSinceStartupAsDouble + 12;
                while (!actors[0].MannerismPlaying && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                Assert.That(actors[0].MannerismPlaying, Is.True);
                for (int i = 1; i < 4; i++) Assert.That(actors[i].MannerismPlaying, Is.False);
                Assert.That(actors[3].Ghost, Is.False, "An empty seat is not a defeated player.");
                view.Hand = new List<Card> { Card.Joker }; view.Version++;
                reactions.Apply(view);
                Assert.That(actors[0].MannerismPlaying, Is.True, "Private hand contents cannot restart, cancel or select a tell.");
                view.Scene = new LiarsDen.Core.Scene { Id = 1, Kind = SceneKind.Pull, Pid = 0, Stage = PullStage.Spin, Dead = true, Jam = true };
                reactions.Apply(view);
                Assert.That(actors[0].MannerismPlaying, Is.False, "The public punishment scene suspends cosmetic tells.");
                view.Scene = null; view.Over = true;
                view.Result = new GameResult { Winner = 1, Name = "Lucky Lou", Emoji = emojis[1] };
                reactions.Apply(view); reactions.Apply(view); view.Version++; reactions.Apply(view);
                Assert.That(victories, Is.EqualTo(1));
                Assert.That(line, Is.EqualTo("Easy money!"));
                Assert.That(actors[1].Reaction, Is.EqualTo(CharacterReaction.Win));
                reactions.Reset();
                Assert.That(actors[0].MannerismPlaying, Is.False);
            }
            finally { Object.Destroy(owner); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator FriendsOnlyLobbyAndRematchScoresFollowTheHost_WithoutChangingRulesFromUI()
        {
            var canvas = new GameObject("Party lobby test", typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            try
            {
                var root = (RectTransform)canvas.transform;
                var session = new HostSession(new NullTransport(), new System.Random(4), "ABCD")
                    { HostPlays = false, FillEmptySeats = false };
                var lobby = canvas.AddComponent<LobbyScreen>(); lobby.Build(root); lobby.SetVisible(true);
                lobby.Render(session, "http://192.168.1.2:8910");
                var panel = root.Find("Lobby/LobbyPanel");
                Assert.That(panel.Find("HostPlays"), Is.Null);
                Assert.That(panel.Find("HostName"), Is.Null);
                Assert.That(panel.GetComponentsInChildren<InputField>(true), Is.Empty);
                Assert.That(panel.Find("ScreenMode").GetComponent<Text>().text.Replace("\n", " "),
                    Is.EqualTo("This screen is the table. Everyone, including the host, joins on a phone."));
                Assert.That(panel.Find("Start").GetComponent<Button>().interactable, Is.False);
                Assert.That(panel.Find("StartHint").GetComponent<Text>().text, Does.Contain("2 connected"));
                Assert.That(panel.Find("Seat1/Name").GetComponent<Text>().text, Does.Contain("Empty seat"));
                Assert.That(panel.Find("ReconnectHint").GetComponent<Text>().text, Does.Contain("forfeit"));
                bool? request = null; lobby.OnFillEmptySeatsChanged += value => request = value;
                panel.Find("FillEmptySeats").GetComponent<Button>().onClick.Invoke();
                Assert.That(request, Is.True);
                Assert.That(session.FillEmptySeats, Is.False, "A visual toggle emits intent; the host owns the rule.");
                session.OnMessage(7, "{\"op\":\"hello\",\"code\":\"ABCD\",\"id\":\"party-phone-one\",\"name\":\"<b>A</b>\",\"emoji\":\"🦝\"}", 0);
                string firstName = session.Peers[0].Name;
                lobby.Render(session, "http://192.168.1.2:8910");
                Assert.That(panel.Find("Start").GetComponent<Button>().interactable, Is.False,
                    "One phone is not enough for friends-only, even though a host is running the table.");
                session.FillEmptySeats = true;
                lobby.Render(session, "http://192.168.1.2:8910");
                Assert.That(panel.Find("Start").GetComponent<Button>().interactable, Is.True, "One phone may play with three bots.");
                Assert.That(panel.Find("Seat1").GetComponent<LobbySeatTile>().IsBot, Is.True);
                session.FillEmptySeats = false;
                session.OnMessage(8, "{\"op\":\"hello\",\"code\":\"ABCD\",\"id\":\"party-phone-two\",\"name\":\"Friend\",\"emoji\":\"🦊\"}", 0);
                lobby.Render(session, "http://192.168.1.2:8910");
                Assert.That(panel.Find("Start").GetComponent<Button>().interactable, Is.True);
                Assert.That(session.Start(0, new System.Random(5)), Is.True);
                Assert.That(session.HostSeat, Is.EqualTo(-1), "The PC is only the public table.");
                session.Game.Over = true;
                session.Game.Result = new GameResult { Winner = 0, Name = firstName, Emoji = "🦝" };
                session.Tick(1);
                var view = GameEngine.View(session.Game, -1);
                Assert.That(view.Hand, Is.Null, "The table result cannot acquire a phone's private hand.");
                var overlay = canvas.AddComponent<Overlay>(); overlay.Build(root);
                overlay.SetRoomScore(session.Scores, session.Matches); overlay.Render(view);
                var score = root.Find("Overlay/Panel/Room Score").GetComponent<RoomLeaderboard>();
                Assert.That(score.Matches, Is.EqualTo(1));
                var scoreName = score.GetComponentsInChildren<Text>(true).First(t => t.name == "Name" && t.text == firstName);
                Assert.That(scoreName.supportRichText, Is.False, "Names in scores are literal, not markup.");
                Assert.That(root.Find("Overlay/Panel/Body").GetComponent<Text>().text, Does.Contain("Finders keepers!"));
                var againBefore = root.Find("Overlay/Panel/Buttons/Again");
                overlay.SetRoomScore(session.Scores, 2);
                Assert.That(score.Matches, Is.EqualTo(2), "Metadata-only score updates repaint an already-visible result without another game snapshot.");
                Assert.That(root.Find("Overlay/Panel/Buttons/Again"), Is.SameAs(againBefore), "Updating scores cannot replace a focused action button.");
                session.BackToLobby(2); lobby.Render(session, "http://192.168.1.2:8910");
                Assert.That(panel.GetComponentInChildren<RoomLeaderboard>(true).Matches, Is.EqualTo(1));
                overlay.Hide(); overlay.SetRoomScore(null, 0); overlay.Render(view);
                Assert.That(score.gameObject.activeSelf, Is.False, "Leaving the room cannot retain its score in a solo result.");
                yield return null;
            }
            finally { Object.Destroy(canvas); }
            yield return null;
        }

        sealed class NullTransport : IPeerTransport
        { public void Send(int connection, string text) { } public void Close(int connection) { } }
    }
}
