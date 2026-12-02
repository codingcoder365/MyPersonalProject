using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>Native desktop borderless by default, explicit saved windowed choice, and a persistent F11 control.</summary>
    public sealed class DisplaySettings : MonoBehaviour
    {
        static DisplaySettings instance;
        RectTransform root;
        ToolbarButton button;
        bool startupDone, saveWindowGeometry, pending;
        RacketDisplayMode requestedMode;
        float nextRefresh, pendingUntil;
        int shownWidth = -1, shownHeight = -1;
        bool shownFullscreen;
        public RectTransform Root => root;
        bool tutorialLayout;
        /// <summary>Keep the fullscreen control clear of the optional lesson's Next and Skip buttons.</summary>
        public static void AvoidTutorial(bool active)
        {
            // The compact icon row already clears the lesson panel and its Next/Skip buttons, so it stays put.
            if (!instance || !instance.root || instance.tutorialLayout == active) return;
            instance.tutorialLayout = active;
            instance.root.Place(Vector2.one, Vector2.one, ToolbarButton.Slot(ToolbarButton.FullscreenSlot), Vector2.one * ToolbarButton.Size);
        }


        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            // Display recovery must not depend on menu/table construction succeeding.
            if (!Application.isEditor && !Application.isBatchMode) EnsureRuntime();
        }

        static DisplaySettings EnsureRuntime()
        {
            if (instance) return instance;
            var owner = new GameObject("Display Settings Runtime");
            instance = owner.AddComponent<DisplaySettings>();
            if (!Application.isEditor) DontDestroyOnLoad(owner);
            return instance;
        }

        /// <summary>One hook after constructing the main UI canvas; independent of menu or table visibility.</summary>
        public static DisplaySettings Attach(RectTransform canvasRoot)
        {
            var settings = EnsureRuntime();
            settings.Build(canvasRoot);
            return settings;
        }

        public void Build(RectTransform canvasRoot)
        {
            if (root && root.parent == canvasRoot) return;
            if (root) Destroy(root.gameObject);
            root = Ui.Rect("Display Settings", canvasRoot);
            root.Place(Vector2.one, Vector2.one, ToolbarButton.Slot(ToolbarButton.FullscreenSlot), Vector2.one * ToolbarButton.Size);
            var layer = root.gameObject.AddComponent<Canvas>();
            layer.overrideSorting = true;
            layer.sortingOrder = 300; // Still reachable above modal menus/tutorial/scene overlays.
            root.gameObject.AddComponent<GraphicRaycaster>();
            // Outermost icon of the top-right row; corners point out for fullscreen, in for windowed.
            button = ToolbarButton.Create(root, "Fullscreen toggle", GlyphShape.Expand, "Fullscreen · F11", () => ToggleFullscreen(), 0);
            ((RectTransform)button.transform).Fill();
            button.Button.interactable = !Application.isEditor && !Application.isBatchMode;
            RefreshLabel(true);
        }

        IEnumerator Start()
        {
            if (startupDone) yield break;
            startupDone = true;
            if (Application.isEditor) yield break; // Never resize the editor Game view or write preferences in tests.
            string[] arguments = Environment.GetCommandLineArgs();
            if (!DisplayPolicy.CanApplyStartup(false, Application.isBatchMode, arguments))
            {
                Debug.Log("The Racket display: launch display options/batch mode preserved; actual " + ActualDisplay() + ".");
                yield break;
            }
            yield return null; // The player window and its monitor must exist before requesting native dimensions.
            var mode = DisplayPolicy.Preference(PlayerPrefs.GetInt(DisplayPolicy.ModeKey, 0));
            if (!TryRequest(mode, out var request))
            {
                Debug.Log("The Racket display: monitor dimensions unavailable; kept " + ActualDisplay() + ". F11 can retry.");
                yield break;
            }
            saveWindowGeometry = mode == RacketDisplayMode.Windowed;
            Apply(request, false);
            float deadline = Time.realtimeSinceStartup + 2f;
            do { yield return null; }
            while (Time.realtimeSinceStartup < deadline &&
                (Screen.width != request.Width || Screen.height != request.Height || CurrentMode() != request.Mode));
            Debug.Log("The Racket display: startup " + request.Mode + " requested " + request.Width + "x" + request.Height +
                "; actual " + ActualDisplay() + ".");
        }

        public bool ToggleFullscreen()
        {
            if (!isActiveAndEnabled || Application.isEditor || Application.isBatchMode) return false;
            var current = pending ? requestedMode : CurrentMode();
            return SetMode(current == RacketDisplayMode.Windowed ? RacketDisplayMode.Borderless : RacketDisplayMode.Windowed);
        }

        public bool SetMode(RacketDisplayMode mode)
        {
            if (!isActiveAndEnabled || Application.isEditor || Application.isBatchMode ||
                (mode != RacketDisplayMode.Borderless && mode != RacketDisplayMode.Windowed)) return false;
            if (CurrentMode() == RacketDisplayMode.Windowed && !pending) RememberWindowGeometry();
            if (!TryRequest(mode, out var request)) return false;
            Apply(request, true);
            Debug.Log("The Racket display: user selected " + request.Mode + " " + request.Width + "x" + request.Height + ".");
            return true;
        }

        bool TryRequest(RacketDisplayMode mode, out DisplayRequest request)
        {
            var monitor = Screen.mainWindowDisplayInfo;
            int width = monitor.width, height = monitor.height;
            if (width <= 0 || height <= 0)
            {
                var desktop = Screen.currentResolution;
                width = desktop.width; height = desktop.height;
            }
            if (width <= 0 || height <= 0) { request = default; return false; }
            request = DisplayPolicy.Request(mode, width, height, monitor.workArea.width, monitor.workArea.height,
                PlayerPrefs.GetInt(DisplayPolicy.WindowWidthKey, 0), PlayerPrefs.GetInt(DisplayPolicy.WindowHeightKey, 0));
            return true;
        }

        void Apply(DisplayRequest request, bool deliberate)
        {
            requestedMode = request.Mode;
            pending = true; pendingUntil = Time.unscaledTime + 1.5f;
            Screen.SetResolution(request.Width, request.Height,
                request.Mode == RacketDisplayMode.Windowed ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow);
            if (deliberate)
            {
                PlayerPrefs.SetInt(DisplayPolicy.ModeKey, (int)request.Mode);
                saveWindowGeometry = request.Mode == RacketDisplayMode.Windowed;
                if (saveWindowGeometry)
                {
                    PlayerPrefs.SetInt(DisplayPolicy.WindowWidthKey, request.Width);
                    PlayerPrefs.SetInt(DisplayPolicy.WindowHeightKey, request.Height);
                }
                PlayerPrefs.Save();
            }
            RefreshLabel(true);
        }

        void RememberWindowGeometry()
        {
            if (Screen.width < 320 || Screen.height < 200) return;
            PlayerPrefs.SetInt(DisplayPolicy.WindowWidthKey, Screen.width);
            PlayerPrefs.SetInt(DisplayPolicy.WindowHeightKey, Screen.height);
        }

        static RacketDisplayMode CurrentMode() => Screen.fullScreenMode == FullScreenMode.Windowed
            ? RacketDisplayMode.Windowed : RacketDisplayMode.Borderless;
        static string ActualDisplay() => Screen.width + "x" + Screen.height + " " + Screen.fullScreenMode;

        void Update()
        {
            if (!Application.isEditor && !Application.isBatchMode && Keyboard.current != null && Keyboard.current.f11Key.wasPressedThisFrame)
                ToggleFullscreen();
            if (pending && (CurrentMode() == requestedMode || Time.unscaledTime >= pendingUntil)) pending = false;
            if (Time.unscaledTime >= nextRefresh) { nextRefresh = Time.unscaledTime + .25f; RefreshLabel(false); }
        }

        void RefreshLabel(bool force)
        {
            if (!button) return;
            bool fullscreen = (pending ? requestedMode : CurrentMode()) != RacketDisplayMode.Windowed;
            int width = Screen.width, height = Screen.height;
            if (!force && shownWidth == width && shownHeight == height && shownFullscreen == fullscreen) return;
            shownWidth = width; shownHeight = height; shownFullscreen = fullscreen;
            button.SetShape(fullscreen ? GlyphShape.Contract : GlyphShape.Expand);
            button.Set(fullscreen ? "Windowed · F11" : "Fullscreen · F11", false, !Application.isEditor && !Application.isBatchMode);
        }

        void OnApplicationQuit()
        {
            if (!Application.isEditor && !Application.isBatchMode && saveWindowGeometry && CurrentMode() == RacketDisplayMode.Windowed)
            { RememberWindowGeometry(); PlayerPrefs.Save(); }
        }
        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (root) Destroy(root.gameObject);
        }
    }
}
