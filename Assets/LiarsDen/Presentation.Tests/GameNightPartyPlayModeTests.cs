using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    /// <summary>Real Solo scene and LAN phone commands, with public forfeits to reach rematches promptly.</summary>
    public sealed class GameNightPartyPlayModeTests
    {
        const string Solo = "Assets/LiarsDen/Scenes/Solo.unity";
        TableController controller;
        readonly List<ClientWebSocket> sockets = new List<ClientWebSocket>();
        CharacterView[] actors;
        Vector3[] homes;
        Transform ui;
        PunishmentStyle priorStyle;
        float priorScale;

        [UnitySetUp] public IEnumerator Load()
        {
            priorStyle = PunishmentSettings.Style; priorScale = ShotTrays.TimeScale;
            PunishmentSettings.SetStyle(PunishmentStyle.Moonshine); ShotTrays.TimeScale = 1;
            yield return SceneManager.LoadSceneAsync(Solo, LoadSceneMode.Single); yield return null;
            controller = Object.FindAnyObjectByType<TableController>();
            controller.AutoPlay = controller.CaptureMoments = false;
            ui = GameObject.Find("UI").transform;
            actors = Enumerable.Range(0,4).Select(i => GameObject.Find("Seat"+i).GetComponentInChildren<CharacterView>(true)).ToArray();
            homes = actors.Select(a => a.transform.position).ToArray();
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            foreach (var socket in sockets) { socket.Abort(); socket.Dispose(); } sockets.Clear();
            PunishmentSettings.SetStyle(priorStyle); ShotTrays.TimeScale = priorScale;
            if (controller) Object.Destroy(controller.gameObject);
            yield return null;
            var scene = SceneManager.GetSceneByPath(Solo);
            if (scene.IsValid() && scene.isLoaded) {
                SceneManager.SetActiveScene(SceneManager.CreateScene("NightCleanup-"+Guid.NewGuid().ToString("N")));
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        [UnityTest] public IEnumerator PhoneRoomChangesDeckPokerAndPartySize_KeepsScoresAndResetsProps()
        {
            controller.HostGame(GameMode.Deck);
            yield return Join(); yield return Join();
            var session = controller.Session;
            string code = session.Code;
            for (int round = 0; round < 3; round++)
            {
                if (round > 0) yield return Join();
                int humans = round + 2;
                bool poker = round == 1;
                yield return Command("\"action\":\"configure\",\"fillEmptySeats\":false,\"showRules\":false,\"mode\":\""+(poker ? "poker" : "deck")+"\"");
                yield return Until(() => session.Mode == (poker ? GameMode.Poker : GameMode.Deck) && !session.FillEmptySeats && !session.ShowQuickRules, "host configuration");
                yield return Command("\"action\":\"start\"");
                yield return Until(() => controller.Game != null && controller.Game.Phase == Phase.Turn, "phone-owned deal");
                yield return null;
                Assert.That(session.HostSeat, Is.EqualTo(-1));
                Assert.That(ui.Find("Controls").gameObject.activeInHierarchy, Is.False);
                Assert.That(actors.Count(a => a.gameObject.activeInHierarchy), Is.EqualTo(humans));
                int[] physical = humans == 2 ? new[]{0,3} : humans == 3 ? new[]{0,1,3} : new[]{0,1,2,3};
                for (int i = 0; i < 4; i++) {
                    Assert.That(ui.Find("HUD/World Layer/Table Layer/Plate "+i).gameObject.activeInHierarchy, Is.EqualTo(i < humans));
                    if (i < humans) Assert.That(Vector3.Distance(actors[i].transform.position, homes[physical[i]]), Is.LessThan(.001f));
                }
                var fans = Object.FindAnyObjectByType<TableCards>();
                int dealt = poker ? 2 : 5;
                yield return Until(() => Enumerable.Range(0,humans).All(i => Fan(fans,i).Length == dealt), "all active hands receive only their public backs");
                for (int i = humans; i < 4; i++) Assert.That(Fan(fans,i), Is.Empty);
                foreach (var sprite in Enumerable.Range(0,humans).SelectMany(i => Fan(fans,i)))
                    Assert.That(sprite.sprite, Is.SameAs(CardArtwork.Back));
                Assert.That(controller.ShotTrays.Showing, Is.EqualTo(!poker), "Deck tray must disappear for Poker and return for Deck.");
                if (!poker) {
                    Assert.That(controller.ShotTrays.DisplayedFullGlasses, Is.EqualTo(6));
                    Assert.That(controller.ShotTrays.DisplayedEmptyGlasses, Is.Zero);
                }

                // Engine's public departure operation ends this fixture without fabricating Result/score fields.
                GameEngine.Forfeit(controller.Game, Enumerable.Range(1,humans-1).ToArray(), controller.Game.Now+1);
                session.MarkDirty();
                yield return Until(() => session.Matches == round+1 && ui.Find("Overlay/Panel").gameObject.activeInHierarchy, "completed match scoreboard");
                Assert.That(session.Scores.Single(s => s.Name == "Night 0").Wins, Is.EqualTo(round+1));
                Assert.That(ui.Find("Overlay/Panel/Room Score").GetComponent<RoomLeaderboard>().Matches, Is.EqualTo(round+1));
                yield return Command("\"action\":\"rematch\"");
                yield return Until(() => controller.Game == null && ui.Find("Lobby").gameObject.activeInHierarchy && !controller.ShotTrays.Showing, "same-room lobby with all table props cancelled");
                Assert.That(controller.Session, Is.SameAs(session)); Assert.That(session.Code, Is.EqualTo(code));
                Assert.That(session.Matches, Is.EqualTo(round+1));
                Assert.That(ui.GetComponentInChildren<PartyQuickRules>(true).IsOpen, Is.False);
            }
            session.ReconnectGraceMs = 100;
            for (int i=1;i<sockets.Count;i++) sockets[i].Abort();
            yield return Until(() => session.Peers.Count(p=>p.Connected)==1 && session.Peers.Count==1, "departed phones expire from lobby");
            yield return Command("\"action\":\"configure\",\"fillEmptySeats\":true,\"mode\":\"poker\"");
            yield return Until(() => session.FillEmptySeats && session.Mode==GameMode.Poker, "one-phone bot-fill mode");
            yield return Command("\"action\":\"start\"");
            yield return Until(() => controller.Game != null, "one phone can start with three house bots");
            Assert.That(controller.Game.Players.Count(p=>p.Human), Is.EqualTo(1));
            Assert.That(controller.Game.Players.Count(p=>p.Participating), Is.EqualTo(4));
            Assert.That(actors.All(a=>a.gameObject.activeInHierarchy), Is.True);
            for (int i=0;i<4;i++) Assert.That(Vector3.Distance(actors[i].transform.position,homes[i]),Is.LessThan(.001f));
            Assert.That(session.Matches, Is.EqualTo(3));
        }

        [UnityTest] public IEnumerator FriendsOnlyForfeitDuringActualPull_CancelsDrinkWithoutInventingAnOutcome()
        {
            controller.StartGame(GameMode.Deck); yield return null; controller.enabled=false;
            var game=GameEngine.Create(GameMode.Deck,new[]{new HumanSeat("One","🦝","a"),new HumanSeat("Two","🦊","b")},0,new System.Random(73),false);
            GameEngine.Tick(game,game.Wait.At);
            Assert.That(GameEngine.Act(game,game.Turn,GameAction.Play(0),game.Now+1),Is.Null);
            GameEngine.Tick(game,game.Wait.At);
            Assert.That(GameEngine.Act(game,game.Turn,GameAction.Liar(),game.Now+1),Is.Null);
            while(game.Scene==null || game.Scene.Kind!=SceneKind.Pull) {
                Assert.That(game.Wait,Is.Not.Null); GameEngine.Tick(game,game.Wait.At);
            }
            var trays=controller.ShotTrays;
            var view=GameEngine.View(game,-1); object token=new object();
            trays.ViewSource=()=>view; trays.TableToken=()=>token; trays.Wanted=()=>true;
            yield return Until(()=>trays.AtMouth,"public drink reaches the victim");
            int victim=game.Scene.Pid, survived=game.Players[victim].Gun.Shots;
            Assert.That(GameEngine.Forfeit(game,victim,game.Now+1),Is.True);
            Assert.That(game.Over,Is.True); Assert.That(game.Scene,Is.Null);
            view=GameEngine.View(game,-1);
            yield return Until(()=>!trays.Drinking && !trays.Returning && !trays.Serving,"cancelled pull returns the shared tray");
            Assert.That(trays.ResultPoisonVisible,Is.False);
            Assert.That(trays.EmptyGlasses(victim),Is.EqualTo(survived));
            Assert.That(game.Players[victim].Gun.Shots,Is.EqualTo(survived));
            Assert.That(Vector3.Distance(trays.TrayPosition,trays.HomePosition),Is.LessThan(.01f));
            Assert.That(trays.ServingHand.Visible || trays.Devil.Busy || trays.Ripple.Playing,Is.False);
        }

        IEnumerator Join()
        {
            int index=sockets.Count;
            var socket=new ClientWebSocket(); sockets.Add(socket);
            using(var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(6))) {
                yield return Await(socket.ConnectAsync(new Uri("ws://127.0.0.1:"+controller.PhonePort+"/ws"),timeout.Token));
                string json="{\"op\":\"hello\",\"code\":\""+controller.Session.Code+"\",\"name\":\"Night "+index+"\",\"emoji\":\"🦝\",\"id\":\"night-"+index+"\"}";
                yield return Await(socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),WebSocketMessageType.Text,true,timeout.Token));
            }
            yield return Until(()=>controller.Session.Peers.Any(p=>p.Connected && p.ClientId=="night-"+index),"phone joins real server");
        }
        IEnumerator Command(string fields)
        {
            using(var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(6)))
                yield return Await(sockets[0].SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes("{\"op\":\"room\","+fields+"}")),WebSocketMessageType.Text,true,timeout.Token));
        }
        static SpriteRenderer[] Fan(TableCards cards,int seat)=>cards.GetComponentsInChildren<SpriteRenderer>().Where(s=>s.name=="Seat "+seat+" card" && s.gameObject.activeInHierarchy).ToArray();
        static IEnumerator Await(Task task)
        {
            yield return Until(()=>task.IsCompleted,"socket operation");
            Assert.That(task.IsCanceled,Is.False); Assert.That(task.Exception,Is.Null);
        }
        static IEnumerator Until(Func<bool> condition,string message)
        {
            double until=Time.realtimeSinceStartupAsDouble+15;
            while(!condition() && Time.realtimeSinceStartupAsDouble<until)yield return null;
            Assert.That(condition(),Is.True,message);
        }
    }
}
