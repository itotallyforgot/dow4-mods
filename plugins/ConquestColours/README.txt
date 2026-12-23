CONQUEST COLOURS {VERSION}
By {AUTHOR}

A companion for Planetary Conquest. Planetary Conquest lets you choose the
colours (Army Painter scheme) of your own army. This mod lets you choose
the colours of the computer-controlled armies too: every enemy army and
the AI allies who fight beside you. It works on the campaign map and in
battles. Planetary Conquest 0.22 can also paint each rival, once per
campaign; this mod's choices are per army, carry over to every campaign,
and win over Planetary Conquest's wherever you set one.

The settings are lists, one per faction, in three groups:

Your army, one list per faction you can play:
* Default: your faction's row under Your paint in Planetary Conquest
  (Settings > Army > Paint). When that row is The game's choice, your Army
  Painter selection, the scheme skirmish uses.
* Army Painter selection: the scheme selected for that faction in Army
  Painter, whatever Planetary Conquest's row says.
* Random, or Random (my schemes): a different scheme every battle. The map
  keeps showing the last one until the next battle.
* Any saved scheme of that faction, by name.

AI allies, one list per faction you can play (allies are your own faction),
and Enemies, one list per enemy army, second armies included:
* Default: what Planetary Conquest shows without this mod, including its own
  rival paint and Your allies' paint.
* Army Painter selection: the scheme selected for that faction in Army
  Painter.
* Same as your paint: what you chose for that faction under Your army, else
  its row under Your paint, else your Army Painter selection.
* Random: any scheme of that faction, presets included.
* Random (my schemes): only schemes you saved or made in Advanced mode.
* Any saved scheme of that faction, by name.

The game's built-in schemes are marked "(preset)". A scheme saved without a
name shows as "Unnamed scheme".

Random colours for enemies and allies stay the same for the whole campaign.
Press "Pick new random colours" to change them. Random never gives an army
your own colours when another scheme is available, so you can always tell
your army apart.

It does not modify Planetary Conquest's files, the game's files, your saves
or your schemes. It does nothing in multiplayer.

REQUIREMENTS
* Dawn of War IV on Windows (Steam).
* DoW4 BepInEx Pack (BepInEx 6 IL2CPP be.793), Nexus mod 2:
  https://www.nexusmods.com/warhammer40000dawnofwariv/mods/2
  Launch the game once after installing it, then quit.
* Planetary Conquest 0.22.x (Nexus mod 49). For 0.19.x to 0.21.x use
  Conquest Colours 0.1.3. Other versions: the mod loads, writes one line to
  the log saying why, and changes nothing.
* Optional: DoW4 MCM (Nexus mod 32), to change every setting from the MODS
  menu. Without it, use this mod's page in Planetary Conquest's settings.

INSTALL
Quick
1. Install the DoW4 BepInEx Pack and Planetary Conquest 0.22.x.
2. Extract this ZIP into the game folder (the one with DawnOfWar4.exe and
   BepInEx).
3. Start the game, open CONQUEST, Settings > Army > Paint, Choose enemy
   and ally colours.

Detailed
1. Close the game.
2. Open the inner DawnOfWar4 folder (the one with DawnOfWar4.exe and
   BepInEx). In Steam: right-click Dawn of War IV, Manage > Browse local
   files.
3. Extract this ZIP there and merge the BepInEx folder.
4. Confirm BepInEx\plugins\ConquestColours\ConquestColours.dll exists, next
   to Planetary Conquest's own BepInEx\plugins\DoW4.Conquest folder.
5. Start the game. BepInEx\LogOutput.log should show "Conquest Colours
   {VERSION} loaded for Planetary Conquest" and its version.
To update, close the game and extract the new ZIP over the old one. Your
settings and random picks are kept.
With DoW4 MCM: the settings are under MODS, Conquest Colours.
Without MCM: use Planetary Conquest's settings screen.

CONFIGURE
Quick
With DoW4 MCM: MODS, Conquest Colours, then pick from the lists.
Without MCM, or if you prefer: CONQUEST, Settings > Army > Paint. On the
line of "Rivals in this campaign", press Choose enemy and ally colours. Use
< and > on each row, then press < Paint to go back.

Detailed
Both places change the same settings and use the same names. The lists under
MODS fill in once the main menu has loaded.
On the page in Planetary Conquest:
* The first row is your army, the second your AI allies, for the faction you
  play in the loaded campaign. The rest are enemies.
* White rows are armies in the campaign you have loaded.
* Grey rows say "not in this campaign". Second armies (Second Company,
  Freebooterz, Rival Dynasty, Rogue Forge) only join campaigns started with
  more than 4 "Forces on the planet". Each has its own setting.
* Where the choice is not a scheme name, the scheme it comes down to now is
  in brackets.
* Pick new random colours re-rolls every random row for the loaded campaign
  and repaints the map. Other campaigns keep their picks.
