<#
Shows the name PadMorph where the interface says PadForge.

PadMorph is a modified version of PadForge, whose name and logo its license
does not cover. Internal names (namespaces, resource keys, file names, pipes)
stay PadForge so upstream changes still merge. Run this again after a merge:
it only changes text that still needs it.

-Check writes nothing and exits 1 when something still needs changing.
#>
param(
    [switch]$Check,
    [string]$Folder = (Join-Path (Split-Path $PSScriptRoot) 'PadForge.App\Resources\Strings')
)
$ErrorActionPreference = 'Stop'

# Only inside a <value>. Two things keep the original name: the credits and
# license text (About_ keys), which state facts about PadForge itself, and
# file names and the MIDI runtime download.
$name = [regex]('(?<=<data name="(?!About_(?!Description"))[^"]+"[^>]*>\s*<value>[^<]*)' +
                'PadForge(?!\.(?:exe|xml)\b|-MIDI|_|\w)')
$utf8 = New-Object Text.UTF8Encoding $false   # a BOM in the file is read and written as a character

$changed = 0
foreach ($file in [IO.Directory]::GetFiles($Folder, 'Strings*.resx')) {
    $old = $utf8.GetString([IO.File]::ReadAllBytes($file))
    $new = $name.Replace($old, 'PadMorph')
    if ($new -cne $old) {
        $changed++
        if (-not $Check) { [IO.File]::WriteAllBytes($file, $utf8.GetBytes($new)) }
    }
}
"$changed string files $(if ($Check) { 'need changing' } else { 'changed' })"
exit [int]($Check -and $changed -gt 0)
