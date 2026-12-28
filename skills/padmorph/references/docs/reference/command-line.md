<!-- https://padforge.org/docs/reference/command-line/ as PadMorph's skill carries it, from padforge.org's wiki/reference/command-line.md. -->
# Command Line

*Every switch PadMorph.exe takes, what each does with and without a running copy, the exit codes, and a PowerShell function that talks to the `PadMorph.Control` pipe.*

PadMorph runs as one copy. Starting PadMorph.exe again with switches hands them to the running copy through the `PadMorph.Control` pipe, prints the answer and exits, with no window. That hand-over runs with your ordinary rights, so a launcher gets no UAC prompt while PadMorph runs. With no copy running, a switch that can start PadMorph starts it, and Windows asks for its rights. Started again with no switch, PadMorph shows its window.

A switch that reaches the running copy goes through [Automation](../features/automation.md): it needs **Allow Outside Programs** on, at **Commands** or higher. `--show` and `--exit` work with Automation off: they reach the running copy over the signal pipe a second start uses to show it, or over its window message from a start with administrator rights. The switches PadMorph is started with apply to the copy they start, with no Automation needed.

---

## Writing switches

- `--name value`, `--name=value`, `/name` and `-name` all work, in any case.
- Switches run in the order given: `PadMorph.exe --engine off --profile Racing --engine on`.
- A switch or value PadMorph does not know stops everything with exit code 2 and the help text.
- Some switches run alone: `--mcp`, `--web`, `--settings-folder`, `--install`, `--tools`, `--call`, `--skill`, `--describe`, `--plugin-kit` and `--summarize`. Given with another switch, the line is refused with exit code 2. `--json` and `--wait` go with anything.

## The switches

