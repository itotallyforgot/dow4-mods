AGGRESSIVE AUTOMATIONS {VERSION}
By {AUTHOR}

One place to automate what you would otherwise click over and over in
single-player battles, paid from one shared bank. You set one reserve for all
jobs, and a higher one for a single job if you want.

WHAT IT DOES
* Economy: builds your faction's income building on every point you hold,
  buys its tiers and adds the power generators. All four factions.
* Convergences (Necrons): places Convergences of Dominion where each covers
  the most new ground. They come first within Economy.
* Auto-cast: new units and newly gained abilities start with autocast on.
  Charges, targeted abilities, weapons, buffs and healing each have their
  own switch. Retreat is never touched.
* Auto-reinforce: squads replace losses by themselves. It pauses close to your
  reserve and starts again above it.
* Upgrades: pick an upgrade once for a unit type and other squads of that type
  get the same one. Upgrades that only add models, such as More Models or a
  squad leader, are bought from the start. Where you have a choice, the mod
  waits for yours. Building upgrades are bought once you right-click them.
* Research: the mod starts the topics in your research list when a building is
  free, then the rest that costs no resources. In the current game that is all
  research. You set the order and switch off what you do not want.
* Right-click: switch any of this on or off on the game's own buttons. What
  the mod buys by itself glows like an ability on autocast.

Normal costs and build times. It does not move, aim or retreat your units,
and does not build production or defences. Single player only.

RIGHT-CLICK
Right-click one of these buttons in a battle. A glow means: the mod does it by
itself. A short note says what you switched.
* A unit's upgrade: for every squad of that unit type.
* A building's upgrade, such as a turret or a production building's: for every
  building that has it. If a slot offers several, one at a time.
* A listening post, its tiers and the power generators: for every point. This
  goes before the three switches under Economy.
* A research topic: the same as On / Off in the research list.
* The Convergence button (Necrons): the same as its switch under Economy.
* An ability: the game's own autocast switch. The mod follows it, also for
  reinforcement.
What you switch here is kept for later battles. Left-click still buys one
thing once. You can turn the glow off; right-click works without it.

THE BANK
Global reserve: an amount each for Requisition, Power and Dominion. No job
spends below it. You can still spend all of it yourself.

Reserve per job: Economy, Convergences, Auto-reinforce, Upgrades and
Research can each keep more than that. The higher of the two numbers counts,
so a job's own number never takes it below the global reserve. 0 means: only
the global one. For example, with 100 Requisition for all jobs and 400 for
Upgrades, the economy spends down to 100, and upgrades are bought only while 400
stay in the bank. A job that waits because of its own higher number holds nothing
back from the others.

Auto-reinforce is paid by the game itself, not by the mod. The mod pauses it
while one more model still fits. Several squads that reinforce at the same
moment can still take the bank slightly below the reserve. Its own number
counts for every ability that costs resources.

Reserve starts (both kinds): right away, or after the opening (every point you
hold has its first income building and, for Necrons, 6 Convergences stand).

Who spends first: Economy first, Army first or Take turns. A job that is
saving for something keeps that amount back from the jobs behind it.

Least gain per Convergence: in Dominion per minute. Each new Convergence adds
less than the last. Below this one is not built and the Dominion stays for
other jobs or for you. Good spots add about 1.5 in a two against two battle,
less on big maps and in big teams, so lower it there. 0 switches it off.

THE RESEARCH LIST
In a battle, open the quick settings and press "Set the order" beside
Research. The list shows every topic the buildings of your faction offer.
* On / Off: topics that are on are researched, from top to bottom. Topics that
  cost no resources start out on, behind the ones you put in order. Switch
  "Take what is free" off to research only your own list.
* Up, Down and Top change the order. A topic you move joins your own list.
* Order: flexible. When the next topic is not available or too expensive yet,
  a later one can go first.
* Order: strict. Nothing behind the next topic starts until it has started.
  Topics that you cannot research in this battle are skipped. Free topics
  outside your list wait until the list is done.
Each faction has its own order. It is kept for all later battles.

