using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LiarsDen.Core;
using LiarsDen.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    /// <summary>Exercises the shipped remote table through the real host wire format, without Steam or a microphone.</summary>
    public sealed class RemoteTableControllerPlayModeTests
    {
        const string SoloScene = "Assets/LiarsDen/Scenes/Solo.unity";
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        TableController controller;
        Transform ui;
        Wire wire;
        CardStyle originalCards;
        PunishmentStyle originalPunishment;

        [UnitySetUp]
        public IEnumerator LoadGame()
        {
            originalCards = CardArtwork.CurrentStyle;
            originalPunishment = PunishmentSettings.Style;
            CardArtwork.SetStyle(CardStyle.Classic);
            PunishmentSettings.SetStyle(PunishmentStyle.Revolver);
            yield return SceneManager.LoadSceneAsync(SoloScene, LoadSceneMode.Single);
            yield return null;
            controller = UnityEngine.Object.FindAnyObjectByType<TableController>();
            Assert.That(controller, Is.Not.Null);
            controller.AutoPlay = false;
            controller.CaptureMoments = false;
            ui = GameObject.Find("UI").transform;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (controller) UnityEngine.Object.Destroy(controller.gameObject);
            yield return null;
            var scene = SceneManager.GetSceneByPath(SoloScene);
            if (scene.IsValid() && scene.isLoaded)
            {
                var empty = SceneManager.CreateScene("RemoteTableCleanup-" + Guid.NewGuid().ToString("N"));
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(scene);
            }
            CardArtwork.SetStyle(originalCards);
            PunishmentSettings.SetStyle(originalPunishment);
            wire = null; controller = null; ui = null;
        }

        [UnityTest]
        public IEnumerator RemoteHandUsesHostSnapshot_AndIntentWaitsForHostReply()
        {
            Connect();
            AssertWaiting();
            wire.Start(GameMode.Deck);
            yield return AssertHand(5);
            Assert.That(wire.Client.LatestView.Me, Is.EqualTo(1), "The host owns seat zero; the remote hand belongs to seat one.");
            CollectionAssert.AreEqual(wire.Host.Game.Players[1].Hand, wire.Client.LatestView.Hand);
            Assert.That(controller.Game, Is.Null, "The rendering client must never create an authoritative game.");
            Assert.That(controller.Session, Is.Null, "The client's host lives only in this transport fixture.");
            Assert.That(ui.Find("Emotes").gameObject.activeInHierarchy, Is.True);
            Assert.That(At<Button>("Emotes/Picker/laugh").interactable, Is.True);

            var snapshot = wire.Client.LatestView;
            int hostVersion = wire.Host.Game.Version;
            long hostTime = wire.Host.Game.Now;
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(wire.Host.Game.Version, Is.EqualTo(hostVersion));
            Assert.That(wire.Host.Game.Now, Is.EqualTo(hostTime), "Client Update cannot tick host rules or time.");
            Assert.That(wire.Client.LatestView, Is.SameAs(snapshot));

            wire.HoldIntents = true;
            Assert.That(controller.Act(GameAction.Play(0)), Is.Null);
            Assert.That(wire.Pending.Count, Is.EqualTo(1));
            Assert.That(wire.Client.ActionPending, Is.True);
            Assert.That(wire.Client.LatestView, Is.SameAs(snapshot), "Sending an intent cannot predict a changed private hand.");
            Assert.That(wire.Host.Game.Version, Is.EqualTo(hostVersion));
            Assert.That(Hand().Length, Is.EqualTo(5));
            wire.DeliverIntents();
            yield return AssertHand(4);
            Assert.That(wire.Client.ActionPending, Is.False);
            CollectionAssert.AreEqual(wire.Host.Game.Players[1].Hand, wire.Client.LatestView.Hand);
            Assert.That(controller.Game, Is.Null);
            AssertNoNativeTransport();
        }

        [UnityTest]
        public IEnumerator RematchReturnsToOnlineWaiting_ThenLeaveClearsRemoteTable()
        {
            Connect();
            wire.Host.FillEmptySeats = false;
            wire.Start(GameMode.Deck);
            yield return AssertHand(5);

            // Interrupt a real public reveal, rather than merely returning from an ordinary turn.
            // Both humans act through HostSession; the rendering client consumes its serialized view.
            Assert.That(controller.Act(GameAction.Play(0)), Is.Null);
            wire.Now = wire.Host.Game.Wait.At; wire.Host.Tick(wire.Now);
            Assert.That(wire.Host.ActLocal(GameAction.Liar(), wire.Now), Is.Null);
            wire.Now = wire.Host.Game.Wait.At; wire.Host.Tick(wire.Now);
            Assert.That(wire.Client.LatestView.Scene.Kind, Is.EqualTo(SceneKind.DeckReveal));
            var reveal = Field<TableReveal>("tableReveal");
            double revealDeadline = Time.realtimeSinceStartupAsDouble + 20;
            while (!reveal.VerdictReady && Time.realtimeSinceStartupAsDouble < revealDeadline) yield return null;
            Assert.That(reveal.VerdictReady, Is.True, "The remote public card must actually open before testing lobby cleanup.");
            Assert.That(reveal.GetComponentsInChildren<CardWidget>().Length, Is.EqualTo(1));
            var revealedFace = reveal.transform.Find("Card 0/Body/Classic Face").GetComponent<Image>();
            Assert.That(revealedFace.enabled, Is.True);
            Assert.That(revealedFace.sprite, Is.SameAs(CardArtwork.Face(wire.Client.LatestView.Scene.Cards[0])));

            int previousVersion = wire.Client.LatestView.Version;
            wire.Host.BackToLobby(++wire.Now);
            Assert.That(wire.Client.LatestView, Is.Null);
            AssertWaiting();
            Assert.That(ui.Find("Controls").gameObject.activeInHierarchy, Is.False);
            Assert.That(ui.Find("Emotes").gameObject.activeInHierarchy, Is.False);
            Assert.That(controller.Game, Is.Null);
            AssertPhysicalCardsCleared();
            AssertTableRevealCleared();
            yield return null;
            yield return null;
            AssertTableRevealCleared();

            wire.Start(GameMode.Poker, false);
            Assert.That(wire.Client.LatestView.Version, Is.LessThan(previousVersion), "A new match accepts the host's reset version.");
            wire.Deal();
            yield return AssertHand(2);
            Assert.That(ui.Find("OnlineLobby").gameObject.activeInHierarchy, Is.False);
            Assert.That(ui.Find("Emotes").gameObject.activeInHierarchy, Is.True);
            string staleState = wire.LastState;
            At<Button>("HUD/Leave").onClick.Invoke();
            yield return null;
            Assert.That(wire.CloseCount, Is.EqualTo(1));
            Assert.That(wire.Client.Connected, Is.False);
            Assert.That(wire.Client.LatestView, Is.Null);
            Assert.That(wire.Client.LobbyNames, Is.Empty);
            Assert.That(Field<ClientSession>("remote"), Is.Null);
            Assert.That(Field<bool>("onlineMode"), Is.False);
            Assert.That(controller.Game, Is.Null);
            Assert.That(controller.Session, Is.Null);
            Assert.That(ui.Find("Menu").gameObject.activeInHierarchy, Is.True);
            Assert.That(ui.Find("OnlineLobby").gameObject.activeInHierarchy, Is.False);
            Assert.That(ui.Find("Controls").gameObject.activeInHierarchy, Is.False);
            Assert.That(ui.Find("Emotes").gameObject.activeInHierarchy, Is.False);
            AssertPhysicalCardsCleared();
            AssertTableRevealCleared();
            Assert.That(wire.Client.Receive(staleState), Is.False, "A delayed former-room state cannot reopen the table after Leave.");
            Assert.That(ui.Find("Menu").gameObject.activeInHierarchy, Is.True);
            AssertNoNativeTransport();
        }

        void Connect()
        {
            wire = new Wire();
            SetField("remote", wire.Client);
            SetField("onlineMode", true);
            wire.Client.StateReceived += view => Invoke("ReceiveRemoteView", view);
            wire.Client.LobbyReceived += () => Invoke("ShowOnlineWaiting");
            wire.Client.Disconnected += () => Invoke("OnlineDisconnected");
            Assert.That(wire.Client.SendHello("Remote", "rook", "remote-ui-test", "ABCD"), Is.True);
            wire.Host.Tick(wire.Now);
            Assert.That(wire.Client.Connected, Is.True);
            Assert.That(wire.Client.Seated, Is.True);
            AssertNoNativeTransport();
        }

        void AssertWaiting()
        {
            Assert.That(ui.Find("OnlineLobby/OnlineInvitation/WaitingRoom").gameObject.activeInHierarchy, Is.True);
            Assert.That(At<Text>("OnlineLobby/OnlineInvitation/WaitingRoom/RoomCode").text, Does.Contain("ABCD"));
            Assert.That(At<Text>("OnlineLobby/OnlineInvitation/WaitingHint").text, Does.Contain("host"));
            Assert.That(At<Button>("OnlineLobby/OnlineInvitation/StartOnline").interactable, Is.False);
            Assert.That(ui.Find("Menu").gameObject.activeInHierarchy, Is.False);
        }

        IEnumerator AssertHand(int count)
        {
            var expected = wire.Client.LatestView.Hand.Select(CardArtwork.Face).ToArray();
            Assert.That(expected.Length, Is.EqualTo(count));
            float deadline = Time.realtimeSinceStartup + 5f;
            // Reused widgets retain their previous face until the flip midpoint. An enabled
            // image and the new hand count alone do not mean the host's replacement is visible.
            while (Time.realtimeSinceStartup < deadline && !HandMatches(expected))
                yield return null;
            var cards = Hand();
            Assert.That(ui.Find("Controls").gameObject.activeInHierarchy, Is.True);
            Assert.That(cards.Length, Is.EqualTo(count));
            for (int i = 0; i < count; i++)
            {
                var face = cards[i].transform.Find("Body/Classic Face").GetComponent<Image>();
                Assert.That(face.enabled, Is.True);
                Assert.That(face.sprite, Is.SameAs(expected[i]), "Each visible face must match this seat's received hand after its reveal animation.");
                Assert.That(cards[i].transform.Find("Body/Back").GetComponent<Image>().enabled, Is.False);
            }
        }

        bool HandMatches(Sprite[] expected)
        {
            var cards = Hand();
            if (cards.Length != expected.Length) return false;
            for (int i = 0; i < cards.Length; i++)
            {
                var face = cards[i].transform.Find("Body/Classic Face").GetComponent<Image>();
                if (!face.enabled || face.sprite != expected[i] ||
                    cards[i].transform.Find("Body/Back").GetComponent<Image>().enabled) return false;
            }
            return true;
        }

        CardWidget[] Hand() => ui.Find("Controls/Hand").GetComponentsInChildren<CardWidget>();
        T At<T>(string path) where T : Component => ui.Find(path).GetComponent<T>();
        T Field<T>(string name) => (T)typeof(TableController).GetField(name, Private).GetValue(controller);
        void SetField(string name, object value) => typeof(TableController).GetField(name, Private).SetValue(controller, value);
        void Invoke(string name, params object[] args) => typeof(TableController).GetMethod(name, Private).Invoke(controller, args);
        void AssertNoNativeTransport()
        {
            Assert.That(controller.GetComponents<Component>().Any(c => c.GetType().Name == "SteamNetBridge"), Is.False);
            var voice = controller.GetComponent<PlayerVoiceChat>();
            Assert.That(voice.VoiceEnabled, Is.False);
            Assert.That(voice.IsRecording, Is.False);
        }
        void AssertPhysicalCardsCleared()
        {
            var cards = Field<TableCards>("tableCards");
            Assert.That(cards.GetComponentsInChildren<SpriteRenderer>().Any(r => r.enabled), Is.False);
            for (int seat = 0; seat < 4; seat++) Assert.That(cards.SelectedCount(seat), Is.Zero);
        }

        void AssertTableRevealCleared()
        {
            var reveal = Field<TableReveal>("tableReveal");
            Assert.That(reveal.Showing, Is.False, "Table Reveal is a direct canvas child and must be cleared separately from HUD/Overlay.");
            Assert.That(reveal.CardCount, Is.Zero);
            Assert.That(reveal.SceneId, Is.EqualTo(-1));
            Assert.That(reveal.GetComponent<CanvasGroup>().alpha, Is.Zero);
            foreach (var card in reveal.GetComponentsInChildren<CardWidget>(true))
            {
                Assert.That(card.gameObject.activeSelf, Is.False);
                Assert.That(card.transform.Find("Body/Back").GetComponent<Image>().enabled, Is.True);
                Assert.That(card.transform.Find("Body/Classic Face").GetComponent<Image>().enabled, Is.False);
                Assert.That(card.transform.Find("Body/Cast Portrait").GetComponent<Image>().enabled, Is.False);
            }
        }

        sealed class Wire : IPeerTransport
        {
            const int Connection = 7;
            public readonly HostSession Host;
            public readonly ClientSession Client;
            public readonly List<string> Pending = new List<string>();
            public long Now;
            public bool HoldIntents;
            public int CloseCount;
            public string LastState;
            public Wire()
            {
                Host = new HostSession(this, new System.Random(3), "ABCD") { HostPlays = true, HostName = "Host" };
                Client = new ClientSession(text =>
                {
                    if (HoldIntents) Pending.Add(text);
                    else Host.OnMessage(Connection, text, Now);
                }, () => CloseCount++);
            }
            public void Start(GameMode mode, bool deal = true)
            {
                Host.Mode = mode;
                Assert.That(Host.Start(++Now, new System.Random(8)), Is.True);
                if (deal) Deal();
            }
            public void Deal()
            {
                Host.Game.Wait.Starter = 1;
                Now = Host.Game.Wait.At;
                Host.Tick(Now);
            }
            public void DeliverIntents()
            {
                HoldIntents = false;
                foreach (string text in Pending) Host.OnMessage(Connection, text, Now);
                Pending.Clear();
                Now += 101;
                Host.Tick(Now);
            }
            public void Send(int connection, string text)
            {
                Assert.That(connection, Is.EqualTo(Connection));
                if (text.Contains("\"op\":\"state\"")) LastState = text;
                Assert.That(Client.Receive(text), Is.True, Client.LastError);
            }
            public void Close(int connection) { CloseCount++; Client.TransportDisconnected(); }
        }
    }
}