| Switch | What it does | With no copy running |
|---|---|---|
| `--profile <name or id>` | Switches to the profile and holds it, so the foreground watcher leaves it alone until the program releases it or you switch yourself. | Starts PadMorph with it, applied once the engine runs |
| `--default-profile` | Releases the hold and goes back to Default. | Starts PadMorph |
| `--engine on`, `--engine off` | Starts or stops the input engine. | Starts PadMorph, with the engine running or not |
| `--controllers on`, `--controllers off` | Turns every virtual controller on or off. | Starts PadMorph that way |
| `--slot <1-16> on`, `--slot <1-16> off` | Turns one virtual controller on or off. | Starts PadMorph that way |
| `--minimized`, `--maximized`, `--tray` | Minimizes, maximizes or hides the window to the tray. | Starts PadMorph that way |
| `--show` | Shows the window. Works with Automation off. | Starts PadMorph |
| `--hide` | Hides the window to the tray. | Exit code 4 |
| `--exit` | Closes PadMorph, as Exit on its tray icon does, and waits for it to end. Works with Automation off. | Exit code 4 |
| `--state` | Prints one line of JSON: version, engine, profile, window, Automation, recording, whether the engine stops while PadMorph is behind, and each virtual controller. | Exit code 4 |
| `--snapshot` | Takes a diagnostics snapshot, which waits on Home for your review. | Exit code 4 |
| `--record start`, `--record stop`, `--record mark [words]` | Starts, stops or marks a [problem recording](../features/problem-recorder.md). A recording a program stops waits on Home for your review. | `--record start` starts PadMorph recording. The others give 4 |
| `--tools [--json]` | Lists the assistant tools with their levels. | Exit code 4 |
| `--call <tool> [json] [--json]` | Calls one assistant tool, through the same gates, and waits on the question card when it needs consent. | Exit code 4 |
| `--skill [name]` | Prints PadMorph's skill for assistants, or one of its files. | The same |
| `--describe <folder>` | Writes the description of every page, as Markdown and JSON. | The same |
| `--plugin-kit <folder>` | Writes the [plugin kit](../features/plugins.md#the-plugin-kit). | The same |
| `--summarize <file>` | Prints a problem recording's summary. | The same |
| `--settings-folder` | Opens Explorer with PadMorph.xml selected. | The same |
| `--install <what>` | Installs for you, as you. See below. | The same |
| `--mcp` | Serves an assistant over standard input and output. See [Assistants](../features/assistants.md#how-it-starts). | Runs, and starts PadMorph when a call needs it and Automation is on |
| `--web` | The web helper, which PadMorph starts itself while **Reach PadMorph From the Web** is on. PadMorph refuses one it did not start. | Exit code 4 |
| `--wait` | Waits until PadMorph exits and returns its exit code. | The same |
| `--json` | Gives refusals as one line of JSON on standard error, and `--tools` and `--call` output as JSON. | The same |
| `--version`, `--help` | Prints the version, or this list. `-h` and `/?` also print it. | The same |

A line that holds a switch giving 4 with no copy running gives 4 as a whole.

### `--install`

`--install` writes into your own folders, Documents moved to OneDrive included, with the rights of the prompt or program that runs it. It writes only its own folder and removes files a newer copy no longer has.

| What | Where |
|---|---|
| `--install autohotkey [folder or file]` | `Documents\AutoHotkey\Lib`, so `#Include <PadMorph>` works. |
| `--install powershell [folder or file]` | Both PowerShell module folders, so `Import-Module PadMorph` works. |
| `--install python [folder or file]` | The user site of each Python found. |
| `--install assistant <program>` | PadMorph's entry in an assistant program's settings. |
| `--install skill <program or folder>` | PadMorph's skill, in the program's skills folder or a folder you name. |

Add `--remove` to take it out, or `--check` to ask: exit code 0 and **current**, 6 and **older** when a copy differs from this PadMorph's, 7 and **not installed**, or 8 and **partial** when the library is current in some places and missing in the others. For `python`, 9 means PadMorph found no Python and 10 that no Python it found answered.

## Exit codes

| Code | Meaning |
|---|---|
| 0 | Done. |
| 1 | PadMorph answered with an error, gave no answer, or the step failed. `--exit` gives 1 when PadMorph still runs a minute later. |
| 2 | A switch or value PadMorph does not know, an unknown tool, or arguments it cannot read. |
| 4 | PadMorph is not running, or another program holds its pipe. |
| 5 | Automation is off, or its level is too low for this. |
| 6 | `--install … --check`: an installed copy differs from this PadMorph's. |
| 7 | `--install … --check`: nothing is installed. |
| 8 | `--install … --check`: the library is current in some places and missing in the others. |
| 9 | `--install python --check`: PadMorph found no Python. |
| 10 | `--install python --check`: no Python PadMorph found answered. |

With `--wait`, the code is the running copy's own when it exits.

---

## The `PadMorph.Control` pipe

A launcher can skip PadMorph.exe and talk to the pipe directly. The pipe serves while Automation is on. Each connection takes one UTF-8 line ending in a newline and answers with one line. A line past 1,024 bytes is answered `error too-long` and runs nothing. Verbs ignore case and never translate.

| Line | Answer |
|---|---|
| `activate <name or id>` | `ok <name>`, or `error unknown-profile`. `error waiting`: the switch would turn on an extra that listens on the network, and waits for your answer on the question card. `error too-many-questions`: the card holds too many questions to put this one, and nothing changed |
| `deactivate` | `ok default`, or `error waiting` or `error too-many-questions`, which mean what they mean for `activate` |
| `query` | `ok <name> pinned` or `ok <name> unpinned`, with `default` when no profile is active |
| `state` | `ok` and one line of JSON |
| `version` | `ok <version> r<build> <commit>` |
| `engine on`, `engine off` | `ok on`, `ok off`. `engine on` answers `error busy` while a stop is still under way |
| `controllers on`, `controllers off` | `ok on`, `ok off` |
| `slot <1-16> on`, `slot <1-16> off` | `ok <n> on`, `ok <n> off`, or `error unknown-slot` when no virtual controller has that number |
| `show`, `hide`, `minimize`, `maximize` | `ok`. `hide` answers `error not-available` when PadMorph has no tray icon to come back through, and the window stays |
| `exit` | `ok`, then PadMorph closes |
| `snapshot` | `ok waiting-for-review`: the snapshot waits on Home for your review. A program may take one a minute, and none while 20 that programs took wait for your review, else `error too-soon` or `error limit-reached` |
| `record start`, `record stop`, `record mark [words]` | `ok recording` after a start, or after a mark while recording, `ok waiting-for-review` after a stop, or `error busy`. `error not-available`: nothing records to stop or mark, or the file could not be made. A program may start one recording every ten seconds, and none while 20 that programs started wait for your review, else `error too-soon` or `error limit-reached` |

Other answers: `error unknown-command`, `error bad-argument`, `error empty` for a blank line, `error too-long` for a line past 1,024 bytes, `error not-allowed` when Automation is off, `error refused` for a program outside your Windows session or below medium integrity, and `error internal`. PadMorph answers every connection, a blank line included.

A program's `activate` or `deactivate` that would turn on an extra that listens on the network and is off now (Web Controller, Motion Server, Game Mods, Game Telemetry or Head Tracking’s UDP input) is answered at once with `error waiting`. PadMorph asks you on its question card first, naming the program, the profile and each extra, and makes the switch if you allow it. If you don't, or nobody answers in two minutes, the profile stays as it was. `error too-many-questions` means the card already holds too many questions to put this one, and nothing changed. A switch that turns on nothing new answers at once. `--profile` and `--default-profile` hand these answers back with exit code 1.

### Check the pipe is PadMorph's

PadMorph creates its pipes first, with Administrators as their owner (the system, when PadMorph runs as the system). A client should send nothing to a pipe of that name with any other owner, since another program could have taken the name while PadMorph was closed. PadMorph's own clients and script libraries make this check.

### A PowerShell function

This function makes the check, sends one line and returns the answer. It needs no administrator rights.

```powershell
function Send-PadMorph {
    param(
        [Parameter(Mandatory)][string]$Line,
        [string]$Pipe = 'PadMorph.Control',
        [int]$TimeoutMs = 2000
    )
    $client = New-Object System.IO.Pipes.NamedPipeClientStream('.', $Pipe,
        [System.IO.Pipes.PipeDirection]::InOut, [System.IO.Pipes.PipeOptions]::None,
        [System.Security.Principal.TokenImpersonationLevel]::Identification)
    try {
        $client.Connect($TimeoutMs)
        # Send nothing unless PadMorph made the pipe: its owner is
        # Administrators, or the system when PadMorph runs as the system.
        $security = if ($PSVersionTable.PSVersion.Major -ge 6) {
            [System.IO.Pipes.PipesAclExtensions]::GetAccessControl($client)
        } else {
            $client.GetAccessControl()
        }
        $owner = $security.GetOwner([System.Security.Principal.SecurityIdentifier]).Value
        if ($owner -ne 'S-1-5-32-544' -and $owner -ne 'S-1-5-18') {
            throw "Another program holds the pipe $Pipe. Nothing was sent."
        }
        $utf8 = New-Object System.Text.UTF8Encoding($false)
        $writer = New-Object System.IO.StreamWriter($client, $utf8)
        $writer.NewLine = "`n"
        $writer.WriteLine($Line)
        $writer.Flush()
        (New-Object System.IO.StreamReader($client, $utf8)).ReadLine()
    }
    finally {
        $client.Dispose()
    }
}
```

```powershell
Send-PadMorph 'activate Racing'    # ok Racing
Send-PadMorph 'deactivate'         # ok default
Send-PadMorph 'state' | ForEach-Object { $_.Substring(3) | ConvertFrom-Json }
```

`Connect` throws a timeout when the pipe is not there: PadMorph is closed, or Automation is off.

For a launcher such as Playnite or LaunchBox, put the function and one call in the before-start and after-exit script actions, or run `PadMorph.exe --profile "Racing"` and `PadMorph.exe --default-profile`, which do the same and exit with a code. [Profiles](../guides/profiles.md) has the launcher steps.

See also: [External Control Internals](https://padforge.org/docs/reference/external-control-internals/), [Automation](../features/automation.md).

---

*Last updated for PadMorph 6.1.0.*
