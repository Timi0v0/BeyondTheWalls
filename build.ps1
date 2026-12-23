[CmdletBinding()]
param([string]$GamePath = $env:STARDEW_GAME_PATH, [string]$ModsPath, [switch]$Test, [switch]$WithPost)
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
    Copy-Item -LiteralPath content/Base -Destination "$stage/BeyondTheWalls.Base" -Recurse
    $dist = New-Item -ItemType Directory -Path dist -Force
    $zip = Join-Path $dist "BeyondTheWalls-$($meta.Version).zip"
    Compress-Archive -Path "$stage/*" -DestinationPath $zip -Force
    if ($WithPost) {
        $post = Join-Path $stage "BeyondTheWalls.Post"
        Copy-Item -LiteralPath content/Post -Destination $post -Recurse
        $postMeta = Get-Content -LiteralPath "$post/manifest.json" -Raw | ConvertFrom-Json
        $extra = Join-Path $dist "BeyondTheWalls.Post-$($postMeta.Version).zip"
        Compress-Archive -LiteralPath $post -DestinationPath $extra -Force
        Write-Output $extra
    }
    if ($ModsPath) {
        foreach ($folder in Get-ChildItem -LiteralPath $stage -Directory) {
            $dest = New-Item -ItemType Directory -Path (Join-Path $ModsPath $folder.Name) -Force
            Get-ChildItem -LiteralPath $folder.FullName | Copy-Item -Destination $dest -Recurse -Force
        }
    }
    Write-Output $zip
} finally { Pop-Location }
