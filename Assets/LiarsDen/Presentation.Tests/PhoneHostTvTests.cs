using System.Collections;
using System.Linq;
using LiarsDen.Core;
using LiarsDen.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    public sealed class PhoneHostTvTests
    {
        GameObject canvas;
        [UnitySetUp] public IEnumerator Setup()
        {
            canvas=new GameObject("Phone host TV test",typeof(RectTransform),typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay; yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup() { if(canvas)Object.Destroy(canvas);yield return null; }

        [UnityTest]
        public IEnumerator LobbyQrStaysVisibleWhilePhoneOwnsReadOnlyControls_AndDesktopFallbackStillWorks()
        {
            var lobby=canvas.AddComponent<LobbyScreen>();lobby.Build((RectTransform)canvas.transform);lobby.SetVisible(true);
            var session=Room(); session.PhoneControlsEnabled=true;
            lobby.Render(session,"http://192.168.1.2:8910");
            var panel=canvas.transform.Find("Lobby/LobbyPanel");
            var qr=panel.GetComponentInChildren<QrCodeImage>();
            Assert.That(qr,Is.Not.Null); Assert.That(qr.Text,Is.EqualTo("http://192.168.1.2:8910/?code=ABCD"));
            Assert.That(qr.GetComponent<RawImage>().enabled,Is.True);
            Assert.That(qr.GetComponent<RawImage>().raycastTarget,Is.False,"Joining does not cover player tiles with a modal.");
            Assert.That(panel.Find("PhoneAddress"),Is.Null,"The joining detail stays in its own compact panel.");
            int requests=0;lobby.OnStart+=()=>requests++;lobby.OnModeChanged+=_=>requests++;
            lobby.OnPunishmentChanged+=_=>requests++;lobby.OnFillEmptySeatsChanged+=_=>requests++;
            Join(session,1,"<b>Host</b>");lobby.Render(session,"http://192.168.1.2:8910");
            Assert.That(session.CanStart,Is.True);
            foreach(string name in new[]{"Start","Deck","Poker","Punishment","FillEmptySeats"})
            {
                var button=panel.Find(name).GetComponent<Button>();
                Assert.That(button.interactable,Is.False,name);
                button.onClick.Invoke(); // Also protect keyboard bindings or stale callback invocations.
            }
            Assert.That(requests,Is.Zero);Assert.That(session.Game,Is.Null);
            var host=panel.Find("PhoneHost").GetComponent<Text>();
            Assert.That(host.text,Is.EqualTo(session.PhoneHostName + " is hosting from their phone"));
            Assert.That(host.supportRichText,Is.False);
            Assert.That(panel.Find("PhoneStartPrompt").GetComponent<Text>().text,Does.Contain("Host taps Start"));
            Assert.That(qr.gameObject.activeInHierarchy&&qr.GetComponent<RawImage>().enabled,Is.True,"Joining the first phone must not dismiss the QR.");
            lobby.Render(session,"http://127.0.0.1:8910");
            Assert.That(qr.Text,Is.Null);Assert.That(qr.GetComponent<RawImage>().enabled,Is.False,"Never advertise a loopback QR to phones.");
            session.PhoneControlsEnabled=false;lobby.Render(session,"http://192.168.1.2:8910");
            var start=panel.Find("Start").GetComponent<Button>();
            Assert.That(start.gameObject.activeInHierarchy&&start.interactable,Is.True);
            start.onClick.Invoke();Assert.That(requests,Is.EqualTo(1));Assert.That(session.Game,Is.Null);
            lobby.SetVisible(false);Assert.That(qr.gameObject.activeInHierarchy,Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator QuickRulesIsOneLiteralTvPageForBothModes_AndCannotAdvanceTheRoom()
        {
            var rules=PartyQuickRules.Create((RectTransform)canvas.transform);
            var room=Room();room.PhoneControlsEnabled=true;Join(room,1,"Host");
            Assert.That(room.SetBriefing(true),Is.True);Assert.That(rules.IsOpen,Is.False);
            foreach(var mode in new[]{GameMode.Deck,GameMode.Poker})
            foreach(string punishment in new[]{"moonshine","revolver"})
            {
                rules.Show(mode,punishment,"<b>Host</b>");
                Assert.That(rules.IsOpen,Is.True);
                var page=rules.transform.Find("Page");
                var body=page.GetComponentsInChildren<Text>().Select(t=>t.text).ToArray();
                Assert.That(body,Does.Contain("Host taps Continue on their phone"));
                Assert.That(page.Find("Host").GetComponent<Text>().supportRichText,Is.False);
                Assert.That(Enumerable.Range(1,4).All(i=>page.Find("Step "+i).gameObject.activeInHierarchy),Is.True);
                Assert.That(rules.GetComponentsInChildren<Button>(),Is.Empty,"No TV Continue, hidden action or nested tutorial navigation.");
                string copy=string.Join(" ",body);
                if(mode==GameMode.Deck) { Assert.That(copy,Does.Contain("1–3"));Assert.That(copy,Does.Contain("Jokers are wild")); }
                else { Assert.That(copy,Does.Contain("once for the whole game"));Assert.That(copy,Does.Contain("normal fold still faces your bet")); }
                Assert.That(room.Game,Is.Null);Assert.That(room.BriefingActive,Is.True);
                yield return null;
                Assert.That(rules.IsOpen,Is.True,"The introduction waits for the authenticated phone command, not a visual timer.");
                rules.Hide();Assert.That(rules.IsOpen,Is.False);
                Assert.That(room.BriefingActive,Is.True,"Hiding a view is not a room command.");
            }
        }
        static HostSession Room()=>new HostSession(new Wire(),new System.Random(3),"ABCD"){HostPlays=false};
        static void Join(HostSession room,int id,string name)=>room.OnMessage(id,new JsonWriter().BeginObject()
            .Prop("op","hello").Prop("code",room.Code).Prop("id","tv-"+id).Prop("name",name).Prop("emoji","🦝").EndObject().ToString(),0);
        sealed class Wire:IPeerTransport {public void Send(int connection,string text){}public void Close(int connection){} }
    }
}