Any choice other than Default wins over Planetary Conquest's own paint.
Army Painter selection and Same as your paint follow those settings as you
change them.
If you rename or delete a scheme you had chosen, that setting goes back to
Default.
When it takes effect: map colours change at once. A battle uses the
settings at the moment you press the game's Start button, so changes made
during a battle show from the next one.
Settings are stored in BepInEx\config\dow4.conquestcolours.cfg by name. You
can edit it with the game closed; a name that is not in the list counts as
Default. Random picks are stored per campaign in
BepInEx\config\dow4.conquestcolours.picks.json.
Menu text is English, except words Planetary Conquest already translates.

USE
Play Planetary Conquest as usual. Enemy commanders, troop stacks and
buildings on the map wear the chosen colours. In a conquest battle, enemy,
third-party and allied AI slots wear the scheme of the force they play, and
your army wears yours.

COMPATIBILITY AND TESTING
Built against Planetary Conquest 0.22.x. Not yet seen in game: the new lists
in this version. Seen in game with 0.1.4: enemies wear their chosen schemes
on the map and in battles. Not yet confirmed: which Army Painter flag marks a scheme
as Advanced. Random (my schemes) counts a scheme
if it is your own, or Advanced, or edited in Advanced mode.
Campaign Colours: both mods can stay installed. Campaign Colours stays out
of conquest battles; if it ever runs there, Conquest Colours runs after it
and decides for the slots it maps, your own included.
A Planetary Conquest update can rearrange the settings screen or rename what
this mod hooks. On any version outside 0.22.x it switches itself off.

TROUBLESHOOTING
If colours do not change, check BepInEx\LogOutput.log for lines from
"Conquest Colours". A line starting "Conquest Colours {VERSION} inactive"
says what is missing. In bug reports include the game build, the Planetary
Conquest version and those log lines. Remove personal information before
sharing logs.

UNINSTALL
Quick
1. Close the game and delete BepInEx\plugins\ConquestColours.
2. Optional: delete BepInEx\config\dow4.conquestcolours.cfg and
   BepInEx\config\dow4.conquestcolours.picks.json.

Detailed
1. Close the game.
2. Delete the folder BepInEx\plugins\ConquestColours.
3. Optional: delete BepInEx\config\dow4.conquestcolours.cfg (your settings)
   and BepInEx\config\dow4.conquestcolours.picks.json (random picks). Keep
   them if you may reinstall.
With DoW4 MCM: MCM stores nothing for this mod beyond that cfg file.
Without MCM: nothing else to remove.
Planetary Conquest and your campaigns carry on unchanged; rivals go back to
Planetary Conquest's colours, and a row under Your paint left on The game's
choice goes back to the faction's stock scheme.

CHANGES
0.2.4
* Fixed: units could lose your chosen colours in a Planetary Conquest
  battle started after a Last Stand or other multiplayer match.
0.2.0 (not released)
* Settings are now lists of scheme names, grouped as Your army, AI allies
  and Enemies, the same way as Artificial Colours. Before, the MODS menu
  showed text boxes with internal codes.
* Built-in schemes show their real names (Blood Ravens, Szarekhan Dynasty)
  instead of codes, on Planetary Conquest's own paint rows too.
* Your army can have a fixed scheme here, and it wins over Planetary
  Conquest's row. AI allies have one setting per faction you play.
* Settings from older versions are carried over.
0.1.4
* For Planetary Conquest 0.22.x only (0.1.3 stays the version for 0.19.x
  to 0.21.x). Planetary Conquest 0.22 moved its paint rows, so the Choose
  enemy and ally colours button and page now sit on Settings > Army > Paint.
* Random each battle for your own army moved from Planetary Conquest's row
  (now a drop-down list) to your own army's row on this mod's page.
* Rows left on Standard colours show Planetary Conquest 0.22's own rival
  paint and Your allies' paint when it sets one.
* Two new choices on every enemy and AI ally row: Your Army Painter
  selection, and Same as your paint.
0.1.3
* Works with Planetary Conquest 0.20.x and 0.21.x as well as 0.19.x. Before,
  it switched itself off on any version after 0.19.
0.1.2
* Your army now wears the scheme on your Paint row in battles. Before, the
  game could put you in another scheme (often your AI allies' colours),
  because it preferred the lobby's scheme, which Planetary Conquest skips.
* The Paint row's empty setting now uses your Army Painter selection for
  that faction, the one skirmish uses, and says so. Planetary Conquest alone
  uses the faction's stock scheme there.
* New Paint row step: Random each battle.
0.1.1
* Your own faction's row on the enemy and ally page is greyed and shows your
  army's colours (it could be changed but did nothing).
* Rows for armies not in the current campaign say so. The AI allies row
  warns when it matches your colours.
* Plainer wording throughout the settings page.
0.1.0
* First release.

CREDITS AND DEVELOPMENT
Created by {AUTHOR} with AI coding assistance. Extends Planetary Conquest by
Cathildro (Nexus mod 49) without changing it. Uses BepInEx and Harmony. No
game assets, game assemblies, Planetary Conquest code, saves or schemes are
bundled.
MIT licence (LICENSE.txt).
