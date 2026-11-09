param([string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.12f1/Editor/Unity.exe')
$ErrorActionPreference = 'Stop'
$repo = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$validationProject = Join-Path $repo 'Temp/BilliardsPhysicsValidation'
New-Item -ItemType Directory -Force -Path "$validationProject/Assets/Editor", "$validationProject/Packages", "$validationProject/ProjectSettings" | Out-Null
Copy-Item -LiteralPath "$repo/Assets/Scripts/Desktop/BilliardsPhysics.cs" -Destination "$validationProject/Assets/BilliardsPhysics.cs" -Force
Copy-Item -LiteralPath "$PSScriptRoot/UnityCollisionChecks.cs" -Destination "$validationProject/Assets/Editor/UnityCollisionChecks.cs" -Force
'{"dependencies":{"com.unity.modules.physics":"1.0.0"}}' | Set-Content "$validationProject/Packages/manifest.json" -Encoding UTF8
Copy-Item -LiteralPath "$repo/ProjectSettings/ProjectVersion.txt" -Destination "$validationProject/ProjectSettings/ProjectVersion.txt" -Force
$arguments = @('-batchmode', '-nographics', '-projectPath', ('"' + $validationProject + '"'), '-executeMethod', 'BilliardsPhysicsValidation.Run', '-logFile', ('"' + "$repo/Temp/BilliardsCollisionChecks.log" + '"'))
$process = Start-Process -FilePath $UnityEditor -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
exit $process.ExitCode
