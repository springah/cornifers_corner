# Testing Cornifer's Corner

Thanks for helping. This page assumes you know Hollow Knight but have never installed a mod.

The mod is an early version that has only been tried on one PC, so expect some rough edges.

There are two things to install: the **Modding API**, which lets the game load mods, and then the
mod itself.

## 1. What you need

- A Windows PC.
- The first Hollow Knight (not Silksong), from Steam or GOG, on version **1.5.12620**.

To see your version, start the game and look at the title screen: the number is in small print in
the lower left, under a row of small icons. If it is not 1.5.12620, stop here. The Modding API below
replaces some of the game's own files and is made for that version only.

## 2. Back up your saves

The mod is not meant to change your saves, but it is young, so make a copy first.

1. Close the game.
2. Press the Windows key and R together, paste this and press Enter:

       %USERPROFILE%\AppData\LocalLow\Team Cherry

3. Copy the `Hollow Knight` folder you see there to somewhere else, such as your Desktop.

That `Hollow Knight` folder is called the **save folder** below. `user1.dat` to `user4.dat` are your
four save slots.

## 3. Install the Modding API

You need v78, which is marked "Pre-release".

**Mod installers:** Lumafly and Scarab are apps that install the API and mods for you. Do not use
them for this. When this page was written, the list they get the API from still had v77, which is for the
older game version 1.5.78. Install v78 by hand.

1. Close the game.
2. Open the [release page for 1.5.12620-78](https://github.com/hk-modding/api/releases/tag/1.5.12620-78).
3. Under "Assets", download `moddingapi.v78.windows.zip`. Not the "Source code" files.
4. Open the game's folder. On Steam: right-click Hollow Knight in your library, then Manage, Browse
   local files. It is often
   `C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight`. On GOG: the folder you installed
   the game to.
5. From there open `hollow_knight_Data`, then `Managed`. You should see a lot of `.dll` files,
   including `Assembly-CSharp.dll`.
6. Copy everything **inside** the zip into that `Managed` folder. Windows should ask whether to
   replace files: say yes. If it does not ask, you are probably in the wrong folder.

   The README inside the zip only says "the game's folder". The files belong in `Managed`.
7. Start the game. The top left corner of the title screen should now say
   `Modding API: 1.5.12620.0-78`.

If you do not see that line, go back over the steps before adding the mod.

## 4. Install the mod

1. Close the game.
2. From the newest release on the [Releases page](https://github.com/springah/cornifers_corner/releases),
   download the zip whose name starts with `CornifersCorner-v`. Not the "Source code" files.
3. In the `Managed` folder from before, open the `Mods` folder. If there is none, create it.
4. Copy the `CornifersCorner` folder from the zip into `Mods`. You should end up with:

       Hollow Knight\hollow_knight_Data\Managed\Mods\CornifersCorner\CornifersCorner.dll

To update later, do the same with the newer zip and replace the files.

## 5. Check that it works

- The top left corner of the title screen lists `Cornifer's Corner` and its version under the
  Modding API line.
- Load a save and stand in a room that is on your map. The minimap is in the top right corner.
- `M` on the keyboard hides it and shows it again.
- The settings are under Options, Mods, Cornifer's Corner Options.

It shows only what the game's own map would show. With no map bought yet, there is no minimap; in an
area whose map you do not own it is hidden too; and rooms you have not mapped are missing. Grub pins
need the grub map from the game. It is also meant to be hidden in menus, while paused, while
the inventory or the big map is open, and in places that are not on the map (dreams, White Palace,
Godhome). The [README](README.md) says what is and is not shown.

## 6. Things worth trying

Just playing normally helps most. Anything from this list is a bonus:

- Playing with the keyboard, and with a controller. The show / hide key is on the keyboard only.
- The show / hide key: does it get in the way of your own key settings? Try choosing another one.
- Every option on the settings screen. Are your choices still there after restarting the game?
- Different resolutions and screen shapes (ultrawide, 16:10, 4:3), full screen and windowed. Is the
  map in the corner, the right size, and not covering anything important?
- Shops, conversations, benches, stag rides and cutscenes. Does the map hide and come back when it
  should?
- Dying. Is the shade marker in the right place, and does it go away once you beat the shade?
- Dream fights, the White Palace and Godhome. The map should be hidden there and return afterwards.
- A new or early save: before you own a map, after buying your first map and the quill, and as you
  map new rooms.
- Quitting to the main menu and loading another save. Does the map belong to the right save?
- Other mods running at the same time.
- Long sessions. Does the game get slower or stutter?

## 7. Report a problem

Use the [issue forms](https://github.com/springah/cornifers_corner/issues/new/choose). You need a
free GitHub account, and what you post is public.

The most useful things to include:

- **`ModLog.txt`** from the save folder (step 2). Drag the file into the form. It starts again every
  time the game starts, so copy it before you play again. Older ones are kept for a few days in the
  `Old ModLogs` folder next to it. It is a plain text file, so you can read through it before you
  post it.
- **A screenshot** with the map visible, if the problem can be seen.
- **Where in the game** it happened: the area, the room, and what you were doing.

"It all worked" is useful too, with your screen resolution and whether you used a controller. Use
the feedback form for that.

## 8. Remove it

**Only the mod:** close the game and delete the `CornifersCorner` folder from `Managed\Mods`. Its
settings are in `CornifersCornerMod.GlobalSettings.json` in the save folder; you can delete that too.

**The Modding API as well:** have the store put the game's original files back.

- Steam: right-click Hollow Knight, Properties, then Installed Files (Local Files in older versions),
  then "Verify integrity of game files".
- GOG Galaxy: open the game's options, Manage Installation, then Verify / Repair.

Afterwards the Modding API line should be gone from the title screen. Some files the API added, and
the `Mods` folder, may stay behind.

**Your saves:** if something went wrong with them, close the game and copy the files from your backup
back into the save folder. If Steam then asks which save to use, choose the one on this computer.

## macOS and Linux

Nobody has tried the mod there. The API release page also has `moddingapi.v78.macos.zip` and
`moddingapi.v78.linux.zip`. According to the API's source code, it looks for mods in:

- Linux: `hollow_knight_Data/Managed/Mods/` in the game's folder
- macOS: `Contents/Resources/Data/Managed/Mods/` inside the game's app

If you try it, please say how it went.
