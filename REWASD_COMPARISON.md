# PadMorph vs reWASD: gaps and roadmap

Checked on 25 December 2026 against PadMorph's source code, reWASD 9.6.0 screenshots, and the reWASD website and help pages. Neither app was run side by side, so this compares features, not how well they perform.

## Summary

PadMorph already matches or beats reWASD on most mapping features. The safety and ease-of-use gaps in phases 1 and 2 are built, and so are the macro recorder, the mappings overlay and a controller tester. What remains is a few missing features.

## Where PadMorph already competes

**Same features in both:** single, double, triple, long, start and release press; turbo and toggle; shift layers; combos; radial menus; Rapid Trigger; crosshair; app detection; command-line control; battery, layer and profile overlays.

**PadMorph is ahead:**

| Area | PadMorph | reWASD |
|---|---|---|
| Price | Free | $14.99 Basic, from $39.99 Advanced |
| Virtual controllers at once | 16 | 4 slots |
| Virtual controller types | Also DualSense, Steam Deck, wheels, flight sticks, MIDI | Xbox 360, Xbox One, DS3, DS4, Switch Pro |
| Analog keyboards | More than 370 models listed | Tested with selected Wooting and Razer models |
| Controller sharing between PCs | Remote Link, local network or internet | Not found |

PadMorph's figures come from its README.

## What to improve

| Priority | Gap | Current state in PadMorph |
|---|---|---|
| Built | Updater followed the wrong app | Update checks are off until PadMorph has its own releases page |
| Built | Mute mouse movement | A switch on each mouse's page on Devices |
| Built | Emergency stop | Ctrl+Alt+Del cutoff and a Stop All Macros shortcut |
| Built | Simpler button editor | Turbo, Long, Short and Double Press are modes of the mapping row |
| Built | Undo for mapping edits | Undo button and Ctrl+Z, 50 steps |
| Built | In-game mappings overlay | A shortcut or macro step shows and hides it. Not over exclusive fullscreen |
| Built | Macro recorder | Record Actions turns a played sequence into steps with its timing. Sticks and triggers are recorded as fully pushed or not |
| Built | Controller tester | A page that checks buttons, sticks, triggers and keyboards |
| 2. Medium | Analog key press zones | No per-key zones; the reWASD importer drops them |
| 2. Medium | Game-specific profiles | 13 genre starters plus Steam Workshop. reWASD lists 1,283 Fortnite and 767 GTA 5 configs |
| 2. Medium | Global press times, minimum output hold | Press times are set per macro; no output hold found |
| 3. Later | Stream & Play | Phone controller exists, without game video or sound |
| 3. Later | Console output (ESP32, GIMX) | Not supported |

## Roadmap

### Phase 1: safety and input (built)

1. **Updates off** until PadMorph has its own releases page. This includes any PadForge update already downloaded.
2. **Stop All Macros:** one shortcut ends every macro and releases held keys, buttons, sticks, rumble and sounds. Press again to resume.
3. **Ctrl+Alt+Del cutoff:** stops macros, turns off virtual controllers and gives the mouse and keyboard back. UAC prompts and Win+L must not trigger it.
4. **Mute mouse movement** during mouse-to-stick. It mutes every mouse, not just one. Tested with simulated movement only, so check it with a real mouse.

### Phase 2: easier mapping (built)

Each mapping row's Mode list holds Toggle, Rapid Trigger, Turbo, On Long Press, On Short Press and On Double Press, with its time beside it. Mute is on the mouse's page on Devices. Undo for mapping edits.

### Phase 3: in-game and macro tools (partly built)

Built: mappings overlay, macro recorder and controller tester. Not built: analog key press zones, global press times and minimum output hold.

### Phase 4: content

Ready-made profiles for popular games.

### Phase 5: large projects

Stream & Play and console output. reWASD's streaming is new and limited to one phone on the local network, so it is not urgent.

## Licence limit

PadMorph is based on PadForge under CC BY-NC-SA 4.0. It can compete as a free app, but selling it needs permission from the PadForge contributors.

## Sources

- https://www.rewasd.com/
- https://www.rewasd.com/releases
- https://www.rewasd.com/checkout
- https://www.rewasd.com/advanced-controller-mapping
- https://help.rewasd.com/mapping-features/stream-and-play.html
- PadMorph source code and `README.md`
