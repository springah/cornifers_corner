# Development

## Build

You need the .NET SDK and the game with the Modding API installed.

1. Copy `local.props.example` to `local.props` and set the path to the game's `Managed` folder, or
   set the environment variable `HOLLOW_KNIGHT_MANAGED`.
2. Run `dotnet build -c Release`. It also copies the DLL into `Managed/Mods/CornifersCorner`. Add
   `-p:InstallMod=false` to build only.

### Unattended test run

Only in a development build (plain `dotnet build`); a Release build does not contain it. With the
environment variable `CORNIFER_DEV` set to `1`, the mod loads save slot 4 by itself, takes
screenshots, writes what it sees to `ModLog.txt` and quits. Without the variable none of this runs.
Use a throwaway save in slot 4.

| Variable | Effect |
| --- | --- |
| `CORNIFER_DEV_OUT` | folder for the screenshots |
| `CORNIFER_DEV_LIMIT` | seconds before it quits in any case (240) |
| `CORNIFER_DEV_MAPS` | open the game's own maps and compare rooms, pins and compass |
| `CORNIFER_DEV_SCENES` | `Scene:gate` list to visit; add `:m` to move around in the scene |
| `CORNIFER_DEV_PHOTO` | wait longer in each scene, for a picture with the whole HUD and no area title |
| `CORNIFER_DEV_DOOR` | `door>Scene:gate`: go through this door of the last scene |
| `CORNIFER_DEV_NAMES` | area names at several zooms, and off |
| `CORNIFER_DEV_PINS` | several pin sizes at several zooms |
| `CORNIFER_DEV_GRUBS` | `map` or `nomap`: with or without the grub map, some grubs not freed, in memory only |
| `CORNIFER_DEV_MARKERS` | `place` or `none`: a few own markers and a shade, or no markers, in memory only |
| `CORNIFER_DEV_UNOWNED` | Greenpath without its map, then without any map, in memory only |
| `CORNIFER_DEV_BREAK` | the HUD option, the key's effect, and a damaged game map |
| `CORNIFER_DEV_SHAPES` | window sizes such as `2560x1080,1440x1080`, each at two panel sizes |
| `CORNIFER_DEV_RELOAD` | go to the main menu and load the slot again |
| `CORNIFER_DEV_MENU` | show the settings screen and try every option |
| `CORNIFER_DEV_STRIP` | forget half of the mapped rooms first, in memory only |
| `CORNIFER_DEV_DUMP` | write the map objects and state machines to text files |

## Release package

`scripts/package.ps1` builds the Release DLL and packs the zip for the Releases page into `dist`. It
checks that the files do not name the PC they were built on.

## What has been tested

The mod was tested on one PC (Windows, Steam) with one late-game save. Parts that save does not
have (grub map, own markers, a shade, areas without a map) were tested by changing the loaded game in
memory.

Screen shapes: 16:9, 21:9, 32:9, 16:10 and 4:3, in a window, at the default and the largest panel size.
The game fills every shape from 16:10 to about 2.39:1 (a 3440x1440 screen just fits) and adds black
bars outside that range. The minimap stays in the top right corner of the game's picture, inside the
bars.

Not tested:

- platforms other than Windows
- a playthrough from the start
- languages other than English
- full screen
- real key presses
- hiding during shops, conversations and cutscenes
- other mods running at the same time. Rooms, areas or pins that other map mods add will not appear.

## How it behaves in detail

- It uses the map art the game has already loaded. The game's own map is only read, never changed.
- It shows rooms you have mapped, the pins you have bought, grub pins if you own the grub map, your own
  map markers, area names, and your shade if you left one behind.
- It stays hidden until you own your first map, and in areas whose map you do not own, where the game's
  quick map has nothing to show either.
- It hides in menus, while paused, while the inventory or the game's own map is open, when the game puts
  its HUD away or its HUD option is off, and in places that are not on the map (dreams, White Palace,
  Godhome).
- With the Knight Marker setting "With Compass" and no charm, the map rests on the middle of the current
  room, so it does not give your position away.
- All names are drawn at one small size, which stays about the same on screen at every zoom. The names of
  whole areas, which look larger on the game's map, are brought down to the size of the place names.
- The show / hide key works only where the minimap can be seen. If a game action is bound to the same
  key, both will happen.

## Game files

This repository contains no game code and no game files, and should stay that way. The one picture from the
game is `docs/screenshot.jpg`, for the README.
