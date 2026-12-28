<#
A PadMorph plugin in PowerShell, from the PadMorph Plugin Kit.

To run it, keep this file beside PadMorph.psm1, which the kit carries too,
and add it in PadMorph: Extras, Plugins, Add a Plugin…, then pick this file,
or drop it on that page. PadMorph shows the file, its signer and its SHA-256,
and runs it with PadMorph's rights whenever the engine runs, in Windows
PowerShell. An edited file shows Approve and Restart on its card.

What it does: it connects as a plugin with the one-time key PadMorph put in
its environment, declares a controller with two buttons, a stick and rumble,
and four settings PadMorph draws on its card: Speed, Tap Fire, Center and
Turns. It moves the stick around a circle at the Speed set, taps Fire once a
second while Tap Fire is on, counts its turns in Turns, writes to its log on
the Plugins page, and prints the feedback games send. Map the controller on
PadMorph's Devices page like any other. README.md lists every verb, event
and kind of setting.
#>

Import-Module (Join-Path $PSScriptRoot 'PadMorph.psm1')

$pf = Connect-PadMorphPlugin 'Kit Plugin'
$pad = Add-PadMorphController kitpad 'Kit Pad' -Buttons Fire, Jump -Axes @{ name = 'Stick X' }, @{ name = 'Stick Y' } -Feedback rumble
$pad.OnRumble({ param($low, $high) [Console]::WriteLine("rumble $low $high") })
Write-PadMorphLog "Declared Kit Pad as $($pad.Id)."

# What the user sets on the plugin's card. Each declaration's answer carries
# the value set in an earlier run, and a change arrives as an event.
$script:Speed = 1.0
$script:TapFire = $true
$script:Center = $false
Register-PadMorphEvent setting {
    param($pairs)
    switch ($pairs['key']) {
        'speed' { $script:Speed = [double]::Parse($pairs['value'], [Globalization.CultureInfo]::InvariantCulture) }
        'fire' { $script:TapFire = $pairs['value'] -eq 'true' }
        default { return }
    }
    Write-PadMorphLog "$($pairs['key']) is $($pairs['value'])."
}
Register-PadMorphEvent press { param($pairs) if ($pairs['key'] -eq 'center') { $script:Center = $true } }
$answer = Invoke-PadMorphRequest 'setting key=speed kind=number name=Speed min=0.5 max=4 step=0.5 unit=x default=1 help="How fast the stick goes round."'
$script:Speed = [double]::Parse($answer.Pairs['value'], [Globalization.CultureInfo]::InvariantCulture)
$answer = Invoke-PadMorphRequest 'setting key=fire kind=switch name="Tap Fire" default=true help="Taps Fire once a second."'
$script:TapFire = $answer.Pairs['value'] -eq 'true'
Invoke-PadMorphRequest 'setting key=center kind=button name=Center help="Takes the stick back to the top."' | Out-Null
Invoke-PadMorphRequest 'setting key=turns kind=status name=Turns' | Out-Null

$clock = [System.Diagnostics.Stopwatch]::StartNew()
$angle = 0.0
$last = 0.0
$shown = -1
# The plugin runs until PadMorph closes its connection.
while ($pf.Connected) {
    $t = $clock.Elapsed.TotalSeconds
    $angle += ($t - $last) * [Math]::PI * $script:Speed
    $last = $t
    if ($script:Center) {
        $script:Center = $false
        $angle = 0.0
    }
    $turns = [int][Math]::Floor($angle / (2 * [Math]::PI))
    if ($turns -ne $shown) {
        $shown = $turns
        Invoke-PadMorphRequest "setting key=turns value=$turns" | Out-Null
    }
    # The stick's two axes and the button as one change.
    $pad.Hold('StickX', [Math]::Round(100 * [Math]::Sin($angle), 1), 'StickY', [Math]::Round(-100 * [Math]::Cos($angle), 1),
        'Fire', ($script:TapFire -and (($t % 1.0) -lt 0.2)))
    # The settings' and the rumble's script blocks run while it waits.
    Wait-PadMorph -Seconds 0.02
}
