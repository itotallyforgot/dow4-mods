PAINTER PIVOTS {VERSION}
for Warhammer 40,000: Dawn of War IV

Hover any piece of a model in the Advanced Army Painter to see which style it
uses, then press F to open that style's editor. Changes apply everywhere the
style is used, the same as clicking the style's Edit button.

Press Ctrl+C over a piece to copy its style and Ctrl+V over another piece to
paste it there, in the same scheme or in another one.

Press I to bring custom styles over from another saved scheme, and to clear
out the custom styles no unit uses.

Press J (or the Duplicate scheme button) on one of your own schemes to start a
copy to work from, the way Edit Scheme already does on an official scheme.

Press L for a list of every paint on the model. It starts with the paints that
cover the fewest parts, so you can reach one that is too small to hover. Tick
rows to give them all one colour at once.

Press K to keep checkpoints of the scheme while you edit, and go back to one.

The Pivots button in the Advanced painter lists every tool with its key.

Press G for the Global Adjust panel: make the whole scheme dirtier or cleaner,
glossier or more matte, more or less metallic, and brighter or dimmer glowing,
on every style at once. Page Up and Page Down step the Dirt directly.

REQUIREMENTS

* Dawn of War IV on Windows (Steam).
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
3. Open Army Painter, switch to Advanced, and hover a model. DoW4 MCM is
   optional.

Detailed
1. Close the game.
2. In Steam, right-click Dawn of War IV, Manage > Browse local files, and open
   the inner DawnOfWar4 folder (the one with DawnOfWar4.exe and BepInEx).
3. Extract this ZIP there and let Windows merge the BepInEx folder. You should
   end up with:
   BepInEx\plugins\ArmyPainterStyleJump\ArmyPainterStyleJump.dll
4. Start the game. BepInEx\LogOutput.log should show
   "Painter Pivots {VERSION} loaded".
To update, close the game and extract the new ZIP over the old one. Your
settings are kept.
With DoW4 MCM: install DoW4 MCM (Nexus mod 32) the same way, before or after
this mod. It adds the in-game settings menu.
Without MCM: nothing else to install. The settings file is created the first
time the game starts with the mod.

CONFIGURE

Quick
* With DoW4 MCM: main menu, MODS, Painter Pivots.
* Without MCM: close the game, change values in
  BepInEx\config\dow4.armypainterstylejump.cfg with Notepad, save, start the
  game.

Detailed
With DoW4 MCM: main menu, MODS, Painter Pivots. Changes save as you make them
and apply right away.
Without MCM: every setting is in BepInEx\config\dow4.armypainterstylejump.cfg,
a plain text file created the first time the game starts with the mod.
1. Close the game. The mod reads the file only when the game starts.
2. Open BepInEx\config\dow4.armypainterstylejump.cfg in Notepad.
3. Find the key from the list below and change the value after the = sign,
   for example PanelKey = G to PanelKey = H. The comment above each line
   shows the default.
4. Save the file and start the game.
Delete the file to go back to the defaults.

All settings:
* Hotkey: any key name from Unity's Input System, for example F, G or E.
* ShowLabel: false hides the label; the hotkey still works.
* LabelOffsetX / LabelOffsetY: label distance from the cursor in pixels.
* LabelFontSize: label text size in pixels (default 20, 0 = game default).
* ShowToolKeys: false drops the label's third line with the tool keys.
* CopyKey / PasteKey / RequireCtrl: copy and paste keys (default C and V with
  Ctrl held). Ctrl+Shift with the same keys copies and pastes the colour only.
* ShowButton (section Pivots): false hides the Pivots button; the keys still
  work.
* ButtonX / ButtonY (section Pivots): Pivots button position in pixels (0 =
  right edge, under the party box).
* ImportKey: shows or hides the style import panel (default I).
* Key (section Checkpoints): shows or hides the checkpoints (default K).
* ToolX / ToolY: position of the open tool (Global Adjust, style import,
  checkpoints, keys) in pixels (0 = docked left of the paint list).
