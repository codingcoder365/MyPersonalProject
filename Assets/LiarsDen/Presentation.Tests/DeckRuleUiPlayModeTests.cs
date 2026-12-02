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
    public sealed class DeckRuleUiPlayModeTests
    {
        [UnityTest]
        public IEnumerator QuickRulesExplainsTheFullDeckAndWildJokers_WhilePokerIsUnchanged()
        {
            var canvas = Canvas();
            try
            {
                var page = PartyQuickRules.Create((RectTransform)canvas.transform);
                page.Show(GameMode.Deck,"moonshine","Friend");
                string text = Copy(page);
                Assert.That(text,Does.Contain("20 cards: 6 Kings · 6 Queens · 6 Aces · 2 Jokers (wild)"));
                Assert.That(text,Does.Not.Contain("Jacks"));
                Assert.That(text,Does.Contain("Classic · play 1–3"));
                page.Show(GameMode.Deck,"moonshine","Friend","shifty",5);
                text = Copy(page);
                Assert.That(text,Does.Contain("Shifty Deck"));
                Assert.That(text,Does.Contain("publicly assigns 4, 6 and 8 copies"));
                Assert.That(text,Does.Contain("Jokers are wild"));
                Assert.That(text,Does.Contain("First Out · play 1–5"));
                Assert.That(text,Does.Contain("next player must call Liar or let you win this round"));
                Assert.That(text,Does.Contain("last survivor wins the match"));
                page.Show(GameMode.Poker,"moonshine","Friend","standard");
                text = Copy(page);
                page.Show(GameMode.Poker,"moonshine","Friend","shifty",5);
                Assert.That(Copy(page),Is.EqualTo(text),"Deck modifiers never change Poker instructions.");
            }
            finally { Object.Destroy(canvas); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator LobbyPresetRequiresItsCurrentHost_AndOnlineGuestsPokerAndSearchCannotChangeIt()
        {
            var canvas = Canvas();
            try
            {
                var room = new HostSession(new Wire(),new System.Random(8),"ABCD") { HostPlays = true };
                var lobby = canvas.AddComponent<LobbyScreen>(); lobby.Build((RectTransform)canvas.transform); lobby.SetVisible(true);
                string requested = null; int requests = 0;
                lobby.OnDeckRuleChanged = value => { requested=value; requests++; };
                lobby.Render(room,"http://192.168.1.2:8910");
                var button = canvas.transform.Find("Lobby/LobbyPanel/DeckRule").GetComponent<Button>();
                Assert.That(button.gameObject.activeInHierarchy && button.interactable,Is.True);
                button.onClick.Invoke(); Assert.That(requested,Is.EqualTo("shifty"));
                Assert.That(room.DeckRule,Is.EqualTo("standard"),"UI requests never mutate the authoritative room themselves.");
                room.DeckRule="shifty"; room.PhoneControlsEnabled=true;
                lobby.Render(room,"http://192.168.1.2:8910"); button.onClick.Invoke();
                Assert.That(requests,Is.EqualTo(1)); Assert.That(button.gameObject.activeInHierarchy,Is.False);
                Assert.That(canvas.transform.Find("Lobby/LobbyPanel/PhoneSettings").GetComponent<Text>().text,Does.Contain("Shifty Deck"));
                room.PhoneControlsEnabled=false; room.Mode=GameMode.Poker;
                lobby.Render(room,"http://192.168.1.2:8910"); button.onClick.Invoke();
                Assert.That(requests,Is.EqualTo(1)); Assert.That(button.gameObject.activeInHierarchy,Is.False);
                lobby.SetVisible(false);

                var online = canvas.AddComponent<OnlineLobbyScreen>(); online.Build((RectTransform)canvas.transform); online.SetVisible(true);
                online.OnDeckRuleChanged = value => { requested=value; requests++; };
                online.ShowWaiting("ABCD",new[]{"Friend"},true,"deck","moonshine",true,"standard");
                button=canvas.transform.Find("OnlineLobby/OnlineInvitation/DeckRule").GetComponent<Button>();
                button.onClick.Invoke(); Assert.That(requests,Is.EqualTo(2)); Assert.That(requested,Is.EqualTo("shifty"));
                online.ShowWaiting("ABCD",new[]{"Friend"},false,"deck","moonshine",false,"shifty");
                button.onClick.Invoke(); Assert.That(requests,Is.EqualTo(2)); Assert.That(button.interactable,Is.False);
                online.ShowWaiting("ABCD",new[]{"Friend"},true,"deck","moonshine",true,"standard");
                online.SetMatching(true,12,1); button.onClick.Invoke(); Assert.That(requests,Is.EqualTo(2));
                online.SetMatching(false,0,0);
                online.ShowWaiting("ABCD",new[]{"Friend"},true,"poker","moonshine",true,"shifty");
                button.onClick.Invoke(); Assert.That(requests,Is.EqualTo(2)); Assert.That(button.gameObject.activeInHierarchy,Is.False);
            }
            finally { Object.Destroy(canvas); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator FirstOutLobbyChoiceIsOwnerOnly_AndNeverMutatesTheRoomLocally()
        {
            var canvas = Canvas();
            try
            {
                var room = new HostSession(new Wire(),new System.Random(8),"ABCD") { HostPlays=true };
                var lobby = canvas.AddComponent<LobbyScreen>(); lobby.Build((RectTransform)canvas.transform); lobby.SetVisible(true);
                int requested=0,requests=0;
                lobby.OnMaxPlayCardsChanged=value=>{requested=value;requests++;};
                lobby.Render(room,"http://192.168.1.2:8910");
                var button=canvas.transform.Find("Lobby/LobbyPanel/MaxPlayCards").GetComponent<Button>();
                button.onClick.Invoke(); Assert.That(requested,Is.EqualTo(5)); Assert.That(room.MaxPlayCards,Is.EqualTo(3));
                room.MaxPlayCards=5; room.PhoneControlsEnabled=true;
                lobby.Render(room,"http://192.168.1.2:8910"); button.onClick.Invoke();
                Assert.That(requests,Is.EqualTo(1)); Assert.That(button.gameObject.activeInHierarchy,Is.False);
                Assert.That(canvas.transform.Find("Lobby/LobbyPanel/PhoneSettings").GetComponent<Text>().text,Does.Contain("First Out"));
                room.PhoneControlsEnabled=false; room.Mode=GameMode.Poker;
                lobby.Render(room,"http://192.168.1.2:8910"); button.onClick.Invoke(); Assert.That(requests,Is.EqualTo(1));
                lobby.SetVisible(false);
                var online=canvas.AddComponent<OnlineLobbyScreen>(); online.Build((RectTransform)canvas.transform); online.SetVisible(true);
                online.OnMaxPlayCardsChanged=value=>{requested=value;requests++;};
                online.ShowWaiting("ABCD",new[]{"Friend"},true,"deck","moonshine",true,"standard",3);
                button=canvas.transform.Find("OnlineLobby/OnlineInvitation/MaxPlayCards").GetComponent<Button>();
                button.onClick.Invoke(); Assert.That(requested,Is.EqualTo(5)); Assert.That(requests,Is.EqualTo(2));
                online.ShowWaiting("ABCD",new[]{"Friend"},false,"deck","moonshine",false,"standard",5);
                button.onClick.Invoke(); Assert.That(requests,Is.EqualTo(2)); Assert.That(button.interactable,Is.False);
                online.ShowWaiting("ABCD",new[]{"Friend"},true,"deck","moonshine",true,"standard",5);
                online.SetMatching(true,12,1);button.onClick.Invoke(); Assert.That(requests,Is.EqualTo(2));
                online.SetMatching(false,0,0);online.SetBusy(true);button.onClick.Invoke();Assert.That(requests,Is.EqualTo(2));
                online.SetBusy(false);button.onClick.Invoke();Assert.That(requested,Is.EqualTo(3));Assert.That(requests,Is.EqualTo(3));
                online.ShowWaiting("ABCD",new[]{"Friend"},true,"poker","moonshine",true,"standard",5);
                button.onClick.Invoke();Assert.That(requests,Is.EqualTo(3));Assert.That(button.gameObject.activeInHierarchy,Is.False);
            }
            finally { Object.Destroy(canvas); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator HudNamesTheOriginalFullDeck_NotThePrivateHandOrUndealtRemainder()
        {
            var canvas = Canvas();
            try
            {
                var root=(RectTransform)canvas.transform;
                var actors=new CharacterView[4];
                for(int i=0;i<4;i++)
                {
                    var actor=new GameObject("Count test actor"); actor.transform.SetParent(root,false);
                    actors[i]=actor.AddComponent<CharacterView>(); actors[i].enabled=false;
                }
                var hud=canvas.AddComponent<Hud>(); hud.Build(root,actors,null,Vector3.zero);
                foreach(var anchor in canvas.GetComponentsInChildren<WorldAnchor>()) anchor.enabled=false;
                var view=new GameView { Mode=GameMode.Deck,Me=-1,Phase=Phase.Turn,Turn=0,
                    Players=Enumerable.Range(0,4).Select(i=>new PlayerView { Pid=i,Name="Friend",Alive=i<2,Participating=i<2,Cards=5 }).ToArray(),
                    Deck=new DeckView { Table=Card.King,Composition=new DeckComposition(8,4,6,2) } };
                hud.Render(view);
                var label=root.Find("HUD/World Layer/Table Layer/Table Readout/Deck Composition").GetComponent<Text>();
                string text=label.text;
                Assert.That(text,Is.EqualTo("Deck has 8 Kings + 2 wild Jokers"),"The caption names only the table rank's honest supply.");
                Assert.That(Hud.DeckCaption(Card.Queen,new DeckComposition(8,4,6,2)),Is.EqualTo("Deck has 4 Queens + 2 wild Jokers"));
                Assert.That(Hud.DeckCaption(Card.Ace,new DeckComposition(6,6,1,1)),Is.EqualTo("Deck has 1 Ace + 1 wild Joker"));
                Assert.That(Hud.DeckCaption(Card.King,null),Is.EqualTo("Deck has 6 Kings + 2 wild Jokers"));
                view.Deck.Pile=7; view.Players[0].Cards=1; view.Hand=new System.Collections.Generic.List<Card>{Card.Joker};
                hud.Render(view); Assert.That(label.text,Is.EqualTo(text));
                view.Deck.MaxPlayCards=5; view.Deck.Last=new LastPlayView { Pid=0,N=1 };
                view.Phase=Phase.Busy; view.Message="‹Friend› emptied their hand and wins the round.";
                hud.Render(view);
                var notice=root.Find("HUD/Message").GetComponent<Text>();
                Assert.That(notice.enabled,Is.False,"An ordinary pending play must not open a winner notice.");
                view.Deck.RoundWinner=0;
                hud.Render(view); Assert.That(notice.enabled,Is.True); Assert.That(notice.text,Does.Contain("wins the round"));
                view.Scene=new LiarsDen.Core.Scene { Kind=SceneKind.DeckReveal };
                hud.Render(view); Assert.That(label.gameObject.activeInHierarchy,Is.False,"The reveal keeps its clear felt space.");
                Assert.That(notice.enabled,Is.False,"A truthful called finish must wait for the reveal verdict, not this notice.");
                view.Scene=new LiarsDen.Core.Scene { Kind=SceneKind.Pull }; hud.Render(view); Assert.That(notice.enabled,Is.False);
                view.Scene=null; view.Over=true; hud.Render(view); Assert.That(notice.enabled,Is.False); view.Over=false;
                view.Deck.RoundWinner=-1; hud.Render(view); Assert.That(notice.enabled,Is.False);
                view.Scene=null; view.Mode=GameMode.Poker; view.Poker=new PokerView { AllIn=-1,Board=new System.Collections.Generic.List<Card>() };
                hud.Render(view); Assert.That(label.gameObject.activeSelf,Is.False);
            }
            finally { Object.Destroy(canvas); }
            yield return null;
        }

        static GameObject Canvas() => new GameObject("Deck preset UI test",typeof(RectTransform),typeof(Canvas));
        static string Copy(Component page) => string.Join(" ",page.GetComponentsInChildren<Text>().Select(t=>t.text));
        sealed class Wire : IPeerTransport { public void Send(int connection,string text) {} public void Close(int connection) {} }
    }
}
