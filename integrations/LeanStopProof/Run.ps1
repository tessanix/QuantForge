$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    foreach ($file in 'market-hours/market-hours-database.json','symbol-properties/symbol-properties-database.csv') {
        $expected = if ($file.StartsWith("market-hours")) {
            "4A3AE2CE060A3E80BAA29ADC6675266732B522438AE185AE0A925073ABA56AD1"
        } else {
            "44DC6576F3E888FED52187A10484AF2DAFE630D0F11F50F01EA6AA40861A8C9E"
        }
        $path = "bin/demo/Data/$file"
        if (!(Test-Path $path)) {
            New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
            Invoke-WebRequest "https://raw.githubusercontent.com/QuantConnect/Lean/master/Data/$file" -OutFile $path
        }
        if ((Get-FileHash $path).Hash -ne $expected) { throw "Métadonnées modifiées, vérifier la révision de $file" }
    }
    dotnet run --project LeanStopProof.csproj
    if ($LASTEXITCODE) {throw 'Échec LEAN'}
    $stats = (Get-Content bin/demo/OrbDemo-summary.json -Raw | ConvertFrom-Json).statistics
    if ($stats."Total Orders" -ne "2" -or $stats."End Equity" -ne "2195.5") { throw "Écart de résultat" }
} finally {Pop-Location}
