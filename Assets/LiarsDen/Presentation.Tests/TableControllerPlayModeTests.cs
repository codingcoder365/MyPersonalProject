using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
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

namespace LiarsDen.Presentation.Tests
{
    /// <summary>Exercises the shipped scene and its real UI/controller/socket wiring in PlayMode.</summary>
    public sealed class TableControllerPlayModeTests
    {
        const string SoloScene = "Assets/LiarsDen/Scenes/Solo.unity";
        readonly List<ClientWebSocket> phones = new List<ClientWebSocket>();
        TableController controller;
        Transform ui;
        CardStyle originalCardStyle;
        int originalJukeboxSetting;
        PunishmentStyle originalPunishment;

        [UnitySetUp]
        public IEnumerator LoadGame()
        {
            originalCardStyle = CardArtwork.CurrentStyle;
            originalPunishment = PunishmentSettings.Style;
            PunishmentSettings.SetStyle(PunishmentStyle.Revolver);
            originalJukeboxSetting = PlayerPrefs.GetInt("racket.jukebox", 1);
            PlayerPrefs.SetInt("racket.jukebox", 1);
            CardArtwork.SetStyle(CardStyle.Classic);
            yield return SceneManager.LoadSceneAsync(SoloScene, LoadSceneMode.Single);
            yield return null; // TableController.Start builds the scene UI.
            controller = UnityEngine.Object.FindAnyObjectByType<TableController>();
            Assert.That(controller, Is.Not.Null, "Solo scene must retain its TableController script reference.");
            controller.AutoPlay = false;
            controller.CaptureMoments = false;
            ui = GameObject.Find("UI").transform;
            Assert.That(ui.Find("Menu").gameObject.activeInHierarchy, Is.True);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            CardArtwork.SetStyle(originalCardStyle);
            PunishmentSettings.SetStyle(originalPunishment);
            PlayerPrefs.SetInt("racket.jukebox", originalJukeboxSetting);
            foreach (var phone in phones) { phone.Abort(); phone.Dispose(); }
            phones.Clear();
            if (controller) UnityEngine.Object.Destroy(controller.gameObject);
            yield return null; // OnDestroy must dispose the listener even when a test failed.
            var gameScene = SceneManager.GetSceneByPath(SoloScene);
            if (gameScene.IsValid() && gameScene.isLoaded)
            {
                var empty = SceneManager.CreateScene("LiarDenTestCleanup-" + Guid.NewGuid().ToString("N"));
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(gameScene);
            }
            controller = null;
            ui = null;
        }

