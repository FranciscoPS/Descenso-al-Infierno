param(
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe',
    [switch]$CannonOnly,
    [switch]$RewardsOnly,
    [switch]$PlayerRulesOnly
)

$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $UnityEditor -PathType Leaf)) { throw "No se encontró Unity: $UnityEditor" }
$repositoryPath = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$validationPath = Join-Path $repositoryPath ('.utmp/PerformanceValidation-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $validationPath | Out-Null
foreach ($folder in @('Assets', 'Packages', 'ProjectSettings')) {
    Copy-Item -LiteralPath (Join-Path $repositoryPath $folder) -Destination $validationPath -Recurse
}
$editorScriptsPath = Join-Path $validationPath 'Assets/Editor'
New-Item -ItemType Directory -Path $editorScriptsPath -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'PerformanceProbe.cs') -Destination (Join-Path $validationPath 'Assets/PerformanceProbe.cs')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'OverhealValidation.cs') -Destination (Join-Path $validationPath 'Assets/OverhealValidation.cs')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'PerformanceBatch.cs') -Destination $editorScriptsPath
$logPath = Join-Path $validationPath 'performance-validation.log'
$entryPoint = if ($PlayerRulesOnly) { 'PerformanceBatch.BeginPlayerRules' } elseif ($RewardsOnly) { 'PerformanceBatch.BeginRewards' } elseif ($CannonOnly) { 'PerformanceBatch.BeginCannon' } else { 'PerformanceBatch.Begin' }
$arguments = @('-batchmode', '-projectPath', ('"' + $validationPath + '"'),
    '-executeMethod', $entryPoint, '-logFile', ('"' + $logPath + '"'))
Write-Output "Validación aislada: $validationPath"
$process = Start-Process -FilePath $UnityEditor -ArgumentList $arguments -WindowStyle Hidden -PassThru
if (!$process.WaitForExit(300000)) {
    # Only the process launched for this validation is stopped; no editor or project files are removed.
    Stop-Process -Id $process.Id
    throw "La validación excedió 5 minutos. Registro: $logPath"
}
$passed = Select-String -LiteralPath $logPath -Pattern '^\[PerformanceProbe\] ALL PASS' -Quiet
Select-String -LiteralPath $logPath -Pattern '^\[(PerformanceProbe|PerformanceValidation|DiceValidation|CombatRulesValidation|BossPresentationValidation)\]' |
    ForEach-Object Line
if ($process.ExitCode -ne 0 -or !$passed) { throw "Falló la validación. Registro: $logPath" }
Write-Output "Capturas: $(Join-Path $validationPath 'Logs/PerformanceCaptures')"