* ImportX / ImportY and PanelX / PanelY: the 1.3.0 positions of the style
  import and Global Adjust panels. This version still reads them while ToolX /
  ToolY are 0; the next one will not.
* Key (section Duplicate): duplicates the selected own scheme (default J). In
  1.3.0 this was DuplicateKey = D, which also moves the camera; that line is
  now ignored.
* ShowButton (section Duplicate): false hides the Duplicate scheme button; the
  key still works.
* ButtonX / ButtonY (section Duplicate): button position in pixels (0 = under
  the scheme name).
* ListKey: shows or hides the paint list (default L).
* ListX / ListY: paint list position in pixels (0 = docked at the right edge,
  under the party box).
* PanelKey: shows or hides the Global Adjust panel (default G).
* RaiseKey / LowerKey: Dirt step keys (default PageUp / PageDown).
* Step: change per press or click (default 0.1 = 10%, 0.01 to 1).
* LayerName: the effect layer the Dirt row and keys change, matched against its title
  in the style editor (default Dirt).
* Layer: 1-4 to pick an effect layer by position instead of by name.
* VerboseLogging: true logs each hover and jump, for bug reports.
Every key can be set to None to switch it off.

USE

1. Open the Army Painter and switch to Advanced.
2. Hover a piece of the model. A label next to the cursor shows the style's
   colour, its name, its material and how many parts use it.
3. Press F to edit that style. Save as usual.

F is ignored while a style editor is already open, while the cursor is over a
panel, while you type in a text field, and while Ctrl or Alt is held. The mod
does nothing outside the Army Painter, so matches are unaffected.

PIVOTS BUTTON, PANELS AND KEYBOARD

The Pivots button sits at the right edge, under the party box. Click it for
every tool with its key: Paints (L), Adjust (G), Import styles (I), Duplicate
scheme (J, on the scheme list), Checkpoints (K) and Keys, a page with every
key. The hover label shows the tool keys on a third line; ShowToolKeys turns
that off.

At most two panels are open: the paint list at the right edge and one tool
beside it. Opening another tool replaces the tool, never the list, so you can
tick rows in the list while you work in Adjust.

Keyboard: press Tab (Shift+Tab goes back) to put a visible focus on the open
panels. The arrow keys move it, Enter uses the focused button or opens a
list row's editor, Space ticks a list row, Left and Right step a focused
Adjust row, and Escape closes the menu, then the tool, then the list. A mouse
click ends the keyboard focus. Escape only leaves the painter when none of
these panels is open.

Not there: controller support and screen-reader support. The panels are drawn
by the mod, not by the game's own interface, so a controller and a screen
reader do not reach them.

COPY AND PASTE A STYLE

In the Advanced painter (with no style editor open), hover a piece and press
Ctrl+C to copy its style. Hover another piece and press Ctrl+V to paste it onto
that piece's style. This uses the game's own copy and paste, so the game's undo
reverts it. A notice confirms each copy and paste.

The copy keeps the style as it was when you pressed Ctrl+C, and it survives
opening another scheme (the game's own copy is emptied whenever editing starts
or ends). So you can copy a style in one scheme, open another and paste it
there. Only a copy made with Ctrl+C over a piece or a paint list row is kept
this way. Paste changes the look of the style you paste onto; to add the style
itself to another scheme, use the style import below.

PAINT LIST

In the Advanced painter (with no style editor open), press L to show or hide
the list at the right edge. It has one row for every paint (style) the selected
unit uses, with its colour (as a swatch, a hex value and a short name such as
"dark red"), name, material and how many parts use it. The paints on the
fewest parts come first. Use < and > to turn the page.

* Point at a row: the game outlines every part with that paint.
* Click a row, or press F on it: opens its style editor.
* Ctrl+C and Ctrl+V on a row: copy and paste its style, the same as on a piece.
  Ctrl+Shift+C and Ctrl+Shift+V copy and paste its colour only.
* Click the box at the left of a row, or press Space on it, to tick it.
* Right-click a row: selects all its parts, like a right-click in the game's
  own style list.
