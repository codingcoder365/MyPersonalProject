using LiarsDen.Core;
using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Wiring for the moonshine "spike and shuffle" trays. They read the same public view this screen renders (the
    /// host's own seat view, or the online client's latest view), so nothing private reaches them.
    /// </summary>
    public sealed partial class TableController
    {
        ShotTrays shotTrays;
        GameView shotView;
        Game shotViewGame;
        int shotViewVersion = int.MinValue;

        /// <summary>The table's shot trays (tests and tooling).</summary>
        public ShotTrays ShotTrays => shotTrays;

        void BuildShotGlasses(Vector3 tableCenter)
        {
            shotTrays = ShotTrays.Create(chars, tableCenter);
            shotTrays.Jug = moonshine;
            overlay.BindDealer(shotTrays, gun, moonshine);
            dealerShadow.ServiceSource = () => moonshineGame ? shotTrays.Presence : gun.Presence;
            shotTrays.ViewSource = ShotView;
            shotTrays.TableToken = () => remote != null ? (object)remote : game;
            shotTrays.Wanted = () => moonshineGame && (remote != null ? remoteTable : game != null);
        }

        GameView ShotView()
        {
            if (remote != null) return remoteTable ? remote.LatestView : null;
            if (game == null) return null;
            if (!ReferenceEquals(game, shotViewGame) || game.Version != shotViewVersion)
            {
                shotView = GameEngine.View(game, Seat);
                shotViewGame = game;
                shotViewVersion = game.Version;
            }
            return shotView;
        }
    }
}
