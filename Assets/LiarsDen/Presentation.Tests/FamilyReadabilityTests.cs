using System;
using System.Collections;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    public sealed class FamilyReadabilityTests
    {
        [TestCase(0,6)] [TestCase(3,3)] [TestCase(5,1)]
        public void DeckSeparatesShotsRemainingFromTheSingleBadShot(int survived,int remaining)
        {
            var p = new PlayerView { Alive=true, Shots=survived, Cards=2 };
            var shots = PublicRiskText.For(GameMode.Deck,p,true);
            Assert.That(shots.Summary, Is.EqualTo(remaining + (remaining == 1 ? " shot left" : " shots left")));
            Assert.That(shots.Risk, Is.EqualTo("1 spiked · 1 in " + remaining + " risk"));
            Assert.That(shots.Detail, Does.Contain(survived + " survived"));
            var gun = PublicRiskText.For(GameMode.Deck,p,false);
            Assert.That(gun.Summary, Does.Contain("chamber"));
            Assert.That(gun.Risk, Is.EqualTo("1 bullet · 1 in " + remaining + " risk"));
            Assert.That(gun.Summary + gun.Risk, Does.Not.Contain("shot"));
            // The seat tag's single chip carries the same public odds in the fewest words, for either style.
            Assert.That(shots.Chip, Is.EqualTo("1 in " + remaining));
            Assert.That(gun.Chip, Is.EqualTo(shots.Chip));
            Assert.That(shots.Danger, Is.EqualTo(1f / remaining).Within(1e-5));
            Assert.That(shots.Kind, Is.EqualTo(RiskChipKind.Risk));
        }

        [Test]
        public void ChipColorRisesThroughCalmAmberAndRed()
        {
            Color For(int survived) => SeatTag.ChipColor(PublicRiskText.For(GameMode.Deck,
                new PlayerView { Alive=true, Shots=survived }, true));
            Assert.That(For(1), Is.EqualTo(For(0)), "1 in 6 and 1 in 5 stay calm");
            Assert.That(For(2), Is.Not.EqualTo(For(0)), "1 in 4 warms up");
            Assert.That(For(3), Is.EqualTo(For(2)));
            Assert.That(For(4), Is.Not.EqualTo(For(3)), "1 in 2 turns red");
            Assert.That(For(5), Is.EqualTo(For(4)));
        }

        [Test]
        public void PokerRiskIncludesFullLoadEscapeAndDistinguishesOrdinaryFromSafeFold()
        {
            var p = new PlayerView { Alive=true, Bet=3, Folded=true };
            var risk = PublicRiskText.For(GameMode.Poker,p,false);
            Assert.That(risk.Summary, Is.EqualTo("3 of 8 loaded"));
            Assert.That(risk.Risk, Is.EqualTo("FOLDED · 37.5% risk"));
            Assert.That(risk.Chip, Is.EqualTo("FOLDED · 3 in 8"));
            Assert.That(risk.Danger, Is.EqualTo(.375f).Within(1e-5));
            p.Bet=8; p.AllIn=true; p.Folded=false;
            risk = PublicRiskText.For(GameMode.Poker,p,true);
            Assert.That(risk.Summary, Is.EqualTo("8 of 8 spiked"));
            Assert.That(risk.Risk, Is.EqualTo("95% risk · 5% escape"));
            Assert.That(risk.Chip, Is.EqualTo("ALL IN · 95%"), "A full load never claims certainty.");
            p.Coward=true; risk=PublicRiskText.For(GameMode.Poker,p,true);
            Assert.That(risk.Summary, Is.EqualTo("SAFE FOLD"));
            Assert.That(risk.Risk, Is.EqualTo("No punishment this hand"));
            Assert.That(risk.Chip, Is.EqualTo("SAFE")); Assert.That(risk.Kind, Is.EqualTo(RiskChipKind.Safe));
            p.Alive=false; Assert.That(PublicRiskText.For(GameMode.Poker,p,true).Summary, Is.EqualTo("GHOST"));
            Assert.That(PublicRiskText.For(GameMode.Poker,p,true).Chip, Is.EqualTo("OUT"));
            p.Participating=false; Assert.That(PublicRiskText.For(GameMode.Poker,p,true).Summary, Is.Empty);
            Assert.That(PublicRiskText.For(GameMode.Poker,p,true).Chip, Is.Empty);
        }

        [Test]
        public void EveryVisibleBeatIgnoresFutureOutcomeUntilPublicResult()
        {
            var scene = Pull();
            foreach (bool moonshine in new[]{false,true})
                foreach (DealerActionBeat beat in Enum.GetValues(typeof(DealerActionBeat)))
                {
                    scene.Dead=false; scene.Jam=false; scene.Line="";
                    string baseline=DealerActionText.DuringPull(scene,moonshine,beat);
                    scene.Dead=true; scene.Jam=true; scene.Line="future result";
                    Assert.That(DealerActionText.DuringPull(scene,moonshine,beat), Is.EqualTo(baseline));
                    Assert.That(baseline, Does.Not.Contain("survived").And.Not.Contain("knocked out"));
                }
            scene.Stage=PullStage.Result;
            Assert.That(DealerActionText.DuringPull(scene,true,DealerActionBeat.Preparing), Does.Contain("knocked out"));
        }

        [UnityTest]
        public IEnumerator NamesStayLargeAndLiteral_TagCarriesOneRiskChip_AndOnlyRisingRiskPops()
        {
            var owner=new GameObject("Family HUD test",typeof(RectTransform),typeof(Canvas));
            var old=PunishmentSettings.Style;
            try
            {
                PunishmentSettings.SetStyle(PunishmentStyle.Moonshine);
                var root=(RectTransform)owner.transform; var chars=new CharacterView[4];
                for(int i=0;i<4;i++) { var actor=new GameObject("HUD actor");actor.transform.SetParent(root,false);
                    chars[i]=actor.AddComponent<CharacterView>();chars[i].enabled=false; }
                var hud=owner.AddComponent<Hud>();hud.Build(root,chars,null,Vector3.zero);
                foreach(var anchor in owner.GetComponentsInChildren<WorldAnchor>()) anchor.enabled=false;
                var view=View();view.Players[1].Name="<b>Guest</b>";view.Players[1].Shots=2;
                hud.Render(view);
                var plate=root.Find("HUD/World Layer/Table Layer/Plate 1");
                var tag=plate.GetComponent<SeatTag>();
                var name=plate.Find("Name").GetComponent<Text>();
                Assert.That(name.text,Is.EqualTo("<b>Guest</b>"));Assert.That(name.supportRichText,Is.False);
                Assert.That(name.fontSize,Is.GreaterThanOrEqualTo(30),"Names stay TV-sized.");
                var chip=plate.Find("Risk/Text").GetComponent<Text>();
                Assert.That(chip.text,Is.EqualTo("1 in 4"));
                Assert.That(plate.GetComponentsInChildren<Text>().Count(t=>t.enabled&&t.text.Length>0),Is.EqualTo(2),
                    "Only the name and one risk chip are permanent text.");
                Assert.That(((RectTransform)plate).rect.height,Is.LessThanOrEqualTo(SeatTag.Height));
                Assert.That(plate.Find("Risk/Icon").GetComponent<Image>().enabled,Is.True,"Moonshine shows the glass icon.");
                Assert.That(tag.Pulse,Is.Zero,"The first render is not a rise.");

                Assert.That(root.Find("HUD/World Layer/Table Layer/Plate 0").GetComponent<SeatTag>().Active,Is.True);
                Assert.That(root.Find("HUD/World Layer/Table Layer/Plate 0/Turn pointer").gameObject.activeSelf,Is.True);
                Assert.That(plate.Find("Turn pointer").gameObject.activeSelf,Is.False,"Only the acting seat gets the pointer.");

                view.Players[1].Shots=3;hud.Render(view);
                Assert.That(chip.text,Is.EqualTo("1 in 3"));
                Assert.That(tag.Pulse,Is.GreaterThan(.9f),"A survived shot pops the chip.");
                yield return new WaitForSecondsRealtime(1f);
                Assert.That(tag.Pulse,Is.Zero);
                view.Players[1].Shots=0;hud.Render(view);
                Assert.That(chip.text,Is.EqualTo("1 in 6"));
                Assert.That(tag.Pulse,Is.Zero,"A fresh match lowers the odds quietly.");

                view.Mode=GameMode.Poker;view.Poker=new PokerView { Board=new System.Collections.Generic.List<Card>() };
                view.Players[1].Bet=3;hud.Render(view);
                Assert.That(chip.text,Is.EqualTo("3 in 8"));
                view.Players[1].Coward=true;hud.Render(view);Assert.That(chip.text,Is.EqualTo("SAFE"));
                Assert.That(plate.Find("Risk/Icon").GetComponent<Image>().enabled,Is.False);
                view.Players[1].Participating=false;hud.Render(view);Assert.That(plate.gameObject.activeSelf,Is.False);
            }
            finally { PunishmentSettings.SetStyle(old);Object.Destroy(owner); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator RevolverCaptionFollowsTheRealCylinderThenAim_AndStopsAtPublicResultOrHide()
        {
            var owner=new GameObject("Dealer caption test",typeof(RectTransform),typeof(Canvas));
            var old=PunishmentSettings.Style;
            try
            {
                PunishmentSettings.SetStyle(PunishmentStyle.Revolver);
                var overlay=owner.AddComponent<Overlay>();overlay.Build((RectTransform)owner.transform);
                var gunObject=new GameObject("Caption gun");gunObject.transform.SetParent(owner.transform,false);
                var gun=gunObject.AddComponent<RevolverView>();overlay.BindDealer(null,gun,null);
                var view=View();view.Scene=Pull();view.Scene.Dead=true;view.Scene.Jam=true;
                gun.Shaking=true;gun.Present(new Vector3(0,1.7f,1));overlay.Render(view);
                var label=owner.transform.Find("Overlay/Revolver Banner/Result").GetComponent<Text>();
                yield return null;
                Assert.That(label.text,Is.EqualTo("Spinning the cylinder…"));
                yield return Until(()=>gun.Aiming);yield return null;
                Assert.That(label.text,Is.EqualTo("Taking aim… hold your breath."));
                Assert.That(gun.HammerCocked,Is.True);
                view.Scene.Stage=PullStage.Result;view.Scene.Dead=false;view.Scene.Jam=false;
                overlay.Render(view);gun.FinishPull();yield return null;
                Assert.That(label.text,Is.EqualTo("Click · survived!"));
                overlay.Hide();yield return null;
                Assert.That(label.transform.parent.gameObject.activeSelf,Is.False);
            }
            finally { PunishmentSettings.SetStyle(old);Object.Destroy(owner); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator TrayCaptionFollowsShuffleServeLiftAndDrink_WithoutPredictingPoison()
        {
            var owner=new GameObject("Tray caption test",typeof(RectTransform),typeof(Canvas));
            var old=PunishmentSettings.Style;float oldScale=ShotTrays.TimeScale;
            try
            {
                ShotTrays.TimeScale=1;PunishmentSettings.SetStyle(PunishmentStyle.Moonshine);
                var cast=new CharacterView[4];
                for(int i=0;i<4;i++) { cast[i]=CharacterView.Create(owner.transform,new Vector3(i-1.5f,0,1));cast[i].Setup("🦝");cast[i].enabled=false; }
                var trays=ShotTrays.Create(cast,new Vector3(0,.8f,0));trays.transform.SetParent(owner.transform,true);
                var view=View();view.Scene=Pull();view.Scene.Dead=true;view.Scene.Jam=true;
                trays.ViewSource=()=>view;trays.Wanted=()=>true;trays.TableToken=()=>owner;
                var overlay=owner.AddComponent<Overlay>();overlay.Build((RectTransform)owner.transform);overlay.BindDealer(trays,null,null);
                overlay.Render(view);var label=owner.transform.Find("Overlay/Revolver Banner/Result").GetComponent<Text>();
                // Create() leaves the tray hidden until its first Update. The banner follows
                // the actual tray in LateUpdate, which can run after the test coroutine resumes.
                // Synchronize on the prop phase first; do not accept the Preparing fallback.
                yield return Until(()=>trays.Showing && trays.Shuffling);
                Assert.That(trays.Serving || trays.Drinking,Is.False);
                yield return null;
                Assert.That(trays.Shuffling,Is.True,"The first cue must be observed during the real shuffle.");
                Assert.That(label.text,Is.EqualTo("Shuffling the shots…"));
                yield return Until(()=>trays.Serving);yield return null;
                Assert.That(label.text,Is.EqualTo("Serving the tray…"));
                yield return Until(()=>trays.Drinking);yield return null;
                Assert.That(label.text,Is.EqualTo(trays.AtMouth?"Drinking… hold your breath.":"Lifting the drink…"));
                yield return Until(()=>trays.AtMouth);yield return null;
                Assert.That(label.text,Is.EqualTo("Drinking… hold your breath."));
                Assert.That(trays.ResultPoisonVisible,Is.False);
                view.Scene=null;view.Version++;overlay.Render(view);yield return null;
                Assert.That(label.transform.parent.gameObject.activeSelf,Is.False);
                overlay.Hide();Assert.That(owner.transform.Find("Overlay/House Action").gameObject.activeSelf,Is.False);
            }
            finally { ShotTrays.TimeScale=oldScale;PunishmentSettings.SetStyle(old);Object.Destroy(owner); }
            yield return null;
        }

        static Scene Pull()=>new Scene { Id=51,Kind=SceneKind.Pull,Stage=PullStage.Spin,Pid=0,Odds="1 in 6",Why="called it wrong" };
        static GameView View()=>new GameView { Mode=GameMode.Deck,Me=-1,Phase=Phase.Turn,Turn=0,Deck=new DeckView { Table=Card.King },
            Players=Enumerable.Range(0,4).Select(i=>new PlayerView { Pid=i,Name="Guest "+i,Alive=true,Cards=5 }).ToArray() };
        static IEnumerator Until(Func<bool> predicate)
        { double end=Time.realtimeSinceStartupAsDouble+12;while(!predicate()){Assert.That(Time.realtimeSinceStartupAsDouble,Is.LessThan(end));yield return null;} }
    }
}