* The list hides while a style editor is open and comes back after it.

Good to know:
* The game keeps the paints per unit type. If nothing is outlined, another
  variant of the unit uses that paint.
* The number counts parts, not their size. A tiny zone that shares its paint
  with many other parts is further down the list, and changing that paint
  changes all of them.

BRING STYLES FROM ANOTHER SCHEME

In the Advanced painter (with no style editor open), press I to show or hide
the style import panel. It lists the custom styles of one of your other saved
schemes. Use < and > at the top to step through your schemes: your own
faction's come first. The scheme you are editing is never offered, and the
mod only reads the other schemes, it never changes them.

Each row says whether the style is new here, already here, or already here
but different (it was changed in one of the two schemes).

* Click a style's name: brings that one style over and paints the model
  parts you have selected with it, like clicking a style in the game's own
  list. With no parts selected it is only added.
* Tick styles and press Add: brings all the ticked styles over and paints
  nothing. They appear under Custom Styles, ready to use.
* New styles start ticked. A style that is already here but different starts
  unticked: tick it to replace this scheme's version, which changes every
  part that uses it.
* Importing the same scheme again updates or skips, it never makes copies.
* Also bring the main colours: replaces this scheme's main colours with the
  other scheme's. Only for schemes of the same faction, and off by default.
* A scheme holds at most 128 custom styles. The import stops there and says
  how many did not fit.
* Undo last import takes the last import back, styles that were updated
  included, and puts painted parts back on what they wore. It is gone once
  you change the scheme or the unit, or stop editing. The game's own undo
  keeps working too.
* Nothing is kept until you save the scheme. Leaving without saving drops it.

Styles from another faction are marked "may look different": a style uses
its faction's own textures, so a texture may not exist in the other faction.

SET ONE COLOUR ON MANY STYLES

1. Copy a colour: hover a piece or a list row with that colour and press
   Ctrl+Shift+C. To use a new colour, set it on any style in the game's own
   style editor first, then copy it from there.
2. Tick the rows in the paint list that should get it.
3. Press Set colour. Untick clears the ticks.

Only the base colour changes. Material, gloss, metal, dirt and the other
effects stay, and so do a pattern and a gradient's own colours: on a gradient
it is the first colour. HSL styles have no colour of their own (they shift the
colour of the piece's texture) and are skipped, and the notice says so.

Ctrl+Shift+V over a piece or row pastes the copied colour onto that one style.
Each Set colour or paste is one undo step in the game's undo and keeps an
automatic checkpoint first.

CHECKPOINTS

Press K (or pick Checkpoints from the Pivots menu) while editing in the
Advanced painter.

* Keep checkpoint stores a copy of the scheme as it is now. You have three
  slots; a fourth checkpoint replaces your oldest one.
* The mod also keeps the last three automatic checkpoints, taken before its
  own bulk actions: Set colour, colour paste, style import, removing unused
  styles, the first Global Adjust change after opening the panel, and a
  restore. Automatic ones never replace yours.
* Pick a checkpoint and press Restore. Restore first keeps a checkpoint of the
  scheme as it is, so you can go back to that one the same way; if that copy
  fails, nothing is restored. It brings back every style, colour and value,
  and which style each part of every unit wears. The scheme's name stays as it
  is now.
* Checkpoints live in memory only. They stay while you change units, and are
  dropped when you save, discard, open another scheme or leave the editor.
* The mod checks every checkpoint as it is kept: it is the scheme's own scheme
  code, read back and compared. A copy that does not read back the same is
  refused with a notice. A restore is checked the same way: if the scheme does
  not come back exactly as the checkpoint, the restore is called off and the
  scheme is put back as it was.
* A restore starts the game's undo again from the restored scheme. The undo
  steps from before are dropped, since they can refer to styles the restore
  removed. To take a restore back, restore the checkpoint taken before
  restore.

DUPLICATE A SCHEME

On an official scheme the game's Edit Scheme already works on a copy, so the
original stays. On your own schemes it saves over the original. Duplicate
gives your own schemes the same copy to work from, in Basic and Advanced.

1. Pick one of your own schemes (not while editing).
2. Press J, or click Duplicate scheme under the scheme name. It shows exactly
   where the game shows its Edit Scheme button.
3. You are now editing "<name> copy" (then "copy 2", "copy 3" if those names
   are taken). Rename it with the game's pencil if you like.
4. Save Scheme keeps the copy as a new scheme. Discard Changes drops it and
   nothing is left behind.

The copy carries everything the game's own copy does: main colours, custom
styles, which style each part of every unit wears, decals and badges. It
also carries each style's pattern and the position of a radial gradient,
which the game's own working copy leaves out. It gets
its own id. It does not take over the original's scheme code (share it again
to get one) or its place as your active scheme, unless you use the game's save
and set active. The original is never changed. The game has no limit on saved
schemes that the mod could find.

