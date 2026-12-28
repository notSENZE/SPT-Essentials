[CmdletBinding()]
param(
    [string]$SptPath = 'S:\SPT-5',
    [string]$DoctorPath = 'S:\SPT-IL2CPP-DOCTOR\spt-il2cpp-doctor.exe',
    [switch]$RunTests
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet build SPTEssentials.sln -c Release "-p:SPTInstallPath=$SptPath" --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Build fehlgeschlagen.' }
    & $DoctorPath scan --spt-dir $SptPath --fail-on warn
    if ($LASTEXITCODE -ne 0) { throw 'Doctor-Prüfung fehlgeschlagen.' }
    if ($RunTests) {
        dotnet build tests\Tests.slnx -c Release --nologo
        if ($LASTEXITCODE -ne 0) { throw 'Test-Build fehlgeschlagen.' }
        & $DoctorPath scan --spt-dir $SptPath --fail-on warn
        if ($LASTEXITCODE -ne 0) { throw 'Doctor-Prüfung nach Test-Build fehlgeschlagen.' }
        foreach ($name in @('AttachmentMover', 'Breacher', 'Tripwire', 'RaidModdable', 'AttachmentServer', 'AttachmentIcons')) {
            dotnet run --project "tests\$name\$name.Tests.csproj" -c Release --no-build
            if ($LASTEXITCODE -ne 0) { throw "$name-Prüfungen fehlgeschlagen." }
        }
        dotnet run --project tests\PatchDefinitions\PatchDefinitions.Tests.csproj -c Release --no-build -- $SptPath (Join-Path $PSScriptRoot 'SPTEssentials.Client\bin\Release\SPTEssentials.Client.dll')
        if ($LASTEXITCODE -ne 0) { throw 'Patch-Definitionen sind mit der installierten SPT-Patchverwaltung nicht verwendbar.' }
    }
}
finally { Pop-Location }
