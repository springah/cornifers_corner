# Cornifer's Corner

A Hollow Knight mod: a small minimap in the top right corner of the screen.

Status: early development. The mod loads and appears in the mod list; the minimap itself is not in yet.

Targets Hollow Knight 1.5.12620 with Modding API v78 (pre-release).

This repository contains no game assets and no game code.

## Build

You need the .NET SDK and a copy of the game with the Modding API installed.

1. Copy `local.props.example` to `local.props` and set the path to the game's `Managed` folder
   (or set the environment variable `HOLLOW_KNIGHT_MANAGED`).
2. Run `dotnet build`. The DLL is copied into `Managed/Mods/CornifersCorner`.

## Licence

MIT, see `LICENSE`.