In Advanced, a Basic scheme already offers the game's own Create button, and
in Basic an Advanced scheme cannot be edited, so Duplicate is not offered
there.

REMOVE UNUSED STYLES

In the style import panel, press Remove unused styles. It checks every unit
in the scheme, not only the one on screen, and lists the custom styles that
no part of any unit uses. Nothing is removed until you press Remove; Keep
them goes back. Leaving without saving brings removed styles back; the game's
undo does not.

GLOBAL ADJUST PANEL

In the Advanced painter (with no style editor open), press G to show or hide
the panel beside the paint list. It has four rows: Dirt, Gloss, Metallic and
Emission. Each changes that property on every style in the scheme, the base
slots and all custom styles.

* Drag a slider right for more, left for less. The model updates while you
  drag.
* Click - or + to step by 10%.
* Changes are relative: every style keeps its difference from the others.
  Moving a slider back to 0 restores the values the panel started from.
* Each drag or click is one undo step, so the game's undo reverts it.
* Reset all to start puts every value back to where it was when the panel
  opened.
* If you undo or edit a style while the panel is open, the panel starts again
  from the new values.

Page Up and Page Down step Dirt by 10% without opening the panel; they share
the panel's Dirt slider.

UNINSTALL

Quick
1. Close the game and delete BepInEx\plugins\ArmyPainterStyleJump.
2. Optional: delete BepInEx\config\dow4.armypainterstylejump.cfg to remove
   your settings.

Detailed
1. Close the game.
2. Delete the folder BepInEx\plugins\ArmyPainterStyleJump.
3. Optional: delete BepInEx\config\dow4.armypainterstylejump.cfg. Keep it if
   you may reinstall and want your settings back.
With DoW4 MCM: MCM stores nothing for this mod beyond that cfg file. Painter
Pivots drops off the MODS list. Keep MCM installed if other mods use it.
Without MCM: nothing else to remove.
Painter Pivots writes no file besides its cfg and is idle outside Army
Painter. Its edits go through the game's own painter, so schemes you saved
keep those edits after you uninstall. Your saves and campaigns are not
changed.

TROUBLESHOOTING

No label on hover, no list on L, no panel on I or K, or no Duplicate button?
Check that Army Painter is in Advanced mode and that
BepInEx\LogOutput.log shows "Painter Pivots {VERSION} loaded". In bug reports
include the game build and the lines from "Painter Pivots". Remove personal
information before sharing logs.

COMPATIBILITY

Built for game version 1.0.8 (build 7153.120364, Steam build 27447005) with
BepInEx 6.0.0-be.793. The hover label, F and the Dirt keys were confirmed in
the game on earlier versions. The paint list (1.2.0) was tried in the
painter: it opened and opened a style's editor, with no errors. The style
import (fixed in 1.4.1) and cross-scheme paste, and the Pivots button, colour
tools, checkpoints and keyboard use (1.4.0), pass automated checks but have
not been tried in the game yet. Duplicate has run in the game without errors.
A game update can rename what the mod hooks; if the label stops appearing,
check BepInEx\LogOutput.log and report the error.

