[CmdletBinding()]
param([Parameter(Mandatory = $true)][string]$UnityEditorPath)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $UnityEditorPath -PathType Leaf)) { throw 'Unity-Editor nicht gefunden.' }
$projectPath = Join-Path $PSScriptRoot 'licensed-source-assets\unity-bundles'
$logPath = Join-Path $PSScriptRoot 'unity-bundle-build.log'
$arguments = '-batchmode -force-d3d11 -quit -projectPath "' + $projectPath + '" -executeMethod BuildEssentialsBundles.Build -logFile "' + $logPath + '"'
$unityProcess = Start-Process -FilePath $UnityEditorPath -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
if ($unityProcess.ExitCode -ne 0) { throw "Unity-Build fehlgeschlagen. Log: $logPath" }
foreach ($name in @('spte_compact_hud.bundle', 'spte_breaching_charge.bundle')) {
    $source = Join-Path $projectPath "BuildOutput\$name"
    if (!(Test-Path -LiteralPath $source)) { throw "Unity hat $name nicht erstellt." }
}
foreach ($name in @('spte_compact_hud.bundle', 'spte_breaching_charge.bundle')) {
    Copy-Item -LiteralPath (Join-Path $projectPath "BuildOutput\$name") -Destination (Join-Path $PSScriptRoot "SPTEssentials.Server\bundles\$name") -Force
}
Copy-Item -LiteralPath (Join-Path $projectPath 'Assets\BreachingCharge\PBR\BreachingChargeIcon.png') -Destination (Join-Path $PSScriptRoot 'SPTEssentials.Client\Assets\BreachingChargeIcon.png') -Force
Write-Host 'Bundles im angegebenen Unity-Editor gebaut, geprüft und übernommen.'
