using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    public sealed class FeltClothPlayModeTests
    {
        [UnityTest]
        public IEnumerator ClothCanRevertIndependently_WithoutChangingTheFeltArtworkOrLighting()
        {
            const string path = "Assets/LiarsDen/Scenes/Solo.unity";
            yield return SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
            yield return null;
            try
            {
                var room = Object.FindAnyObjectByType<CasinoAtmosphere>();
                Assert.That(room, Is.Not.Null);
                var material = GameObject.Find("TableTop").GetComponent<Renderer>().sharedMaterial;
                var map = material.GetTexture("_BaseMap");
                var tint = material.GetColor("_BaseColor");
                var tiling = material.GetTextureScale("_BaseMap");
                int lights = Object.FindObjectsByType<Light>().Length;
                Assert.That(room.FeltSheenEnabled, Is.True);
                room.FeltSheenEnabled = false;
                Assert.That(material.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"));
                Assert.That(material.GetTexture("_BaseMap"), Is.SameAs(map));
                Assert.That(material.GetColor("_BaseColor"), Is.EqualTo(tint));
                Assert.That(material.GetTextureScale("_BaseMap"), Is.EqualTo(tiling));
                room.FeltSheenEnabled = true;
                Assert.That(material.shader.name, Is.EqualTo("TheRacket/FeltCloth"));
                Assert.That(material.GetTexture("_BaseMap"), Is.SameAs(map));
                Assert.That(material.GetColor("_BaseColor"), Is.EqualTo(tint));
                Assert.That(material.GetTextureScale("_BaseMap"), Is.EqualTo(tiling));
                Assert.That(Object.FindObjectsByType<Light>().Length, Is.EqualTo(lights));
            }
            finally
            {
                var controller = Object.FindAnyObjectByType<TableController>();
                if (controller) Object.Destroy(controller.gameObject);
            }
            yield return null;
            var scene = SceneManager.GetSceneByPath(path);
            if (scene.IsValid() && scene.isLoaded)
            {
                SceneManager.SetActiveScene(SceneManager.CreateScene("FeltCleanup-" + Guid.NewGuid().ToString("N")));
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }
    }
}
