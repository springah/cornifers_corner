# Cornifer's Corner

A Hollow Knight mod that keeps a small map in the top right corner of the screen while you play.

![The minimap in the top right corner during play](docs/screenshot.jpg)

- It follows the knight and uses the game's own map art.
- It shows what the game's map would show: mapped rooms, area names, the pins you bought, your own markers.
- It stays hidden until you own a map of the area you are in.
- It hides in menus, while the inventory or the big map is open, and in places that are not on the map.

## Requirements

- Hollow Knight 1.5.12620
- [Modding API](https://github.com/hk-modding/api/releases) v78 (`1.5.12620-78`, a pre-release); no other mods needed

## Install

Download the zip from [Releases](https://github.com/springah/cornifers_corner/releases) and unzip it into
`Hollow Knight/hollow_knight_Data/Managed/Mods`. New to mods? [TESTING.md](TESTING.md) goes step by step.

## Settings

In the game: Options, Mods, Cornifer's Corner Options.

| Setting | Values | Default |
| --- | --- | --- |
| Minimap | Off, On | On |
| Size | 20% to 50% of the picture height | 28% |
| Zoom | 50% to 200%, higher is closer | 100% |
| Opacity | 30% to 100% | 80% |
| Area Names | Off, On | On |
| Pin Size | 50% to 100% of the size on the game's map | 70% |
| Knight Marker | Always, or only with the Wayward Compass charm | Always |
| Show / Hide Key | None, M, N, B, V, G, H, F6, F7, F8 | M |

## Status

Early test build, 0.2.1, tried on one PC (Windows, Steam) with one late-game save.
Dreamer pins, flame pins and the Dream Gate are not shown.

Building it yourself and what has been tested: [DEVELOPMENT.md](DEVELOPMENT.md).

MIT licence, see [LICENSE](LICENSE). Unofficial fan project; Hollow Knight belongs to Team Cherry.
