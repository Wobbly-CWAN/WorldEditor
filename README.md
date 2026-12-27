# Build Mode

Build and rearrange things on the island in [Wobbly Life](https://store.steampowered.com/app/1211020/). Fly around, pick things from a window with pictures, and put them down: walls, floors, roofs, doors, furniture, lamps, buttons, vehicles and more. You can also move, colour or delete much of what's already on the island.

This is an early version (0.1.0). It does a lot, and it still has rough edges. Please read [Known limits](#known-limits) before you install it for a child.

## Install

You need Wobbly Life 1.2 on Steam and [CWAN](https://github.com/Wobbly-CWAN/CWAN/releases), the mod manager.

1. In CWAN, pick the game and click **Make modded copy**. Your normal game stays as it is.
2. In that copy, install **Build Mode**. CWAN adds Map Overlay, ModdingToolkit and BepInEx by itself.
3. Press **Play** in CWAN and load a world.

## Open it

Press **Tab** or **F2** (**R3**, the right stick click, on a gamepad) and pick **Build mode**. Your character stays where it is while you fly. You can only go so far from it; walk closer to build farther away. Right click (**B**) leaves.

## Controls

| What | Keyboard and mouse | Gamepad |
|---|---|---|
| Fly | WASD, mouse to look | sticks |
| Fly down, up | Q, E (or Space) | LT, RT |
| Fly faster | hold Shift | left stick click |
| Open and close the Build window | Tab or C | Y |
| Pick up, put down | left click | A |
| Cancel, or leave | right click | B |
| Change or colour a thing | F | X |
| Delete what you point at or hold | X or Delete | right stick click |
| Turn, or go to the next place | mouse wheel (R too) | LB, RB |
| Turn a little | Shift + wheel | |
| Up, down, or turn a wall round | Ctrl + wheel | D-pad up, down |
| Undo, redo | Ctrl+Z, Ctrl+Y | D-pad left, right |

The bar at the bottom of the screen shows the buttons that work at that moment. Hold left click (A) with a building part to lay a row of them.

## Your changes, and how to undo them

In the Build window, **Settings > Your changes** lists what you changed. From there you can put a deleted thing back, let a moved one loose, or delete something you added. Ctrl+Z undoes your last steps.

**Missions.** Things that missions need are protected. If you turn that off in Settings, a mission may stop working until you put its things back, and that world **never earns achievements again**. It can't be undone. Build Mode asks first, and copies your world to `CWAN-backups` in the copy's `Save` folder. If the world already earned no achievements, it makes no copy.

## Where the changes are saved

A modded copy made by CWAN has its own saves, separate from your normal game. It starts with a copy of the worlds you had when you made it. What you do in the copy doesn't show up in the normal game.

Build Mode keeps its changes in a file beside the world's save, and doesn't rewrite the game's own save with them:

```
%USERPROFILE%\AppData\LocalLow\RubberBandGames\Wobbly Life\CWAN\<copy id>\Save\<your Steam ID>\GameSaves\SaveSlot_<number>\Mods\cwan.mapoverlay.island.wobblymap
```

Older copies of it are in the `backups` folder next to it. On Linux the same path is inside the game's Proton prefix.

**To get the untouched world back**, pick one:

- Play your normal game from Steam. Build Mode never touched it.
- In the modded copy, uninstall Build Mode and Map Overlay in CWAN. Leave ModdingToolkit installed. It keeps the copy's worlds apart from your normal game's. Without it, the copy would use your normal worlds.
- To start building over: close the game, then delete `cwan.mapoverlay.island.wobblymap` in that world's `Mods` folder **and** the files in `Mods\backups` whose names start the same way. If you leave the backups, the mod brings your changes back from them.

## Removing the mod

Without the mod, the island is as the game made it: things you added aren't there, and things you moved, coloured or deleted are back in their old places. The file with your changes stays on disk, so installing the mod again brings them back. Achievements that you switched off stay off, as long as ModdingToolkit is installed.

Leave ModdingToolkit installed. It keeps the copy's worlds apart from your normal game's. Without it, the copy would use your normal worlds.

## Known limits

- **Early version.** Expect bugs. Keep an eye on it in a world you care about.
- **Your own local games only.** It isn't made for online play. While someone on another PC is in your game you can't build, and they may not see what you built. In someone else's game you can't build at all.
- **Slow on weak PCs**, most of all with a lot of things built.
- **Gamepad:** nobody has tried it yet with a real gamepad in hand. The buttons above are what it's set up to use.
- A wall that stands free on the ground can't be swapped for a window. A window can take a wall's place when the wall stands on the edge of a floor.
- Only the island: nothing can be changed in Space or the Arcade.
- Game version 1.2 on Steam. Game Pass isn't offered through CWAN yet.

Something broke? Open an [issue](https://github.com/Wobbly-CWAN/WorldEditor/issues) and say what you were doing. `BepInEx/LogOutput.log` in the copy's folder helps a lot.

## Building from source

This repo holds Build Mode (`BuildMode/`). It builds on [Map Overlay](https://github.com/Wobbly-CWAN/MapOverlay): clone it next to this one, build it in Release, then `dotnet build BuildMode/BuildMode.csproj -c Release`. Tests without the game: `dotnet test tests/BuildModeTests`.

`MapEditor/` is unfinished and isn't released. `BuildModeSelfTest/` is an in-game test for developers and isn't released either.

## License

[LGPL-3.0](LICENSE). This is a fan-made mod. It isn't made or endorsed by the makers of Wobbly Life.