YOUR HAND WINS
Switch an ability off on a unit and the mod leaves it off. New units of that
type start with it off too. Cancel an upgrade the mod bought and it stays
cancelled for that squad. Cancel a research and it is switched off in the
list until you start it yourself or switch it on again. "Forget everything"
clears what it has learnt: picks, right-clicks and the research list.

OTHER MODS
* Easy Econ: its settings are carried over on the first launch. If both are
  installed, this mod does the work and holds Easy Econ off.
* Auto Cast by Default, Auto Upgrade Units: if one is installed, the matching
  part here stays off, so nothing is done twice.
* Auto Upgrade - Right-Click Autocast: this mod now does the same job. With
  both installed a right-click can reach both, so use one of the two.

REQUIREMENTS
* Dawn of War IV on Windows (Steam). Tested on version 1.0.8 (build
  7153.120364, Steam build 27447005).
* DoW4 BepInEx Pack (BepInEx 6 IL2CPP be.793), Nexus mod 2:
  https://www.nexusmods.com/warhammer40000dawnofwariv/mods/2
  Launch the game once after installing it, then quit.
* Optional: DoW4 MCM (Nexus mod 32) for the full settings menu (main menu,
  MODS).

INSTALL
Quick
1. Install the DoW4 BepInEx Pack and start the game once.
2. Extract this ZIP into the game folder (the one with DawnOfWar4.exe and
   BepInEx).
3. Start the game and play a skirmish or a campaign mission. DoW4 MCM is
   optional.

Detailed
1. Close the game.
2. Open the inner DawnOfWar4 folder (the one with DawnOfWar4.exe and
   BepInEx). In Steam: right-click Dawn of War IV, Manage > Browse local
   files.
3. Extract this ZIP there and merge the BepInEx folder.
4. Confirm BepInEx\plugins\AggressiveAutomations\AggressiveAutomations.dll
   exists.
5. Start the game. BepInEx\LogOutput.log should show
   "Aggressive Automations {VERSION} loaded".
6. Start a battle. A small strip at the top of the screen says what the mod
   is doing. You can have a button beside the game's menu button instead.
To update, close the game and extract the new ZIP over the old one. Your
settings and what it has learnt are kept.
With DoW4 MCM: install DoW4 MCM (Nexus mod 32) the same way, before or after
this mod. It adds the full settings menu.
Without MCM: nothing else to install. The battle strip has the most used
settings. The settings file is created the first time the game starts with
the mod.

CONFIGURE
Quick
* In a battle: click the strip at the top of the screen, or the AA button
  beside the game's menu button, for the quick settings.
* "Show" in the quick settings picks what you see: strip, button or nothing.
* "Strip distance from the top" moves the strip down, for missions that show
  their progress there.
* "Set the order" beside Research opens the research list.
* With DoW4 MCM: main menu, MODS, Aggressive Automations.
* Without MCM: close the game, change values in
  BepInEx\config\dow4.aggressiveautomations.cfg with Notepad, save, start
  the game.
Keys in a battle:
  Ctrl+F9   everything off and on, for this session
  Ctrl+F10  hide and show the strip or button
  Ctrl+F6   auto-cast off and on
  Ctrl+F7   auto-reinforce off and on; off stops the squads using it

Detailed
With DoW4 MCM: main menu, MODS, Aggressive Automations. Changes save as you
make them.
Without MCM: every setting is in BepInEx\config\dow4.aggressiveautomations.cfg,
a plain text file created the first time the game starts with the mod.
1. Close the game. The mod reads the file only when the game starts.
2. Open BepInEx\config\dow4.aggressiveautomations.cfg in Notepad.
3. Find the section in [brackets] and the key from the list below, and
   change the value after the = sign. For example, under [Bank] change
   Power = 0 to Power = 100 to always keep 100 Power.
4. Save the file and start the game.
Delete the file to go back to the defaults. What the mod has learnt is in
dow4.aggressiveautomations.learnt.txt, next to it. "Forget everything"
clears it.

