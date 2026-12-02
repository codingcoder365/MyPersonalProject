using System.Collections;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LiarsDen.Presentation.Tests
{
    public sealed class DealerShadowLoomPlayModeTests
    {
        [UnityTest]
        public IEnumerator ReachLoomsAndWithdrawsAtTheSameRightOrigin_WithSoftSeparatedHorns()
        {
            var owner = new GameObject("Looming House test");
            try
            {
                var effect = DealerShadow.Create(owner.transform);
                var pose = new DealerPresence { Active = true, Side = 1, Variation = 1, Weight = 1,
                    Position = new Vector3(3.1f, 1.04f, -2.45f), Hand = new Vector3(2.95f, 1.04f, -2.25f) };
                effect.ServiceSource = () => pose;
                effect.Apply(new GameView { Mode = GameMode.Deck, Phase = Phase.Busy,
                    Scene = new LiarsDen.Core.Scene { Kind = SceneKind.Pull, Stage = PullStage.Spin } });
                yield return null; yield return null;
                var surfaces = effect.GetComponentsInChildren<SpriteRenderer>(true);
                var wall = surfaces.Single(x => x.name == "Horned wall shadow");
                var penumbra = surfaces.Single(x => x.name == "Wall penumbra");
                var nearScale = wall.transform.localScale;
                var nearPosition = wall.transform.position;
                var block = new MaterialPropertyBlock(); wall.GetPropertyBlock(block);
                Assert.That(block.GetFloat("_HornFocus"), Is.InRange(.35f, .50f),
                    "The narrow tips retain a soft edge without merging into the body blur.");
                penumbra.GetPropertyBlock(block);
                Assert.That(block.GetFloat("_HornFocus"), Is.InRange(.6f, 1f));
                pose.Hand = new Vector3(-.7f, 1.04f, .7f);
                yield return null; yield return null;
                Assert.That(effect.ServiceSide, Is.EqualTo(1));
                Assert.That(wall.transform.localScale.y, Is.GreaterThan(nearScale.y + .075f));
                Assert.That(wall.transform.localScale.y, Is.LessThan(1.20f));
                Assert.That(wall.transform.position.y, Is.GreaterThan(nearPosition.y));
                Assert.That(wall.transform.position.x, Is.InRange(.01f, 2.1f));
                Assert.That(Vector3.Distance(wall.transform.position, nearPosition), Is.LessThan(.3f));
                foreach (var surface in surfaces)
                {
                    Assert.That(surface.color.r + surface.color.g + surface.color.b, Is.Zero);
                    Assert.That(surface.color.a, Is.InRange(.001f, .44f));
                }
                pose.Hand = new Vector3(2.95f, 1.04f, -2.25f);
                yield return null; yield return null;
                Assert.That(Vector3.Distance(wall.transform.localScale, nearScale), Is.LessThan(.001f),
                    "Withdrawal reverses the same reach, without an independent looping sway.");
                effect.Clear();
                yield return null; yield return null;
                Assert.That(surfaces.All(x => !x.enabled), Is.True);
                Assert.That(effect.GetComponentsInChildren<Light>(true), Is.Empty);
            }
            finally { Object.Destroy(owner); }
        }

        [UnityTest]
        public IEnumerator ActualHornTipsRemainBelowTheSignAndInsideTheFullTableCamera_AtBothOrbits()
        {
            var owner = new GameObject("House framing regression");
            var cameraObject = new GameObject("Solo framing reference", typeof(Camera));
            try
            {
                var camera = cameraObject.GetComponent<Camera>();
                camera.enabled = false; camera.fieldOfView = 42; camera.aspect = 16f / 9;
                var effect = DealerShadow.Create(owner.transform);
                var pose = new DealerPresence();
                effect.ServiceSource = () => pose;
                var view = new GameView { Mode = GameMode.Deck, Phase = Phase.Busy,
                    Scene = new LiarsDen.Core.Scene { Kind = SceneKind.Pull, Stage = PullStage.Spin } };
                foreach (float orbit in new[] { -32f, 0, 32f })
                {
                    var rotation = Quaternion.Euler(0, orbit, 0);
                    var pivot = new Vector3(0, .9f, .3f);
                    camera.transform.SetPositionAndRotation(pivot + rotation * (new Vector3(0, 2.75f, -4.9f) - pivot),
                        rotation * Quaternion.Euler(19, 0, 0));
                    var hand = new Vector3(-.25f, .83f, -.3f);
                    var plan = DealerMotion.Begin(new Vector3(0, .82f, .2f), hand, 1, camera);
                    pose = new DealerPresence { Active = true, Position = plan.Source, Hand = hand,
                        Side = plan.Side, Variation = plan.Variation, Weight = 1 };
                    effect.Apply(view);
                    yield return null; yield return null;
                    var wall = effect.GetComponentsInChildren<SpriteRenderer>(true).Single(x => x.name == "Horned wall shadow");
                    // Measured tip UVs from the original Devil alpha, independent of runtime scale.
                    foreach (float u in new[] { .36695f, .63301f })
                    {
                        var rect = wall.sprite.rect; var pivotPixels = wall.sprite.pivot;
                        var local = new Vector3((rect.width * u - pivotPixels.x) / wall.sprite.pixelsPerUnit,
                            (rect.height * .93652f - pivotPixels.y) / wall.sprite.pixelsPerUnit, 0);
                        var world = wall.transform.TransformPoint(local);
                        var screen = camera.WorldToViewportPoint(world);
                        Assert.That(world.y, Is.LessThan(2.10f), "Tips must stay under the foreground sign/crossbeam.");
                        Assert.That(screen.z, Is.GreaterThan(camera.nearClipPlane));
                        Assert.That(screen.x, Is.InRange(.10f, .97f), "Both horns must be inside the full table frame.");
                        Assert.That(screen.y, Is.InRange(.65f, .89f), "The old enlarged shadow put both tips above y=1.");
                    }
                }
            }
            finally { Object.Destroy(owner); Object.Destroy(cameraObject); }
        }

        [Test]
        public void NewShadersAreIncludedSupportedAndHaveNoCompilerErrors()
        {
            foreach (string name in new[] { "DevilShadow", "FeltCloth", "HouseGlass" })
            {
                var shader = Resources.Load<Shader>("Shaders/" + name);
                Assert.That(shader, Is.Not.Null, name + " must be included in player builds.");
                Assert.That(shader.isSupported, Is.True, name + " must run on the current URP device.");
#if UNITY_EDITOR
                var errors = UnityEditor.ShaderUtil.GetShaderMessages(shader)
                    .Where(x => x.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
                Assert.That(errors, Is.Empty, string.Join("\n", errors.Select(x => x.message)));
#endif
            }
        }
    }
}
