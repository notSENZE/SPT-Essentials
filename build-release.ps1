[CmdletBinding()]
param(
    [string]$SptPath = 'S:\SPT-5',
    [string]$DoctorPath = 'S:\SPT-IL2CPP-DOCTOR\spt-il2cpp-doctor.exe'
)
$ErrorActionPreference = 'Stop'
$iconPath = Join-Path $PSScriptRoot 'SPTEssentials.Client\Assets\BreachingChargeIcon.png'
$icon = [System.Drawing.Bitmap]::new($iconPath)
try {
    $visiblePixels = 0
    for ($y=0; $y -lt $icon.Height; $y++) {
        for ($x=0; $x -lt $icon.Width; $x++) {
            if ($icon.GetPixel($x,$y).A -gt 0) { $visiblePixels++ }
        }
    }
    if ($visiblePixels -lt 1000) { throw 'Das Charge-Icon ist leer oder praktisch vollständig transparent.' }
}
finally { $icon.Dispose() }
foreach ($bundleName in @('spte_compact_hud.bundle', 'spte_breaching_charge.bundle')) {
    $bundlePath = Join-Path $PSScriptRoot "SPTEssentials.Server\bundles\$bundleName"
    $stream = [System.IO.File]::OpenRead($bundlePath)
    try {
        $header = New-Object byte[] 160
        $count = $stream.Read($header, 0, $header.Length)
        $text = [System.Text.Encoding]::ASCII.GetString($header, 0, $count)
        if (!$text.StartsWith("UnityFS" + [char]0)) {
            throw "$bundleName hat keinen gültigen UnityFS-Dateikopf."
        }
    }
    finally { $stream.Dispose() }
}
& (Join-Path $PSScriptRoot 'build.ps1') -SptPath $SptPath -DoctorPath $DoctorPath -RunTests
[xml]$project = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'SPTEssentials.Client\SPTEssentials.Client.csproj')
$version = $project.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$releaseRoot = Join-Path $PSScriptRoot ('artifacts\SPTEssentials-' + $version + '-' + [Guid]::NewGuid().ToString('N'))
$client = Join-Path $releaseRoot 'BepInEx\plugins\SENZE - SPT Essentials.Client'
$server = Join-Path $releaseRoot 'SPT_Runtime\user\mods\SENZE - SPT Essentials.Server'
New-Item -ItemType Directory -Path $client, $server -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'SPTEssentials.Client\bin\Release\SPTEssentials.Client.dll') -Destination $client
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'SPTEssentials.Server\bin\Release\SPTEssentials.Server.dll') -Destination $server
foreach ($name in @('config', 'db', 'bundles', 'bundles.json')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "SPTEssentials.Server\$name") -Destination $server -Recurse
}
foreach ($name in @('README.md', 'LICENSE', 'THIRD-PARTY-NOTICES.md', 'licenses', 'RELEASE-NOTES.md')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $releaseRoot -Recurse
}
$expectedFiles = @(
    'BepInEx/plugins/SENZE - SPT Essentials.Client/SPTEssentials.Client.dll'
    'SPT_Runtime/user/mods/SENZE - SPT Essentials.Server/SPTEssentials.Server.dll'
    'SPT_Runtime/user/mods/SENZE - SPT Essentials.Server/bundles.json'
    'SPT_Runtime/user/mods/SENZE - SPT Essentials.Server/bundles/spte_breaching_charge.bundle'
    'SPT_Runtime/user/mods/SENZE - SPT Essentials.Server/bundles/spte_compact_hud.bundle'
    'SPT_Runtime/user/mods/SENZE - SPT Essentials.Server/config/compat/compatibility.jsonc'
    'SPT_Runtime/user/mods/SENZE - SPT Essentials.Server/db/CustomItems/50BMG_Slug.json'
    'SPT_Runtime/user/mods/SENZE - SPT Essentials.Server/db/CustomItems/BreachingCharge.jsonc'
    'SPT_Runtime/user/mods/SENZE - SPT Essentials.Server/db/CustomItems/DoorBreacherShotgun.json'
    'SPT_Runtime/user/mods/SENZE - SPT Essentials.Server/db/CustomItems/Superslug.json'
    'README.md'
    'RELEASE-NOTES.md'
    'LICENSE'
    'THIRD-PARTY-NOTICES.md'
    'licenses/AirFilterQOL-MIT.txt'
    'licenses/HarmonyOS-Sans-License.txt'
    'licenses/Pause-MIT.txt'
)
$actualFiles = @(Get-ChildItem -LiteralPath $releaseRoot -File -Recurse | ForEach-Object {
    [System.IO.Path]::GetRelativePath($releaseRoot, $_.FullName).Replace('\', '/')
})
if (Compare-Object $expectedFiles $actualFiles) {
    throw 'Das Release-Verzeichnis enthält unerwartete Dateien oder es fehlen Paketbestandteile.'
}
$releaseDirectory = Join-Path (Split-Path $PSScriptRoot -Parent) '-RELEASE-'
New-Item -ItemType Directory -Path $releaseDirectory -Force | Out-Null
$archive = Join-Path $releaseDirectory "SPTEssentials-$version.zip"
Compress-Archive -Path (Join-Path $releaseRoot '*') -DestinationPath $archive -CompressionLevel Optimal -Force
$checksum = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
($checksum + '  ' + [System.IO.Path]::GetFileName($archive)) |
    Set-Content -LiteralPath ([System.IO.Path]::ChangeExtension($archive, '.sha256'))
Write-Host "Release erstellt: $archive"


