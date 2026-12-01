using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    public sealed class DisplaySettingsPlayModeTests
    {
        [UnityTest]
        public IEnumerator DisplayControlStaysAboveModalUi_AndEditorNeverChangesScreenOrPreference()
        {
            if (!Application.isEditor) Assert.Ignore("Editor guard regression must not resize a running player test window.");
            int width = Screen.width, height = Screen.height;
            var mode = Screen.fullScreenMode;
            bool hadPreference = PlayerPrefs.HasKey(DisplayPolicy.ModeKey);
            int savedPreference = PlayerPrefs.GetInt(DisplayPolicy.ModeKey, -1);
            var canvas = new GameObject("Display controls test", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            try
            {
                var settings = canvas.AddComponent<DisplaySettings>();
                settings.Build((RectTransform)canvas.transform);
                var modal = Ui.Panel(canvas.transform, "Later modal", Color.black);
                modal.rectTransform.Fill(); modal.raycastTarget = true;
                yield return null;
                var toggle = settings.Root.Find("Fullscreen toggle").GetComponent<Button>();
                Assert.That(toggle.gameObject.activeInHierarchy, Is.True);
                Assert.That(toggle.GetComponentInChildren<Text>().text, Does.Contain("F11"));
                Assert.That(settings.Root.GetComponent<Canvas>().overrideSorting, Is.True);
                Assert.That(settings.Root.GetComponent<Canvas>().sortingOrder, Is.GreaterThan(canvas.GetComponent<Canvas>().sortingOrder));
                Assert.That(toggle.interactable, Is.False, "The editor's Game view is controlled by the editor, not the standalone policy.");
                Assert.That(settings.ToggleFullscreen(), Is.False);
                Assert.That(settings.SetMode(RacketDisplayMode.Windowed), Is.False);
                toggle.onClick.Invoke();
                yield return null;
                Assert.That(Screen.width, Is.EqualTo(width)); Assert.That(Screen.height, Is.EqualTo(height));
                Assert.That(Screen.fullScreenMode, Is.EqualTo(mode));
                Assert.That(PlayerPrefs.HasKey(DisplayPolicy.ModeKey), Is.EqualTo(hadPreference));
                Assert.That(PlayerPrefs.GetInt(DisplayPolicy.ModeKey, -1), Is.EqualTo(savedPreference));
            }
            finally { Object.Destroy(canvas); }
            yield return null;
        }
    }
}
