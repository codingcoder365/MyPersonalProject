using NUnit.Framework;

namespace LiarsDen.Presentation.Tests
{
    public sealed class DisplayPolicyTests
    {
        [Test]
        public void FirstRunAndInvalidPreferencesUseNativeBorderless_ExplicitWindowedSurvives()
        {
            foreach (int saved in new[] { 0, -1, 2, 3, 99 })
            {
                var request = DisplayPolicy.Request(DisplayPolicy.Preference(saved), 2560, 1440, 2560, 1400, 1280, 720);
                Assert.That(request.Mode, Is.EqualTo(RacketDisplayMode.Borderless));
                Assert.That(request.Width, Is.EqualTo(2560)); Assert.That(request.Height, Is.EqualTo(1440));
            }
            var deliberate = DisplayPolicy.Request(DisplayPolicy.Preference(1), 2560, 1440, 2560, 1400, 1600, 900);
            Assert.That(deliberate.Mode, Is.EqualTo(RacketDisplayMode.Windowed));
            Assert.That(deliberate.Width, Is.EqualTo(1600)); Assert.That(deliberate.Height, Is.EqualTo(900));
        }

        [TestCase("-screen-fullscreen")]
        [TestCase("-screen-fullscreen=0")]
        [TestCase("-SCREEN-WIDTH")]
        [TestCase("-screen-height=720")]
        [TestCase("-window-mode")]
        [TestCase("-popupwindow")]
        [TestCase("-monitor")]
        [TestCase("-screen-monitor")]
        [TestCase("-parentHWND")]
        [TestCase("-batchmode")]
        [TestCase("-nographics")]
        public void ExplicitLaunchDisplayOptionsAreNeverOverridden(string flag)
        {
            Assert.That(DisplayPolicy.CanApplyStartup(false, false, new[] { "TheRacket.exe", flag, "1280" }), Is.False);
        }

        [Test]
        public void EditorAndBatchAreSafe_OrdinaryLaunchAndGraphicsBackendFlagCanApplyNativePolicy()
        {
            Assert.That(DisplayPolicy.CanApplyStartup(true, false, new string[0]), Is.False);
            Assert.That(DisplayPolicy.CanApplyStartup(false, true, new string[0]), Is.False);
            Assert.That(DisplayPolicy.CanApplyStartup(false, false, new[] { "TheRacket.exe", "-force-d3d11", "-logFile", "player.log" }), Is.True);
            Assert.That(DisplayPolicy.CanApplyStartup(false, false, null), Is.True);
        }

        [TestCase(3840, 2160, 3840, 2120)]
        [TestCase(2560, 1440, 2560, 1400)]
        [TestCase(1920, 1080, 1920, 1040)]
        [TestCase(1280, 720, 1280, 680)]
        [TestCase(800, 600, 800, 560)]
        [TestCase(1080, 1920, 1080, 1880)]
        public void WindowedDefaultFitsCurrentMonitorAndKeepsNativeAspect(int width, int height, int workWidth, int workHeight)
        {
            var request = DisplayPolicy.Request(RacketDisplayMode.Windowed, width, height, workWidth, workHeight);
            Assert.That(request.Width, Is.InRange(1, workWidth - 32));
            Assert.That(request.Height, Is.InRange(1, workHeight - 80));
            Assert.That((double)request.Width / request.Height, Is.EqualTo((double)width / height).Within(.005));
            var movedFromLargeMonitor = DisplayPolicy.Request(RacketDisplayMode.Windowed, width, height, workWidth, workHeight, 5000, 3000);
            Assert.That(movedFromLargeMonitor.Width, Is.InRange(1, workWidth - 32));
            Assert.That(movedFromLargeMonitor.Height, Is.InRange(1, workHeight - 80));
            Assert.That((double)movedFromLargeMonitor.Width / movedFromLargeMonitor.Height, Is.EqualTo(5d / 3d).Within(.005));
        }

        [Test]
        public void InvalidSavedWindowSizesFallBackToFit_AndUnknownNativeSizeIsNeverGuessed()
        {
            var normal = DisplayPolicy.Request(RacketDisplayMode.Windowed, 1920, 1080, 0, 0);
            var invalid = DisplayPolicy.Request(RacketDisplayMode.Windowed, 1920, 1080, 0, 0, -1, int.MaxValue);
            Assert.That(invalid.Width, Is.EqualTo(normal.Width)); Assert.That(invalid.Height, Is.EqualTo(normal.Height));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => DisplayPolicy.Request(RacketDisplayMode.Borderless, 0, 0, 0, 0));
        }
    }
}
