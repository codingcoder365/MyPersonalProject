using System;
using System.Collections;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    public sealed class LobbyQrPlayModeTests
    {
        const string ScenePath = "Assets/LiarsDen/Scenes/Solo.unity";
        TableController controller;

        [UnitySetUp]
        public IEnumerator LoadLobby()
        {
            yield return SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Single);
            yield return null;
            controller = UnityEngine.Object.FindAnyObjectByType<TableController>();
            Assert.That(controller, Is.Not.Null);
            controller.AutoPlay = false;
            controller.CaptureMoments = false;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (controller) UnityEngine.Object.Destroy(controller.gameObject);
            yield return null;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.IsValid() && scene.isLoaded)
            {
                var empty = SceneManager.CreateScene("QrTestCleanup-" + Guid.NewGuid().ToString("N"));
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        [UnityTest]
        public IEnumerator RealHostLobbyEncodesRoomLink_HidesInvalidAddresses_AndClearsCodeWhenStopped()
        {
            controller.HostGame(GameMode.Deck);
            yield return null;
            Assert.That(controller.Session, Is.Not.Null, "The real phone server must have started.");
            Assert.That(controller.PhonePort, Is.GreaterThan(0));
            var ui = GameObject.Find("UI").transform;
            var panel = ui.Find("Lobby/LobbyPanel");
            var invite = ui.Find("Room Invite").GetComponent<RoomInvitePanel>();
            Assert.That(invite.IsOpen, Is.False, "The initial lobby QR is built in, not a modal popup.");
            var lobbyQr = panel.GetComponentInChildren<QrCodeImage>();
            Assert.That(lobbyQr, Is.Not.Null, "The first phone must be able to scan immediately.");
            if (!new Uri(controller.PhoneUrl).IsLoopback) AssertGenerated(lobbyQr, controller.PhoneUrl + "/?code=" + controller.Session.Code);
            panel.Find("Invite").GetComponent<Button>().onClick.Invoke();
            Assert.That(invite.IsOpen, Is.True);
            var qr = invite.transform.Find("Panel/PhoneQr").GetComponent<QrCodeImage>();
            var image = qr.GetComponent<RawImage>();
            Assert.That(((RectTransform)qr.transform).sizeDelta, Is.EqualTo(new Vector2(280, 280)));
            if (new Uri(controller.PhoneUrl).IsLoopback) Assert.That(qr.Text, Is.Null);
            else AssertGenerated(qr, controller.PhoneUrl + "/?code=" + controller.Session.Code);

            string address = "http://192.0.2.44:" + controller.PhonePort;
            invite.SetRoom(controller.Session.Code, address + "/");
            AssertGenerated(qr, address + "/?code=" + controller.Session.Code);
            var firstTexture = image.texture;
            invite.SetRoom(controller.Session.Code, address);
            Assert.That(image.texture, Is.SameAs(firstTexture), "Unchanged metadata reuses the generated QR texture.");
            foreach (string invalid in new[] { "", "not a URL", "file:///tmp/phone", "http://LOCALHOST:3000", "http://127.0.0.2:3000",
                "http://[::1]:3000", "http://0.0.0.0:3000", "http://name:password@192.0.2.44:3000", "http://192.0.2.44:99999" })
            {
                invite.SetRoom(controller.Session.Code, invalid);
                Assert.That(image.enabled, Is.False, invalid);
                Assert.That(qr.Text, Is.Null, invalid);
                Assert.That(qr.Version, Is.Zero, invalid);
                Assert.That(invite.transform.Find("Panel/Hint").GetComponent<Text>().text, Does.Contain("network address"));
            }
            // Starting leaves the lobby and closes joining; the host can reopen it from a compact HUD control.
            controller.Session.OnMessage(999, "{\"op\":\"hello\",\"code\":\"" + controller.Session.Code + "\",\"name\":\"Phone\",\"id\":\"qr-test-phone\"}", 0);
            Assert.That(controller.StartHostedGame(), Is.True);
            yield return null;
            Assert.That(invite.IsOpen, Is.False);
            Assert.That(qr.Text, Is.Null);
            Assert.That(panel.gameObject.activeInHierarchy, Is.False);
            Assert.That(ui.Find("Controls").gameObject.activeInHierarchy, Is.False);
            Assert.That(ui.Find("HUD/Room").gameObject.activeInHierarchy, Is.False, "No long address is printed across the game.");
            var game = controller.Game; int version = game.Version;
            ui.Find("HUD/Invite").GetComponent<Button>().onClick.Invoke();
            Assert.That(invite.IsOpen, Is.True);
            Assert.That(game.Version, Is.EqualTo(version), "Opening joining never changes the match.");
            invite.transform.Find("Panel/Close").GetComponent<Button>().onClick.Invoke();
            Assert.That(invite.IsOpen, Is.False);
            ui.Find("HUD/Leave").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.That(controller.Session, Is.Null);
            Assert.That(controller.PhonePort, Is.Zero);
            Assert.That(qr.Text, Is.Null, "A stopped room must not retain an encoded join link.");
            Assert.That(image.enabled, Is.False);
        }

        static void AssertGenerated(QrCodeImage qr, string expected)
        {
            Assert.That(qr.Text, Is.EqualTo(expected));
            Assert.That(qr.Version, Is.InRange(1, 10));
            var image = qr.GetComponent<RawImage>();
            Assert.That(image.enabled, Is.True);
            var texture = image.texture as Texture2D;
            Assert.That(texture, Is.Not.Null);
            Assert.That(texture.width, Is.EqualTo(texture.height));
            Assert.That(texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(texture.GetPixels32().Any(pixel => pixel.r < 40 && pixel.a == 255), Is.True);
            Assert.That(texture.GetPixels32().Any(pixel => pixel.r > 240 && pixel.a == 255), Is.True);
            Canvas.ForceUpdateCanvases();
            Assert.That(image.canvasRenderer.GetMesh().vertexCount, Is.GreaterThanOrEqualTo(4));
        }
    }
}