        [UnityTest]
        public IEnumerator MoonshineProp_RevealsPoisonOnlyAfterResult_AndRevolverStillWorks()
        {
            PunishmentSettings.SetStyle(PunishmentStyle.Moonshine);
            controller.StartGame(GameMode.Deck);
            yield return null;
            controller.enabled = false;
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var moonshine = (MoonshineView)typeof(TableController).GetField("moonshine", flags).GetValue(controller);
            var gun = (RevolverView)typeof(TableController).GetField("gun", flags).GetValue(controller);
            var cast = (CharacterView[])typeof(TableController).GetField("chars", flags).GetValue(controller);
            Assert.That(moonshine.gameObject.activeSelf, Is.True);
            Assert.That(gun.gameObject.activeSelf, Is.False);
            var view = GameEngine.View(controller.Game, -1);
            view.Scene = new LiarsDen.Core.Scene { Id = 900, Kind = SceneKind.Pull, Stage = PullStage.Spin, Pid = 0,
                Dead = true, Jam = true, Line = "must stay hidden" };
            int version = controller.Game.Version;
            moonshine.Apply(view, cast);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(moonshine.IsDrinking, Is.True);
            Assert.That(moonshine.PoisonVisible, Is.False);
            view.Scene.Stage = PullStage.Result;
            moonshine.Apply(view, cast);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(moonshine.PoisonVisible, Is.True);
            Assert.That(controller.Game.Version, Is.EqualTo(version), "The cosmetic punishment cannot advance Core.");
            moonshine.GoHome();
            Assert.That(moonshine.PoisonVisible, Is.False);
            PunishmentSettings.SetStyle(PunishmentStyle.Revolver);
            controller.StartGame(GameMode.Deck);
            Assert.That(moonshine.gameObject.activeSelf, Is.False);
            Assert.That(gun.gameObject.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator CharacterViewerLoadsAllDirections_CardArtRenders_AndBellIsReachable()
        {
            var bar = GameObject.Find("Salvaged BackBarCabinet").GetComponent<Renderer>();
            Assert.That(bar.bounds.size.y, Is.InRange(2f, 2.6f), "The Blender prop must import upright at metre scale.");
            var ambience = UnityEngine.Object.FindAnyObjectByType<CasinoAtmosphere>();
            var windowLight = GameObject.Find("Cool light through barn window").GetComponent<Light>();
            float baseLight = windowLight.intensity;
            ambience.PreviewDistantStorm();
            yield return WaitUntil(() => windowLight.intensity > baseLight + .1f, "distant lightning should softly illuminate the window");
            yield return WaitUntil(() => Mathf.Abs(windowLight.intensity - baseLight) < .02f, "the window light should settle after one pulse");
            var sounds = UnityEngine.Object.FindAnyObjectByType<Sfx>();
            sounds.Muted = true;
            sounds.DistantThunder();
            Assert.That(sounds.GetComponents<AudioSource>().All(source => source.mute), Is.True, "Mute also covers the storm channel.");
            sounds.Muted = false;
            foreach (string expression in new[] { "angle", "blink", "worried", "smug", "shocked" })
                for (int i = 0; i < 8; i++)
                    Assert.That(Resources.Load<Texture2D>("Characters/LuckyLou/" + expression + i), Is.Not.Null);

            var titleCard=ui.Find("Menu").GetComponentInChildren<CardWidget>();
            yield return WaitUntil(()=>!titleCard.transform.Find("Body/Back").GetComponent<Image>().enabled,"title card reveal");
            Canvas.ForceUpdateCanvases();
            var classicFace = titleCard.transform.Find("Body/Classic Face").GetComponent<Image>();
            Assert.That(classicFace.enabled, Is.True, "The default pack displays complete traditional playing-card artwork.");
            Assert.That(classicFace.sprite.name, Does.EndWith("/KS"));
            Assert.That(classicFace.canvasRenderer.GetMesh().vertexCount, Is.GreaterThanOrEqualTo(4));
            for (int suit = 0; suit < 4; suit++) for (int rank = 2; rank <= 14; rank++)
                Assert.That(CardArtwork.Face(new Card(rank,suit)), Is.Not.Null, "Every Poker card must have its classic artwork.");
            Assert.That(CardArtwork.Face(Card.Joker), Is.Not.Null);
            Assert.That(CardArtwork.Back.bounds.size.x, Is.EqualTo(1.28f).Within(.01f), "Classic and House backs keep the same physical dimensions.");
            ComponentAt<Button>("Menu/CardPack").onClick.Invoke();
            yield return null;
            var cardPortrait = titleCard.transform.Find("Body/Cast Portrait").GetComponent<Image>();
            Assert.That(CardArtwork.CurrentStyle, Is.EqualTo(CardStyle.House));
            Assert.That(cardPortrait.enabled, Is.True);
            Assert.That(cardPortrait.sprite.name, Does.Contain("LuckyLou"));
            Assert.That(classicFace.enabled, Is.False);
            ComponentAt<Button>("Menu/CardPack").onClick.Invoke();
            yield return null;
            foreach (var style in new[] { CardStyle.Moonshine, CardStyle.Gilded })
            {
                Assert.That(CardArtwork.CurrentStyle, Is.EqualTo(style));
                Assert.That(classicFace.enabled, Is.True);
                Assert.That(cardPortrait.enabled, Is.False);
                Assert.That(classicFace.sprite.name, Does.Contain(style.ToString()));
                Assert.That(CardArtwork.Back.texture.width, Is.EqualTo(512));
                Assert.That(CardArtwork.Back.texture.height, Is.EqualTo(712), "Importer must never squash physical cards to a square.");
                foreach (var card in new[] { Card.King, Card.Queen, Card.Ace, Card.Joker, new Card(10, 2) })
                    Assert.That(CardArtwork.Face(card), Is.Not.Null);
                ComponentAt<Button>("Menu/CardPack").onClick.Invoke();
                yield return null;
            }
            Assert.That(CardArtwork.CurrentStyle, Is.EqualTo(CardStyle.Classic));
            Assert.That(classicFace.enabled, Is.True);
            Assert.That(cardPortrait.enabled, Is.False);
            Assert.That(CardArtwork.Back.texture.height, Is.EqualTo(712));

            ComponentAt<Button>("Menu/CharacterPreview").onClick.Invoke();
            yield return null;
            var pick = ComponentAt<Image>("Character Preview/Stage/Slot Rook/Figure");
            Assert.That(pick.sprite.name, Does.StartWith("Characters/Rook/").And.EndWith("0"), "the current seat opens front-facing in the spotlight");
            ComponentAt<Button>("Character Preview/Back").onClick.Invoke();
            Assert.That(ui.Find("Menu").gameObject.activeInHierarchy, Is.True);

            controller.StartGame(GameMode.Deck);
            yield return null;
            var bell = GameObject.Find("Service bell - click for bad advice").GetComponent<SphereCollider>();
            Physics.SyncTransforms();
            var target = bell.transform.TransformPoint(bell.center);
            var ray = Camera.main.ScreenPointToRay(Camera.main.WorldToScreenPoint(target));
            Assert.That(UnityEngine.Object.FindAnyObjectByType<CasinoAtmosphere>().TryRingBell(ray), Is.True,
                "Table geometry must not block interaction with the bell.");
            yield return null;
            Assert.That(ComponentAt<Text>("Room interaction hint").text, Does.Contain("The House:"));
            Assert.That(ComponentAt<Text>("Room interaction hint").raycastTarget, Is.False,
                "Room flavor never blocks a card or uses the rejected-action toast.");
        }

        [UnityTest]
        public IEnumerator MusicLightingAndRoomToysFollowPublicStakes_WithoutChangingTheGame()
        {
            controller.StartGame(GameMode.Deck);
            yield return null;
            controller.enabled = false; // Keep rules still while exercising presentation and cosmetic toys.
            var room = UnityEngine.Object.FindAnyObjectByType<CasinoAtmosphere>();
            var music = UnityEngine.Object.FindAnyObjectByType<AdaptiveMusic>();
            var sound = UnityEngine.Object.FindAnyObjectByType<Sfx>();
            Assert.That(music, Is.Not.Null);
            var view = GameEngine.View(controller.Game, -1);
            int version = controller.Game.Version;
            room.Apply(view); music.Apply(view);
            var roomLight = GameObject.Find("Room Light").GetComponent<Light>();
            yield return WaitUntil(() => music.IsReady && music.UsesGeneratedScore &&
                !music.IsTransitioning && music.CurrentTheme == "Racket_AfterHours", "the gameplay full mix should replace the menu track");
            yield return new WaitForSeconds(.6f);
            float normalLight = roomLight.intensity;
            var decks = music.GetComponents<AudioSource>().Where(s => s.loop &&
                (!s.clip || s.clip.name.StartsWith("Racket_"))).ToArray();
            Assert.That(decks.Length, Is.EqualTo(2), "complete songs crossfade between two decks rather than stack as synchronized stems");
            Assert.That(decks.Count(s => s.isPlaying), Is.EqualTo(1), "a settled mix plays one complete song");
            Assert.That(decks.Single(s => s.isPlaying).clip,
                Is.SameAs(Resources.Load<AudioClip>("Audio/Music/Suno/Racket_AfterHours")));
            float normalMusic = decks.Sum(s => s.volume);
            Assert.That(normalMusic, Is.GreaterThan(.01f));
            view.Scene = new LiarsDen.Core.Scene { Id = 11, Kind = SceneKind.Pull, Pid = 0, Stage = PullStage.Spin };
            room.Apply(view); music.Apply(view);
            Assert.That(music.Suspense, Is.True);
            yield return WaitUntil(() => room.Tension > .7f && music.Tension > .7f, "room and score should rise together from the public pull");
            Assert.That(roomLight.intensity, Is.LessThan(normalLight * .90f), "the room falls back while the table stays readable");
            Assert.That(GameObject.Find("Warm salvage lamp").GetComponent<Light>().intensity, Is.GreaterThan(8.5f));
            // Both decks share the same settled half-volume envelope, including during overlap.
            float spinTarget = Mathf.Lerp(.38f, .32f, music.Tension) * .50f;
            yield return WaitUntil(() => Mathf.Abs(decks.Sum(s => s.volume) - spinTarget) < .006f,
                "both music decks settle to the shared 50% suspense bed");
            Assert.That(decks.Sum(s => s.volume), Is.LessThan(normalMusic), "Suspense still leaves room for the public cue.");
            yield return WaitUntil(() => music.CurrentTheme == "Racket_HeldBreath", "the public pull selects a restrained tense arrangement");
            sound.Muted = true;
            Assert.That(sound.GetComponents<AudioSource>().All(s => s.mute), Is.True, "one sound control must cover music, effects and weather");
            sound.Muted = false;
            Assert.That(sound.GetComponents<AudioSource>().All(s => !s.mute), Is.True);
            room.Apply(null); music.Apply(null);
            Assert.That(music.Suspense, Is.False);
            yield return WaitUntil(() => room.Tension < .1f && music.Tension < .1f, "menu reset releases the dramatic hold");
            yield return WaitUntil(() => !music.IsTransitioning && music.CurrentTheme == "Racket_CheapSuits",
                "returning to the menu restores its own whole mix");
            Physics.SyncTransforms();
            var jukebox = GameObject.Find("Salvaged Jukebox").GetComponent<BoxCollider>();
            var ray = Camera.main.ScreenPointToRay(Camera.main.WorldToScreenPoint(jukebox.transform.TransformPoint(jukebox.center)));
            bool wasEnabled = music.JukeboxEnabled;
            Assert.That(room.TryToggleJukebox(ray), Is.True);
            Assert.That(music.JukeboxEnabled, Is.EqualTo(!wasEnabled));
            Assert.That(sound.Muted, Is.False, "the jukebox only controls music");
            Assert.That(room.TryToggleJukebox(ray), Is.True);
            Assert.That(music.JukeboxEnabled, Is.EqualTo(wasEnabled));
            var tray = GameObject.Find("Lucky dice - click to tempt fate").GetComponent<BoxCollider>();
            ray = Camera.main.ScreenPointToRay(Camera.main.WorldToScreenPoint(tray.transform.TransformPoint(tray.center)));
            Assert.That(room.TryRollDice(ray), Is.True);
            var die = tray.transform.Find("Lucky die 0");
            float homeY = die.localPosition.y;
            yield return new WaitForSeconds(.25f);
            Assert.That(die.localPosition.y, Is.GreaterThan(homeY + .04f));
            yield return new WaitForSeconds(.8f);
            Assert.That(die.localPosition.y, Is.EqualTo(homeY).Within(.002f));
            Assert.That(controller.Game.Version, Is.EqualTo(version), "room toys and mood must never advance rules or RNG");
            var sources = sound.GetComponents<AudioSource>();
            UnityEngine.Object.Destroy(controller.gameObject);
            yield return null;
            Assert.That(sources.All(s => !s), Is.True, "all music/effect channels die with the table controller");
        }

        [UnityTest]
        public IEnumerator LineupCastScreen_EightPlayersStareAtThePick_HouseTabIsReadOnly_AndSoloAvatarSticks()
        {
            ComponentAt<Button>("Menu/CharacterPreview").onClick.Invoke();
            var preview=ui.GetComponent<CharacterPreview>();
            yield return null;
            string[] players={"Rook","Fox","Frog","Owl","Octopus","Rooster","Ruby","Dorian"};
            Assert.That(preview.Lineup.Select(g=>g.Id).ToArray(),Is.EqualTo(players));
            Assert.That(preview.Lineup.Select(g=>g.Emoji).ToArray(),Is.EqualTo(Content.Avatars),"Core, phones and the lineup share one cast");
            foreach(var guest in DirectionalCharacterArt.Guests)
                foreach(string expression in new[]{"angle","blink","worried","smug","shocked"})
                    Assert.That(Resources.Load<Texture2D>("Characters/"+guest.Id+"/"+expression+"0"),Is.Not.Null,"retired renders stay too: "+guest.Id+" / "+expression);
            foreach(var guest in preview.Lineup)
            {
                Assert.That(ComponentAt<Image>("Character Preview/Stage/Slot "+guest.Id+"/Figure").sprite.name,Does.StartWith("Characters/"+guest.Id+"/"));
                Assert.That(guest.KnownFor,Is.Not.Empty); Assert.That(guest.Tell,Is.Not.Empty); Assert.That(guest.Quotes,Is.Not.Empty);
            }
            Assert.That(preview.SelectedId,Is.EqualTo("Rook"));

            ComponentAt<Button>("Character Preview/Stage/Slot Frog/Figure").onClick.Invoke();
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(preview.SelectedId,Is.EqualTo("Frog"));
            Assert.That(ComponentAt<Image>("Character Preview/Stage/Slot Frog/Figure").sprite.name,Does.EndWith("0"),"the pick faces the room");
            Assert.That(ComponentAt<Image>("Character Preview/Stage/Slot Rook/Figure").sprite.name,Does.EndWith("7"),"left of the pick turns right to stare");
            Assert.That(ComponentAt<Image>("Character Preview/Stage/Slot Rooster/Figure").sprite.name,Does.EndWith("1"),"right of the pick turns left to stare");
            Assert.That(ComponentAt<Text>("Character Preview/Quote Bubble/Text").text,Does.Contain(DirectionalCharacterArt.ById("Frog").Quotes[0]));

            ComponentAt<Button>("Character Preview/HouseTab").onClick.Invoke();
            yield return null;
            Assert.That(preview.Lineup.Select(g=>g.Id).ToArray(),Is.EqualTo(new[]{"LuckyLou","MadameVex","BigTony","Devil"}));
            Assert.That(ComponentAt<Button>("Character Preview/Choose").interactable,Is.False,"bots and the Devil are not seats");
            Assert.That(ComponentAt<Text>("Character Preview/Rap Sheet/KnownLabel").text,Is.EqualTo("PLAYS LIKE"));
            ComponentAt<Button>("Character Preview/PlayersTab").onClick.Invoke();
            yield return null;

            preview.Select(1); // Velvet the fox.
            ComponentAt<Button>("Character Preview/Choose").onClick.Invoke();
            Assert.That(ui.Find("Menu").gameObject.activeInHierarchy,Is.True);
            controller.StartGame(GameMode.Deck);
            yield return null;
            Assert.That(controller.Game.Players[0].Emoji,Is.EqualTo("🦊"));
            Assert.That(GameObject.Find("Seat0").GetComponentInChildren<CharacterView>().CharacterId,Is.EqualTo("Fox"));
        }

        [UnityTest]
        public IEnumerator OuterSeatsStayFrontFacingThroughIdleShakeAndFocus_OrbitIsDeliberate()
        {
            controller.StartGame(GameMode.Deck);
            yield return null;
            controller.enabled = false; // Hold game events while exercising the real camera/actor components.
            var director = Camera.main.GetComponent<CameraDirector>();
            director.Interactive = true;
            var actors = UnityEngine.Object.FindObjectsByType<CharacterView>();
            Func<int,bool> allDirection = n => actors.All(actor => actor.transform.Find("Sprite").GetComponent<SpriteRenderer>().sprite.name.EndsWith(n.ToString()));
            director.SetOrbitDegrees(0); director.Release();
            yield return WaitUntil(() => allDirection(0), "all four actors should face forward at the normal table camera");
            director.Shake(1);
            for (int i = 0; i < 12; i++) { yield return null; Assert.That(allDirection(0), Is.True, "Idle drift and shake must not rotate outer-seat portraits."); }
            director.SetOrbitDegrees(-32);
            yield return WaitUntil(() => allDirection(1), "deliberate orbit should select consistent quarter views");
            director.Focus(actors.First(actor=>actor.CharacterId=="Rook").Head);
            yield return WaitUntil(() => allDirection(0), "the raccoon's close-up should return all portraits to their fronts");
            director.SetOrbitDegrees(0); director.Release();
            yield return WaitUntil(() => Mathf.Abs(director.CharacterAzimuth) < .1f, "camera should center after focus");
            director.SetOrbitDegrees(32);
            yield return WaitUntil(() => allDirection(7), "the opposite orbit should use the other quarter view");
            director.Focus(actors.First(actor=>actor.CharacterId=="BigTony").Head);
            yield return WaitUntil(() => allDirection(0), "the pig's close-up should keep the cast front facing");
            director.SetOrbitDegrees(0); director.Release();
            for (int i = 0; i < 12; i++) { yield return null; Assert.That(allDirection(0), Is.True); }
        }

        [UnityTest]
        public IEnumerator CastReactsToPublicPlayRevealAndSurvival()
        {
            var actors=new CharacterView[4];
            var view=new GameView{Mode=GameMode.Deck,Phase=Phase.Turn,Turn=0,Players=new PlayerView[4],Bubbles=new Bubble[4]};
            string[] emojis={"🦝","🐀","🐍","🐷"};
            for(int i=0;i<4;i++)
            {
                actors[i]=GameObject.Find("Seat"+i).GetComponentInChildren<CharacterView>(true);
                actors[i].Setup(emojis[i]);
                view.Players[i]=new PlayerView{Pid=i,Emoji=emojis[i],Alive=true,Cards=5};
            }
            var reactions=new CastReactions(actors);
            reactions.Apply(view);
            view.Players[1].Cards=4;view.Turn=2;
            view.Deck=new DeckView{Last=new LastPlayView{Pid=1,N=1},Pile=1};
            view.Fx=new FxEvent{N=1,Kind=FxKind.Card};
            reactions.Apply(view);yield return null;
            Assert.That(actors[1].Reaction,Is.EqualTo(CharacterReaction.Play));
            Assert.That(actors[1].Expression,Is.EqualTo("smug")); // No truth information was available.
            view.Scene=new LiarsDen.Core.Scene{Id=1,Kind=SceneKind.DeckReveal,Accused=1,Caller=2,Lied=true,
                Cards=new List<Card>{Card.Queen},Truth=new List<bool>{false}};
            reactions.Apply(view);yield return null;
            Assert.That(actors[1].Reaction,Is.EqualTo(CharacterReaction.Idle),"The cast waits while the played card opens.");
            yield return WaitUntil(()=>actors[1].Reaction==CharacterReaction.Caught,"public verdict reaction follows the shared card-flip delay");
            Assert.That(actors[1].Expression,Is.EqualTo("shocked"));
            Assert.That(actors[2].Reaction,Is.EqualTo(CharacterReaction.Gloat));
            view.Scene=new LiarsDen.Core.Scene{Id=2,Kind=SceneKind.Pull,Pid=1,Stage=PullStage.Spin};
            reactions.Apply(view);yield return null;
            Assert.That(actors[1].Shaking,Is.True);
            Assert.That(actors[1].Expression,Is.EqualTo("worried"));
            view.Scene.Stage=PullStage.Result;view.Scene.Dead=false;
            reactions.Apply(view);yield return null;
            Assert.That(actors[1].Shaking,Is.False);
            Assert.That(actors[1].Reaction,Is.EqualTo(CharacterReaction.Relief));
        }

        [UnityTest]
        public IEnumerator HostMenuOpensLobby_EmptyTvCannotStart_BackStopsListener()
        {
            var host = ComponentAt<Button>("Menu/Host");
            Assert.That(host.interactable, Is.True, "Hosting must be reachable from the shipped menu.");
            host.onClick.Invoke();
            yield return null;

            Assert.That(controller.Session, Is.Not.Null);
            Assert.That(controller.PhonePort, Is.GreaterThan(0));
            Assert.That(controller.PhoneUrl, Does.StartWith("http://"));
            Assert.That(ui.Find("Lobby").gameObject.activeInHierarchy, Is.True);
            Assert.That(ui.Find("Menu").gameObject.activeInHierarchy, Is.False);
            Assert.That(controller.Session.HostPlays, Is.False);
            Assert.That(ComponentAt<Text>("Lobby/LobbyPanel/JoinPanel/RoomCode").text, Does.Contain(controller.Session.Code));
            Assert.That(ui.Find("Lobby/LobbyPanel/PhoneAddress"), Is.Null);
            Assert.That(ComponentAt<Button>("Lobby/LobbyPanel/Invite").interactable, Is.True);
            Assert.That(ComponentAt<Button>("Lobby/LobbyPanel/Start").interactable, Is.False);
            Assert.That(controller.StartHostedGame(), Is.False);
            Assert.That(controller.Game, Is.Null);

            int port = controller.PhonePort;
            Assert.That(PortIsListening(port), Is.True, "The lifecycle probe must see the running host first.");
            ComponentAt<Button>("Lobby/LobbyPanel/Back").onClick.Invoke();
            yield return null;
            Assert.That(controller.Session, Is.Null);
            Assert.That(controller.PhonePort, Is.Zero);
            Assert.That(ui.Find("Menu").gameObject.activeInHierarchy, Is.True);
            yield return AssertListenerClosed(port);
        }

        [UnityTest]
        public IEnumerator TvReceivesRemotePlay_RefreshesPublicHud_AgainKeepsPeers_LeaveStopsListener()
        {
            ComponentAt<Button>("Menu/Host").onClick.Invoke();
            Assert.That(controller.Session, Is.Not.Null);
            for (int i = 0; i < 4; i++) yield return JoinPhone(i);
            yield return WaitUntil(() => controller.Session.Peers.Count == 4, "four phones should reach the lobby");
            yield return null;
            Assert.That(ComponentAt<Button>("Lobby/LobbyPanel/Start").interactable, Is.False);
            yield return Send(phones[0], "{\"op\":\"room\",\"action\":\"configure\",\"showRules\":false}");
            yield return Send(phones[0], "{\"op\":\"room\",\"action\":\"start\"}");
            yield return WaitUntil(() => controller.Game != null && controller.Game.Phase == Phase.Turn, "initial deal should complete");

            Assert.That(controller.Session.HostSeat, Is.EqualTo(-1));
            Assert.That(ui.Find("Controls").gameObject.activeInHierarchy, Is.False, "TV must not expose any private hand controls.");
            for (int i = 0; i < 4; i++)
            {
                Assert.That(controller.Game.Players[i].Human, Is.True);
                Assert.That(ComponentAt<Text>("HUD/World Layer/Table Layer/Plate " + i + "/Name").text,
                    Is.EqualTo("Phone" + i), "The public HUD must not identify a private local seat.");
            }
            Assert.That(controller.Act(GameAction.Play(0)), Is.Not.Null, "A TV host has no player seat.");

            int actingSeat = controller.Game.Turn;
            int previousVersion = controller.Game.Version;
            Assert.That(controller.Game.Players[actingSeat].Hand.Count, Is.EqualTo(5));
            var heldCards = UnityEngine.Object.FindAnyObjectByType<TableCards>();
            yield return Send(phones[actingSeat], "{\"op\":\"choice\",\"count\":2}");
            yield return WaitUntil(() => heldCards.SelectedCount(actingSeat) == 2, "phone selection should raise two card backs in Unity");
            Assert.That(controller.Game.Version, Is.EqualTo(previousVersion), "Cosmetic selection must not change the rules state.");
            yield return Send(phones[actingSeat], "{\"op\":\"act\",\"a\":{\"type\":\"play\",\"idx\":[0]}}");
            yield return WaitUntil(() => controller.Game.Version > previousVersion, "socket action should reach the authoritative game");
            yield return null; // Allow the host HUD to repaint from the changed version.

            Assert.That(controller.Game.Players[actingSeat].Hand.Count, Is.EqualTo(4));
            Assert.That(heldCards.SelectedCount(actingSeat), Is.Zero, "Playing clears the cosmetic selection.");
            Assert.That(heldCards.GetComponentsInChildren<SpriteRenderer>().Count(sr => sr.name == "Seat " + actingSeat + " card"), Is.EqualTo(4),
                "The held fan shows the public count without a redundant HUD box.");
            Assert.That(ComponentAt<Text>("HUD/Message").text, Is.EqualTo(Ui.FixYou(Ui.Esc(controller.Game.Message))));
            Assert.That(ComponentAt<Text>("HUD/World Layer/Table Layer/Table Readout/Last Move/Body/Who").text, Is.EqualTo("Phone" + actingSeat + " claims"));
            Assert.That(ComponentAt<Text>("HUD/World Layer/Table Layer/Table Readout/Last Move/Body/Claim").text, Does.StartWith("1 × "),
                "The felt card shows the public count from the phone's play, never which card.");

            var session = controller.Session;
            string roomCode = session.Code;
            ui.GetComponent<Overlay>().OnAgain.Invoke();
            Assert.That(controller.Game, Is.Not.Null, "A stale TV callback cannot bypass the phone host.");
            GameEngine.Forfeit(controller.Game, new[] { 1, 2, 3 }, 0);
            session.MarkDirty();
            yield return WaitUntil(() => controller.Game.Over, "The finished game permits a phone rematch.");
            yield return Send(phones[0], "{\"op\":\"room\",\"action\":\"rematch\"}");
            yield return WaitUntil(() => controller.Game == null, "The phone host returns to the lobby.");
            Assert.That(controller.Session, Is.SameAs(session));
            Assert.That(controller.Game, Is.Null);
            Assert.That(session.Code, Is.EqualTo(roomCode));
            Assert.That(session.Peers.Count, Is.EqualTo(4));
            Assert.That(session.Peers.All(peer => peer.Connected), Is.True);
            Assert.That(ui.Find("Lobby").gameObject.activeInHierarchy, Is.True);
            Assert.That(ui.Find("Controls").gameObject.activeInHierarchy, Is.False);
            Assert.That(controller.StartHostedGame(), Is.True, "The same connected room should start another round.");
            yield return null;

            int port = controller.PhonePort;
            Assert.That(PortIsListening(port), Is.True, "The lifecycle probe must see the running host first.");
            ComponentAt<Button>("HUD/Leave").onClick.Invoke();
            yield return null;
            Assert.That(controller.Game, Is.Null);
            Assert.That(controller.Session, Is.Null);
            Assert.That(ui.Find("Menu").gameObject.activeInHierarchy, Is.True);
            yield return AssertListenerClosed(port);
        }

        [UnityTest]
        public IEnumerator PhonePokerRoomIsTableOnly_TwoPhonesPlay_AndLeavingRestoresSolo()
        {
            ComponentAt<Button>("Menu/Host").onClick.Invoke();
            Assert.That(ui.Find("Lobby/LobbyPanel/HostPlays"), Is.Null);
            Assert.That(ui.Find("Lobby/LobbyPanel/HostName"), Is.Null);
            Assert.That(controller.Session.HostPlays, Is.False);
            controller.Session.HostPlays = true; // A stale/programmatic preference cannot create a PC seat in a LAN room.
            Assert.That(controller.StartHostedGame(), Is.False, "The shared screen cannot occupy a seat to start by itself.");
            Assert.That(controller.Session.HostPlays, Is.False, "LAN start enforces table-only behavior beyond hiding the checkbox.");
            yield return JoinPhone(0); yield return JoinPhone(1);
            yield return WaitUntil(() => controller.Session.CanStart, "Connected phones make the table ready.");
            yield return Send(phones[0], "{\"op\":\"room\",\"action\":\"configure\",\"mode\":\"poker\",\"showRules\":false}");
            yield return Send(phones[0], "{\"op\":\"room\",\"action\":\"start\"}");
            yield return WaitUntil(() => controller.Game != null && controller.Game.Players[0].Hand.Count == 2, "phone poker hands should be dealt");

            Assert.That(controller.Game.Mode, Is.EqualTo(GameMode.Poker));
            Assert.That(controller.Session.HostSeat, Is.EqualTo(-1));
            Assert.That(controller.Game.Players.Count(player => player.Human), Is.EqualTo(2));
            Assert.That(controller.Game.Players[0].Name, Is.EqualTo("Phone0"));
            Assert.That(controller.Game.Players[1].Name, Is.EqualTo("Phone1"));
            Assert.That(ui.Find("Controls").gameObject.activeInHierarchy, Is.False);
            Assert.That(ui.Find("Controls/Hand").GetComponentsInChildren<CardWidget>(true).Count(card => card.gameObject.activeInHierarchy), Is.Zero);
            Assert.That(ComponentAt<Text>("HUD/World Layer/Table Layer/Plate 0/Name").text, Is.EqualTo("Phone0"));
            Assert.That(controller.Act(GameAction.Call()), Is.Not.Null);
            int port = controller.PhonePort;
            Assert.That(PortIsListening(port), Is.True);
            ComponentAt<Button>("HUD/Leave").onClick.Invoke();
            yield return null;
            Assert.That(controller.Session, Is.Null); Assert.That(controller.Game, Is.Null);
            yield return AssertListenerClosed(port);
            yield return SoloStarts(GameMode.Poker, 2);
        }

        [UnityTest]
        public IEnumerator DestroyingUiBeforeHostStillDisposesListener()
        {
            controller.HostGame(GameMode.Deck);
            int port = controller.PhonePort;
            Assert.That(PortIsListening(port), Is.True);
            controller.enabled = false;
            UnityEngine.Object.DestroyImmediate(ui.gameObject);
            UnityEngine.Object.Destroy(controller.gameObject);
            yield return null;
            Assert.That(controller == null, Is.True);
            yield return AssertListenerClosed(port);
        }

        [UnityTest]
        public IEnumerator UnloadingHostSceneDisposesListener()
        {
            controller.HostGame(GameMode.Deck);
            Assert.That(controller.Session, Is.Not.Null);
            int port = controller.PhonePort;
            Assert.That(PortIsListening(port), Is.True, "The lifecycle probe must see the running host first.");
            var scene = controller.gameObject.scene;
            var empty = SceneManager.CreateScene("LiarDenUnloadTest-" + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            yield return SceneManager.UnloadSceneAsync(scene);
            yield return null;
            Assert.That(controller == null, Is.True);
            yield return AssertListenerClosed(port);
        }

        [UnityTest]
        public IEnumerator SoloDeckStillStartsFromMenu() => SoloStarts(GameMode.Deck, 5);

        [UnityTest]
        public IEnumerator SoloPokerStillStartsFromMenu() => SoloStarts(GameMode.Poker, 2);

        IEnumerator SoloStarts(GameMode mode, int handSize)
        {
            ComponentAt<Button>(mode == GameMode.Deck ? "Menu/Deck" : "Menu/Poker").onClick.Invoke();
            ComponentAt<Button>("Menu/Play").onClick.Invoke();
            yield return WaitUntil(() => controller.Game != null && controller.Game.Players[0].Hand.Count == handSize, "solo hand should be dealt");
            Assert.That(controller.Game.Mode, Is.EqualTo(mode));
            Assert.That(controller.Session, Is.Null);
            Assert.That(controller.PhonePort, Is.Zero);
            Assert.That(controller.Game.Players.Count(player => player.Human), Is.EqualTo(1));
            Assert.That(ui.Find("Controls").gameObject.activeInHierarchy, Is.True);
            Assert.That(ui.Find("Controls/Hand").GetComponentsInChildren<CardWidget>().Length, Is.EqualTo(handSize));
            Assert.That(ui.Find("Menu").gameObject.activeInHierarchy, Is.False);
            ComponentAt<Button>("HUD/Leave").onClick.Invoke();
            yield return null;
            Assert.That(controller.Game, Is.Null);
            Assert.That(ui.Find("Menu").gameObject.activeInHierarchy, Is.True);
        }

        IEnumerator JoinPhone(int index)
        {
            var phone = new ClientWebSocket();
            phones.Add(phone);
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
                yield return Await(phone.ConnectAsync(new Uri("ws://127.0.0.1:" + controller.PhonePort + "/ws"), timeout.Token), "WebSocket connection");
            yield return Send(phone, "{\"op\":\"hello\",\"code\":\"" + controller.Session.Code + "\",\"name\":\"Phone" + index
                + "\",\"emoji\":\"fox\",\"id\":\"presentation-test-" + index + "\"}");
            yield return WaitUntil(() => controller.Session.Peers.Count == index + 1, "phone hello should be processed by TableController.Update");
        }

        static IEnumerator Send(ClientWebSocket phone, string message)
        {
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
                yield return Await(phone.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(message)), WebSocketMessageType.Text, true, timeout.Token), "WebSocket send");
        }

        static IEnumerator Await(Task task, string operation)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 6;
            while (!task.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(task.IsCompleted, Is.True, operation + " timed out.");
            Assert.That(task.IsCanceled, Is.False, operation + " was cancelled.");
            Assert.That(task.Exception, Is.Null, operation + " failed.");
        }

        static IEnumerator WaitUntil(Func<bool> condition, string expectation)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 5;
            while (!condition() && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(condition(), Is.True, expectation);
        }

        static IEnumerator AssertListenerClosed(int port)
        {
            // A refused ConnectAsync can spend seconds in OS retries, and an exclusive rebind
            // can be blocked by accepted sockets in TIME_WAIT. Check actual LISTEN state.
            double deadline = Time.realtimeSinceStartupAsDouble + 2;
            while (PortIsListening(port) && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(PortIsListening(port), Is.False,
                "Leaving/unloading must remove the listening socket on port " + port + ".");
        }

        static bool PortIsListening(int port)
        {
            var network = IPGlobalProperties.GetIPGlobalProperties();
            // Unity Mono's Win32IPGlobalProperties.GetActiveTcpListeners also includes
            // SYN_SENT, FIN_WAIT1/2 and CLOSE_WAIT. Its connection table includes LISTEN,
            // unlike .NET's API, so filter that raw table explicitly on Mono.
            // See Unity-Technologies/mono: System.Net.NetworkInformation/Win32IPGlobalProperties.cs.
            if (Type.GetType("Mono.Runtime") != null)
                return network.GetActiveTcpConnections().Any(connection =>
                    connection.LocalEndPoint.Port == port && connection.State == TcpState.Listen);
            return network.GetActiveTcpListeners().Any(endpoint => endpoint.Port == port);
        }

        T ComponentAt<T>(string path) where T : Component
        {
            var target = ui.Find(path);
            Assert.That(target, Is.Not.Null, "Expected UI path: " + path);
            var component = target.GetComponent<T>();
            Assert.That(component, Is.Not.Null, "Expected " + typeof(T).Name + " at " + path);
            return component;
        }
    }
}
