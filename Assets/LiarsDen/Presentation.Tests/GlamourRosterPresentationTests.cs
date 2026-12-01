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
    public sealed class GlamourRosterPresentationTests
    {
        [Test]
        public void ActiveGlamourCastResolvesWithoutRemovingLegacyArtOrHouseRoles()
        {
            Assert.That(DirectionalCharacterArt.Players.Select(g => g.Emoji), Is.EqualTo(Content.Avatars));
            Assert.That(DirectionalCharacterArt.Players.Length, Is.EqualTo(8));
            Assert.That(DirectionalCharacterArt.ForEmoji("🐱").Id, Is.EqualTo("Ruby"));
            Assert.That(DirectionalCharacterArt.ForEmoji("🐺").Id, Is.EqualTo("Dorian"));
            Assert.That(DirectionalCharacterArt.ById("Wolf").Kind, Is.EqualTo(DirectionalCharacterArt.Role.Retired));
            Assert.That(DirectionalCharacterArt.ForEmoji("unknown").Id, Is.EqualTo("Rook"));
            Assert.That(DirectionalCharacterArt.House.Select(g => g.Id), Is.EqualTo(new[] { "LuckyLou", "MadameVex", "BigTony", "Devil" }));
            foreach (string id in new[] { "Ruby", "Dorian" })
            {
                for (int direction = 0; direction < 8; direction++)
                    foreach (string face in new[] { "angle", "blink", "worried", "smug", "shocked" })
                        Assert.That(Resources.Load<Texture2D>("Characters/" + id + "/" + face + direction), Is.Not.Null,
                            id + " needs its original direction/expression render.");
                Assert.That(DirectionalCharacterArt.Frame(id, 8, "missing-expression"),
                    Is.SameAs(DirectionalCharacterArt.Frame(id, 0)), "Missing expressions fall back to that character's neutral frame.");
                var guest = DirectionalCharacterArt.ById(id);
                Assert.That(CharacterMannerisms.VictoryLine(guest.Emoji), Does.Not.Contain("House always"));
                foreach (float endpoint in new[] { 0f, 1f })
                {
                    var rest = CharacterMannerisms.Sample(id, endpoint, 0);
                    Assert.That(rest.Offset, Is.EqualTo(Vector3.zero)); Assert.That(rest.Roll, Is.Zero);
                }
                for (int frame = 0; frame <= 100; frame++)
                {
                    var pose = CharacterMannerisms.Sample(id, frame / 100f, 1);
                    Assert.That(pose.Offset.magnitude, Is.LessThan(.04f));
                    Assert.That(Mathf.Abs(pose.Roll), Is.LessThan(4));
                    Assert.That(Mathf.Abs(pose.Width), Is.LessThan(.03f));
                    Assert.That(Mathf.Abs(pose.Height), Is.LessThan(.03f));
                }
            }
        }

        [UnityTest]
        public IEnumerator EightChoiceLineupFitsTheDesignFrameAndBothNewAvatarsCanBeChosen()
        {
            var owner = new GameObject("Glamour lineup test", typeof(RectTransform));
            try
            {
                var root = (RectTransform)owner.transform;
                root.sizeDelta = new Vector2(1920, 1080);
                var preview = owner.AddComponent<CharacterPreview>();
                string chosen = null; preview.OnChoose = emoji => chosen = emoji;
                preview.Build(root); preview.Open();
                yield return null;
                Assert.That(preview.Lineup.Count, Is.EqualTo(8));
                foreach (string id in new[] { "Ruby", "Dorian" })
                {
                    int index = preview.Lineup.ToList().FindIndex(g => g.Id == id);
                    preview.Select(index, true);
                    yield return null;
                    var figure = root.Find("Character Preview/Stage/Slot " + id + "/Figure").GetComponent<RectTransform>();
                    var slot = (RectTransform)figure.parent;
                    Assert.That(Mathf.Abs(slot.anchoredPosition.x) + figure.rect.width * 1.2f * .5f + 3,
                        Is.LessThan(960), "Even the selected end character and idle sway remain inside the design frame.");
                    Assert.That(figure.GetComponent<Image>().sprite.name, Does.StartWith("Characters/" + id + "/"));
                    preview.Choose();
                    Assert.That(chosen, Is.EqualTo(DirectionalCharacterArt.ById(id).Emoji));
                    preview.Open();
                    Assert.That(preview.SelectedId, Is.EqualTo(id), "Reopening keeps the selected seat.");
                }
                preview.ShowHouse(true);
                chosen = null; preview.Choose(); Assert.That(chosen, Is.Null, "House regulars remain unselectable.");
            }
            finally { Object.Destroy(owner); }
            yield return null;
        }
    }
}
