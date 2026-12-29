# Build Mode

Build and rearrange things on the island in [Wobbly Life](https://store.steampowered.com/app/1211020/). Fly around, pick things from a window with pictures, and put them down: walls, floors, roofs, doors, furniture, lamps, buttons, vehicles and more. You can also move, colour or delete much of what's already on the island.

This is an early version (0.2.0). It does a lot, and it still has rough edges. Please read [Known limits](#known-limits) before you install it for a child.

## Install

You need Wobbly Life 1.2, on Steam or PC Game Pass, and [CWAN](https://github.com/Wobbly-CWAN/CWAN/releases), the mod manager.

On Steam:

1. In CWAN, pick the game and click **Make modded copy**. Your normal game stays as it is.
2. In that copy, install **Build Mode**. CWAN adds Map Overlay, ModdingToolkit and BepInEx by itself.
3. Press **Play** in CWAN and load a world.

On PC Game Pass (the Xbox app on a Windows PC, not an Xbox console):

1. Start the game once from the Xbox app.
2. In CWAN, pick **Wobbly Life (Xbox app)** and click **Add mods**. The Xbox game can't be copied, so the mods go into the game you have, for everyone who plays it on that PC.
3. Tick **Build Mode**, click **Apply**, then **Apply** again.
4. Press **Play**. With mods on you start with no worlds, so make a new one. Your Xbox worlds are kept apart and come back when you remove the mods.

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
| Turn, or go to the next place, while holding | mouse wheel (R too) | LB, RB |
| Copy what you point at | middle click or R | RB |
| The last thing again, with empty hands (no key where Z flies forward, as on AZERTY) | Z | LB |
| Turn a little | Shift + wheel | |
| Up, down, or turn a wall round | Ctrl + wheel | D-pad up, down |
| Undo, redo | Ctrl+Z, Ctrl+Y | D-pad left, right |

**Where a part goes.** To the first place you look through, and a near miss counts. Nothing far behind a wall is picked. For a place behind the one shown, turn the wheel (**LB**, **RB**), a notch a place. From above, point at the foot of the floor's edge you want. A wall that's there is swapped by pointing anywhere at it. Where the same wall stands already, the outline is red; for a place out from the house's corner, point at the ground there or turn the wheel. A part of ours in a free place (not a floor or a roof) goes up and down 10 cm a notch with Ctrl + wheel (D-pad up, down), from 1 m under its place to 5 m over it. Another place starts at its normal height again.

**Copy and the last thing again.** A copy has the colours and size of what you point at, and is turned the same way. **Z** (**LB**) gives you a new one of the last thing you had in your hand, also after you deleted it; it doesn't undo anything. Ready-made sets while they're whole (their parts can be copied), the spawn point, trees and other scenery, and some of the game's own things can't be copied. **Z** still gives you a new ready-made set or spawn point that you had in your hand. On an AZERTY keyboard Z flies forward, so there's no key for the last thing there.

**Fine tuning.** Hold left click (**A**) as you put a thing down, or point at one and press **F** (**X**), then pick a fine tune row.

| What, while fine tuning | Keyboard and mouse | Gamepad |
|---|---|---|
| Move the thing (position) or lean it (rotation) | WASD, arrows for a tiny step | left stick, D-pad |
| Down, up (position) | Q, E (or Space) | LT, RT |
| Turn left, right (rotation) | Q, E (R turns right) | LT, RT |
| Turn a degree at a time | mouse wheel | LB, RB |
| Turn a tenth of a degree | Shift + wheel | |
| Switch position and rotation | F | X |
| Stand it straight (rotation) | C | Y |
| Keep, put it back | left click, right click | A, B |

**Spawn point.** Put one down and whoever gets knocked out near it comes back there. You only see it while building.

**Buttons.** A button connects itself to the nearest door or lamp when you put it down. To change that, point at it, press **F** (**X**), choose **Link** and click doors and lamps. Right click (**B**) when you're done.

The bar at the bottom of the screen shows the buttons that work at that moment. Hold left click (A) with a building part to lay a row of them.

## Your changes, and how to undo them

In the Build window, **Settings > Your changes** lists what you changed. From there you can put a deleted thing back, let a moved one loose, or delete something you added. Ctrl+Z undoes your last steps.

**Missions.** Things that missions need are protected. If you turn that off in Settings, a mission may stop working until you put its things back, and that world **never earns achievements again**. It can't be undone. Build Mode asks first, and copies your world to `CWAN-backups` in the copy's `Save` folder. If the world already earned no achievements, it makes no copy.

## Where the changes are saved

On Steam, a modded copy made by CWAN has its own saves, separate from your normal game. It starts with a copy of the worlds you had when you made it. What you do in the copy doesn't show up in the normal game.

Build Mode keeps its changes in a file beside the world's save, and doesn't rewrite the game's own save with them:

```
%USERPROFILE%\AppData\LocalLow\RubberBandGames\Wobbly Life\CWAN\<copy id>\Save\<your Steam ID>\GameSaves\SaveSlot_<number>\Mods\cwan.mapoverlay.island.wobblymap
```

Older copies of it are in the `backups` folder next to it. On Linux the same path is inside the game's Proton prefix.

On Game Pass the modded worlds are under `%USERPROFILE%\AppData\LocalLow\RubberBandGames\Wobbly Life\CWAN\<id>\Save`, with each world's `Mods` folder inside. Your Xbox cloud saves aren't opened or changed.

**To get the untouched world back**, pick one:

- Steam: play your normal game from Steam. Build Mode never touched it.
- Game Pass: in CWAN, choose **File > Remove all mods**. Your Xbox worlds come back.
- In the modded copy, uninstall Build Mode and Map Overlay in CWAN. Leave ModdingToolkit installed. It keeps the copy's worlds apart from your normal game's. Without it, the copy would use your normal worlds.
- To start building over: close the game, then delete `cwan.mapoverlay.island.wobblymap` in that world's `Mods` folder **and** the files in `Mods\backups` whose names start the same way. If you leave the backups, the mod brings your changes back from them.

## Removing the mod

Without the mod, the island is as the game made it: things you added aren't there, and things you moved, coloured or deleted are back in their old places. The file with your changes stays on disk, so installing the mod again brings them back. Achievements that you switched off stay off, as long as ModdingToolkit is installed.

Leave ModdingToolkit installed. It keeps the copy's worlds apart from your normal game's. Without it, the copy would use your normal worlds.

## Known limits

- **Early version.** Expect bugs. Keep an eye on it in a world you care about.
- **Your own local games only.** It isn't made for online play. While someone on another PC is in your game you can't build, and they may not see what you built. In someone else's game you can't build at all.
- **Game Pass: don't host online.** On Game Pass, play local games only. Don't host online with these mods for now, because a world set to friends only may not stay so.
- **Slow on weak PCs**, most of all with a lot of things built.
- **Gamepad:** nobody has tried it yet with a real gamepad in hand. The buttons above are what it's set up to use.
- A wall that stands free on the ground can't be swapped for a window. A window can take a wall's place when the wall stands on the edge of a floor.
- Only the island: nothing can be changed in Space or the Arcade.
- Game version 1.2 only, on Steam or PC Game Pass.

Something broke? Open an [issue](https://github.com/Wobbly-CWAN/WorldEditor/issues) and say what you were doing. `BepInEx/LogOutput.log` in the copy's folder helps a lot.

## Building from source

This repo holds Build Mode (`BuildMode/`). It builds on [Map Overlay](https://github.com/Wobbly-CWAN/MapOverlay): clone it next to this one, build it in Release, then `dotnet build BuildMode/BuildMode.csproj -c Release`. Tests without the game: `dotnet test tests/BuildModeTests`.

`MapEditor/` is unfinished and isn't released. `BuildModeSelfTest/` is an in-game test for developers and isn't released either.

## License

[LGPL-3.0](LICENSE). This is a fan-made mod. It isn't made or endorsed by the makers of Wobbly Life.
