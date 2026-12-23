# Cornifer's Corner

A Hollow Knight mod that keeps a small map in the top right corner of the screen while you play.
It is centred on the knight and follows as you move.

- It uses the map art the game has already loaded, so it looks like the game's own map.
- It shows what the game's map would show: rooms you have mapped, the pins you have bought, grub
  pins if you own the grub map, your own map markers, area names, and your shade if you left one
  behind.
- It stays hidden until you own your first map, and in areas whose map you do not own, where the
  game's quick map has nothing to show either.
- It hides in menus, while paused, while the inventory or the game's own map is open, when the game
  puts its HUD away or its HUD option is off, and in places that are not on the map (dreams, White
  Palace, Godhome).

**Status:** early version, 0.2.1. Tested on one PC (Windows, Steam) with one late-game save. Parts
that save does not have (grub map, own markers, a shade, areas without a map) were tested by changing
the loaded game in memory. Not tested: other platforms, a playthrough from the start, languages other
than English, real key presses, and hiding during shops, conversations and cutscenes. Not tested with
other map mods; rooms, areas or pins they add will not appear.
Dreamer pins, flame pins and the Dream Gate are not shown.

## Requirements

- Hollow Knight 1.5.12620
- [Hollow Knight Modding API](https://github.com/hk-modding/api/releases) v78 (`1.5.12620-78`, a pre-release)

No other mods are needed.

## Install

Download the zip from the [Releases page](https://github.com/springah/cornifers_corner/releases) and
unzip it into the game's `Mods` folder, so that `CornifersCorner.dll` ends up in:

    Hollow Knight/hollow_knight_Data/Managed/Mods/CornifersCorner/

New to mods, or helping to test? [TESTING.md](TESTING.md) goes through it step by step, including the
Modding API, backing up your saves and reporting problems.

## Settings

In the game: Options, Mods, Cornifer's Corner Options.

| Setting | Values | Default |
| --- | --- | --- |
| Minimap | Off, On | On |
| Size | 20% to 50% of the height of the game's picture | 28% |
| Zoom | 50% to 200%, higher is closer | 100% |
| Opacity | 30% to 100% | 80% |
| Area Names | Off, On | On |
| Pin Size | 50% to 100% of the size on the game's map; does not change the knight | 70% |
| Knight Marker | Always, With Compass (only while Wayward Compass is equipped) | Always |
| Show / Hide Key | None, M, N, B, V, G, H, F6, F7, F8 | M |

With "With Compass" and no charm, the map rests on the middle of the current room, so it does not
give your position away.

All names are drawn at one small size, which stays about the same on screen at every zoom. The names of
whole areas, which look larger on the game's map, are brought down to the size of the place names.

The show / hide key works only where the minimap can be seen. If you have bound a game action to the
same key, both will happen; pick another key or None.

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
| `CORNIFER_DEV_DOOR` | `door>Scene:gate`: go through this door of the last scene |
| `CORNIFER_DEV_NAMES` | area names at several zooms, and off |
| `CORNIFER_DEV_PINS` | several pin sizes at several zooms |
| `CORNIFER_DEV_GRUBS` | `map` or `nomap`: with or without the grub map, some grubs not freed, in memory only |
| `CORNIFER_DEV_MARKERS` | `place` or `none`: a few own markers and a shade, or no markers, in memory only |
| `CORNIFER_DEV_UNOWNED` | Greenpath without its map, then without any map, in memory only |
| `CORNIFER_DEV_BREAK` | the HUD option, the key's effect, and a damaged game map |
| `CORNIFER_DEV_RELOAD` | go to the main menu and load the slot again |
| `CORNIFER_DEV_MENU` | show the settings screen and try every option |
| `CORNIFER_DEV_STRIP` | forget half of the mapped rooms first, in memory only |
| `CORNIFER_DEV_DUMP` | write the map objects and state machines to text files |

## Licence

MIT, see `LICENSE`. This repository contains no game code and no game assets. Hollow Knight belongs
to Team Cherry; this is an unofficial fan project.