All settings (cfg section, key, default):
  Start
    AutomationsOn            true           The main switch. Ctrl+F9 does not
                                            change it.
    WhoSpendsFirst           Economy first  Economy first, Army first or Take
                                            turns.
    OnOffKey                 Ctrl+F9
    InBattle                 Strip          Strip, Button or Hidden: what you
                                            see during a battle.
    StripFromTop             0              Moves the strip down. 0 to 600; the
                                            screen counts as 1080 high.
    RightClickGlow           true           The glow on what the mod buys.
  Keys (Ctrl, Shift or Alt plus F1 to F12 or a letter; empty: no key)
    StripKey                 Ctrl+F10
    AutoCastKey              Ctrl+F6
    ReinforceKey             Ctrl+F7
  Bank
    Requisition              0              The global reserve.
    Power                    0
    Dominion                 0
    ReserveStarts            Right away     Right away or After the opening.
    LeastGainPerConvergence  0.3            Dominion per minute. 0: off.
  Reserve per job (0: only the global reserve)
    EconomyRequisition       0              Also EconomyPower and
                                            EconomyDominion.
    ConvergencesRequisition  0              Also ConvergencesPower and
                                            ConvergencesDominion.
    ReinforceRequisition     0              Also ReinforcePower and
                                            ReinforceDominion.
    UnitUpgradesRequisition  0              Also UnitUpgradesPower and
                                            UnitUpgradesDominion.
    ResearchRequisition      0              Also ResearchPower and
                                            ResearchDominion.
  Economy
    BuildOnPoints            true           Income building on every point.
    UpgradeTiers             true           Its tiers.
    Generators               true           The power generators.
    Convergences             true           Necrons.
    MostConvergences         20             Stop at this many. 0 to 60.
    LeastNewGround           30             Per cent of the circle that your
                                            Matrix does not cover yet.
    DistanceFromEnemies      45             0 ignores enemies.
  Units
    AutoCastAbilities        true
    AutoReinforce            true
    BuyRememberedUpgrades    true           Upgrades as a whole. Off: none.
    BuySquadSize             true           Upgrades that only add models.
    TakeFree                 true           Research and building upgrades that
                                            cost no resources.
    RepeatResearch           true           Research as a whole. Off: none.
    ResearchOrder            Flexible       Flexible or Strict.
    RememberMyChoices        true           Off stops learning.
    ForgetEverything         false          Clears what it has learnt, then
                                            switches itself off.
  Auto-cast (each counts while AutoCastAbilities is true)
    Charges                  true
    Targeted                 true           Such as grenades.
    Weapons                  true
    Buffs                    true
    HealAndRepair            true
    SwitchOnInSaves          false          Also sets up units in a save you
                                            load.
  Debug
    ProbeOnly                false          Log only, order nothing.
    VerboseLogging           false
    IntervalTicks            10             Simulation ticks between checks.
    OpeningConvergences      6              Necrons: how many end the opening.
    LeastRate                50             Pause Convergences when a spot
                                            pays under this per cent of the
                                            best rate seen. 0: off.
    BuyUpgrades              *_listeningpost*,*_powergenerator*
    NeverBuyUpgrades         *turret*,*defen*,*weapon*,*shield*,*bunker*
    NeverAutoCast            *attach_character*,*reinforcement_area_*
      Identifiers, comma separated, * wildcards.

KNOWN LIMITS
* Some abilities have no autocast in the game itself, for example attaching a
  hero to a squad and some auras. The mod leaves those to you and names each
  one once in the log.
* The game pays for reinforcement directly, so several squads at once can dip
  slightly below your reserve.
* Research: one topic per building at a time. The mod does not fill the
  building's queue.
* Right-click sets one building upgrade for all your buildings, not for one.
* The research list opens only during a battle, and shows the faction you are
  playing. In single player you can pause first.
* With a strict order, a topic that cannot be reached in a battle can hold up
  the rest. The list says which one is next: move it down or switch it off.
* A game update can break the hooks. Test again after updating.

TROUBLESHOOTING
The strip says what the mod is waiting for. For more, check
BepInEx\LogOutput.log for lines from "Aggressive Automations". They say what
was bought, what was refused and why, and how many abilities are automatic.
If one job misbehaves, switch that job off and keep the rest. In bug reports
include the game build, your faction and those lines. Remove personal
information before sharing logs.

UNINSTALL
Quick
1. Close the game and delete BepInEx\plugins\AggressiveAutomations.
2. Optional: delete the two dow4.aggressiveautomations files in
   BepInEx\config to remove your settings and what it has learnt.

