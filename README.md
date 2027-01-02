# Build Mode

Build and rearrange things on the island in [Wobbly Life](https://store.steampowered.com/app/1211020/). Fly around, pick things from a window with pictures, and put them down: walls, floors, roofs, doors, furniture, lamps, buttons, vehicles and more. You can also move, colour or delete much of what's already on the island.

This is an early version (0.6.0). It does a lot, and it still has rough edges. Please read [Known limits](#known-limits) before you install it.

Vanilla players are players who don't have the mods.

To make maps of your own, as files you can pass on, use the [Map Editor](https://github.com/Wobbly-CWAN/MapEditor), a separate mod.

## Install

You need Wobbly Life 1.2, on Steam or PC Game Pass, and [CWAN](https://github.com/Wobbly-CWAN/CWAN/releases), the mod manager.

On Steam:

1. In CWAN, pick the game and click **Create modded instance...**. CWAN makes a copy of the game for mods, and your normal game stays as it is.
2. In that copy, install **Build Mode**. CWAN adds Map Overlay, ModdingToolkit and BepInEx by itself.
3. Press **Play** in CWAN and load a world.

On PC Game Pass (the Xbox app on a Windows PC, not an Xbox console):

1. Start the game once from the Xbox app.
2. In CWAN, pick **Wobbly Life (Xbox app)** and click **Add mods**. The Xbox game can't be copied, so the mods go into the game you have, for everyone who plays it on that PC.
3. Tick **Build Mode**, click **Apply**, then **Apply** again.
4. Press **Play**. With mods on you start with no worlds, so make a new one. Your Xbox worlds are kept apart and come back when you remove the mods.

## Open it

Press **Tab** or **F2** (**R3**, the right stick click, on a gamepad) and pick **Build mode**. Your character stays where it is while you fly. You can only go so far from it; walk closer to build farther away. Right click (**B**) leaves.

While a game mode of WobblyScript 1.3.0 or later runs, Build Mode is closed. It opens again when the game ends.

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

**Where a part goes.** To the first place you look through, and a near miss counts. Nothing far behind a wall is picked. For a place behind the one shown, turn the wheel (**LB**, **RB**), a notch a place. From above, point at the foot of the floor's edge you want. A wall of yours that's there is swapped by pointing at it below its top metre. Where the same wall stands already, the outline is red; for a place out from the house's corner, point at the ground there or turn the wheel. A part of ours in a free place (not a floor or a roof) goes up and down 10 cm a notch with Ctrl + wheel (D-pad up, down), from 1 m under its place to 5 m over it. Another place starts at its normal height again.

**Moving obstacles.** There are 24 moving obstacles and a speed pad from the arcade's Wobble Run. They move as soon as you put them down, for vanilla players too.

**While a map is loaded** by a script or a game you can't build. Build Mode says so, with the map's name. End the map in **F2**, **Maps**.

**Walls on walls.** Hold a wall, window or doorway and point at the top of a wall that's there: the new one goes on it, as high as you like. Point lower and it takes the old one's place. You can put a floor in between later. When more than half the walls of a closed room are raised, its roof goes on the top ones. Fences and the game's own walls don't go on top.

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

**Markers and start places.** They're in the **Special** group of the Build window, next to the spawn point. A box, round or ring marker marks a place for a game mode or a script, and a start place says where to begin and which way to face. You see them while building. In play, a ring marker shows as a ring and the others are hidden, until you choose otherwise, and nothing bumps into them. A marker goes on the ground or the water you point at, and floats in front of you when there's neither. Give markers one name and numbers to make a course: a copy gets the next number. A line leads from each ring marker or checkpoint to the next one of its course; "Gate 7" and "Gate 8" are both on the course Gate.

**A marker in play.** In its Change window, **Look in play** makes it a ring (on a box, a frame on the ground) or a beam of light 60 m high, in one of eight colours. Only the host's PC shows these.

Two more looks are the game's own, so everybody sees them, vanilla players too. **Column** is a column of light from the game's races, 24 m wide and 26 m high, in green, yellow, red or chequered. **Race ring** is the game's green ring, 29 m across. Their size is fixed, and only the marker's own area counts: the window says when the two don't fit. Nothing is paid and no race of the game starts. Put each checkpoint where it can be seen from the one before, at most 150 m away with columns and 100 m with the race ring. A map has at most 32 of them at once; the others show a beam or a ring on the host's PC.

Tick **Foam blocks for vanilla** to put a yellow and red foam block on each side of it, which everybody sees. The blocks are ordinary things: you can move or delete them, and they stay where they are when the marker moves.

**Kill zone and checkpoint.** A marker can be a kill zone or a checkpoint, without a script. Whoever gets into a kill zone goes back to their last checkpoint, or the nearest spawn point. It works for vanilla players too. They get out of a car first; the car stays. A thing you placed that they had in their hands goes back to its place. Kill zones don't work during a job, so somebody on a job isn't put back.

**Height.** A marker or start place goes up to 300 m: set **Up**, the height above the ground, in its Change window, or use Ctrl + wheel (D-pad up, down) while you carry it. Your camera stays within 80 m of your character. To change, copy or delete one that is far off, look at it. For planes, put start places about 150 m above the highest ground on the way. A plane loses about 80 m before it flies.

**Doors.** A door from the game, held at a wall, shows the opening it will get. It goes into the wall, and the wall gets an opening for it. Take the door out and the wall is whole again. A doorway you built yourself stays.

**Buttons.** A button connects itself to the nearest door or lamp when you put it down. To change that, point at it, press **F** (**X**), choose **Link** and click doors and lamps. Right click (**B**) when you're done.

**Name:** give a thing a name in its Change window. The list of changes shows it and finds it by that name; capitals don't matter.

**Light colour** and **Brightness** of a ceiling lamp are in its Change window. Without a light colour the light takes the shade's.

The bar at the bottom of the screen shows the buttons that work at that moment. Hold left click (A) with a building part to lay a row of them.

## Paint mode

New in 0.3.0. You fly as in Build mode, with a brush instead of a hand, and click what you want painted.

**Open it.** Press **Tab** or **F2** (**R3** on a gamepad) and pick **Paint mode**. If you are building already, put down what you hold and pick **Paint** at the top of the Build window. On a keyboard, **F2** and **Paint mode** does the same, and **Build mode** there switches back. Right click (**B**) takes you back to building, or leaves if you came straight from the mod menu.

| What | Keyboard and mouse | Gamepad |
|---|---|---|
| Paint; hold and sweep for more | left click | A |
| Take the paint off | X or Delete | right stick click |
| Next, previous paint in the bar | mouse wheel (R too) | RB, LB |
| Pin or unpin the chosen paint | F | X |
| How much one click paints | Ctrl + wheel | D-pad up, down |
| All paints (the Paint window) | Tab or C | Y |
| Back to building, or leave | right click | B |
| Undo, redo | Ctrl+Z, Ctrl+Y | D-pad left, right |

**The bar** at the bottom holds ten paints. The first time it has red, orange, yellow, green, turquoise, blue, purple, pink, white and brown. Wheel down (**RB**) goes to the next one and wheel up (**LB**) to the one before, as a list scrolls. A new paint takes the place of the one you haven't used for longest. Each player has their own bar, also in split screen, and the game remembers it.

**Pins.** **F** (**X**) pins the chosen paint, and unpins it again. A pinned paint has a small pin on it and is never pushed out. The pinned ones stand together at the left. You can pin eight of the ten, so two places stay free for new paints.

**A ding and a ring** at the aim say that paint went on; for more than one thing the ring shows how many. Paint that comes off, or an undo, sounds different and the ring closes. A click that changed nothing gives a small tick and the brush shakes.

**The dropper** stands left of the bar. Click anything you see and its colour goes into your brush and your bar.

**The Paint window** (**Tab** or **C**, **Y**) has 24 colours with their names. Click one and it's in your brush. **More colours** gives you any other colour. A paint with one colour paints the whole thing, both parts of a chair or a lamp alike. **Colour 2** gives the second part its own colour. Posts and frames of walls stay off-white, and some furniture keeps parts in its own colour (handles, screens, metal). **F** (**X**, or a right click) on a colour pins it without closing the window.

**How much one click paints.** Ctrl + wheel (D-pad up, down) goes through the steps. The icons beside the bar show them, and the step's name shows for a moment when it changes. What a click would paint is outlined before you click.

| You point at | First step | Second step | Third step |
|---|---|---|---|
| A wall, window or doorway, from inside | This tile | All walls in this room | All walls in this building (its inside walls) |
| A wall, window or doorway, from outside | This tile | The outside of these walls | All walls in this building (its outside walls) |
| A floor | This tile | All floors in this room | All floors in this building |
| A roof | This tile | All connected pieces | All roofs of this building |
| A fence | This one | The whole run | |
| Furniture, vehicles and everything else | This one | | |

**Walls have two sides.** A click paints the side you look at, so you can paint a room without changing the outside of the house, and the other way round.

**From outside.** Point at a house's wall from the street and choose the second step: it paints the outside of the walls joined to that one, on that floor of the house. The inside isn't touched. A shed that doesn't touch the house isn't painted either, and neither is the storey above. For every outside wall of the building, use the third step.

**A room** is a place closed in by walls all round. Windows and doorways count as walls. If there's a gap, the second step is greyed and the game says "This wall isn't in a closed room." A click then paints the one wall. A room without a floor between its two rows of walls is painted to the top. From outside, one click paints one row.

**Taking paint off.** **X** or **Delete** (right stick click) gives a thing its own colour back. It follows the same steps, so it can clear a whole room.

Known limits of Paint mode:

- Plain colours only for now. No patterns or textures yet.
- Furniture, vehicles and fences are coloured as before: the whole thing in one colour, and a second colour where the thing has two. Only walls have two sides.
- The room and building steps work on walls, floors and roofs that you built with Build Mode. Other things are painted one at a time.
- Where one long wall reaches past a room, that side has one paint along its whole length. So where a partition meets the middle of an 8 m wall, both rooms see the same paint on it.
- A porch or balcony counts as outside.
- A fence run stops at a gate.
- Some things can't be painted: scenery, things a mission needs while they are protected, and things without a colour of their own. The game says that it "keeps its colour".
- If you go back to 0.2.0, a world painted in 0.3.0 still opens. It shows a wall's front paint on both sides.
- If you go back to 0.3.0, a world with markers, start places or walls on walls still opens. The markers stay in the file and aren't shown.

## Your changes, and how to undo them

In the Build window, **Settings > Your changes** lists what you changed. From there you can put a deleted thing back, let a moved one loose, or delete something you added. Ctrl+Z undoes your last steps.

**Save this world as a map.** In **Settings > Your changes**, **Save this world as a map** asks for a title and an author, and saves what you built on the island as a map file of its own. The [Map Editor](https://github.com/Wobbly-CWAN/MapEditor) can open it. Your world stays as it is. Playing maps in Tag, Race, Football and Hide and seek needs WobblyScript 1.3.0 and new game packs, which come later.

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
- **What vanilla players see.** They see the game's own things you place that stay put and work, and the loose ones: most furniture, most doors, vehicles you can drive, the ten House walls and the foam blocks.
- **What they don't see.** The parts Build Mode builds itself: walls, windows, doorways, floors, roofs, ramps, steps, stairs, the building set's own fence, ceiling lamps and the spawn point. Walls, floors, roofs and ramps are still solid, so vanilla players can bump into them and stand on them.
- Things that are for looks only mostly show on the host's PC alone, such as trains, many shops and machines, and some TVs and kitchen machines. Marker rings and beams show only on the host's PC; columns and race rings show to everybody. Foam blocks show to everybody.
- **Some of the game's things are for looks only**, such as shops, cash machines, job machines, puzzle parts and the cannon. Nothing you place earns money or counts for a mission.
- **Your own local games only.** It isn't made for online play. While someone on another PC is in your game you can't build, and they may not see what you built. In someone else's game you can't build at all.
- **Friends only isn't a lock.** It hides your game from the server list, but anyone with the invite code can still join.
- **Slow on weak PCs**, most of all with a lot of things built.
- **Gamepad:** nobody has tried it yet with a real gamepad in hand. The buttons above are what it's set up to use.
- A wall that stands free on the ground can't be swapped for a window. A window can take a wall's place when the wall stands on the edge of a floor.
- Only the island: nothing can be changed in Space or the Arcade.
- Game version 1.2 only, on Steam or PC Game Pass.

Something broke? Open an [issue](https://github.com/Wobbly-CWAN/WorldEditor/issues) and say what you were doing. `BepInEx/LogOutput.log` in the copy's folder helps a lot.

## Building from source

This repo holds Build Mode (`BuildMode/`). It builds on [Map Overlay](https://github.com/Wobbly-CWAN/MapOverlay): clone it next to this one, build it in Release, then `dotnet build BuildMode/BuildMode.csproj -c Release`. Tests without the game: `dotnet test tests/BuildModeTests`.

`BuildModeSelfTest/` is an in-game test for developers and isn't released.

## License

[LGPL-3.0](LICENSE). This is a fan-made mod. It isn't made or endorsed by the makers of Wobbly Life.
