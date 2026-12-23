BATTLE BREAKDOWN {VERSION}
By {AUTHOR}

See who killed what, with which unit and which ability, while you play a Last
Stand run and after it ends.

WHAT IT SHOWS
* Players: kills, whole squads wiped out, damage dealt and taken, losses and
  heroes downed, for everyone on your side and for the waves. Your side's
  players have their commander in brackets.
* Units: the same numbers for each type of unit, with the player it belongs to.
* Abilities: kills by ability and by weapon, with the player and each one's
  share.
* Enemies: what you killed, how much damage it took and how much it did.
* Waves: time, kills, damage and losses for each wave, as a table or a chart.
  The table has each wave's total and, under it, each player's part with
  their share of that wave's damage.
* Compare: two runs next to each other.
* Earlier: your saved reports.
The button on the right shows everyone, one player, the players only or the
AI only. In Last Stand the AI is the waves. On Players it picks between
players and AI, players only and AI only.

SORT, FILTER AND GROUP
* Click a column to sort by it. Click again to turn the order round, and a
  third time to go back.
* Units, Abilities and Enemies have filters: infantry, vehicles, monsters,
  heroes or buildings, and light, medium or heavy. The classes are the game's
  own unit tags. Light is bikes and cavalry. Heavy is heavy infantry and
  walkers. Medium is the other infantry and vehicles.
* The button on the right groups the table by type or by class, with a total
  for each group. Abilities can also be grouped by the unit that used them.
* Copy, next to Close, puts the table you see on the clipboard as text.
* For abilities, type and weight mean the enemy that was killed. So Vehicles
  plus Heavy shows what kills heavy vehicles.

DPS AND NAMES
* The last column of Players and Units is DPS, damage per second. The small
  button at the end of its heading switches what it counts:
  match: since the first hit of that player or unit.
  wave: since the current wave began, in Last Stand.
  60 s: the last 60 seconds, so you see which unit does the work right now.
  Wave and 60 s need the battle running, so a finished report shows match.
* The small button in the name heading of Players, Units, Abilities and
  Enemies switches between the names you see in the game (game) and the codes
  in the game's files (code), for example unit_nec_wraith_claws_tls. With
  codes, variants that share a name get a row each. On Players it changes the
  commander in brackets.
* Both choices are kept for the next battle (DpsColumn and ShowCodes).

EARLIER REPORTS AND COMPARING
* Earlier lists your saved reports, the newest first. Open shows one in the
  same tables. In the main menu the report key opens this list.
* Compare puts a saved report next to the one on the screen: totals, rates,
  damage by unit and kills by ability, for the whole team or only for you.
* It also works during a battle, against an earlier run. The choice stays until
  you press Stop comparing or close the game.
* Show chart, under Waves, draws kills and damage per wave. Point at a wave to
  see its numbers. While you compare, the other run's bars are next to yours.
* With several players each bar is split by player, in the colour the game
  gave that player. Colours, below the chart, switches to colours chosen for
  colour blindness. Patterns adds stripes and dots, so the parts also differ
  without colour.

THE STRIP
The line with the running totals at the top of the screen. The bottom row of
the report sets its shape, width, height and opacity; you see the change at
once. The font follows the size, and a narrow,
tall strip puts its numbers below each other. Text never gets too small or too
faint to read: a strip too small for it is drawn a little larger.

STRIP, BUTTON OR NOTHING
"Show" in the bottom row of the report picks what you see. Button puts a small
BB beside the game's menu button; point at it for the running totals, click it
for the report. It turns gold when a report is ready. Ctrl+F11 always works.

YOUR DAMAGE PER SECOND
* The strip shows your own damage per second over the last 10 seconds, for
  example "1,240 dps". Nobody else's damage is in that number.
* An arrow up means more than a tenth above your average while fighting, an
  arrow down more than a tenth below. No arrow: about average. It starts after
  30 seconds of fighting.
* "While fighting" leaves out the quiet time: only seconds with a hit of yours
  in the 10 seconds before them count. Breaks between waves do not pull the
  average down.
* The line above the Players table shows that average and your best 10 seconds,
  with the wave and the unit that did most of it.
* "Dps" on the bottom row of the report switches it off and on.

It only reads what the game tells its own screens. It gives no orders and
changes nothing in the battle.

