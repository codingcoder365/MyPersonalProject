param([string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe')
$project = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if (-not (Test-Path -LiteralPath $Unity)) { throw "Unity executable not found: $Unity" }
$taskLog = Join-Path $project 'Logs/Editor-D3D11.log'
New-Item -ItemType Directory -Force -Path (Split-Path $taskLog) | Out-Null
Start-Process -FilePath $Unity -ArgumentList @('-projectPath', ('"' + $project + '"'), '-force-d3d11', '-logFile', ('"' + $taskLog + '"')) -WindowStyle Hidden
