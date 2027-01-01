# Fonctions communes aux deux sondes locales. Les montants attendus restent propres au scénario.
function Initialize-LeanMetadata {
    $expected = [ordered]@{
        'market-hours/market-hours-database.json' = '4A3AE2CE060A3E80BAA29ADC6675266732B522438AE185AE0A925073ABA56AD1'
        'symbol-properties/symbol-properties-database.csv' = '44DC6576F3E888FED52187A10484AF2DAFE630D0F11F50F01EA6AA40861A8C9E'
    }
    foreach ($file in $expected.Keys) {
        $path = Join-Path $PWD.ProviderPath "bin/demo/Data/$file"
        $candidate = $path
        if (!(Test-Path -LiteralPath $path)) {
            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path)) | Out-Null
            $candidate = "$path.partial-$([guid]::NewGuid().ToString('N'))"
            Invoke-WebRequest "https://raw.githubusercontent.com/QuantConnect/Lean/master/Data/$file" -OutFile $candidate
        }
        if ((Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash -ne $expected[$file]) {
            throw "Métadonnées modifiées, vérifier la révision de $file."
        }
        if ($candidate -ne $path) { [IO.File]::Move($candidate, $path) }
    }
}

function Assert-LeanSummary([string]$ExpectedEquity) {
    $stats = (Get-Content -LiteralPath 'bin/demo/OrbDemo-summary.json' -Raw | ConvertFrom-Json).statistics
    if ($stats.'Total Orders' -ne '2' -or $stats.'End Equity' -ne $ExpectedEquity) {
        throw "Résultat LEAN inattendu. Deux ordres et $ExpectedEquity USD attendus."
    }
}
