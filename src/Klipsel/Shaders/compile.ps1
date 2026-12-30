$fxc = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\fxc.exe" | Select-Object -Last 1
foreach ($s in 'VS', 'PS') { & $fxc.FullName /nologo /O3 /Qstrip_debug /Qstrip_reflect /T "$($s.ToLower())_4_0" /E $s /Fo "$PSScriptRoot\HdrToSdr_$s.cso" "$PSScriptRoot\HdrToSdr.hlsl"; if ($LASTEXITCODE) { exit 1 } }
