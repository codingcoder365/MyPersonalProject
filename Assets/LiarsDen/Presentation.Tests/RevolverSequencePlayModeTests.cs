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
            float turning = gun.CylinderAngle;
            yield return new WaitForSecondsRealtime(.85f);
            Assert.That(gun.CylinderSpinning, Is.False);
            Assert.That(gun.HammerCocked, Is.True, "Settling must not fire the hammer.");
            Assert.That(Mathf.Abs(gun.CylinderAngle - turning), Is.GreaterThan(5));
            float locked = gun.CylinderAngle;
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(locked, Mathf.Round(locked / 60) * 60)), Is.LessThan(.01f));
            var aim = gun.transform.rotation;
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(gun.CylinderAngle, Is.EqualTo(locked).Within(.001f));
            Assert.That(Quaternion.Angle(aim, gun.transform.rotation), Is.LessThan(.15f), "Aim holds still before the result.");
            Assert.That(gun.HammerCocked, Is.True);
            Assert.That(gun.Presence.Side, Is.EqualTo(-1));
            gun.Kick();
            Assert.That(gun.HammerCocked, Is.False);
            yield return null;
            Assert.That(gun.CylinderAngle, Is.EqualTo(locked).Within(.001f), "No cylinder turning through a shot.");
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
