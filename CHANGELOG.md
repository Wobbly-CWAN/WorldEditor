# Changelog

## 0.6.0 (2027-01-02)

Needs ModdingToolkit 0.10.1 and Map Overlay 0.6.0.

- Added: 24 moving obstacles and a speed pad from the arcade's Wobble Run, such as hammers, turning discs and beach ball cannons. They move for everybody, vanilla players too, as soon as they're put down.
- Added: Save this world as a map, in Settings, Your changes. What you built on the island becomes a map file of its own, for the Map Editor to open. Your world stays as it is. Playing maps in Tag, Race, Football and Hide and seek needs WobblyScript 1.3.0 and new game packs, which come later.
- Added: while a script has loaded a map, Build Mode says so, with the map's name, when you can't build.
- Changed: Build Mode is closed while a game mode of WobblyScript 1.3.0 or later runs. If one starts while you build, what's in your hand goes back and a typed name is kept.
- Changed: a name you're typing is kept when you press another button in the Change window.

## 0.5.0 (2027-01-02)

Needs ModdingToolkit 0.7.2 and Map Overlay 0.5.0.

- Added: two more looks for a marker in play. Column is the game's column of light, in green, yellow, red or chequered. Race ring is the game's green ring. Everybody sees them, vanilla players too.
- Their size is fixed, and only the marker's own area counts. The Change window says so when the two don't fit.
- A world with them opens in 0.4.0, which shows a beam or a ring on the host's PC instead.

## 0.4.0 (2027-01-01)

Needs ModdingToolkit 0.7.2 and Map Overlay 0.4.0.

- Added: box, round and ring markers, and start places, for game modes and scripts. You see them while building; in play they're hidden and nothing bumps into them. They go on the ground, on water, in the air, and inside buildings. A ring put on the ground or on water stands a quarter of its height into it, so you can walk or sail through.
- A marker can count loose things such as a ball: tick Things in its Change window, and narrow it with Which things and Also while carried.
- Markers with the same name can be numbered. A copy of a numbered one gets the next number, and lines show the order of ring markers and checkpoints.
- Added: a marker can be seen while playing, as a ring or a beam of light 60 m high, in eight colours. Only the host's PC shows it. A ring marker shows as a ring unless you choose otherwise.
- Added: a box to tick in a marker's Change window for foam blocks. It puts a foam block on each side of the marker, which everybody sees.
- Added: markers and start places go up to 300 m, by the Up slider (height above the ground) in the Change window or with the wheel, whose steps grow with the height. One that is far off can be changed, copied and deleted by looking at it.
- A marker's size can be set in its Change window, from 0.5 to 100 m (a ring from 2 to 60 m, a round one's width from 1 m).
- The spawn point, the start place and the markers are in a group of their own, Special.
- While a script has changed a door or a lamp, Build Mode tells you that they look the way you built them until you leave.
- Vanilla players don't see walls, floors, roofs and ramps you build, but they can bump into them. Things that are for looks only mostly show on the host's PC alone.
- Vanilla players now see the game's ten House walls you place, and a number of other things of the game that stay where they are.
- Added: the arcade's nine foam blocks, under Toys & beach. Vanilla players see them.
- Added: a For scripts row in the Change window. Give things tags such as checkpoint, so that script packs can find them. Markers and start places offer checkpoint, start and change without typing. A copy of a marker keeps its tags.
- Added: values in For scripts, such as laps 3 or circuit Yes, for script packs to read. Make your own, or pick circuit, laps and vehicle on markers and start places. A copy of a marker keeps its values. For a race, set them on the start place with number 1.
- Added: a Name row in the Change window, up to 40 characters. The list of changes shows it.
- Added: ceiling lamps can have their own light colour and a brightness from 0 to 2. Maps from 0.3.0 look the same.
- A copied lamp keeps its light colour and brightness.
- Added: walls, windows and doorways go on top of walls, with or without a floor between. Roofs, lamps and Paint Mode's room step go by the full height.
- Fixed: on a slow PC, holding Q or E (LT or RT) counted as a tap and moved one small step.
- Added: a marker can be a kill zone or a checkpoint, without a script. Whoever gets into a kill zone goes back to their last checkpoint, or the nearest spawn point. It works for vanilla players too.
- You can now walk through the doorway of Yellow Outline Wall with Door.
- Worlds saved by 0.1.0, 0.2.0 and 0.3.0 load as before.

