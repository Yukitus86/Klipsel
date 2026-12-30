# Builds dist\Klipsel.exe. Needs a .NET SDK and the Windows 11 SDK (for Windows.winmd); the EXE itself needs neither.
$ErrorActionPreference = 'Stop'
dotnet build "$PSScriptRoot\src\Klipsel" -c Release -nologo
if ($LASTEXITCODE) { exit $LASTEXITCODE }
if (Get-Process Klipsel -ErrorAction SilentlyContinue) { throw "Klipsel laeuft noch. Bitte ueber das Tray-Menue beenden und noch einmal starten." }
New-Item -ItemType Directory -Force "$PSScriptRoot\dist" | Out-Null
Copy-Item "$PSScriptRoot\src\Klipsel\bin\Release\net48\Klipsel.exe" "$PSScriptRoot\dist\" -Force
