# PadMorph: what was built and what to check

28 December 2026

## The app

`PadMorph.App/bin/Release/net10.0-windows10.0.26100.0/win-x64/publish/PadMorph.exe`

It asks for administrator rights when it starts. The finished exe was started twice: it opened, responded and closed cleanly. Its pages were checked in the test build of the same code, not by clicking through this exe. PadMorph saves its settings beside the exe, so put it in a folder of its own.

## What was added

| Feature | Where |
|---|---|
| Turbo, On Long Press, On Short Press, On Double Press | The Mode list on any mapping row |
| Controller Tester | Its own page in the sidebar. Checks buttons, sticks, triggers and keyboards |
| Record Actions | In a macro, beside Add Action. Turns a played sequence into steps with its timing |
| Mappings on screen | Show or Hide Mappings: a Profiles page shortcut, or a macro step |
| New app icon | The exe, window and tray |
| Undo for mappings | Undo button beside Map All, or Ctrl+Z (50 steps, no redo) |
| Stop All Macros | Profiles page shortcut, or a macro step. Use it again to resume |
| Ctrl+Alt+Del stops remapping | On by default. Settings > Input Engine |
| Mute Mouse Movement | A mouse's page on Devices. It mutes every mouse |
| Updates off | An update would have replaced PadMorph with PadForge |

The rest of the interface keeps its existing design.

## Security

Fixed:

- Importing a shared profile now lists every program its macros run, and any sound loaded from a network path, and asks first.
- PadMorph starts the Windows task scheduler tool by its full path, so another program cannot be run in its place with administrator rights.

Checked with no problem found: NuGet packages with known vulnerabilities, driver downloads, archive and XML imports, and the local automation connection.

Left as designed, but worth knowing:

- The web controller over HTTPS needs no code, so anyone on your network can use it while it is on.
- Game telemetry and head tracking accept data from the whole network while they are on.

## Tests

The full run on 27 December passed about 27,700 tests. One part of it, the automation tests, did not finish; most of those were run again on 28 December and passed.

- **5 failures came from the new pages.** All are fixed and pass.
- **9 are lighting tests** that find an extra lighting device, probably this laptop's own keyboard lighting.
- **6 check behaviour without administrator rights**, and failed because the tests ran with them. Run again without them, they pass.
- **2 depend on speed or animation timing** and fail on this PC even when run alone.
- **1 needs the rename committed**, so that the build can read its version number.
- **1 (a shared PlayStation controller) passed** when run again.

The full suite was not run again after the fixes, only the affected groups.

Press modes, Undo and Stop All Macros were also tried in the running app with a virtual controller. The macro recorder and the mappings overlay were tested by automated tests, not yet in a game.

## Check by hand

1. Settings shows no update controls.
2. Start a turbo macro and a latched key, then use Stop All Macros. Both stop and no key stays stuck.
3. Map the mouse to a stick with Mute Mouse Movement on. The pointer stays still and the stick moves.
4. Press Ctrl+Alt+Del, then Cancel. The virtual controllers are off, and come back when you turn them on from Home.
5. Open an administrator prompt, then press Win+L. Remapping stays on after both.
6. Change a mapping and press Ctrl+Z.
7. Try each new press mode on a real button.
8. Open Controller Tester with a real controller.
9. Record a macro with Record Actions and play it back.
10. Add a Show or Hide Mappings shortcut on Profiles and use it in a game.

## Not built

Analog key zones, global press times, ready-made game profiles, game streaming and console output. `REWASD_COMPARISON.md` has the roadmap.

## Before you release PadMorph

- **You cannot sell it** without permission from the PadForge contributors (CC BY-NC-SA 4.0).
- The report link and the "submit mapping" link still go to PadForge.
- Some translated text for the new press modes was put together from existing translations and has not been reviewed. Malagasy and Zulu are partly in English.
- The README's picture of the Updates card is out of date.
