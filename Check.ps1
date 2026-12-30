[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Unity)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$editor = (Resolve-Path -LiteralPath $Unity).Path
if (Test-Path -LiteralPath "$root\Temp\UnityLockfile") {
    throw 'Close this Unity project before starting the checks.'
}
foreach ($pkg in 'com.vrchat.base','com.vrchat.worlds') {
    if (-not (Test-Path -LiteralPath "$root\Packages\$pkg\package.json")) {
        throw "Restore $pkg with VRChat Creator Companion first."
    }
}
$logs = Join-Path $root 'Builds\Checks'
New-Item -Path $logs -ItemType Directory -Force | Out-Null
function Invoke-NocturneEditor([string]$phase, [string[]]$flags) {
    $log = Join-Path $logs "$phase.log"
    $options = @('-batchmode', '-force-d3d11', '-projectPath', ('"'+$root+'"'), '-logFile', ('"'+$log+'"')) + $flags
    $p = Start-Process -FilePath $editor -ArgumentList $options -WindowStyle Hidden -PassThru
    if (-not $p.WaitForExit(1200000)) { throw "Unity timed out. Inspect $log and process $($p.Id)." }
    if ($p.ExitCode -ne 0) { throw "$phase failed ($($p.ExitCode)). Inspect $log" }
    if (Select-String -LiteralPath $log -Quiet -Pattern 'error CS\d+|Shader error in |INTERACTION FAIL|Udon runtime exception') {
        throw "Compiler or runtime error. Inspect $log"
    }
}
# On first import, the SDK writes its helper scripts into Assets/UdonSharp.
# Start a second editor after the import so these types are compiled.
Invoke-NocturneEditor -phase Import -flags @('-quit')
Invoke-NocturneEditor -phase Studio -flags @('-executeMethod','NocturneVR.Editor.StudioCheck.Run','-quit')
$report = Join-Path $logs 'Studio.log'
if (!(Select-String -LiteralPath $report -SimpleMatch 'MIXOLOGY PASS' -Quiet)) {
    throw "Missing test result. Inspect $report"
}
Write-Output "PASS - $report"
