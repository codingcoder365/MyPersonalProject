using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LiarsDen.Presentation.Tests
{
    public sealed class RevolverSequencePlayModeTests
    {
        GameObject owner;
        RevolverView gun;
        [UnitySetUp] public IEnumerator Create()
        {
            owner = new GameObject("Revolver sequence test");
            gun = owner.AddComponent<RevolverView>();
            Assert.That(gun.HasModel, Is.True);
            yield return null;
        }
        [UnityTearDown] public IEnumerator Destroy()
        {
            if (owner) Object.Destroy(owner);
            yield return null;
        }
        [UnityTest] public IEnumerator CylinderLocksAndHammerHoldsBeforePublicResult()
        {
            gun.Shaking = true;
            gun.Present(new Vector3(-1, 1.7f, .5f));
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(gun.CylinderSpinning, Is.True);
            Assert.That(gun.Aiming, Is.False, "The cylinder is prepared low before the weapon aims.");
            float turning = gun.CylinderAngle;
            yield return new WaitForSecondsRealtime(.85f);
            Assert.That(gun.CylinderSpinning, Is.False);
            Assert.That(gun.Aiming, Is.True);
            Assert.That(gun.HammerCocked, Is.True, "Settling must not fire the hammer.");
            Assert.That(Mathf.Abs(gun.CylinderAngle - turning), Is.GreaterThan(5));
            float locked = gun.CylinderAngle;
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(locked, Mathf.Round(locked / 60) * 60)), Is.LessThan(.01f));
            var aim = gun.transform.rotation;
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(gun.CylinderAngle, Is.EqualTo(locked).Within(.001f));
            Assert.That(Quaternion.Angle(aim, gun.transform.rotation), Is.LessThan(.15f), "Aim holds still before the result.");
            Assert.That(gun.HammerCocked, Is.True);
            Assert.That(gun.Presence.Side, Is.EqualTo(1));
            gun.Kick();
            Assert.That(gun.HammerCocked, Is.False);
            yield return null;
            Assert.That(gun.CylinderAngle, Is.EqualTo(locked).Within(.001f), "No cylinder turning through a shot.");
        }

        [UnityTest] public IEnumerator GunEntryIsLowerRightAndRepeatedSnapshotsCannotRecaptureTheCamera()
        {
            var cam = Camera.main;
            bool created = !cam;
            if (created) { cam = new GameObject("Revolver entry camera").AddComponent<Camera>(); cam.tag = "MainCamera"; }
            var oldPosition = cam.transform.position; var oldRotation = cam.transform.rotation;
            try
            {
                cam.transform.SetPositionAndRotation(new Vector3(0, 2.75f, -4.9f),
                    Quaternion.LookRotation(new Vector3(0, .9f, .3f) - new Vector3(0, 2.75f, -4.9f)));
                var head = new Vector3(-1, 1.7f, .5f);
                gun.Shaking = true; gun.Present(head);
                var source = gun.Presence.Position;
                var viewport = cam.WorldToViewportPoint(source);
                Assert.That(viewport.x, Is.GreaterThan(1)); Assert.That(viewport.y, Is.LessThan(0));
                Assert.That(gun.transform.position, Is.EqualTo(source));
                yield return new WaitForSecondsRealtime(.35f);
                var preparation = gun.transform.position;
                cam.transform.SetPositionAndRotation(new Vector3(-4, 3, -2), Quaternion.Euler(20, 50, 0));
                gun.Present(head); // A repeated Spin snapshot after a close-up/orbit.
                Assert.That(gun.Presence.Position, Is.EqualTo(source));
                Assert.That(gun.Presence.Side, Is.EqualTo(1));
                Assert.That(Vector3.Distance(gun.transform.position, preparation), Is.LessThan(.001f));
                gun.FinishPull();
                Assert.That(gun.Aiming, Is.True);
                Assert.That(gun.HammerCocked, Is.False);
                var aim = gun.transform.rotation;
                yield return new WaitForSecondsRealtime(.1f);
                Assert.That(Quaternion.Angle(aim, gun.transform.rotation), Is.LessThan(.01f));
                gun.enabled = false;
                Assert.That(gun.Presence.Active, Is.False);
            }
            finally
            {
                if (created) Object.Destroy(cam.gameObject);
                else cam.transform.SetPositionAndRotation(oldPosition, oldRotation);
            }
        }
        [UnityTest] public IEnumerator EarlyClickLocksImmediatelyAndNextPullCanStartFresh()
        {
            gun.Shaking = true;
            gun.Present(new Vector3(1, 1.7f, .5f));
            yield return new WaitForSecondsRealtime(.15f);
            gun.FinishPull();
            float locked = gun.CylinderAngle;
            Assert.That(gun.CylinderSpinning, Is.False);
            Assert.That(gun.HammerCocked, Is.False);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(gun.CylinderAngle, Is.EqualTo(locked).Within(.001f));
            gun.GoHome();
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(gun.Presence.Active, Is.False);
            gun.Shaking = true;
            gun.Present(new Vector3(1, 1.7f, .5f));
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(gun.CylinderSpinning, Is.True);
            Assert.That(gun.CylinderAngle, Is.GreaterThan(locked));
            Assert.That(gun.Presence.Side, Is.EqualTo(1));
        }
    }
}
