// Just enough of the game's types to run the real Shared/SinglePlayer.cs without the game.
namespace KingArt.Application { interface ILoadingManager { bool IsMultiplayer { get; } } }
namespace KingArt.BattleLib
{
    sealed class Battle
    {
        internal static Battle Instance;
        internal static bool IsMultiplayerGame;
    }
}
namespace KingArt.GameLib { sealed class Game { internal bool IsMultiplayerGame; } }
namespace KingArt.Ui.Public.MVVM.Util { static class UiHudUtil { internal static KingArt.Application.ILoadingManager _loadingManagerReference; } }
namespace Dow4Shared { static class Services { internal static T Get<T>(T value) => value; } }
sealed class FakeLoader : KingArt.Application.ILoadingManager { public bool IsMultiplayer { get; set; } }
