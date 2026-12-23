// One fail-closed single-player check for our plugins, compiled into each one that links it (needs
// Services.cs). Three independent sources must all read single player: the Game, the simulation's own
// static flag, and the loading manager. Anything unreadable counts as multiplayer.
using System;
using KingArt.Application;
using KingArt.BattleLib;
using KingArt.GameLib;

namespace Dow4Shared
{
    internal static class SinglePlayer
    {
        // Null when every source reads single player, else the first source that reads multiplayer or
        // could not be read. loader null = the HUD's ILoadingManager reference. simAfterBattleStarts:
        // ask only the loading manager while Battle.Instance is null, for a caller that also runs during
        // loading, before the battle exists (Campaign Colours resolves schemes while prewarming models).
        // The Game and the simulation write their flags when a battle is set up and never clear them, so
        // until then they still describe the previous match. Once the battle exists all three must agree.
        internal static string WhyNot(Game game, ILoadingManager loader = null, bool simAfterBattleStarts = false)
        {
            bool loading;
            try { loading = simAfterBattleStarts && Battle.Instance == null; }
            catch (Exception e) { return $"Battle.Instance unreadable ({e.GetType().Name}: {e.Message})"; }

            try { if (game == null) return "no Game"; if (!loading && game.IsMultiplayerGame) return "Game.IsMultiplayerGame"; }
            catch (Exception e) { return $"Game.IsMultiplayerGame unreadable ({e.GetType().Name}: {e.Message})"; }

            try { if (!loading && Battle.IsMultiplayerGame) return "Battle.IsMultiplayerGame"; }
            catch (Exception e) { return $"Battle.IsMultiplayerGame unreadable ({e.GetType().Name}: {e.Message})"; }

            try
            {
                loader ??= Services.Get(KingArt.Ui.Public.MVVM.Util.UiHudUtil._loadingManagerReference);
                if (loader == null) return "no loading manager";
                if (loader.IsMultiplayer) return "ILoadingManager.IsMultiplayer";
            }
            catch (Exception e) { return $"ILoadingManager.IsMultiplayer unreadable ({e.GetType().Name}: {e.Message})"; }
            return null;
        }
    }
}
