EASY ECON {VERSION}
By {AUTHOR}

Builds and upgrades your income for you in single-player battles. When you
hold a resource point, the mod builds your faction's requisition building on
it, then its two upgrade tiers, and the three power generator tiers, as soon
as you can afford each one. It uses the same order the HUD's upgrade buttons
send, so the game charges the normal price and nothing is free.

Covers all four factions: Space Marines (Listening Post), Adeptus Mechanicus,
Orks and Necrons (Requisition and Power, or Dominion for Necrons). Turrets,
defences and production buildings are never bought.

For Necrons it also places Convergences of Dominion. It looks along the edge
of your Power Matrix, lets the game check each spot the way the build cursor
does, and builds where it covers the most new ground. Spots closer to your
Tomb Citadel win when the new ground is similar. Convergences come first: while
a good spot is open, upgrades that cost Dominion wait.

NEW IN 0.4.0
* Right-click an income upgrade, a generator or the Convergence button to
  switch automatic buying of it on or off for all your buildings. What the mod
  buys glows like an ability on autocast.

NEW IN 0.3.2
* Necrons: Convergences of Dominion are placed for you, ahead of every other
  purchase. Set how much new ground a spot must cover, how many may stand, and
  how far to stay from enemies, or turn it off.

NEW IN 0.2.2
* The on/off hotkey now works while paused and catches short taps. It only
  switches the mod for this session and no longer changes the saved Enabled
  setting, which stays the starting state.
* Less work per check: the buying rules are read once when you change them,
  and probe lines are written only with ProbeOnly or VerboseLogging on.
* "Waiting" and price lines are logged again in each new battle.

NEW IN 0.2.1
* Stricter single-player check: three separate multiplayer flags must all say
  single player, and the mod waits until the game it sees belongs to the
  battle that is running. If any check cannot be read, it stays off.
* The "waiting" log line now uses the game's own net income per second for
  its estimate.

NEW IN 0.2.0
* Separate reserves for Requisition, Power and Dominion: the amount of each
  resource to keep in the bank after a purchase.
* Buying is on by default. Earlier builds only logged in probe mode.

REQUIREMENTS
* Dawn of War IV on Windows (Steam). Built for version 1.0.8
  (build 7153.120364, Steam build 27447005); economy tested on 1.0.6.
* DoW4 BepInEx Pack (BepInEx 6 IL2CPP be.793), Nexus mod 2:
  https://www.nexusmods.com/warhammer40000dawnofwariv/mods/2
  Launch the game once after installing it, then quit.
* Optional: DoW4 MCM (Nexus mod 32) for an in-game settings menu (main menu,
  MODS). 0.5.2 or later on Hotfix 1.0.6.

INSTALL
Quick
1. Install the DoW4 BepInEx Pack and start the game once.
2. Extract this ZIP into the game folder (the one with DawnOfWar4.exe and
   BepInEx).
3. Start the game. DoW4 MCM is optional.

Detailed
1. Close the game.
2. Open the inner DawnOfWar4 folder (the one with DawnOfWar4.exe and
   BepInEx). In Steam: right-click Dawn of War IV, Manage > Browse local
   files.
3. Extract this ZIP there and merge the BepInEx folder.
4. Confirm BepInEx\plugins\AutoEconomy\AutoEconomy.dll exists.
5. Start the game. BepInEx\LogOutput.log should show
   "Easy Econ {VERSION} loaded".
To update, close the game and extract the new ZIP over the old one. Your
settings are kept.
With DoW4 MCM: install DoW4 MCM (Nexus mod 32) the same way, before or after
this mod. It adds the in-game settings menu.
Without MCM: nothing else to install. The settings file is created the first
time the game starts with the mod.

CONFIGURE
Quick
* With DoW4 MCM: main menu, MODS, Easy Econ.
* Without MCM: close the game, change values in
  BepInEx\config\dow4.autoeconomy.cfg with Notepad, save, start the game.
In battle, Ctrl+F9 turns the mod on and off.

Detailed
With DoW4 MCM: main menu, MODS, Easy Econ. Changes save as you make them and
apply right away. Enabled is whether the mod starts on. Ctrl+F9 switches the
mod on or off until you quit the game; it does not change the saved Enabled
setting.
Without MCM: every setting is in BepInEx\config\dow4.autoeconomy.cfg, a plain
text file created the first time the game starts with the mod.
1. Close the game. The mod reads the file only when the game starts.
2. Open BepInEx\config\dow4.autoeconomy.cfg in Notepad.
3. Find the section in [brackets] and the key from the table below, and
   change the value after the = sign. For example, under [Spending] change
   ReservePower = 0 to ReservePower = 100 to always keep 100 Power. The
   comment above each line shows the default.
4. Save the file and start the game.
Delete the file to go back to the defaults.

