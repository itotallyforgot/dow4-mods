# Dawn of War IV mods by Kalabaster

Source code of my BepInEx plugins for Warhammer 40,000: Dawn of War IV. Every release on Nexus Mods is built from a
tagged commit here, and the same zip is attached to the matching GitHub release with its SHA-256.

| Mod | Folder |
|---|---|
| [Aggressive Automations](https://www.nexusmods.com/warhammer40000dawnofwariv/mods/91) | `AggressiveAutomations` |
| [Easy Econ](https://www.nexusmods.com/warhammer40000dawnofwariv/mods/66) | `AutoEconomy` |
| [Battle Breakdown](https://www.nexusmods.com/warhammer40000dawnofwariv/mods/93) | `BattleBreakdown` |
| [Painter Pivots](https://www.nexusmods.com/warhammer40000dawnofwariv/mods/45) | `ArmyPainterStyleJump` |
| [Campaign Colours](https://www.nexusmods.com/warhammer40000dawnofwariv/mods/44) | `CampaignArmyPainter` |
| [Conquest Colours (optional file of Campaign Colours)](https://www.nexusmods.com/warhammer40000dawnofwariv/mods/44) | `ConquestColours` |
| [Artificial Colours (optional file of Campaign Colours)](https://www.nexusmods.com/warhammer40000dawnofwariv/mods/44) | `ArtificialColours` |

Each folder has the plugin's README with install, settings and uninstall steps. Folders ending in `.Checks` are console
tests for the parts that do not need the game.

## Check that a download is the published build

1. Open the release on this repository's Releases page whose tag names the mod and version, for example
   `aggressive-automations-v0.7.0`.
2. Compare the SHA-256 of the zip you downloaded from Nexus with the one in the release's `.sha256` file. In
   PowerShell: `Get-FileHash .\AggressiveAutomations-0.7.0.zip`. The same number means the same file.

## Rebuild it yourself

The build is reproducible: the same source and the same game version give a byte-identical DLL on any machine.

1. Install the [.NET 8 SDK](https://dotnet.microsoft.com/download), the game, and the
   [DoW4 BepInEx Pack](https://www.nexusmods.com/warhammer40000dawnofwariv/mods/2). Start the game once, so that
   BepInEx creates `BepInEx\interop` from your copy of the game.
2. Check out the release's tag, then build the plugin, with the folder that holds `DawnOfWar4.exe`:

       dotnet build -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\DawnOfWar4\DawnOfWar4"

3. Compare the SHA-256 of `bin\Release\net6.0\<Plugin>.dll` with the DLL line of the release's `.sha256` file.

The game's own files and the ones BepInEx makes from them are not in this repository: they belong to the game's
makers. A different game version can give a different DLL; each release names the game version it was built for.

## What the plugins do not do

They make no network connections, start no programs and load no native code. They write files only inside the
BepInEx folder: their settings and their own reports, such as Battle
Breakdown's match records. Painter Pivots edits Army Painter schemes, which
the game saves as usual. No game files or saved games are changed. The code is here to check all of that.

## License

MIT, see LICENSE. Uses BepInEx and Harmony.