## 0.3.0

Needs ModdingToolkit 0.7.0 and Map Overlay 0.3.0.

- **Paint mode**, in the mod menu and as **Paint** in the Build window: fly round with a brush and click what you want painted. Hold and sweep for more.
- A bar with ten paints at the bottom of the view. **F** (**X**) pins one so it stays; pinned paints stand together at the left and are kept for next time.
- Tab (Y) opens all the paints: 24 colours, any other colour, a second colour for things with two, and pins.
- A wall has two sides, each with its own paint.
- A paint with one colour paints the whole of a thing with two parts, such as a chair and its cushion. A paint with two colours gives each part its own.
- Ctrl + wheel (D-pad up, down) changes how much one click paints: a wall, floor or roof tile, the room or roof, or the whole building.
- Point at a house's wall from outside and the room step paints the outside of the walls joined to it, on that floor. The inside isn't touched.
- A sound and a splash ring at the aim when paint goes on or comes off.
- A dropper that takes a colour from anything you see, and taking the paint off with X or Delete (right stick click).
- Plain colours only for now. Furniture, vehicles and fences are coloured as before, the whole thing at once.
- A wall that reaches past a room has one paint on that side, so where a partition meets the middle of an 8 m wall both rooms see it.
- A fence run stops at a gate.
- A door from the game, held at a wall, shows the wall around it with the opening it will get. On a plain wall the outline is green, since nothing is taken away.
- Take a door out of its wall, by moving or deleting it, and the wall is whole again in its paints. One undo brings the door and its doorway back. This is for doors you place from now on; a doorway you built yourself stays.
- New in the menu: Trampoline, Bouncy Castle, Pool Noodle, Floating Bed, two sandwiches and Jelly.
- More of the game's things work when you place them: lily pads (they sink under you, the pink one bounces), the conveyor belt, the golf tee, the talking sofa, telescopes, fire hoses, and the gong (hit it with something you can carry, like the Gong Hammer).
- Those you placed with an earlier version, for looks then, work now too.
- Beds, wardrobes, vehicle phones and toilets you place beside a house that's for sale can be used. The house's own things stay locked until you buy it.
- A copied ceiling lamp keeps its frame's colour.
- Worlds saved by 0.1.0 and 0.2.0 load as before.

## 0.2.0

Needs ModdingToolkit 0.7.0 and Map Overlay 0.2.0.

- Point at a button to see what it's connected to. **Link** in its Change window connects it to more doors and lamps, or takes one off.
- Copy what you point at with the middle mouse button or R (RB). The copy is turned as the original.
- Z (LB) with empty hands gives you the last thing you had in your hand again.
- Ctrl + wheel (D-pad up, down) lifts or lowers a wall, window, doorway, fence, stairs, steps or ramp that is in its place, 10 cm at a time.
- A part goes to the first place you look through, a near miss counting, and no longer to one far behind it. The wheel goes on to the places behind.
- Steps and ramps go anywhere, and snap to a house's entrance.
- One roof in the Build window.
- You stay put when you stop on ramps, steps and stairs on the way up.
- You only see a spawn point while building.
- Fine tuning: Q and E move a thing down and up (they did nothing on a keyboard) and turn it in rotation. The wheel turns one degree a notch, and a tenth with Shift.
- Walls on an upper floor no longer show under it from the storey below. Houses already built are fixed too.

## 0.1.0

First release of Build Mode. Needs ModdingToolkit 0.7.0 and Map Overlay 0.1.0. Game 1.2.

- Fly around the island and build with walls, floors and roofs.
- Add things from a window with pictures: furniture, lamps, doors, gates, decoration, vehicles and more.
- Move, turn, colour and delete things, also much of what was already there.
- Buttons and levers that open doors and switch lamps.
- Undo and redo, and a list of your changes.
- Keyboard and mouse, or gamepad.

Known limits: early version; your own local games only; slow on weak PCs; not tried yet with a real gamepad; a free-standing wall can't be swapped for a window.