All settings (cfg section, key, default):
  General
    Enabled             true      Starting state; Ctrl+F9 does not change it.
    ToggleHotkey        Ctrl+F9   Ctrl/Shift/Alt plus F1-F12 or a letter.
    RightClickGlow      true      The glow on what the mod buys.
    ProbeOnly           false     Log the options without buying anything.
  Spending
    ReserveRequisition  0         Requisition to keep after a purchase.
    ReservePower        0         Power to keep after a purchase.
    ReserveDominion     0         Dominion to keep after a purchase (Necrons).
    IntervalTicks       10        Simulation ticks between passes.
  Convergence (Necrons)
    BuildConvergences   true      Place Convergences of Dominion for you.
    MinNewGround        30        Skip spots where less than this percentage
                                  of the new circle is ground your Matrix does
                                  not cover yet. The best spots have 55 to 60.
    MaxConvergences     20        Stop while this many stand, counting your
                                  own. Range 0 to 60.
    AvoidEnemyRange     45        Distance to keep from enemies you can see.
                                  0 ignores enemies.
  Filter
    IncludePatterns     *_listeningpost*,*_powergenerator*
    ExcludePatterns     *turret*,*defen*,*weapon*,*shield*,*bunker*
      Upgrade identifiers to buy and never to buy, comma separated, *
      wildcards, case insensitive. An upgrade you switch off with a
      right-click is added to ExcludePatterns by its full name.
  Debug
    VerboseLogging      false     Log each purchase and skipped option.
    DumpUpgradeTable    false     Write every structure upgrade option to
                                  BepInEx\AutoEconomy-upgrades.tsv once per
                                  launch.

Reserves default to 0 on purpose: income upgrades pay for themselves, and
holding money back delays the income that would refill it. Raise a reserve if
you want the mod to leave room for reinforcements or units.

USE
Capture resource points as usual. Ctrl+F9 turns the mod on and off during a
battle, until you quit the game.

Right-click a listening post, one of its tiers, a generator or the Convergence
button to switch automatic buying of it on or off. A glow means the mod buys it.
The choice counts for all your buildings and is kept for later battles.
Left-click still buys one thing once. If Aggressive Automations is installed,
it does this instead.

SINGLE-PLAYER ONLY
The mod acts only in a running battle that the game, the simulation and the
loading screen all report as single player, and only once the game it reads
belongs to that battle. If it cannot read one of these, it does nothing.

KNOWN LIMITS
* It only buys on points you own when the pass runs. A point the enemy takes
  mid-order is dropped and logged.
* The game sometimes refuses the first order on a just-captured point; the mod
  retries after a short wait.
* What a Convergence earns depends on the map. The game divides the ground it
  adds by the size of the map and by the number of players on your team, so
  large maps and team games pay less for each one.
* The game caps Dominion from Matrix coverage. Once new ground pays less than
  half of what it did, building pauses and upgrades may spend. It resumes if
  you lose ground.
* Only Convergences are placed. Tomb Pylons, which start a new patch of
  Matrix, are yours to place.
* After a Convergence is destroyed the mod stays away from that spot for a
  while.
* A game update can break the hooks; re-test after updating.

TROUBLESHOOTING
Turn on VerboseLogging and check BepInEx\LogOutput.log for lines from
"Easy Econ". Each point logs once what it is waiting for, with an estimate
from your net income. "gate closed" lines say why the mod is not acting. In bug reports include the game build, your faction and
those lines. Remove personal information before sharing logs.

UNINSTALL
Quick
1. Close the game and delete BepInEx\plugins\AutoEconomy.
2. Optional: delete BepInEx\config\dow4.autoeconomy.cfg to remove your
   settings.

Detailed
1. Close the game.
2. Delete the folder BepInEx\plugins\AutoEconomy.
3. Optional: delete BepInEx\config\dow4.autoeconomy.cfg. Keep it if you may
   reinstall and want your settings back.
With DoW4 MCM: MCM stores nothing for this mod beyond that cfg file. Easy
Econ drops off the MODS list. Keep MCM installed if other mods use it.
Without MCM: nothing else to remove.
Easy Econ writes nothing to your saves or game files. Buildings it bought in
a battle stay, the same as buildings you bought yourself.

CHANGES
0.4.0
* Right-click an income upgrade, a generator or the Convergence button to
  switch automatic buying of it on or off for all your buildings. What the mod
  buys glows like an ability on autocast.
* Fixed: an upgrade that still needs a higher tier is bought as soon as it
  unlocks. The wait could run to minutes after a few refused orders.
0.3.2
* Necrons: places Convergences of Dominion at the edge of the Power Matrix,
  ahead of every other purchase, with settings for least new ground, how many
  and distance from enemies.
0.2.2
* The toggle hotkey switches it on and off for the session; Enabled stays
  your saved start state. Works while paused.
* Less work per pass; log lines reset each battle.
* Includes the 0.2.1 changes below (first upload since 0.2.0).
0.2.1 (not released)
* Same strict single-player check as Cheeky Cheats; anything uncertain
  leaves it off.
* Income estimate uses the game's own net income figure.
0.2.0
* First release on Nexus as Easy Econ.
* Separate reserves for Requisition, Power and Dominion.
* Buys by default with a quiet log (probe and verbose logging off).
* Settings grouped in DoW4 MCM: Auto Economy, Reserves, Buying rules, Debug.
* Earlier 0.1.x builds were development builds: probe mode, order
  confirmation, all four factions, replaced-point handling and price checks.

CREDITS
Right-click to switch automatic buying, shown by the autocast glow, is an idea
from Auto Upgrade - Right-Click Autocast by obuw83 (Nexus mod 107). The code
here is our own.
Created by {AUTHOR} with AI coding assistance. Uses BepInEx and Harmony.
No game assets or game assemblies are bundled. MIT licence (LICENSE.txt).
