using System;
using System.Collections.Generic;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    public sealed class DeckModifierProtocolTests
    {
        sealed class Wire : IPeerTransport
        {
            public readonly Dictionary<int,string> Welcome=new Dictionary<int,string>(), State=new Dictionary<int,string>(), Lobby=new Dictionary<int,string>();
            public void Close(int connection) { }
            public void Send(int connection,string text)
            {
                string op=(string)JsonReader.TryParseObject(text)["op"];
                if(op=="welcome")Welcome[connection]=text;
                else if(op=="state")State[connection]=text;
                else if(op=="lobby")Lobby[connection]=text;
            }
        }
        static void Join(HostSession room,int connection,long now=0) => room.OnMessage(connection,
            "{\"op\":\"hello\",\"code\":\"ABCD\",\"name\":\"P"+connection+"\",\"emoji\":\"🦝\",\"id\":\"secret-"+connection+"\"}",now);
        static void Configure(HostSession room,int connection,string fields,long now=0)=>room.OnMessage(connection,"{\"op\":\"room\",\"action\":\"configure\","+fields+"}",now);
        static string Envelope(GameView view,string rule)=>"{\"op\":\"state\",\"role\":\"watch\",\"deckRule\":\""+rule+"\",\"v\":"+Protocol.ViewJson(view)+"}";

        [Test]
        public void OnlyPhoneHostChoosesPreset_ItFreezesAndSurvivesPokerAndRematch()
        {
            var wire=new Wire(); var room=new HostSession(wire,new Random(7),"ABCD"){PhoneControlsEnabled=true};
            Join(room,1);Join(room,2);
            Assert.That(room.DeckRule,Is.EqualTo("standard"));
            Configure(room,2,"\"deckRule\":\"shifty\""); Assert.That(room.DeckRule,Is.EqualTo("standard"));
            Configure(room,1,"\"deckRule\":\"shifty\",\"fillEmptySeats\":false");
            Assert.That(room.DeckRule,Is.EqualTo("shifty"));
            Configure(room,1,"\"mode\":\"poker\",\"deckRule\":\"invalid\"");
            Assert.That(room.Mode,Is.EqualTo(GameMode.Deck),"Invalid compound configuration must not partially change the mode.");
            Assert.That(room.SetBriefing(true),Is.True);
            Configure(room,1,"\"deckRule\":\"standard\""); room.DeckRule="standard";
            Assert.That(room.DeckRule,Is.EqualTo("shifty"));
            room.SetBriefing(false); Assert.That(room.Start(1),Is.True);
            room.Tick(room.Game.Wait.At);
            Assert.That(room.Game.DeckRule,Is.EqualTo(Core.DeckRule.Shifty));
            room.DeckRule="standard";Configure(room,1,"\"deckRule\":\"standard\"");
            Assert.That(room.DeckRule,Is.EqualTo("shifty"));
            var client=new ClientSession(_=>{});
            Assert.That(client.Receive(wire.Welcome[1]),Is.True);
            Assert.That(client.Receive(wire.State[1]),Is.True,client.LastError);
            Assert.That(client.DeckRule,Is.EqualTo("shifty"));
            Assert.That(client.LatestView.Deck.Composition.IsStandard,Is.False);
            Join(room,3,room.Game.Now+1);
            Assert.That(wire.Welcome[3],Does.Contain("\"deckRule\":\"shifty\""));
            Configure(room,3,"\"deckRule\":\"standard\"",room.Game.Now+1);
            Assert.That(room.DeckRule,Is.EqualTo("shifty"));
            long now=room.Game.Now+2;
            GameEngine.Forfeit(room.Game,1,now); room.Tick(now); room.BackToLobby(++now);
            room.Mode=GameMode.Poker; Assert.That(room.Start(++now),Is.True); room.Tick(room.Game.Wait.At);
            Assert.That(room.Game.DeckRule,Is.EqualTo(Core.DeckRule.Standard));
            Assert.That(room.DeckRule,Is.EqualTo("shifty"),"Poker ignores but does not erase the next Deck setting.");
            Assert.That(client.Receive(wire.Lobby[1]),Is.True,client.LastError);
            Assert.That(client.Receive(wire.State[1]),Is.True,client.LastError);
            Assert.That(client.DeckRule,Is.EqualTo("shifty")); Assert.That(client.LatestView.Deck,Is.Null);
            room.BackToLobby(room.Game.Now+1); room.Mode=GameMode.Deck;
            Assert.That(room.DeckRule,Is.EqualTo("shifty"));
            client.TransportDisconnected(); Assert.That(client.DeckRule,Is.EqualTo("standard"));
        }

        [Test]
        public void LegacyMissingFieldsDefaultToStandard_AndMalformedMixOrPresetDoesNotReplaceView()
        {
            var game=GameEngine.Create(GameMode.Deck,new[]{new HumanSeat("P","🦝","private")},0,new Random(9));
            GameEngine.Tick(game,game.Wait.At);
            var view=GameEngine.View(game,-1);
            const string composition="\"composition\":{\"K\":6,\"Q\":6,\"A\":6,\"J\":2}";
            string current=Envelope(view,"standard");
            var client=new ClientSession(_=>{});
            Assert.That(client.Receive("{\"op\":\"welcome\",\"code\":\"ABCD\",\"you\":7}"),Is.True);
            string legacy=current.Replace("\"deckRule\":\"standard\",","").Replace(composition+",","");
            Assert.That(client.Receive(legacy),Is.True,client.LastError);
            Assert.That(client.DeckRule,Is.EqualTo("standard"));
            Assert.That(client.LatestView.Deck.Composition.IsStandard,Is.True);
            var retained=client.LatestView;
            foreach(string invalid in new[]{
                "{\"K\":8,\"Q\":8,\"A\":4,\"J\":2}","{\"K\":5,\"Q\":5,\"A\":8,\"J\":2}",
                "{\"K\":6,\"Q\":6,\"A\":6,\"J\":3}","{\"K\":6,\"Q\":6,\"A\":6}",
                "{\"K\":\"6\",\"Q\":6,\"A\":6,\"J\":2}","{\"K\":6.5,\"Q\":6,\"A\":6,\"J\":2}",
                "{\"K\":6,\"Q\":6,\"A\":6,\"J\":2,\"remaining\":5}","null"})
            {
                Assert.That(client.Receive(current.Replace(composition,"\"composition\":"+invalid)),Is.False,invalid);
                Assert.That(client.LatestView,Is.SameAs(retained)); Assert.That(client.DeckRule,Is.EqualTo("standard"));
            }
            Assert.That(client.Receive(current.Replace("\"deckRule\":\"standard\"","\"deckRule\":\"shifty\"")),Is.False,"Preset and announced mix must agree.");
            Assert.That(client.Receive(current.Replace("\"deckRule\":\"standard\"","\"deckRule\":\"surprise\"")),Is.False);
            Assert.That(client.LatestView,Is.SameAs(retained));
            Assert.That(current,Does.Not.Contain("private").And.Not.Contain("remaining"));
        }

        [TestCase(1,true)] [TestCase(2,false)] [TestCase(3,false)] [TestCase(4,false)]
        public void ShiftyPhoneSnapshotsStayPrivateThroughCompleteSeededMatches(int humans,bool fill)
        {
            for(int seed=1;seed<=4;seed++)
            {
                var wire=new Wire();var room=new HostSession(wire,new Random(83+seed),"ABCD"){
                    FillEmptySeats=fill,PhoneControlsEnabled=true,DeckRule="shifty",PushIntervalMs=0};
                var clients=new Dictionary<int,ClientSession>();
                for(int c=1;c<=humans;c++){Join(room,c);clients[c]=new ClientSession(_=>{});Assert.That(clients[c].Receive(wire.Welcome[c]),Is.True);}
                Assert.That(room.Start(0),Is.True);var random=new Random(seed*91);long now=0;int steps=0;
                while(!room.Game.Over && steps++<6000)
                {
                    var game=room.Game;
                    if(game.Phase==Phase.Turn && game.Players[game.Turn].Human)
                    {
                        var hand=game.Players[game.Turn].Hand;
                        bool mayCall=game.Deck.Last!=null && game.Deck.Last.Pid!=game.Turn;
                        var act=mayCall && (hand.Count==0 || random.NextDouble()<.5)?GameAction.Liar():GameAction.Play(0);
                        room.OnMessage(game.Turn+1,"{\"op\":\"act\",\"a\":"+Protocol.ActionJson(act)+"}",++now);
                    }
                    else {Assert.That(game.Wait,Is.Not.Null);now=Math.Max(now+1,game.Wait.At);}
                    room.Tick(now);
                    for(int c=1;c<=humans;c++)
                    {
                        var client=clients[c];Assert.That(client.Receive(wire.State[c]),Is.True,client.LastError);
                        Assert.That(client.DeckRule,Is.EqualTo("shifty"));
                        CollectionAssert.AreEqual(game.Players[c-1].Hand,client.LatestView.Hand);
                        Assert.That(wire.State[c],Does.Not.Contain("secret-").And.Not.Contain("\"bullet\"").And.Not.Contain("\"remaining\""));
                        if(game.Deck!=null)Assert.That(client.LatestView.Deck.Composition.Kings,Is.EqualTo(game.Deck.Composition.Kings));
                    }
                }
                Assert.That(room.Game.Over,Is.True);Assert.That(room.Game.BotFallbacks,Is.Zero);
                Assert.That(room.Matches,Is.EqualTo(1));Assert.That(room.Scores.Sum(s=>s.Wins),Is.EqualTo(1));
            }
        }
    }
}
