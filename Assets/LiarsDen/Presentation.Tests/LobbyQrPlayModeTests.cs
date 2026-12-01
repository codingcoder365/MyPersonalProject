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
            var lobby = ui.GetComponent<LobbyScreen>();
            var qr = panel.Find("PhoneQr").GetComponent<QrCodeImage>();
            var image = qr.GetComponent<RawImage>();
            Assert.That(panel.Find("PhoneAddress").GetComponent<Text>().text, Is.EqualTo(controller.PhoneUrl));
            Assert.That(((RectTransform)qr.transform).sizeDelta, Is.EqualTo(new Vector2(230, 230)));

            // A test runner may have no LAN adapter. Real hosting must then retain its explicit fallback.
            if (new Uri(controller.PhoneUrl).IsLoopback)
            {
                Assert.That(image.enabled, Is.False);
                Assert.That(qr.Text, Is.Null);
            }
            else AssertGenerated(qr, controller.PhoneUrl + "/?code=" + controller.Session.Code);

            // Deterministic documentation address exercises layout/texture wiring even on an offline runner.
            // No network request is made to this address; the actual local listener remains running.
            string address = "http://192.0.2.44:" + controller.PhonePort;
            lobby.Render(controller.Session, address + "/");
            AssertGenerated(qr, address + "/?code=" + controller.Session.Code);
            var firstTexture = image.texture;
            lobby.Render(controller.Session, address);
            Assert.That(image.texture, Is.SameAs(firstTexture), "A lobby keepalive must reuse its existing QR texture.");
            Assert.That(panel.Find("QrCaption").gameObject.activeSelf, Is.True);
            Assert.That(((RectTransform)panel.Find("PhoneAddress")).anchoredPosition.x, Is.EqualTo(-225));

            foreach (string invalid in new[] { "", "not a URL", "file:///tmp/phone", "http://LOCALHOST:3000", "http://127.0.0.2:3000",
                "http://[::1]:3000", "http://0.0.0.0:3000", "http://name:password@192.0.2.44:3000", "http://192.0.2.44:99999" })
            {
                lobby.Render(controller.Session, invalid);
                Assert.That(image.enabled, Is.False, invalid);
                Assert.That(qr.Text, Is.Null, invalid);
                Assert.That(qr.Version, Is.Zero, invalid);
                Assert.That(panel.Find("QrCaption").gameObject.activeSelf, Is.False);
                Assert.That(panel.Find("NetworkHint").GetComponent<Text>().text, Does.Contain("No LAN address"));
                Assert.That(((RectTransform)panel.Find("PhoneAddress")).anchoredPosition.x, Is.EqualTo(-355));
            }

            lobby.Render(controller.Session, address);
            AssertGenerated(qr, address + "/?code=" + controller.Session.Code);
            panel.Find("Back").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.That(controller.Session, Is.Null);
            Assert.That(controller.PhonePort, Is.Zero);
            Assert.That(qr.Text, Is.Null, "A stopped room must not retain an encoded join link.");
            Assert.That(image.enabled, Is.False);
            Assert.That(ui.Find("Lobby").gameObject.activeInHierarchy, Is.False);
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
