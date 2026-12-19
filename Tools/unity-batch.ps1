param([Parameter(Mandatory=$true)][string]$Method, [string]$Log = "BatchRun", [switch]$Graphics, [switch]$NoQuit, [string]$BuildTarget, [int]$TimeoutSeconds = 3600)
# Runs a static editor method of this project in Unity batch mode and prints compile errors / exceptions.
$unity = "C:\Program Files\Unity\Hub\Editor\6000.6.4f1\Editor\Unity.exe"
$project = (Resolve-Path "$PSScriptRoot\..").Path
$logFile = "$project\Logs\$Log.log"
$args = @('-batchmode', '-quit', '-projectPath', "`"$project`"", '-executeMethod', $Method, '-logFile', "`"$logFile`"")
if ($BuildTarget) { $args += @('-buildTarget', $BuildTarget) }
if (-not $Graphics) { $args = @('-nographics') + $args }
if ($NoQuit) { $args = $args | Where-Object { $_ -ne '-quit' } }
$p = Start-Process -FilePath $unity -ArgumentList $args -PassThru
if (-not $p.WaitForExit($TimeoutSeconds * 1000)) { Stop-Process -Id $p.Id -Force; "Timed out after $TimeoutSeconds s" }
"ExitCode: $($p.ExitCode)"
Select-String -Path $logFile -Pattern "error CS\d+|Exception:|NullReference|LKTEST|Scripts have compiler errors" | Select-Object -First 150 | ForEach-Object { $_.Line }