HOW IT COUNTS
* Kills are single enemies: each model, vehicle or building. Squads counts a
  squad once, when its last member dies.
* Kills per minute and DPS on match count from the first kill or hit of that
  player or unit, so joining late or buying a unit late is no handicap. They
  are averages over all that time, breaks between waves included. For what
  happens right now, use the strip or set DPS to 60 s.
* DPS on wave and on 60 s divides by at least 10 seconds, so one early hit is
  no record.
* Only damage to enemies counts. Damage you do to your own side does not.
* The game does not say which ability caused a hit, only which one caused a
  death. So there are kills by ability, but no damage by ability.
* A kill belongs to the player and unit that killed that enemy, and a squad to
  whoever killed its last member.
* The game's own result screen counts differently: squads plus vehicles, to
  whoever hit the squad last, without kills by buildings.
* When the game names neither an ability nor a weapon, the kill is under the
  unit that made it, with how it was done: melee, ranged, area damage or damage
  over time. If even that is missing, it says "(cause not named)".
* Weapons have no display name in the game, so they show a readable form of
  their code.
* A report starts when you enter the battle. For a loaded save, that is the
  moment you load it.

REQUIREMENTS
* Dawn of War IV on Windows (Steam). Built for version 1.0.8, build
  7153.120364.
* DoW4 BepInEx Pack (BepInEx 6 IL2CPP be.793), Nexus mod 2:
  https://www.nexusmods.com/warhammer40000dawnofwariv/mods/2
  Launch the game once after installing it, then quit.
* Optional: DoW4 MCM (Nexus mod 32) for an in-game settings menu (main menu,
  MODS).

INSTALL
Quick
1. Install the DoW4 BepInEx Pack and start the game once.
2. Extract this ZIP into the game folder (the one with DawnOfWar4.exe and
   BepInEx).
3. Start the game and play Last Stand. DoW4 MCM is optional.

Detailed
1. Close the game.
2. Open the inner DawnOfWar4 folder (the one with DawnOfWar4.exe and
   BepInEx). In Steam: right-click Dawn of War IV, Manage > Browse local
   files.
3. Extract this ZIP there and merge the BepInEx folder.
4. Confirm BepInEx\plugins\BattleBreakdown\BattleBreakdown.dll exists.
5. Start the game. BepInEx\LogOutput.log should show
   "Battle Breakdown {VERSION} loaded".
To update, close the game and extract the new ZIP over the old one. Your
settings and saved reports are kept.
With DoW4 MCM: install DoW4 MCM (Nexus mod 32) the same way, before or after
this mod. It adds the in-game settings menu.
Without MCM: nothing else to install. The settings file is created the first
time the game starts with the mod.

CONFIGURE
Quick
* In a battle: click the strip or the BB button, or press Ctrl+F11, to open and close the report. After the battle, Ctrl+F11 opens the last one.
* With DoW4 MCM: main menu, MODS, Battle Breakdown.
* Without MCM: close the game, change values in
  BepInEx\config\dow4.battlebreakdown.cfg with Notepad, save, start the game.

Detailed
With DoW4 MCM: main menu, MODS, Battle Breakdown. Changes save as you make them.
Without MCM: every setting is in BepInEx\config\dow4.battlebreakdown.cfg, a
plain text file created the first time the game starts with the mod.
1. Close the game. The mod reads the file only when the game starts.
2. Open BepInEx\config\dow4.battlebreakdown.cfg in Notepad.
3. Change the value after the = sign. For example, change
   OtherBattles = false to OtherBattles = true.
4. Save the file and start the game.
Delete the file to go back to the defaults.

All settings (cfg section, key, default):
  Report
    Enabled         true      Count kills, damage and losses. Takes effect in
                              the next battle.
    InBattle        Strip     Strip, Button or Hidden: what you see while it
                              counts. Also on the report.
    OpenKey         Ctrl+F11  Ctrl, Shift or Alt plus F1 to F12 or a letter.
                              Empty: no key.
    SaveFile        true      Save each report as a text file.
    OtherBattles    false     Also count campaign, skirmish and conquest
                              battles. Single player only.
    DpsColumn       Match     Match, Wave or Minute: what the DPS column
                              counts. Also in its heading.
    ShowCodes       false     The game's codes in place of the names you see
                              in the game. Also in the name heading.
  Strip (sizes are for a 1920 x 1080 screen and scale with yours)
    DamagePerSecond true      Your own damage per second on the strip. Also on
                              the report.
    Width           560       120 to 900.
    Height          32        24 to 160.
    Opacity         100       0 to 100, of the background. 0 leaves only the
                              text.
  Chart
    ColourBlindColours false  Colours chosen for colour blindness instead of
                              the players' own. Also on the chart.
    Patterns        false     Stripes and dots on the chart's bars. Also on
                              the chart.
  Debug
    VerboseLogging  false     Log each wave.

