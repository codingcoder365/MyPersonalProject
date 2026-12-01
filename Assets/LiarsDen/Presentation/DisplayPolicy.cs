using System;

namespace LiarsDen.Presentation
{
    public enum RacketDisplayMode { Borderless = 0, Windowed = 1 }

    public readonly struct DisplayRequest
    {
        public readonly RacketDisplayMode Mode;
        public readonly int Width, Height;
        public DisplayRequest(RacketDisplayMode mode, int width, int height) { Mode = mode; Width = width; Height = height; }
    }

    /// <summary>Pure policy, independently testable without changing a real display or Unity preferences.</summary>
    public static class DisplayPolicy
    {
        public const string ModeKey = "racket.display.mode";
        public const string WindowWidthKey = "racket.display.windowWidth";
        public const string WindowHeightKey = "racket.display.windowHeight";

        public static bool HasExplicitDisplayArguments(string[] arguments)
        {
            if (arguments == null) return false;
            foreach (string value in arguments)
            {
                if (string.IsNullOrEmpty(value)) continue;
                int separator = value.IndexOf('=');
                string flag = (separator < 0 ? value : value.Substring(0, separator)).ToLowerInvariant();
                switch (flag)
                {
                    case "-screen-fullscreen": case "-screen-width": case "-screen-height":
                    case "-window-mode": case "-popupwindow": case "-monitor": case "-screen-monitor":
                    case "-parenthwnd": case "-batchmode": case "-nographics": return true;
                }
            }
            return false;
        }

        public static bool CanApplyStartup(bool editor, bool batch, string[] arguments)
            => !editor && !batch && !HasExplicitDisplayArguments(arguments);

        public static RacketDisplayMode Preference(int saved)
            => saved == (int)RacketDisplayMode.Windowed ? RacketDisplayMode.Windowed : RacketDisplayMode.Borderless;

        public static DisplayRequest Request(RacketDisplayMode mode, int nativeWidth, int nativeHeight,
            int workWidth, int workHeight, int savedWidth = 0, int savedHeight = 0)
        {
            if (nativeWidth <= 0 || nativeHeight <= 0) throw new ArgumentOutOfRangeException(nameof(nativeWidth));
            if (mode != RacketDisplayMode.Windowed)
                return new DisplayRequest(RacketDisplayMode.Borderless, nativeWidth, nativeHeight);

            // Leave room for the title bar, taskbar and window edges on the window's current monitor.
            int maximumWidth = Math.Max(1, Math.Min(nativeWidth, workWidth > 0 ? workWidth : nativeWidth) - 32);
            int maximumHeight = Math.Max(1, Math.Min(nativeHeight, workHeight > 0 ? workHeight : nativeHeight) - 80);
            if (savedWidth >= 320 && savedHeight >= 200)
            {
                double fit = Math.Min(1, Math.Min((double)maximumWidth / savedWidth, (double)maximumHeight / savedHeight));
                return new DisplayRequest(mode, Math.Max(1, (int)Math.Floor(savedWidth * fit)), Math.Max(1, (int)Math.Floor(savedHeight * fit)));
            }
            double scale = Math.Min(.85, Math.Min((double)maximumWidth / nativeWidth, (double)maximumHeight / nativeHeight));
            return new DisplayRequest(mode, Math.Max(1, (int)Math.Floor(nativeWidth * scale)), Math.Max(1, (int)Math.Floor(nativeHeight * scale)));
        }
    }
}
