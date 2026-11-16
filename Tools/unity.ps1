# Runs a Unity editor method in batch mode and prints the interesting log lines.
#
#   powershell -File Tools\unity.ps1 NumberCannonSetup.BuildAll
#   powershell -File Tools\unity.ps1 NumberCannonSetup.BuildWindows
#
# Close the Unity editor first: a project can only be open in one Unity at a time.
param(
    [Parameter(Mandatory = $true)][string]$Method,
    [string]$LogName = "unity_batch"
)

$project = Split-Path -Parent $PSScriptRoot
$unity = "C:\Program Files\Unity\Hub\Editor\6000.3.27f2\Editor\Unity.exe"
$log = Join-Path $project "Logs\$LogName.log"

New-Item -ItemType Directory -Force (Join-Path $project "Logs") | Out-Null
if (Test-Path $log) { Remove-Item $log }

$p = Start-Process -FilePath $unity -ArgumentList @(
    "-batchmode", "-quit", "-projectPath", "`"$project`"",
    "-executeMethod", $Method, "-logFile", "`"$log`"") -PassThru -Wait

"exit code: $($p.ExitCode)"

if (Test-Path $log) {
    Select-String -Path $log -Pattern "error CS|warning CS0|Exception|=== NUMBER|Scene saved|BUILD RESULT|TAKE |CANNON pivot|No material mapping|not found in|missing|executeMethod" |
        ForEach-Object { $_.Line } | Select-Object -Unique -First 60
}
