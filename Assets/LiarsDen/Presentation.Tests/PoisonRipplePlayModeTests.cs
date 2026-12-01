using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LiarsDen.Presentation.Tests
{
    public sealed class PoisonRipplePlayModeTests
    {
        [UnityTest]
        public IEnumerator ResourceShaderRetriggerCancelAndExpiryReuseOneSurface()
        {
            var owner = new GameObject("Poison ripple test owner");
            try
            {
                var effect = PoisonRipple.Create(owner.transform);
                effect.Play(new Vector3(0, 1, 0), .08f);
                Assert.That(effect.Playing, Is.True);
                Assert.That(effect.UsesRippleShader, Is.True, "Import Resources/Effects/PoisonRipple.shader with the component.");
                var renderer = effect.GetComponentInChildren<MeshRenderer>();
                var material = renderer.sharedMaterial;
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                yield return new WaitForSecondsRealtime(.10f);
                var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block);
                Assert.That(block.GetFloat("_Opacity"), Is.GreaterThan(.4f));
                effect.Play(new Vector3(.1f, 1, .1f), .09f);
                Assert.That(effect.Progress, Is.Zero);
                Assert.That(renderer.sharedMaterial, Is.SameAs(material));
                Assert.That(renderer.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
                Assert.That(effect.GetComponentsInChildren<Renderer>(true).Length, Is.EqualTo(1));
                Assert.That(effect.GetComponentsInChildren<Light>(true), Is.Empty);
                Assert.That(effect.GetComponentsInChildren<Collider>(true), Is.Empty);
                effect.Cancel(); Assert.That(effect.Playing, Is.False); Assert.That(renderer.enabled, Is.False);
                effect.Play(Vector3.up);
                yield return new WaitForSecondsRealtime(PoisonRipple.Duration + .08f);
                Assert.That(effect.Playing, Is.False); Assert.That(renderer.enabled, Is.False);
            }
            finally { Object.Destroy(owner); }
        }

        [UnityTest]
        public IEnumerator DisableAndDestroyRemoveAllOwnedGraphics()
        {
            var owner = new GameObject("Poison ripple cleanup owner");
            try
            {
                var effect = PoisonRipple.Create(owner.transform);
                effect.Play(Vector3.up);
                var renderer = effect.GetComponentInChildren<MeshRenderer>();
                var material = renderer.sharedMaterial;
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                effect.enabled = false; Assert.That(effect.Playing, Is.False);
                effect.enabled = true; Assert.That(effect.Playing, Is.False);
                effect.Play(new Vector3(float.NaN, 0, 0)); Assert.That(effect.Playing, Is.False);
                effect.Play(Vector3.up); Assert.That(effect.Playing, Is.True);
                Object.Destroy(effect);
                yield return null; yield return null;
                Assert.That(owner.GetComponentsInChildren<Renderer>(true), Is.Empty);
                Assert.That(material == null, Is.True);
                Assert.That(mesh == null, Is.True);
            }
            finally { Object.Destroy(owner); }
        }
    }
}