SAVED REPORTS
Each report is saved in BepInEx\BattleBreakdowns as a text file named after the
date and the map. In Last Stand it is written again at every new wave, so a
crash costs one wave at most. The .report file next to it is what the Earlier
list opens; delete both to remove a report. Both files have the display names
of the players in them. Remove them before you share a file if they would mind.

KNOWN LIMITS
* Kill numbers differ from the game's own result screen, which counts in
  another way (see HOW IT COUNTS). Damage is the same. At the end of a battle
  the log shows both next to each other.
* A few units can still show a readable form of their code instead of their
  name.
* A destroyed building counts for whoever hit it last.

TROUBLESHOOTING
No strip or button? The mod counts only in Last Stand unless you switch on
OtherBattles. Check BepInEx\LogOutput.log for lines from "Battle Breakdown". In
bug reports include the game build and those lines, above all the one that
starts "report done" and the ones that start "check slot". Remove personal
information before sharing logs.

UNINSTALL
Quick
1. Close the game and delete BepInEx\plugins\BattleBreakdown.
2. Optional: delete BepInEx\config\dow4.battlebreakdown.cfg and the folder
   BepInEx\BattleBreakdowns.

Detailed
1. Close the game.
2. Delete the folder BepInEx\plugins\BattleBreakdown.
3. Optional: delete BepInEx\config\dow4.battlebreakdown.cfg (your settings) and
   the folder BepInEx\BattleBreakdowns (your saved reports). Keep them if you
   may reinstall.
With DoW4 MCM: MCM stores nothing for this mod beyond that cfg file. Battle
Breakdown drops off the MODS list. Keep MCM installed if other mods use it.
Without MCM: nothing else to remove.
The mod writes nothing to your saves or game files.

CHANGES
0.5.0
* Changed: damage per minute is now damage per second (DPS), on Players, Units
  and Compare.
* New: the DPS heading switches between match (since the first hit), wave
  (this wave so far) and 60 s (the last minute). It replaces the column
  "Last 60 s", and Players has it too.
* New: the name heading switches between the names you see in the game and the
  game's codes.
* New: the AI's last minute is counted too, so AI only shows its DPS.
* Fixed: a player name made only of emoji or symbols showed blank in the
  tables and charts. It now reads Ally or Opponent, with the commander.
0.4.0
* New: the Waves table shows each wave's total and, under it, each player's
  part with their share of the wave's damage, so you can compare players
  wave by wave.
* New: with several players, each bar of the wave chart is split by player, in
  the player's own colour, with a legend.
* New: Colours on the chart switches to colours chosen for colour blindness.
  Patterns adds stripes and dots, so the parts differ without colour. Both
  also in DoW4 MCM.
* New: the commander of each player is in brackets after the name, for example
  "Name (Captain)".
* New: the button on the right shows everyone, one player, the players only or
  the AI only. In Last Stand the AI is the waves.
0.3.0
* New: choose what you see during a battle: the strip, a small BB button
  beside the game's menu button, or nothing. Set it on the report or in DoW4
  MCM. A strip you had switched off stays hidden.
* New: the strips and buttons of Battle Breakdown and Aggressive Automations
  make room for each other, and only one panel is open at a time.
* Changed: without another strip above it, the strip sits at the very top.
0.2.0
* New: your own damage per second over the last 10 seconds on the strip, with
  an arrow when it is above or below your average while fighting.
* New: the Units table shows the damage of the last 60 seconds during a battle.
* New: the report names your best 10 seconds, with the wave and the unit.
* Changed: the strip is wider by default (560 instead of 460) to fit the new
  number. A width you already have is kept.
0.1.3
* First public release.

CREDITS
Created by {AUTHOR} with AI coding assistance. Uses BepInEx and Harmony.
No game assets or game assemblies are bundled. MIT licence (LICENSE.txt).
