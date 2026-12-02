using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiarsDen.Presentation.Tests
{
    public sealed class MusicControlPlayModeTests
    {
        [UnityTest]
        public IEnumerator SavedOffIsVisible_AndBothJukeboxAndMasterMuteStayInSync()
        {
            bool had = PlayerPrefs.HasKey("racket.jukebox");
            int saved = PlayerPrefs.GetInt("racket.jukebox", 1);
            GameObject owner = null, canvas = null;
            try
            {
                PlayerPrefs.SetInt("racket.jukebox", 0);
                owner = new GameObject("Music control source");
                var music = owner.AddComponent<AdaptiveMusic>();
                canvas = new GameObject("Music control canvas", typeof(RectTransform), typeof(Canvas));
                var control = canvas.AddComponent<MusicControl>();
                control.Build((RectTransform)canvas.transform, music);
                var label = control.Root.GetComponentInChildren<Text>();
                Assert.That(label.text, Is.EqualTo("Music: off"));
                Assert.That(music.JukeboxEnabled, Is.False, "Opening the UI must preserve a deliberate preference.");
                Assert.That(control.Root.GetComponent<Canvas>().sortingOrder, Is.EqualTo(300));
                control.Root.GetComponentInChildren<Button>().onClick.Invoke();
                Assert.That(music.JukeboxEnabled, Is.True);
                Assert.That(PlayerPrefs.GetInt("racket.jukebox"), Is.EqualTo(1));
                Assert.That(label.text, Is.EqualTo("Music: on"));
                music.SetJukeboxEnabled(false); // Physical room jukebox.
                yield return null;
                Assert.That(label.text, Is.EqualTo("Music: off"));
                music.SetMuted(true);
                control.Toggle();
                Assert.That(label.text, Is.EqualTo("Music: muted"));
                Assert.That(music.Muted, Is.True);
                music.SetMuted(false);
                yield return null;
                Assert.That(label.text, Is.EqualTo("Music: on"));
            }
            finally
            {
                if (canvas) Object.DestroyImmediate(canvas);
                if (owner) Object.DestroyImmediate(owner);
                if (had) PlayerPrefs.SetInt("racket.jukebox", saved); else PlayerPrefs.DeleteKey("racket.jukebox");
            }
        }
    }
}
