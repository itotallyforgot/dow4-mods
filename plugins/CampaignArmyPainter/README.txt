CAMPAIGN COLOURS {VERSION}

Choose Army Painter schemes for your army, AI allies and enemies from one
menu. Open Army Painter, then choose Colours for every army.

Pick a faction and configure its primary scheme under Your army, Allies or
Enemies. Secondary and tertiary rows are optional. Use primary makes an
extra army wear that role's primary colour. For example, one Ork ally and two
Ork enemies use the Ork ally primary and the Ork enemy primary and secondary.
Stock keeps the paint the game or another mod would supply.

Story forces gives named Ork and Mechanicus armies their own scheme in every
story mission, whether you fight them or fight beside them. A force left on
Use ally or enemy choice follows the Allies and Enemies tabs. Your own army
always uses Your army, whichever leader you play.

  Orks: Guzcutta, Gorgutz, Other Orks
  Adeptus Mechanicus: Potentia-Delta-9, Sek-Ix-23, Nulpherus-1, Other

Apply normally lets other mods replace Campaign Colours' result. Apply
aggressively runs after ordinary Harmony paint hooks. Other mods that apply
colour outside that lookup can require separate compatibility work.

Random picks stay fixed until you use Reroll recent mode, or change at
every battle with Random: each battle. Story campaigns and Last Stand have
separate picks. Other offline battles share one set.
Last Stand applies enemy primaries to AI waves on your screen. Other
multiplayer and online campaigns are excluded.

Conquest Colours and Artificial Colours can stay installed. In Planetary
Conquest and Artificial Conquest battles, Apply normally leaves the colours to
those mods. Apply aggressively puts your choices here on top. The campaign
maps keep their own colours either way.

REQUIREMENTS
* Dawn of War IV on Windows (Steam).
* DoW4 BepInEx Pack (BepInEx 6 IL2CPP be.793), Nexus mod 2:
  https://www.nexusmods.com/warhammer40000dawnofwariv/mods/2
  Launch the game once after installing it, then quit.

INSTALL
Quick
1. Install the DoW4 BepInEx Pack and start the game once.
2. Extract this ZIP into the game folder (the one with DawnOfWar4.exe and
   BepInEx).
3. Open Army Painter and press Colours for every army. Start a battle to see
   your choices.

Detailed
1. Close the game.
2. Open the inner DawnOfWar4 folder (the one with DawnOfWar4.exe and
   BepInEx). In Steam: right-click Dawn of War IV, Manage > Browse local
   files.
3. Extract this ZIP there and merge the BepInEx folder.
4. Confirm BepInEx\plugins\CampaignArmyPainter\CampaignArmyPainter.dll
   exists.
5. Start the game. BepInEx\LogOutput.log should show
   "Campaign Colours {VERSION} loaded".
6. Open Army Painter. Colours for every army is at the bottom right.
To update, close the game and extract the new ZIP over the old one. Your
settings are kept. If you had AllFactions on in 0.2.3, allies and enemies
start on Army Painter selection. That now includes armies of your own
faction.
You do not need DoW4 MCM. The mod has its own menu in Army Painter.

CONFIGURE
Quick
1. Open Army Painter and press Colours for every army.
2. Choose a tab: Your army, Allies, Enemies or Story forces.
3. Choose a faction on the left.
4. Use < and > to change the scheme on each row.
5. Start a new battle, or restart the mission.

Detailed
Each row can be:
* Stock: keep the paint the game or another mod gives that army.
* Army Painter selection: the scheme you have selected for that faction in
  Army Painter.
* Random from all, or Random from mine: a random scheme for that faction,
  from every scheme or only your own.
* A scheme by name: always that one.
* Use primary (Secondary and Tertiary rows): copy the Primary row.
* Use ally or enemy choice (Story forces rows): no special scheme for this
  force.
The buttons at the bottom:
* Colours enabled turns the whole mod on or off.
* AI waves enabled turns the Last Stand colours on or off.
* Random: keep / Random: each battle. Keep keeps random schemes until you
  reroll them. Each battle picks new ones every time a battle loads, also
  when you replay a mission. Off (keep) by default; in MCM it is
  RandomEachBattle.
* Reroll recent mode picks new random schemes for the kind of battle you
  played last.
* Apply normally / Apply aggressively: see above.
You do not need DoW4 MCM or Notepad. If MCM is installed, the same settings
show there as plain text; the Army Painter menu is easier. Settings are in
BepInEx\config\dow4.campaignarmypainter.cfg, random picks in
BepInEx\config\dow4.campaignarmypainter.picks.json. To go back to the
defaults, close the game and delete the cfg file.

TROUBLESHOOTING
Colours not changing? Check that the bottom of the menu says Colours enabled,
then restart the mission. If another paint mod is installed, try Apply
aggressively. In bug reports include the game build, the mission or mode, the
faction, and the lines from "Campaign Colours" in BepInEx\LogOutput.log.
Remove personal information before sharing logs.

UNINSTALL
Quick
1. Close the game and delete BepInEx\plugins\CampaignArmyPainter.
2. Optional: delete dow4.campaignarmypainter.cfg and
   dow4.campaignarmypainter.picks.json from BepInEx\config to remove your
   settings and random picks.

Detailed
1. Close the game.
2. Delete the folder BepInEx\plugins\CampaignArmyPainter.
3. Optional: delete BepInEx\config\dow4.campaignarmypainter.cfg and
   BepInEx\config\dow4.campaignarmypainter.picks.json. Keep them if you may
   reinstall and want your choices back.
The mod does not need DoW4 MCM, so there is nothing to remove there. It
writes nothing to your saves, schemes or game files.

CHANGES
0.3.4
* New: Random: each battle, a button at the bottom of Colours for every
  army.
* New: with it on, Random from all and Random from mine pick new schemes
  every battle and every replay, for your army, allies and enemies. It is
  off by default.
0.3.3
* Fixed: Apply aggressively now also wins over Conquest Colours in Planetary
  Conquest battles. Before, Conquest Colours kept the last word.
0.3.2
* Fixed: units kept their original colours in a mission started after a Last
  Stand or other multiplayer match, while buildings were painted correctly.
0.3.1
* New menu in Army Painter: Colours for every army. Choose a scheme for your
  army, your AI allies and your enemies, per faction.
* Second and third armies of the same faction can have their own schemes.
* Story forces: Guzcutta, Gorgutz, Potentia-Delta-9, Sek-Ix-23 and
  Nulpherus-1 can each keep one scheme through the story campaigns.
* Works in skirmish and other offline battles, not only the campaign. Last
  Stand AI waves can use your enemy schemes.
* Random schemes, kept until you press Reroll recent mode.
* Apply aggressively, for when another mod paints over your choices.
* Updating with AllFactions on: allies and enemies start on Army Painter
  selection. That now includes armies of your own faction.
0.3.0 (not released)
* First build of the menu. Its button stayed on screen after leaving Army
  Painter, fixed in 0.3.1.
0.2.3
* With AllFactions on, armies keep their original scheme when your own
  faction cannot be read.
* Stricter single-player check.
0.2.2 (not released)
* Shows as Campaign Colours in DoW4 MCM and the log.
0.2.1
* Works on missions replayed from mission selection.
0.2.0 (not released)
* AllFactions setting: every other faction wears the scheme you selected for
  it in Army Painter.
0.1.5
* First release on Nexus.

CREDITS
Created by {AUTHOR} with AI coding assistance. Uses BepInEx and Harmony.
No game assets or game assemblies are bundled. MIT licence (LICENSE.txt).
