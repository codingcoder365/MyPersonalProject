using System.Collections.Generic;
using LiarsDen.Core;
using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>"Learn from the Devil": the optional guided Deck round. See <see cref="DevilTutorial"/>.</summary>
    public sealed partial class TableController
    {
        DevilTutorial tutorial;

        /// <summary>The tutorial host (read-only use: tests and tooling).</summary>
        public DevilTutorial Tutorial => tutorial;

        void BuildTutorial(GameObject canvasGo, RectTransform canvasRoot)
        {
            // Same point the HUD's table-card read-out is pinned to (see Start).
            var cardPoint = new Vector3(0, 0.8f, 0.3f) + new Vector3(0, 0, -0.6f);
            var felt = GameObject.Find("TableTop");
            if (felt && felt.TryGetComponent<Renderer>(out var feltRenderer))
            {
                var b = feltRenderer.bounds;
                cardPoint = new Vector3(b.center.x, b.max.y, b.center.z) + new Vector3(0, 0, -0.6f);
            }

            tutorial = canvasGo.AddComponent<DevilTutorial>();
            tutorial.Build(canvasRoot);
            tutorial.CurrentGame = () => game;
            tutorial.TableCardPoint = () => cardPoint;
            tutorial.Click = () => sfx.Tap();
            tutorial.BackToMenu = Leave;
            menu.OnTutorial = StartTutorial;
            var selectionChanged = controls.SelectionChanged;
            controls.SelectionChanged = count =>
            {
                selectionChanged?.Invoke(count);
                tutorial.OnSelection(count);
            };
        }

        /// <summary>Start the Devil's guided Liar's Deck round: you plus three scripted regulars.</summary>
        public void StartTutorial()
        {
            StopHosting();
            mode = GameMode.Deck;
            var seats = new List<HumanSeat> { new HumanSeat("You", localAvatar, "local") };
            foreach (var bot in Content.Bots) seats.Add(new HumanSeat(bot.Name, bot.Emoji, "house-tutorial"));
            game = GameEngine.Create(GameMode.Deck, seats, NowMs(), seed != 0 ? new System.Random(seed) : new System.Random());
            tutorial.Begin(game);
            BeginTable();
        }
    }
}
