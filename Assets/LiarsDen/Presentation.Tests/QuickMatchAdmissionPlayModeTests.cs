using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using LiarsDen.Net;
using LiarsDen.Steam;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    /// <summary>Real typed session acknowledgements, synthetic transport; no Steam initialization or microphone.</summary>
    public sealed class QuickMatchAdmissionPlayModeTests
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        GameObject host;
        TableController controller;
        SteamNetBridge bridge;

        [SetUp]
        public void Create()
        {
            host = new GameObject("Quick Match admission test");
            controller = host.AddComponent<TableController>(); controller.enabled = false; // No scene Start/native setup.
            bridge = host.AddComponent<SteamNetBridge>(); bridge.enabled = false;
            Set(controller, "steam", bridge); Set(controller, "onlineMode", true);
            Set(controller, "joiningOnlineRoom", true);
        }

        [UnityTearDown]
        public IEnumerator Cleanup() { if (host) UnityEngine.Object.Destroy(host); yield return null; }

        [UnityTest]
        public IEnumerator WelcomeAloneIsNotASeat_ConfirmedLobbyAcknowledgementCompletesAdmission()
        {
            var wire = new SessionReply(false);
            Task<bool> waiting = Begin(wire.Client);
            wire.Deliver(0); // Authenticated welcome only, with no lobby role yet.
            yield return null;
            Assert.That(wire.Client.Connected, Is.True);
            Assert.That(waiting.IsCompleted, Is.False);
            wire.DeliverRemaining();
            yield return Done(waiting);
            Assert.That(waiting.Result, Is.True);
            Assert.That(wire.Client.Seated, Is.True);
            Assert.That(controller.Game, Is.Null, "Admission never creates a second authoritative game.");
        }

        [UnityTest]
        public IEnumerator SpectatorOrDisconnectedAttemptCanRetryWithoutExitingOnline()
        {
            var tooLate = new SessionReply(true);
            Task<bool> watching = Begin(tooLate.Client);
            tooLate.DeliverRemaining();
            yield return Done(watching);
            Assert.That(watching.Result, Is.False);
            Assert.That(tooLate.Client.Role, Is.EqualTo("watch"));
            Assert.That(tooLate.Client.LatestView.Me, Is.EqualTo(-1));
            Assert.That(tooLate.Client.LatestView.Hand, Is.Null);
            Invoke("AbandonOnlineJoin", tooLate.Client);
            Assert.That(Get<bool>(controller, "onlineMode"), Is.True);

            var rejected = new SessionReply(false);
            Task<bool> retry = Begin(rejected.Client);
            rejected.DeliverRemaining(); // Even a just-accepted seat can close before the await continuation runs.
            Invoke("OnlineDisconnected"); // Native relay/welcome fails while a join is pending.
            yield return Done(retry);
            Assert.That(retry.Result, Is.False);
            Assert.That(Get<bool>(controller, "onlineMode"), Is.True, "A failed attempt must not close Quick Match.");
            Invoke("AbandonOnlineJoin", rejected.Client);

            var open = new SessionReply(false);
            Task<bool> seated = Begin(open.Client); open.DeliverRemaining();
            yield return Done(seated);
            Assert.That(seated.Result, Is.True, "The next candidate remains joinable after either failure.");
        }

        [UnityTest]
        public IEnumerator CancelDuringWelcomeWaitRejectsLatePackets_AndCannotCompleteTheNextSearch()
        {
            var old = new SessionReply(false);
            Task<bool> canceled = Begin(old.Client);
            Invoke("StopOnline");
            yield return Done(canceled);
            Assert.That(canceled.Result, Is.False);
            Assert.That(old.Client.Receive(old.Pending[0]), Is.False, "A closed attempt ignores a late welcome.");
            Assert.That(Get<bool>(controller, "onlineMode"), Is.False);
            Set(controller, "onlineMode", true); Set(controller, "joiningOnlineRoom", true);
            var next = new SessionReply(false);
            Task<bool> fresh = Begin(next.Client);
            foreach (var packet in old.Pending) old.Client.Receive(packet);
            yield return null;
            Assert.That(fresh.IsCompleted, Is.False);
            next.DeliverRemaining(); yield return Done(fresh);
            Assert.That(fresh.Result, Is.True);
        }

        [UnityTest]
        public IEnumerator QuickMatchSearchNamesAreLiteral_AndCancelRemainsAvailableWhileBusy()
        {
            var canvas = new GameObject("Online UI review", typeof(RectTransform), typeof(Canvas));
            try
            {
                var screen = canvas.AddComponent<OnlineLobbyScreen>(); screen.Build((RectTransform)canvas.transform);
                screen.SetVisible(true); screen.SetMatching(true, -1, 0); screen.SetBusy(true);
                screen.SetSearchStatus("Joining <size=99>A</size>'s table…");
                var paper = canvas.transform.Find("OnlineLobby/OnlineInvitation");
                Assert.That(paper.Find("ConnectionStatus").GetComponent<Text>().supportRichText, Is.False);
                Assert.That(paper.Find("LeaveOnline").GetComponent<Button>().interactable, Is.True);
                Assert.That(paper.Find("LeaveOnline/Label").GetComponent<Text>().text, Is.EqualTo("Cancel search"));
                Assert.That(paper.Find("QuickMatch").GetComponent<Button>().interactable, Is.False);
                Assert.That(paper.Find("PlayerName").GetComponent<InputField>().interactable, Is.False);
            }
            finally { UnityEngine.Object.Destroy(canvas); }
            yield return null;
        }

        Task<bool> Begin(ClientSession client)
        {
            Set(bridge, "<IsConnected>k__BackingField", true);
            Set(controller, "remote", client);
            return (Task<bool>)typeof(TableController).GetMethod("WaitForOnlineSeatAsync", Private)
                .Invoke(controller, new object[] { client, Get<int>(controller, "onlineEpoch"), 3000 });
        }
        void Invoke(string method, params object[] args) => typeof(TableController).GetMethod(method, Private).Invoke(controller, args);
        static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
        static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
        static IEnumerator Done(Task task)
        {
            float deadline = Time.realtimeSinceStartup + 5;
            while (!task.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(task.IsCompleted, Is.True);
            Assert.That(task.IsFaulted, Is.False, task.Exception?.ToString());
        }

        sealed class SessionReply : IPeerTransport
        {
            public readonly List<string> Pending = new List<string>();
            public readonly ClientSession Client = new ClientSession(_ => { });
            int delivered;
            public SessionReply(bool tableAlreadyStarted)
            {
                var room = new HostSession(this, new System.Random(7), "ABCD") { HostPlays = true, HostName = "Host" };
                if (tableAlreadyStarted) Assert.That(room.Start(0, new System.Random(3)), Is.True);
                Assert.That(Client.SendHello("Guest", "🦝", "peer", "ABCD"), Is.True);
                room.OnMessage(7, new JsonWriter().BeginObject().Prop("op", "hello").Prop("code", "ABCD")
                    .Prop("name", "Guest").Prop("emoji", "🦝").Prop("id", "peer").EndObject().ToString(), 1);
                room.Tick(101);
                Assert.That(Pending.Count, Is.GreaterThanOrEqualTo(2));
            }
            public void Deliver(int index) { Assert.That(Client.Receive(Pending[index]), Is.True, Client.LastError); delivered = index + 1; }
            public void DeliverRemaining() { while (delivered < Pending.Count) Deliver(delivered); }
            public void Send(int connection, string text) => Pending.Add(text);
            public void Close(int connection) { }
        }
    }
}
