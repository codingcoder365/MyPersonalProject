using System;
using System.Collections;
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
    public sealed class LobbyRedesignTests
    {
        GameObject canvas;
        LobbyScreen lobby;
        Transform panel;
        HostSession session;

        [UnitySetUp]
        public IEnumerator Build()
        {
            canvas = new GameObject("Player-first lobby test",typeof(RectTransform),typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            lobby = canvas.AddComponent<LobbyScreen>();
            lobby.Build((RectTransform)canvas.transform); lobby.SetVisible(true);
            panel = canvas.transform.Find("Lobby/LobbyPanel");
            session = Room();
            lobby.Render(session,"http://192.168.1.2:8910");
            yield return null;
        }
        [UnityTearDown]
        public IEnumerator Cleanup() { if(canvas) Object.Destroy(canvas); yield return null; }

        [UnityTest]
        public IEnumerator WaitingRoomCentersOriginalPlayers_AndInvitesUseTheSharedPanelCallback()
        {
            var tiles = panel.GetComponentsInChildren<LobbySeatTile>();
            Assert.That(tiles.Length,Is.EqualTo(4));
            Assert.That(tiles.Count(t=>t.IsBot),Is.EqualTo(3));
            Assert.That(tiles[0].IsEmpty,Is.True,"Reserve one chair for a real phone; don't advertise a zero-human start.");
            Assert.That(canvas.GetComponentsInChildren<QrCodeImage>(true).Length,Is.EqualTo(1),"One compact, persistent joining QR belongs beside the players.");
            Assert.That(panel.Find("HostPlays"),Is.Null); Assert.That(panel.Find("HostName"),Is.Null);
            Assert.That(panel.Find("Start").GetComponent<Button>().interactable,Is.False);
            Assert.That(panel.Find("Standings").gameObject.activeSelf,Is.False,"No empty standings before the first match.");
            int invited=0; lobby.OnInvite+=()=>invited++;
            panel.Find("Invite").GetComponent<Button>().onClick.Invoke();
            tiles[0].GetComponent<Button>().onClick.Invoke();
            Assert.That(invited,Is.EqualTo(2));
            Assert.That(session.Game,Is.Null,"Inviting never enters or starts the game.");
            Join(session,1,"<b>A</b>","🦝");
            lobby.Render(session,null);
            Assert.That(tiles[0].IsEmpty,Is.False); Assert.That(tiles[0].IsBot,Is.False);
            Assert.That(tiles[0].CharacterId,Is.EqualTo("Rook"));
            Assert.That(tiles[0].transform.Find("Name").GetComponent<Text>().supportRichText,Is.False);
            Assert.That(tiles[0].transform.Find("Portrait").GetComponent<Image>().sprite,Is.Not.Null);
            for(int frame=0;frame<5;frame++) yield return null;
            float progress=tiles[0].EntryProgress;
            Assert.That(progress,Is.GreaterThan(0));
            lobby.Render(session,null);
            Assert.That(tiles[0].EntryProgress,Is.EqualTo(progress),"Repeated room metadata cannot restart the player's entry.");
            Assert.That(panel.Find("Start").GetComponent<Button>().interactable,Is.True);
            session.FillEmptySeats=false; lobby.Render(session,null);
            Assert.That(tiles.Count(t=>t.IsBot),Is.Zero);
            Assert.That(panel.Find("Start").GetComponent<Button>().interactable,Is.False);
            Join(session,2,"Friend","🦊"); lobby.Render(session,null);
            Assert.That(panel.Find("Start").GetComponent<Button>().interactable,Is.True);
            int requested=0; lobby.OnStart+=()=>requested++;
            panel.Find("Start").GetComponent<Button>().onClick.Invoke();
            Assert.That(requested,Is.EqualTo(1)); Assert.That(session.Game,Is.Null,"Only the controller owns the start transition.");
            session.OnDisconnected(2,1); lobby.Render(session,null);
            Assert.That(panel.Find("Spectators").gameObject.activeSelf,Is.False,"A disconnected phone is not a watching guest.");
            Assert.That(panel.Find("Start").GetComponent<Button>().interactable,Is.False);
        }

        [UnityTest]
        public IEnumerator FirstRematchShowsMovingStandings_ManualCollapsePersists_AndNewRoomClearsOldNames()
        {
            session.FillEmptySeats=false;
            Join(session,1,"First","🦝"); Join(session,2,"Winner","🦊");
            lobby.Render(session,null); Assert.That(session.Start(0,new System.Random(4)),Is.True);
            lobby.SetVisible(false); // This captures the pre-result zero-win ordering.
            session.Game.Over=true; session.Game.Result=new GameResult{Winner=1,Name="Winner",Emoji="🦊"};
            session.Tick(1); session.BackToLobby(2);
            lobby.Render(session,null);
            var board=panel.Find("StandingsPanel/Leaderboard").GetComponent<RoomLeaderboard>();
            Assert.That(lobby.StandingsOpen,Is.True);
            Assert.That(board.IsAnimating,Is.True,"The first winner should move above the earlier-joined player.");
            int revision=board.AnimationRevision;
            lobby.SetVisible(true); yield return null;
            lobby.Render(session,null);
            Assert.That(board.AnimationRevision,Is.EqualTo(revision));
            panel.Find("Standings").GetComponent<Button>().onClick.Invoke();
            Assert.That(lobby.StandingsOpen,Is.False);
            lobby.Render(session,null);
            Assert.That(lobby.StandingsOpen,Is.False,"An unchanged snapshot must respect a collapsed leaderboard.");
            var other=Room(); other.FillEmptySeats=false;
            Join(other,1,"NewOne","🐸"); Join(other,2,"NewTwo","🦉");
            Assert.That(other.Start(0,new System.Random(5)),Is.True);
            other.Game.Over=true; other.Game.Result=new GameResult{Winner=0,Name="NewOne",Emoji="🐸"};
            other.Tick(1); other.BackToLobby(2);
            lobby.Render(other,null);
            Assert.That(board.Count,Is.EqualTo(2));
            Assert.That(board.IsAnimating,Is.False,"Reused room-local ids cannot inherit another room's rank movement.");
            Assert.That(board.GetComponentsInChildren<Text>().Any(t=>t.text=="First"||t.text=="Winner"),Is.False);
            Assert.That(board.GetComponentsInChildren<Text>().Any(t=>t.text=="NewOne"),Is.True);
        }

        [UnityTest]
        public IEnumerator StandingsLayoutKeepsAllFourPortraitsAndBottomActionsInsideThe720pReferenceFrame()
        {
            Join(session,1,"First","🦝"); lobby.Render(session,null);
            Assert.That(session.Start(0,new System.Random(6)),Is.True); lobby.SetVisible(false);
            session.Game.Over=true; session.Game.Result=new GameResult{Winner=0,Name="First",Emoji="🦝"};
            session.Tick(1); session.BackToLobby(2); lobby.Render(session,null); lobby.SetVisible(true);
            var tiles=panel.GetComponentsInChildren<LobbySeatTile>();
            double deadline=Time.realtimeSinceStartupAsDouble+5;
            while(tiles.Any(t=>Mathf.Abs(t.Rect.localScale.x-.82f)>.005f)&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            foreach(float scale in new[]{1f,2f/3f})
            {
                float left=-960*scale,right=960*scale,bottom=-540*scale,top=540*scale;
                foreach(var tile in tiles)
                {
                    var size=Vector2.Scale(tile.Rect.sizeDelta,(Vector2)tile.Rect.localScale)*scale;
                    var pos=tile.Rect.anchoredPosition*scale;
                    Assert.That(pos.x-size.x/2,Is.GreaterThan(left));Assert.That(pos.x+size.x/2,Is.LessThan(right));
                    Assert.That(pos.y-size.y/2,Is.GreaterThan(bottom));Assert.That(pos.y+size.y/2,Is.LessThan(top));
                    Assert.That(pos.x+size.x/2,Is.LessThan(420*scale),"The standings aside cannot cover a player.");
                }
                foreach(string name in new[]{"Deck","Poker","Punishment","FillEmptySeats","Start","Back","Invite"})
                {
                    var rt=(RectTransform)panel.Find(name);var pos=rt.anchoredPosition*scale;var half=rt.sizeDelta*scale/2;
                    Assert.That(pos.x-half.x,Is.GreaterThan(left));Assert.That(pos.x+half.x,Is.LessThan(right));
                    Assert.That(pos.y-half.y,Is.GreaterThan(bottom));Assert.That(pos.y+half.y,Is.LessThan(top));
                }
            }
        }

        static HostSession Room()=>new HostSession(new Wire(),new System.Random(3),"ABCD"){HostPlays=false};
        static void Join(HostSession room,int id,string name,string emoji)=>room.OnMessage(id,new JsonWriter().BeginObject()
            .Prop("op","hello").Prop("code",room.Code).Prop("id","lobby-"+id).Prop("name",name).Prop("emoji",emoji).EndObject().ToString(),0);
        sealed class Wire:IPeerTransport {public void Send(int connection,string text){} public void Close(int connection){} }
    }
}
