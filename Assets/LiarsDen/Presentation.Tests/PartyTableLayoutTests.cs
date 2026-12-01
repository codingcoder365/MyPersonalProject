using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LiarsDen.Core;
using LiarsDen.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    /// <summary>Shipped-scene host/UI/socket regression for changing room sizes across rematches.</summary>
    public sealed class PartyTableLayoutTests
    {
        const string Solo = "Assets/LiarsDen/Scenes/Solo.unity";
        readonly List<ClientWebSocket> sockets = new List<ClientWebSocket>();
        TableController controller;
        Transform ui;
        CharacterView[] actors;
        Vector3[] originalHomes, originalSpots;
        PunishmentStyle originalPunishment;

        [UnitySetUp]
        public IEnumerator Load()
        {
            originalPunishment = PunishmentSettings.Style;
            PunishmentSettings.SetStyle(PunishmentStyle.Revolver);
            yield return SceneManager.LoadSceneAsync(Solo, LoadSceneMode.Single);
            yield return null;
            controller = Object.FindAnyObjectByType<TableController>();
            Assert.That(controller, Is.Not.Null);
            controller.AutoPlay = false;
            controller.CaptureMoments = false;
            ui = GameObject.Find("UI").transform;
            actors = new CharacterView[4]; originalHomes = new Vector3[4]; originalSpots = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                actors[i] = GameObject.Find("Seat" + i).GetComponentInChildren<CharacterView>(true);
                originalHomes[i] = actors[i].transform.position;
                originalSpots[i] = actors[i].TableSpot;
            }
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            PunishmentSettings.SetStyle(originalPunishment);
            foreach (var socket in sockets) { socket.Abort(); socket.Dispose(); }
            sockets.Clear();
            if (controller) Object.Destroy(controller.gameObject);
            yield return null;
            var scene = SceneManager.GetSceneByPath(Solo);
            if (scene.IsValid() && scene.isLoaded)
            {
                var empty = SceneManager.CreateScene("PartyLayoutCleanup-" + Guid.NewGuid().ToString("N"));
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        [UnityTest]
        public IEnumerator TwoFriendsUseOppositeSeats_KeepRoomScore_AndBotRematchRestoresFourSeatLayout()
        {
            At<Button>("Menu/Host").onClick.Invoke();
            Assert.That(controller.Session, Is.Not.Null);
            var session = controller.Session;
            string roomCode = session.Code;
            Assert.That(session.HostPlays, Is.False);
            Assert.That(ui.Find("Lobby/LobbyPanel/HostPlays"), Is.Null, "A phone room has no PC-player checkbox.");
            Assert.That(ui.Find("Lobby/LobbyPanel/HostName"), Is.Null, "The TV has no private player identity.");
            yield return JoinPhone(0);
            yield return SendRoom(0, "\"action\":\"configure\",\"fillEmptySeats\":false");
            yield return Until(() => !session.FillEmptySeats && !At<Button>("Lobby/LobbyPanel/Start").interactable,
                "Friends-only mode cannot start with an empty table.");
            yield return null;
            Assert.That(At<Button>("Lobby/LobbyPanel/Start").interactable, Is.False, "One phone cannot start friends-only mode.");
            yield return JoinPhone(1);
            yield return Until(() => session.CanStart, "Two connected phones make the table ready.");
            Assert.That(At<Button>("Lobby/LobbyPanel/Start").interactable, Is.False, "The TV defers to the phone host.");
            yield return SendRoom(0, "\"action\":\"start\"");
            yield return Until(() => session.BriefingActive, "The phone host opens the first-game rules page.");
            var intro = ui.GetComponentInChildren<PartyQuickRules>(true);
            Assert.That(intro.IsOpen, Is.True);
            Assert.That(controller.Game, Is.Null, "No dealing or hidden clock advances behind the rules.");
            Assert.That(ui.Find("Lobby").gameObject.activeInHierarchy, Is.False);
            yield return SendRoom(1, "\"action\":\"continue\"");
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(session.BriefingActive, Is.True, "Another phone cannot skip the host's introduction.");
            Assert.That(controller.Game, Is.Null);
            yield return SendRoom(0, "\"action\":\"cancel\"");
            yield return Until(() => !session.BriefingActive && !intro.IsOpen, "The host can return to settings on their phone.");
            Assert.That(ui.Find("Lobby").gameObject.activeInHierarchy, Is.True);
            Assert.That(session.ShowQuickRules, Is.True, "Backing out does not mark the rules as completed.");
            yield return SendRoom(0, "\"action\":\"start\"");
            yield return Until(() => session.BriefingActive && intro.IsOpen, "The rules can be opened again without stale UI.");
            yield return SendRoom(0, "\"action\":\"continue\"");
            yield return Until(() => controller.Game != null && controller.Game.Phase == Phase.Turn,
                "The real host/session must deal the two-player game.");
            Assert.That(controller.Game.Players.Count(p => p.Participating), Is.EqualTo(2));
            Assert.That(intro.IsOpen, Is.False);
            Assert.That(session.ShowQuickRules, Is.False, "The introduction is opt-in again after the first game.");
            Assert.That(controller.Game.Players.Count(p => p.Participating && p.Human), Is.EqualTo(2));
            Assert.That(session.HostSeat, Is.EqualTo(-1));
            Assert.That(ui.Find("Controls").gameObject.activeInHierarchy, Is.False);
            Assert.That(ui.Find("Controls/Hand").GetComponentsInChildren<CardWidget>(true).Count(card => card.gameObject.activeInHierarchy), Is.Zero,
                "The shared screen must never show a private card face.");
            Assert.That(controller.Act(GameAction.Play(0)), Is.Not.Null, "The shared screen cannot play either phone's cards.");
            for (int phone = 0; phone < 2; phone++)
            {
                GameView privateView = null;
                yield return ReadPrivateDeal(sockets[phone], value => privateView = value);
                Assert.That(privateView.Me, Is.EqualTo(phone));
                Assert.That(privateView.Hand.Count, Is.EqualTo(5), "Each phone receives only its own private hand.");
                CollectionAssert.AreEqual(controller.Game.Players[phone].Hand, privateView.Hand);
            }
            Assert.That(actors.Count(a => a.gameObject.activeInHierarchy), Is.EqualTo(2));
            AssertPosition(actors[0].transform.position, originalHomes[0], "The first phone is seated at the first end.");
            AssertPosition(actors[1].transform.position, originalHomes[3], "The second phone takes the opposite end, not the adjacent empty chair.");
            AssertPosition(actors[1].TableSpot, originalSpots[3], "Its table/serving anchor follows the physical seat.");
            for (int i = 0; i < 4; i++)
                Assert.That(At<RectTransform>("HUD/World Layer/Table Layer/Plate " + i).gameObject.activeInHierarchy,
                    Is.EqualTo(i < 2), "Only participating names should remain on the felt.");
            var cards = Object.FindAnyObjectByType<TableCards>();
            yield return Until(() => Fan(cards, 0).Length == 5 && Fan(cards, 1).Length == 5
                && FanNearActor(cards, 1, actors[1]), "The two private-backed fans must settle at their relocated actors.");
            Assert.That(Fan(cards, 2), Is.Empty); Assert.That(Fan(cards, 3), Is.Empty);
            foreach (var card in Fan(cards, 0).Concat(Fan(cards, 1)))
                Assert.That(card.sprite, Is.SameAs(CardArtwork.Back), "The room only renders public card backs.");

            // Use an actual socket departure and the normal forfeit pipeline to finish the match.
            // Shorten this test room's grace, without advancing/replacing Core or inventing a winner.
            session.ReconnectGraceMs = 100;
            sockets[1].Abort();
            yield return Until(() => controller.Game.Over && session.Matches == 1
                && At<RectTransform>("Overlay/Panel").gameObject.activeInHierarchy,
                "A forfeited friends-only opponent should award the remaining human one match.");
            Assert.That(controller.Game.Result.Winner, Is.EqualTo(0));
            Assert.That(controller.Game.Players[1].Human, Is.True, "A friends-only departure cannot silently become a bot.");
            Assert.That(session.Scores.Single(s => s.Name == "PhoneFriend0").Wins, Is.EqualTo(1));
            Assert.That(At<RoomLeaderboard>("Overlay/Panel/Room Score").Matches, Is.EqualTo(1));
            Assert.That(At<Button>("Overlay/Panel/Buttons/Again").gameObject.activeInHierarchy, Is.False);
            var completedGame = controller.Game;
            ui.GetComponent<Overlay>().OnAgain.Invoke();
            Assert.That(controller.Game, Is.SameAs(completedGame), "A stale TV callback cannot rematch a phone-owned room.");
            Assert.That(At<RoomLeaderboard>("Overlay/Panel/Room Score").GetComponentsInChildren<Text>(true).Any(t => t.name == "Name" && t.text == "PhoneFriend0"), Is.True);
            yield return SendRoom(0, "\"action\":\"rematch\"");
            yield return Until(() => controller.Game == null && At<RectTransform>("Lobby").gameObject.activeInHierarchy,
                "Play again should return to the same room lobby.");
            Assert.That(controller.Session, Is.SameAs(session)); Assert.That(session.Code, Is.EqualTo(roomCode));
            Assert.That(session.Matches, Is.EqualTo(1));
            Assert.That(ui.Find("Lobby/LobbyPanel").GetComponentInChildren<RoomLeaderboard>(true).Matches, Is.EqualTo(1));
            Assert.That(At<Button>("Lobby/LobbyPanel/Start").interactable, Is.False,
                "The departed phone is not a second connected friend.");

            yield return JoinPhone(1);
            yield return SendRoom(0, "\"action\":\"configure\",\"fillEmptySeats\":true");
            yield return Until(() => session.FillEmptySeats && session.CanStart,
                "The existing room can switch back to bot fill.");
            yield return SendRoom(0, "\"action\":\"start\"");
            yield return Until(() => controller.Game != null && controller.Game.Phase == Phase.Turn,
                "The four-seat rematch should deal.");
            controller.enabled = false; // Keep bots from acting while their cosmetic deal finishes.
            Assert.That(controller.Game.Players.Count(p => p.Participating), Is.EqualTo(4));
            Assert.That(controller.Game.Players.Count(p => p.Human), Is.EqualTo(2));
            Assert.That(session.HostSeat, Is.EqualTo(-1));
            Assert.That(ui.Find("Controls").gameObject.activeInHierarchy, Is.False);
            Assert.That(actors.Count(a => a.gameObject.activeInHierarchy), Is.EqualTo(4));
            for (int i = 0; i < 4; i++)
            {
                AssertPosition(actors[i].transform.position, originalHomes[i], "Four-player rematch restores physical home " + i);
                AssertPosition(actors[i].TableSpot, originalSpots[i], "Four-player rematch restores table spot " + i);
                Assert.That(At<RectTransform>("HUD/World Layer/Table Layer/Plate " + i).gameObject.activeInHierarchy, Is.True);
            }
            yield return Until(() => Enumerable.Range(0, 4).All(i => Fan(cards, i).Length == 5 && FanNearActor(cards, i, actors[i])),
                "Every restored fan must follow its original seat, with no pooled cards left at a former two-player anchor.");
            Assert.That(session.Matches, Is.EqualTo(1), "Starting a rematch cannot award another result.");
            Assert.That(session.Scores.Single(s => s.Name == "PhoneFriend0").Wins, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator PhoneHostTransferDuringRules_CanContinueWithoutReturningToTheLaptop()
        {
            controller.HostGame(GameMode.Deck);
            yield return JoinPhone(0); yield return JoinPhone(1);
            var session = controller.Session;
            Assert.That(session.PhoneHostName, Is.EqualTo("PhoneFriend0"));
            yield return SendRoom(0, "\"action\":\"start\"");
            yield return Until(() => session.BriefingActive, "The first phone opens the rules.");
            var intro = ui.GetComponentInChildren<PartyQuickRules>(true);
            session.ReconnectGraceMs = 150;
            sockets[0].Abort();
            yield return Until(() => session.PhoneHostName == "PhoneFriend1", "An expired host transfers control to a connected player.");
            Assert.That(intro.IsOpen, Is.True);
            Assert.That(controller.Game, Is.Null);
            yield return SendRoom(1, "\"action\":\"continue\"");
            yield return Until(() => controller.Game != null && controller.Game.Phase == Phase.Turn, "The new host starts directly from their phone.");
            Assert.That(intro.IsOpen, Is.False);
            Assert.That(session.HostSeat, Is.EqualTo(-1));
            Assert.That(controller.Game.Players.Count(p => p.Human), Is.EqualTo(1));
            Assert.That(controller.Game.Players[0].Name, Is.EqualTo("PhoneFriend1"));
            yield return SendRoom(1, "\"action\":\"invite\"");
            var invite = ui.Find("Room Invite").GetComponent<RoomInvitePanel>();
            yield return Until(() => invite.IsOpen, "The phone host can show the join QR during play.");
            yield return SendRoom(1, "\"action\":\"invite\"");
            yield return Until(() => !invite.IsOpen, "The phone host can dismiss joining without touching the laptop.");
        }

        IEnumerator JoinPhone(int index)
        {
            var socket = new ClientWebSocket(); sockets.Add(socket);
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
                yield return Await(socket.ConnectAsync(new Uri("ws://127.0.0.1:" + controller.PhonePort + "/ws"), timeout.Token), "phone connect");
            string hello = "{\"op\":\"hello\",\"code\":\"" + controller.Session.Code
                + "\",\"name\":\"PhoneFriend" + index + "\",\"emoji\":\"🦊\",\"id\":\"party-layout-phone-" + index + "\"}";
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
                yield return Await(socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(hello)), WebSocketMessageType.Text, true, timeout.Token), "phone hello");
            yield return Until(() => controller.Session.Peers.Count(p => p.Connected && p.ClientId == "party-layout-phone-" + index) == 1,
                "The scene controller must consume the real phone hello.");
        }

        IEnumerator SendRoom(int socket, string fields)
        {
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
                yield return Await(sockets[socket].SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes("{\"op\":\"room\"," + fields + "}")),
                    WebSocketMessageType.Text, true, timeout.Token), "phone room control");
        }

        static IEnumerator ReadPrivateDeal(ClientWebSocket socket, Action<GameView> received)
        {
            var bytes = new byte[32768];
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(6)))
                while (!timeout.IsCancellationRequested)
                {
                    int length = 0;
                    WebSocketReceiveResult part;
                    do
                    {
                        var receive = socket.ReceiveAsync(new ArraySegment<byte>(bytes, length, bytes.Length - length), timeout.Token);
                        yield return Await(receive, "phone private state");
                        part = receive.Result;
                        Assert.That(part.MessageType, Is.EqualTo(WebSocketMessageType.Text));
                        length += part.Count;
                        Assert.That(part.EndOfMessage || length < bytes.Length, Is.True, "Phone state exceeds the bounded wire buffer.");
                    } while (!part.EndOfMessage);
                    var message = JsonReader.TryParseObject(Encoding.UTF8.GetString(bytes, 0, length));
                    if (message == null || !message.TryGetValue("op", out var op) || !Equals(op, "state")) continue;
                    Assert.That(message["role"], Is.EqualTo("player"));
                    Assert.That(ViewReader.TryRead(message["v"], out var view, out var error), Is.True, error);
                    if (view.Hand == null || view.Hand.Count != 5) continue;
                    received(view); yield break;
                }
            Assert.Fail("The real phone never received its private deal.");
        }

        static SpriteRenderer[] Fan(TableCards cards, int seat) => cards.GetComponentsInChildren<SpriteRenderer>()
            .Where(card => card.name == "Seat " + seat + " card" && card.gameObject.activeInHierarchy).ToArray();
        static bool FanNearActor(TableCards cards, int seat, CharacterView actor)
        {
            var fan = Fan(cards, seat);
            return fan.Length > 0 && fan.All(card => card.color.a > .98f
                && Vector3.Distance(card.transform.position, actor.HandPosition) < .26f);
        }
        static void AssertPosition(Vector3 actual, Vector3 expected, string message)
            => Assert.That(Vector3.Distance(actual, expected), Is.LessThan(.001f), message);
        static IEnumerator Await(Task task, string name)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 7;
            while (!task.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(task.IsCompleted, Is.True, name + " timed out.");
            Assert.That(task.IsCanceled, Is.False, name + " cancelled.");
            Assert.That(task.Exception, Is.Null, name + " failed.");
        }
        static IEnumerator Until(Func<bool> condition, string expectation)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            while (!condition() && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(condition(), Is.True, expectation);
        }
        T At<T>(string path) where T : Component
        {
            var item = ui.Find(path);
            Assert.That(item, Is.Not.Null, "Missing scene UI: " + path);
            var component = item.GetComponent<T>();
            Assert.That(component, Is.Not.Null, "Missing " + typeof(T).Name + " at " + path);
            return component;
        }
    }
}
