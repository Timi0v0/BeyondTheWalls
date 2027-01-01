[CmdletBinding()]
param([string]$GamePath = $env:STARDEW_GAME_PATH, [string]$ModsPath, [switch]$Test, [switch]$WithPost, [switch]$WithArmin, [switch]$WithReunion, [switch]$WithScouts)
if ($WithScouts) { $WithReunion = $true }
$ErrorActionPreference = 'Stop'
if (!$GamePath) {
    $GamePath = @("D:\Steam\steamapps\common\Stardew Valley", "${env:ProgramFiles(x86)}\Steam\steamapps\common\Stardew Valley") |
        Where-Object { Test-Path -LiteralPath "$_\StardewModdingAPI.dll" } | Select-Object -First 1
}
if (!$GamePath -or !(Test-Path -LiteralPath "$GamePath\StardewModdingAPI.dll")) {
    throw 'Set -GamePath to the directory containing StardewModdingAPI.dll.'
}
Push-Location $PSScriptRoot
try {
    dotnet build src/Core/Core.csproj -c Release "-p:GamePath=$GamePath" --nologo
    if ($LASTEXITCODE) {throw 'Build failed'}
    if ($Test) {
        dotnet run --project tests/Checks/Checks.csproj -c Release
        if ($LASTEXITCODE) {throw 'Checks failed'}
    }
    $meta = Get-Content -LiteralPath src/Core/manifest.json -Raw | ConvertFrom-Json
    $stage = Join-Path $PSScriptRoot ('.local/package-' + [guid]::NewGuid())
    $core = New-Item -ItemType Directory -Path "$stage/BeyondTheWalls" -Force
    Copy-Item -LiteralPath src/Core/manifest.json,src/Core/bin/Release/net6.0/BeyondTheWalls.dll -Destination $core
    Copy-Item -LiteralPath content/Base -Destination "$stage/BeyondTheWalls.Base" -Exclude 'chara_detail_*.png' -Recurse
    if (Get-ChildItem -LiteralPath "$stage/BeyondTheWalls.Base" -Recurse -Filter 'chara_detail_*.png') {
        throw 'Reference images must stay outside the release package.'
    }
    $dist = New-Item -ItemType Directory -Path dist -Force
    $zip = Join-Path $dist "BeyondTheWalls-$($meta.Version).zip"
    Compress-Archive -Path "$stage/*" -DestinationPath $zip -Force
    foreach ($name in 'Post','Armin','Reunion','Scouts') {
        if (($name -eq 'Post' -and !$WithPost) -or ($name -eq 'Armin' -and !$WithArmin -and !$WithReunion) -or
            ($name -eq 'Reunion' -and !$WithReunion) -or ($name -eq 'Scouts' -and !$WithScouts)) { continue }
        $addon = Join-Path $stage "BeyondTheWalls.$name"
        Copy-Item -LiteralPath "content/$name" -Destination $addon -Recurse
        $addonMeta = Get-Content -LiteralPath "$addon/manifest.json" -Raw | ConvertFrom-Json
        $extra = Join-Path $dist "BeyondTheWalls.$name-$($addonMeta.Version).zip"
        Compress-Archive -LiteralPath $addon -DestinationPath $extra -Force
        Write-Output $extra
    }
    if ($WithReunion) {
        $trio = Join-Path $dist "BeyondTheWalls-Trio-$($meta.Version).zip"
        Compress-Archive -LiteralPath "$stage/BeyondTheWalls","$stage/BeyondTheWalls.Base","$stage/BeyondTheWalls.Armin","$stage/BeyondTheWalls.Reunion" -DestinationPath $trio -Force
        Write-Output $trio
    }
    if ($WithScouts) {
        $six = Join-Path $dist "BeyondTheWalls-Six-$($meta.Version).zip"
        $sixFolders = @("$stage/BeyondTheWalls","$stage/BeyondTheWalls.Base","$stage/BeyondTheWalls.Armin","$stage/BeyondTheWalls.Reunion","$stage/BeyondTheWalls.Scouts")
        Compress-Archive -LiteralPath $sixFolders -DestinationPath $six -Force
        Write-Output $six
        # Only the opt-in test archive gets a config. Never deploy it via -ModsPath.
        $testing = Join-Path $dist "BeyondTheWalls-Six-Test-$($meta.Version).zip"
        $testConfig = Join-Path $core.FullName "config.json"
        try {
            Set-Content -LiteralPath $testConfig -Encoding Ascii -Value '{"TestMode":true}'
            Compress-Archive -LiteralPath $sixFolders -DestinationPath $testing -Force
            Write-Output $testing
        } finally {
            if (Test-Path -LiteralPath $testConfig) { Remove-Item -LiteralPath $testConfig }
        }
    }
    if ($ModsPath) {
        foreach ($folder in Get-ChildItem -LiteralPath $stage -Directory) {
            $dest = New-Item -ItemType Directory -Path (Join-Path $ModsPath $folder.Name) -Force
            Get-ChildItem -LiteralPath $folder.FullName | Copy-Item -Destination $dest -Recurse -Force
        }
    }
    Write-Output $zip
} finally { Pop-Location }
