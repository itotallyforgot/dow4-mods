ARTIFICIAL COLOURS {VERSION}
By {AUTHOR}

A companion for Artificial Conquest. It lets you choose the colours (Army
Painter scheme) of every army in Artificial Conquest battles: your own army,
the computer-controlled enemies and any AI allies on your team.

For each of those three groups there is one setting per faction (Space
Marines, Orks, Necrons, Adeptus Mechanicus, Imperial Guard). Choose one of:
* Default: leave it to Artificial Conquest (its subfaction scheme, or for
  your army its "Use painter preset" setting). This is what you get without
  this mod.
* Army Painter selection (your army only): the scheme you selected for that
  faction in Army Painter, the one skirmish uses.
* Random: any scheme of that faction, presets included.
* Random (my schemes): only schemes you saved or made in Advanced mode.
* Any saved scheme of that faction by name. The game's built-in schemes are
  marked "(preset)".

Random enemies and allies keep their pick for the whole campaign. Your own
army gets a new random pick every battle. An enemy of your own faction never
gets your Army Painter selection at random when another scheme is
available, so you can tell your army apart.

It does not modify Artificial Conquest's files, the game's files, your saves
or your schemes. It only reads Artificial Conquest's pending battle order and
its save list. It does nothing in co-op, skirmish or multiplayer, and the
campaign map holograms keep Artificial Conquest's colours.

REQUIREMENTS
* Dawn of War IV on Windows (Steam).
* DoW4 BepInEx Pack (BepInEx 6 IL2CPP be.793), Nexus mod 2:
  https://www.nexusmods.com/warhammer40000dawnofwariv/mods/2
  Launch the game once after installing it, then quit.
* Artificial Conquest (Nexus mod 46). Built against 1.17.0. Without it the
  mod loads, says so in the log, and changes nothing.
* DoW4 MCM (Nexus mod 32), to change the settings in game:
  https://www.nexusmods.com/warhammer40000dawnofwariv/mods/32
  Without MCM, edit the config file instead (see CONFIGURE).

INSTALL
Quick
1. Install the DoW4 BepInEx Pack, Artificial Conquest and DoW4 MCM.
2. Extract this ZIP into the game folder (the one with DawnOfWar4.exe and
   BepInEx).
3. Start the game and open MODS, Artificial Colours.

Detailed
1. Close the game.
2. Open the inner DawnOfWar4 folder (the one with DawnOfWar4.exe and
   BepInEx). In Steam: right-click Dawn of War IV, Manage > Browse local
   files.
3. Extract this ZIP there and merge the BepInEx folder.
4. Confirm BepInEx\plugins\ArtificialColours\ArtificialColours.dll exists,
   next to Artificial Conquest's BepInEx\plugins\KronusBridge folder.
5. Start the game. BepInEx\LogOutput.log should show "Artificial Colours
   {VERSION} loaded".
To update, close the game and extract the new ZIP over the old one. Your
settings and random picks are kept.
With DoW4 MCM: install DoW4 MCM (Nexus mod 32) the same way, before or after
this mod. It adds the settings menu.
Without MCM: nothing else to install. The settings file is created the first
time the game starts with the mod.

CONFIGURE
Quick
With DoW4 MCM: main menu, MODS, Artificial Colours. Pick a value in each
dropdown under Your army, AI allies and Enemies. The next Artificial Conquest
battle uses them.
Without MCM: close the game, change values in
BepInEx\config\dow4.artificialcolours.cfg with Notepad, save, start the game.

Detailed
* The scheme lists fill in once the main menu has loaded. A scheme you save
  in Army Painter during the session shows up within about 10 seconds.
* If a chosen scheme is renamed or deleted, that setting reads as Default.
* A battle uses the settings at the moment it starts, so changes made during
  a battle show from the next one.
* Settings are stored in BepInEx\config\dow4.artificialcolours.cfg, one line
  per group and faction. The value is the dropdown text (Default, Army
  Painter selection, Random, Random (my schemes), or the scheme's name). You
  can edit it with the game closed.
* Random picks are stored per campaign in
  BepInEx\config\dow4.artificialcolours.picks.json. Delete it with the game
  closed to roll new random colours.

USE
Play Artificial Conquest as usual. In each campaign battle your army, the
enemies and any AI allies wear the schemes you chose.

COMPATIBILITY AND TESTING
Seen in game with Artificial Conquest 1.17.0: your army in its Army Painter
selection and in a named scheme, and enemy Space Marines in a named custom
scheme, across four campaign battles including a battle with two enemy
armies.
Astartes Overhaul: works alongside it. Its chapter presets show up in the
lists like any other scheme.
Campaign Colours and Conquest Colours: all three can stay installed. Each
only acts in its own kind of battle.

TROUBLESHOOTING
If colours do not change, check BepInEx\LogOutput.log for lines from
"Artificial Colours". Each battle logs one line per army, for example
"slot 2 (enemy, Space Marines) wears ...". In bug reports include the game
build, the Artificial Conquest version and those log lines. Remove personal
information before sharing logs.

UNINSTALL
Quick
1. Close the game and delete BepInEx\plugins\ArtificialColours.
2. Optional: delete the two dow4.artificialcolours files in BepInEx\config.

Detailed
1. Close the game.
2. Delete BepInEx\plugins\ArtificialColours.
3. Optionally delete BepInEx\config\dow4.artificialcolours.cfg and
   BepInEx\config\dow4.artificialcolours.picks.json.
With DoW4 MCM: MCM stores nothing for this mod beyond that cfg file.
Without MCM: nothing else to remove.
Armies go back to Artificial Conquest's colours and your campaigns carry on.

CHANGES
0.1.6
* Fixed: units could lose your chosen colours in an Artificial Conquest
  battle started after a Last Stand or other multiplayer match.
0.1.1 (not released)
* Built-in schemes show their real names (Blood Ravens, Szarekhan Dynasty)
  instead of codes. Schemes saved without a name show as "Unnamed scheme".
* A chosen scheme whose name ends in a space is no longer reset to Default
  the next time the game starts.
* Settings from 0.1.0 are carried over.
0.1.0: First release.

LICENSE
MIT. See LICENSE.txt.