CHANGES
1.4.1
* Fixed: the style import (I) said "No other saved scheme has custom styles"
  although other schemes had them. It lists them now. Reported by a player.
* Changed: if your saved schemes cannot be read, the panel says so instead of
  saying there are none, and the log says how many were read.

1.4.0
* New: the Pivots button lists every tool with its key, plus a Keys page.
* New: tick paint list rows and press Set colour to give them one colour.
  Only the base colour changes.
* New: Ctrl+Shift+C / Ctrl+Shift+V copy and paste a colour only.
* New: press K for checkpoints: three of yours plus three automatic ones,
  restored with a safety checkpoint first. A restore that does not match
  exactly is called off.
* New: a restore starts the game's undo again from the restored scheme; the
  checkpoint taken before restore takes it back.
* New: Tab, the arrow keys, Enter, Space and Escape work the panels.
* New: list rows show a hex value and a short colour name.
* Changed: the list plus one tool at most; a new tool replaces the open one.
* Changed: panels dock under the party box and clear the scheme code button.
* Changed: one ToolX / ToolY setting for every tool. The 1.3.0 panel and
  import positions are still read in this version.
* Changed: Duplicate moved from D to J, since D also moves the camera.
* Fixed: one game undo takes back one Global Adjust change (it took two
  undo slots per change and the first undo did nothing).
* Fixed: Duplicate keeps each style's pattern and radial gradient position.
* Fixed: the style import sees styles that differ only in their pattern or
  radial gradient position as different.
* Fixed: Escape no longer closes the mod's panels while you type in a text
  field or hold Ctrl or Alt.
1.3.0
* New: press I to bring custom styles over from another saved scheme. Click
  a style to add it and paint the selected parts with it, or tick several and
  press Add.
* New: importing the same scheme again updates or skips, never duplicates. A
  style that differs is left alone unless you tick it.
* New: Undo last import, including updated styles and painted parts.
* New: Remove unused styles checks every unit in the scheme, lists what it
  would remove and asks first.
* New: Ctrl+C keeps the style as copied, so Ctrl+V works in another scheme.
* New: press D, or click Duplicate scheme, on one of your own schemes to work
  on a copy, Basic or Advanced. The original stays as it is.
* New: settings for the panel's key and position. Any key can be set to None.
* New: the 1.2.0 paint list below, never uploaded on its own: press L for
  every paint on the model.
1.2.0 (not released)
* New: press L for a list of every paint on the current model, the ones on the
  fewest parts first. Point at a row to outline its parts.
* New: on a row, click or F opens the style editor, Ctrl+C / Ctrl+V copy and
  paste, and right-click selects all its parts.
* New: settings for the list's key and position.
1.1.3
* Idles outside the painter: no per-frame work in battle.
* The Global Adjust panel closes and starts fresh when you leave the
  Advanced painter.
* Smaller drawing and input costs; no feature change.
* Includes the 1.1.1 and 1.1.2 changes below (first upload since 1.1.0).
1.1.2 (not released)
* Shows as Painter Pivots in DoW4 MCM and the log.
* Settings have readable names and are grouped in DoW4 MCM: features first,
  positions below, Debug last.
1.1.1 (not released)
* Global Adjust panel sliders and buttons respond to clicks again (1.1.0
  ignored them).
1.1.0
* Global Adjust panel: Dirt, Gloss, Metallic and Emission on every style, in
  both directions.
* The Dirt notice shows the value the way the slider shows it.
* First release on Nexus as Painter Pivots.
1.0.1
* Larger label text (configurable), with the box sized to the text.
* Hover copy and paste of a whole style (Ctrl+C, Ctrl+V).
* Bulk dirt keys.
1.0.0
* First release (as Army Painter Style Jump): hover label on the part under
  the cursor and a hotkey into its style editor.

CREDITS
Created by {AUTHOR} with AI coding assistance. Uses BepInEx and Harmony.
No game assets or game assemblies are bundled. MIT licence (LICENSE.txt).
