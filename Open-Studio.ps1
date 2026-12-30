$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$library = Join-Path $project 'Library'
$request = Join-Path $library 'NocturneStudio.open'
$instance = Join-Path $library 'EditorInstance.json'
$lockfile = Join-Path $project 'Temp\UnityLockfile'

function Get-ProjectEditor {
    if (Test-Path -LiteralPath $instance) {
        $info = Get-Content -LiteralPath $instance -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($info.process_id) {
            $process = Get-Process -Id $info.process_id -ErrorAction SilentlyContinue
            if ($process.ProcessName -eq 'Unity') { return $process }
        }
    }
}

function Test-ProjectBusy {
    if (-not (Test-Path -LiteralPath $lockfile)) { return $false }
    try {
        $file = [IO.File]::Open($lockfile, 'Open', 'Read', 'None')
        $file.Dispose()
        return $false
    } catch [IO.IOException] { return $true }
}

try {
    if (-not (Test-Path -LiteralPath "$project\Assets\Editor\NocturneStudioLauncher.cs")) {
        throw '没有找到调酒实验室。请在完整的 NaMixology 工程根目录运行入口。'
    }
    [IO.Directory]::CreateDirectory($library) | Out-Null
    # A second double-click can arrive before Unity has created its own lock.
    try {
        $gate = [IO.File]::Open("$request.lock", 'OpenOrCreate', 'ReadWrite', 'None')
    } catch [IO.IOException] {
        if (-not (Test-Path -LiteralPath "$request.lock")) { throw }
        if (-not (Get-ProjectEditor)) { return }
    }
    $unity = Get-ProjectEditor
    if (-not $unity -and -not (Test-ProjectBusy)) {
        $version = ((Get-Content -LiteralPath "$project\ProjectSettings\ProjectVersion.txt" -First 1) -split ' ')[-1]
        if (!(Test-Path "$project\Packages\com.vrchat.worlds\package.json") -or !(Test-Path "$project\Packages\com.vrchat.base\package.json")) {
            throw '请先通过 VRChat Creator Companion 恢复 Worlds 和 Base 依赖。'
        }
        $editor = "$env:ProgramFiles\Unity\Hub\Editor\$version\Editor\Unity.exe"
        if (-not (Test-Path -LiteralPath $editor -PathType Leaf)) {
            throw "请先用 Unity Hub 的 $version 打开本工程，再双击此入口。"
        }
        Write-Host '正在启动 Unity，准备调酒实验室…'
        Start-Process -FilePath $editor -ArgumentList ('-projectPath "'+$project+'" -force-d3d11') -WindowStyle Normal
    } elseif ($unity) {
        # Restore the exact editor owning this project, even if it is minimised.
        try { [void](New-Object -ComObject WScript.Shell).AppActivate($unity.Id) } catch { }
    }
    [IO.File]::WriteAllText($request, 'open')
    $until = [DateTime]::UtcNow.AddMinutes(3)
    while (Test-Path -LiteralPath $request) {
        if ((Get-Content -LiteralPath $request -Raw -ErrorAction SilentlyContinue) -eq 'failed') {
            throw '调酒实验室未能加载，请查看 Unity 控制台。'
        }
        if ([DateTime]::UtcNow -ge $until) { throw 'Unity 还没有响应。请检查编译提示，或在 Unity 中选择 Nocturne → 调酒实验室。' }
        Start-Sleep -Milliseconds 300
    }
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Yellow
    exit 1
} finally {
    if ($gate) { $gate.Dispose() }
}
