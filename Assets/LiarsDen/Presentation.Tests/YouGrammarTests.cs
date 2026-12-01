using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Presentation.Tests
{
    /// <summary>Solo calls the local player "You": every engine line must read as English in both punishment styles.</summary>
    public sealed class YouGrammarTests
    {
        PunishmentStyle original;

        [SetUp] public void Remember() => original = PunishmentSettings.Style;
        [TearDown] public void Restore() => PunishmentSettings.SetStyle(original);

        [TestCase(PunishmentStyle.Moonshine, "You reach for a shot…")]
        [TestCase(PunishmentStyle.Revolver, "You pick up the revolver…")]
        public void PullAnnouncement_UsesYouVerbForm(PunishmentStyle style, string expected)
        {
            PunishmentSettings.SetStyle(style);
            Assert.That(Shown("You picks up the revolver…"), Is.EqualTo(expected));
        }

        [Test]
        public void EngineLinesAboutYou_ReadCorrectly()
        {
            PunishmentSettings.SetStyle(PunishmentStyle.Moonshine);
            Assert.That(Shown("You calls liar on Lucky Lou!"), Is.EqualTo("You call liar on Lucky Lou!"));
            Assert.That(Shown("You is dead."), Is.EqualTo("You are dead."));
            Assert.That(Shown("You survives."), Is.EqualTo("You survive."));
            Assert.That(Shown("Everyone else folded. You takes the hand."), Is.EqualTo("Everyone else folded. You take the hand."));
            Assert.That(Shown("You folded and will pull with 3 bullets."), Is.EqualTo("You folded and will drink with 3 spiked shots."));
            Assert.That(Ui.FixYou("You drinks a shot."), Is.EqualTo("You drink a shot."));
            Assert.That(Ui.FixYou("You pulls the trigger."), Is.EqualTo("You pull the trigger."));
            Assert.That(Shown("Lucky Lou picks up the revolver…"), Is.EqualTo("Lucky Lou reaches for a shot…"), "other players keep the third person");
        }

        // The same pipeline the HUD uses for the table message.
        static string Shown(string engineMessage) => Ui.FixYou(Ui.Esc(PunishmentSettings.PresentMessage(engineMessage)));
    }
}