Detailed
1. Close the game.
2. Delete the folder BepInEx\plugins\AggressiveAutomations.
3. Optional: delete BepInEx\config\dow4.aggressiveautomations.cfg (your
   settings) and BepInEx\config\dow4.aggressiveautomations.learnt.txt (what
   it has learnt). Keep them if you may reinstall.
With DoW4 MCM: MCM stores nothing for this mod beyond that cfg file. The mod
drops off the MODS list. Keep MCM installed if other mods use it.
Without MCM: nothing else to remove.
The mod writes nothing to your saves or game files. What it bought in a
battle stays, the same as if you had bought it yourself. If Easy Econ is
installed, it works again on its own.

CHANGES
0.7.0
* New: right-click an upgrade, a research topic, a listening post, a generator
  or the Convergence button to switch automatic buying on or off. What the mod
  buys by itself glows like an ability on autocast.
* New: upgrades that only add models to a squad are bought from the start, with
  their own switch ("Buy squad-size upgrades").
* New: research that costs no resources starts by itself after your own list,
  with its own switch ("Take what is free").
* New: building upgrades. Right-click one and every building of yours gets it.
* Changed: the job "Unit upgrades" is now called "Upgrades".
* Fixed: an upgrade that still needs a higher tier or research is bought once it
  unlocks. Squads that had asked for it too early used to miss it for the whole
  battle.
* Fixed: the mod no longer saves up for an upgrade that is still locked, which
  kept resources from your other jobs.
* Fixed: after buying something that needs Waaagh, the next one no longer waits
  a few seconds.
0.6.0
* New: the research list. Set the order yourself, switch single topics on or
  off, and add topics you have never researched. In a battle: quick settings,
  "Set the order" beside Research.
* New: a flexible or a strict research order. Strict waits for the next topic
  before it starts a later one.
* New: move the strip down with "Strip distance from the top", so it does not
  cover mission progress bars.
* Changed: cancelling a research switches it off in the list and keeps its
  place. It used to be forgotten.
0.5.1
* Fixed: a unit upgrade or research topic that costs only Requisition no
  longer waits for Power. One pick short of Power used to hold up every
  pick after it.
* Changed: saving for a price holds back only the resource it is short of,
  so its Requisition stays free for other buys.
0.5.0
* New: research. Research a topic once yourself and the mod starts it for you
  in later battles, in the order you first did them.
* New: research has its own switch and its own reserve. Cancel a topic and the
  mod forgets it.
0.4.0
* New: choose what you see during a battle: the strip, a small AA button
  beside the game's menu button, or nothing. Set it in the quick settings or
  in DoW4 MCM. A strip you had switched off stays hidden.
* New: the strips and buttons of Aggressive Automations and Battle Breakdown
  make room for each other, and only one panel is open at a time.
0.3.0
* New: a reserve per job. Economy, Convergences, Auto-reinforce and Unit
  upgrades can each keep more than the global reserve, set in the battle panel
  or in DoW4 MCM.
* Changed: the reserve you already set is now the global one. No job goes
  below it, whatever its own number says.
* Changed: auto-reinforce pauses while one more model still fits above the
  reserve, so it dips below it less.
0.2.0
* New: Ctrl+F10 hides and shows the battle strip.
* New: Ctrl+F6 switches auto-cast off and on, Ctrl+F7 auto-reinforce.
  Switching auto-reinforce off now stops the squads that were using it.
* New: a switch for each kind of ability (charges, targeted, weapons, buffs,
  heal and repair).
* New: an option to switch abilities on for units in a save you load. Off by
  default.
* Fixed: an ability that an upgrade takes away and gives back is switched on
  again.
* Changed: keys need exactly their own modifiers, so Ctrl+F9 no longer
  answers to Ctrl+Shift+F9.
0.1.0
* First release.

CREDITS
Right-click to switch automatic buying, shown by the autocast glow, is an idea
from Auto Upgrade - Right-Click Autocast by obuw83 (Nexus mod 107). The code
here is our own.
Created by {AUTHOR} with AI coding assistance. Uses BepInEx and Harmony.
No game assets or game assemblies are bundled. MIT licence (LICENSE.txt).
