#requires -Version 7.1

function Get-QuantForgeRoot {
    [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
}

# Le contrôle préalable évite les calculs inutiles. Le renommage exclusif protège aussi
# d'une destination créée par un autre processus pendant l'étude.
function Assert-NewStudyFiles([string[]]$Paths) {
    foreach ($path in $Paths) {
        if (Test-Path -LiteralPath $path) { throw "Destination déjà occupée : $path" }
    }
}

function Write-NewStudyText([string]$Path, [string]$Content) {
    $target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)
    $pending = "$target.partial-$([guid]::NewGuid().ToString('N'))"
    $stream = [IO.File]::Open($pending, 'CreateNew', 'Write', 'None')
    try {
        try {
            $bytes = [Text.Encoding]::UTF8.GetBytes($Content + [Environment]::NewLine)
            $stream.Write($bytes, 0, $bytes.Length)
        } finally { $stream.Dispose() }
        [IO.File]::Move($pending, $target)
    } finally {
        if ([IO.File]::Exists($pending)) { [IO.File]::Delete($pending) }
    }
}
