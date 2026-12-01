using System.Collections;
using System.Collections.Generic;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    public sealed class DealerHandMotionPlayModeTests
    {
        [UnityTest]
        public IEnumerator ServingHandRetainsItsOriginAcrossCenterAndCameraRotation_AndReleasesAtEndpoints()
        {
            var owner = new GameObject("Dealer hand motion owner");
            var camera = Camera.main;
            bool createdCamera = !camera;
            if (createdCamera) { camera = new GameObject("Dealer motion camera").AddComponent<Camera>(); camera.tag = "MainCamera"; }
            var cameraPosition = camera.transform.position;
            var cameraRotation = camera.transform.rotation;
            try
            {
                var hand = DealerTrayHand.Create(owner.transform);
                var shadow = DealerShadow.Create(owner.transform);
                shadow.ServiceSource = () => hand.Presence;
                shadow.Apply(new GameView { Mode = GameMode.Deck, Phase = Phase.Turn, Deck = new DeckView() });
                foreach (int side in new[] { -1, 1 })
                {
                    camera.transform.SetPositionAndRotation(new Vector3(0, 2.75f, -4.9f),
                        Quaternion.LookRotation(new Vector3(0, .9f, .3f) - new Vector3(0, 2.75f, -4.9f)));
                    var plan = DealerMotion.Begin(new Vector3(0, .82f, 0), new Vector3(side, .82f, .2f), side < 0 ? 0 : 1);
                    var entry = camera.WorldToViewportPoint(plan.Source);
                    Assert.That(entry.x, Is.GreaterThan(1)); Assert.That(entry.y, Is.LessThan(0));
                    hand.Begin(plan);
                    for (int sample = 0; sample <= 8; sample++)
                    {
                        var tray = new Vector3(Mathf.Lerp(-1, 1, sample / 8f), .82f, .2f);
                        hand.SetPassPose(tray, Vector3.right, .5f);
                        Assert.That(hand.Visible, Is.True, "The original hand model must be available.");
                        Assert.That(hand.Presence.Active, Is.True);
                        Assert.That(hand.Presence.Side, Is.EqualTo(1));
                        Assert.That(hand.Presence.Position, Is.EqualTo(plan.Source));
                        Assert.That(hand.Presence.Variation, Is.EqualTo(plan.Variation));
                        var pose = hand.transform.position;
                        var rotation = hand.transform.rotation;
                        camera.transform.SetPositionAndRotation(new Vector3(sample - 4, 3, 6), Quaternion.Euler(15, sample * 45, 0));
                        hand.SetPassPose(tray, Vector3.right, .5f);
                        Assert.That(Vector3.Distance(hand.transform.position, pose), Is.LessThan(.0001f));
                        Assert.That(Quaternion.Angle(hand.transform.rotation, rotation), Is.LessThan(.1f), "Camera orbit cannot rotate an already latched reach.");
                    }
                    yield return null; yield return null; // Read the actual hand pose in the shadow's LateUpdate.
                    Assert.That(shadow.FollowingService, Is.True);
                    Assert.That(shadow.ServiceSide, Is.EqualTo(hand.Presence.Side), "The physical hand and its shadow share one source.");
                    Assert.That(shadow.ServiceWeight, Is.EqualTo(hand.Presence.Weight).Within(.001f));
                    var fixedTray = new Vector3(.1f, .82f, .2f);
                    foreach (float join in new[] { .22f, .78f })
                    {
                        hand.SetPassPose(fixedTray, Vector3.right, join - .0001f);
                        var before = hand.transform.position;
                        hand.SetPassPose(fixedTray, Vector3.right, join + .0001f);
                        Assert.That(Vector3.Distance(before, hand.transform.position), Is.LessThan(.002f), "Reach, contact and withdrawal meet without snapping.");
                    }
                    hand.SetPassPose(fixedTray, Vector3.right, 1);
                    Assert.That(hand.Visible, Is.False); Assert.That(hand.Presence.Active, Is.False);
                }
                hand.Hide();
                Assert.That(hand.Presence.Active, Is.False);
                yield return null;
            }
            finally
            {
                Object.Destroy(owner);
                if (createdCamera) Object.Destroy(camera.gameObject);
                else camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            }
        }

        [UnityTest]
        public IEnumerator VialTourKeepsOneOriginAcrossBothSidesAndCameraOrbit_ThenCancelsPresence()
        {
            var camera = Camera.main;
            bool createdCamera = !camera;
            if (createdCamera) { camera = new GameObject("Dealer vial camera").AddComponent<Camera>(); camera.tag = "MainCamera"; }
            var cameraPosition = camera.transform.position;
            var cameraRotation = camera.transform.rotation;
            float timeScale = ShotTrays.TimeScale;
            ShotTrays.TimeScale = 1;
            var spike = DevilSpike.Create();
            try
            {
                Assert.That(spike.HasModel, Is.True);
                camera.transform.SetPositionAndRotation(new Vector3(0, 2.75f, -4.9f),
                    Quaternion.LookRotation(new Vector3(0, .9f, .3f) - new Vector3(0, 2.75f, -4.9f)));
                spike.TableCenter = new Vector3(0, .82f, 0);
                var drops = new List<int>();
                spike.Visit(new[] { new Vector3(-1, .9f, .2f), new Vector3(1, .9f, .2f) }, drops.Add);
                double deadline = Time.realtimeSinceStartupAsDouble + 12;
                Vector3 origin = default;
                bool latched = false, crossed = false;
                while (spike.Busy)
                {
                    Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline), "The finite vial tour should finish.");
                    yield return null;
                    var presence = spike.Presence;
                    if (!presence.Active) continue;
                    if (!latched)
                    {
                        origin = presence.Position; latched = true;
                        var entry = camera.WorldToViewportPoint(origin);
                        Assert.That(entry.x, Is.GreaterThan(1)); Assert.That(entry.y, Is.LessThan(0));
                    }
                    Assert.That(presence.Side, Is.EqualTo(1));
                    Assert.That(presence.Position, Is.EqualTo(origin));
                    Assert.That(presence.Weight, Is.InRange(0f, 1f));
                    crossed |= presence.Hand.x > .25f;
                    camera.transform.SetPositionAndRotation(new Vector3(3, 3, 5), Quaternion.Euler(15, 180, 0));
                }
                Assert.That(latched && crossed, Is.True, "The hand actually visited both sides while retaining its origin.");
                CollectionAssert.AreEqual(new[] { 0, 1 }, drops, "Every public theatrical drop lands once and in order.");
                Assert.That(spike.Presence.Active, Is.False);
                spike.Visit(new[] { new Vector3(1, .9f, .2f) }, _ => Assert.Fail("Cancelled tour must not deliver a drop."));
                spike.Cancel();
                yield return null;
                Assert.That(spike.Presence.Active, Is.False); Assert.That(spike.Busy, Is.False);
            }
            finally
            {
                ShotTrays.TimeScale = timeScale;
                Object.Destroy(spike.gameObject);
                if (createdCamera) Object.Destroy(camera.gameObject);
                else camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            }
        }
    }
}
