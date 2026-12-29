<#
.SYNOPSIS
    Starts SmartParking ASP.NET Core web server (loopback) and optional Python ANPR service (loopback).
.DESCRIPTION
    - Verifies bin/Release/net10.0/SmartParking.exe freshness against source files; rebuilds Release if missing/stale.
    - Never auto-migrates or auto-seeds any database.
    - Serializes concurrent launches with a per-port OS Mutex so duplicates are never spawned.
    - Tracks root PID + actual TCP listener PID (with StartTimeTicks) in .run/smartparking.json (handles venv Python child & dotnet run child).
    - Cleans up ONLY processes spawned by this run on timeout/failure; never stops foreign listeners.
    - Falls back cleanly to local Tesseract.js (Anpr__Enabled=false) when Python ANPR is skipped or unavailable.
#>
param(
    [int]$WebPort = 5075,
    [int]$AnprPort = 8001,
    [string]$Environment = 'Development',
    [string]$ConnectionString = '',
    [string]$AppExe = '',
    [switch]$SkipAnpr,
    [switch]$NoBuild,
    [switch]$EnableDemoOtp,
    [string]$StateFile = '',
    [int]$HealthTimeoutSec = 25,
    [int]$AnprReadyTimeoutSec = 35
)

$ErrorActionPreference = 'Stop'
$repoRoot = $PSScriptRoot
if (-not $StateFile) {
    $StateFile = Join-Path $repoRoot '.run\smartparking.json'
}
$stateDir = Split-Path -Parent $StateFile
New-Item -ItemType Directory -Force -Path $stateDir | Out-Null

function Get-OwnedProcessByPidTicks($pidVal, $ticksVal) {
    if (-not $pidVal -or -not $ticksVal) { return $null }
    $proc = Get-Process -Id ([int]$pidVal) -ErrorAction SilentlyContinue
    if (-not $proc) { return $null }
    try {
        if ($proc.StartTime.ToUniversalTime().Ticks -ne [long]$ticksVal) { return $null }
    } catch { return $null }
    return $proc
}

function Get-OwnedEntryProcess($entry) {
    if (-not $entry) { return $null }
    $p = Get-OwnedProcessByPidTicks $entry.listenerPid $entry.listenerStartTicks
    if ($p) { return $p }
    return Get-OwnedProcessByPidTicks $entry.pid $entry.startTicks
}

function Get-PortListenerPid([int]$port) {
    try {
        $conn = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($conn -and $conn.OwningProcess -gt 0) { return [int]$conn.OwningProcess }
    } catch {}
    return $null
}

function Test-PortInUse([int]$port) {
    return [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port -contains $port
}

function Stop-OwnedTree([int]$rootPid, [long]$rootTicks) {
    $root = Get-OwnedProcessByPidTicks $rootPid $rootTicks
    if (-not $root) { return }
    $children = @()
    try {
        $all = Get-CimInstance Win32_Process -ErrorAction SilentlyContinue
        $queue = [System.Collections.Generic.Queue[int]]::new()
        $queue.Enqueue($rootPid)
        $seen = [System.Collections.Generic.HashSet[int]]::new()
        $seen.Add($rootPid) | Out-Null
        while ($queue.Count -gt 0) {
            $cur = $queue.Dequeue()
            foreach ($row in $all) {
                if ([int]$row.ParentProcessId -eq $cur -and $seen.Add([int]$row.ProcessId)) {
                    $children += [int]$row.ProcessId
                    $queue.Enqueue([int]$row.ProcessId)
                }
            }
        }
    } catch {}
    [array]::Reverse($children)
    foreach ($cpid in $children) {
        Stop-Process -Id $cpid -Force -ErrorAction SilentlyContinue
    }
    Stop-Process -Id $rootPid -Force -ErrorAction SilentlyContinue
    $root.WaitForExit(3000) | Out-Null
}

function Test-BuildStale([string]$exePath) {
    if (-not (Test-Path $exePath)) { return $true }
    $exeTime = (Get-Item $exePath).LastWriteTimeUtc
    $watchDirs = @('Controllers','Services','Models','Data','Helpers','Views','Migrations','wwwroot')
    $watchFiles = @('Program.cs','SmartParking.csproj','appsettings.json')
    foreach ($f in $watchFiles) {
        $fp = Join-Path $repoRoot $f
        if ((Test-Path $fp) -and ((Get-Item $fp).LastWriteTimeUtc -gt $exeTime)) {
            return $true
        }
    }
    foreach ($d in $watchDirs) {
        $dp = Join-Path $repoRoot $d
        if (-not (Test-Path $dp)) { continue }
        $newer = Get-ChildItem -Path $dp -Recurse -File -ErrorAction SilentlyContinue |
            Where-Object { $_.LastWriteTimeUtc -gt $exeTime } |
            Select-Object -First 1
        if ($newer) { return $true }
    }
    return $false
}

function Read-State {
    if (-not (Test-Path $StateFile)) { return $null }
    try { return Get-Content $StateFile -Raw | ConvertFrom-Json } catch { return $null }
}

function Save-State($obj) {
    $json = $obj | ConvertTo-Json -Depth 5
    $tmp = "$StateFile.tmp"
    Set-Content -Path $tmp -Value $json -Encoding UTF8
    Move-Item -Path $tmp -Destination $StateFile -Force
}

function Get-ProcessTreeSet([int]$rootPid) {
    $set = [System.Collections.Generic.HashSet[int]]::new()
    $set.Add($rootPid) | Out-Null
    try {
        $all = Get-CimInstance Win32_Process -ErrorAction SilentlyContinue
        $queue = [System.Collections.Generic.Queue[int]]::new()
        $queue.Enqueue($rootPid)
        while ($queue.Count -gt 0) {
            $cur = $queue.Dequeue()
            foreach ($row in $all) {
                if ([int]$row.ParentProcessId -eq $cur -and $set.Add([int]$row.ProcessId)) {
                    $queue.Enqueue([int]$row.ProcessId)
                }
            }
        }
    } catch {}
    return $set
}

function Build-ProcessRecord($proc, [int]$port, [string]$role, [string]$exe, [bool]$anprEnabled = $false) {
    $listenerPid = Get-PortListenerPid $port
    if (-not $listenerPid) {
        return $null
    }
    $tree = Get-ProcessTreeSet $proc.Id
    if (-not $tree.Contains($listenerPid)) {
        Write-Warning "Cổng $port đang do PID $listenerPid không thuộc cây tiến trình gốc $($proc.Id) ($role) nắm giữ (nghi race)."
        return $null
    }
    $lp = Get-Process -Id $listenerPid -ErrorAction SilentlyContinue
    if (-not $lp) { return $null }
    $rootStart = $proc.StartTime.ToUniversalTime()
    $listenerStart = $lp.StartTime.ToUniversalTime()
    if ($listenerStart -lt $rootStart.AddSeconds(-2)) {
        Write-Warning "PID $listenerPid ($role) có StartTime sớm hơn tiến trình gốc $($proc.Id). Từ chối ghi nhận."
        return $null
    }
    return @{
        pid = $proc.Id
        startTicks = $rootStart.Ticks
        listenerPid = $listenerPid
        listenerStartTicks = $listenerStart.Ticks
        port = $port
        role = $role
        exe = $exe
        anprEnabled = $anprEnabled
    }
}

$mutexName = "Local\SmartParkingLauncher_$WebPort"
$mutex = [System.Threading.Mutex]::new($false, $mutexName)
$hasLock = $false

try {
    try {
        $hasLock = $mutex.WaitOne([TimeSpan]::FromSeconds(45))
    } catch [System.Threading.AbandonedMutexException] {
        $hasLock = $true
    }
    if (-not $hasLock) {
        throw "Không lấy được khóa khởi động ($mutexName). Một tiến trình start.ps1 khác đang chạy."
    }

    $existing = Read-State
    $existingWeb = if ($existing) { Get-OwnedEntryProcess $existing.web } else { $null }
    $existingAnpr = if ($existing) { Get-OwnedEntryProcess $existing.anpr } else { $null }

    if ($existingWeb) {
        Write-Output "SmartParking web đã đang chạy (PID $($existingWeb.Id), cổng $($existing.web.port)). Không khởi động trùng."
        if ($existingAnpr) {
            Write-Output "Python ANPR đã đang chạy (PID $($existingAnpr.Id), cổng $($existing.anpr.port))."
        }
        exit 0
    }

    if (Test-PortInUse $WebPort) {
        throw "Cổng web $WebPort đang bị tiến trình khác sử dụng. Không khởi động trùng hoặc dừng tiến trình ngoài."
    }

    # Resolve web binary and ensure Release build is fresh when using default binary
    $webFile = ''
    $defaultReleaseExe = Join-Path $repoRoot 'bin\Release\net10.0\SmartParking.exe'
    if ($AppExe) {
        if (-not (Test-Path $AppExe)) { throw "Không tìm thấy AppExe: $AppExe" }
        $webFile = (Resolve-Path $AppExe).Path
    } else {
        if (-not $NoBuild -and (Test-BuildStale $defaultReleaseExe)) {
            Write-Output 'Phát hiện mã nguồn mới hơn hoặc chưa có bin\Release\net10.0\SmartParking.exe. Đang build Release...'
            dotnet build (Join-Path $repoRoot 'SmartParking.csproj') -c Release --nologo
            if ($LASTEXITCODE -ne 0) {
                throw "Build Release thất bại (mã thoát $LASTEXITCODE). Dừng khởi động."
            }
        }
        if (-not (Test-Path $defaultReleaseExe)) {
            throw "Không tìm thấy $defaultReleaseExe sau kiểm tra build."
        }
        $webFile = $defaultReleaseExe
    }

    # Start Python ANPR if requested and available
    $anprEntry = $null
    $anprReady = $false
    $anprEngine = 'none'
    $anprDetectorLoaded = $false
    $startedAnprProc = $null
    $startedAnprTicks = [long]0

    $venvPython = Join-Path $repoRoot 'anpr_service\.venv\Scripts\python.exe'
    if ($SkipAnpr) {
        Write-Output 'Bỏ qua Python ANPR (-SkipAnpr). Web dùng Tesseract.js cục bộ.'
    } elseif ($existingAnpr -and [int]$existing.anpr.port -eq $AnprPort) {
        try {
            $rd = Invoke-RestMethod -Uri "http://127.0.0.1:$AnprPort/ready" -TimeoutSec 4
            if ($rd.ready) {
                $anprReady = $true
                $anprEngine = $rd.engine
                $anprDetectorLoaded = [bool]$rd.detector.loaded
                $anprEntry = $existing.anpr
                Write-Output "Tái sử dụng Python ANPR đang chạy (PID $($existingAnpr.Id), engine=$anprEngine)."
            }
        } catch {
            Write-Warning 'Python ANPR đang chạy nhưng /ready lỗi; web sẽ dùng Tesseract.js dự phòng.'
        }
    } elseif (Test-PortInUse $AnprPort) {
        Write-Warning "Cổng ANPR $AnprPort đang bị tiến trình khác sử dụng. Không chạm tiến trình ngoài; web sẽ dùng Tesseract.js cục bộ."
    } elseif (-not (Test-Path $venvPython)) {
        Write-Warning "Không tìm thấy venv Python tại $venvPython. Web sẽ dùng Tesseract.js cục bộ."
    } else {
        Write-Output "Đang khởi động Python ANPR trên http://127.0.0.1:$AnprPort ..."
        $env:ANPR_HOST = '127.0.0.1'
        $env:ANPR_PORT = "$AnprPort"
        $env:ANPR_ALLOW_REMOTE = 'false'
        try {
            $startedAnprProc = Start-Process -FilePath $venvPython `
                -ArgumentList '-m','anpr_service.app' `
                -WorkingDirectory $repoRoot `
                -WindowStyle Hidden `
                -PassThru
            $startedAnprTicks = $startedAnprProc.StartTime.ToUniversalTime().Ticks
            $deadline = (Get-Date).AddSeconds($AnprReadyTimeoutSec)
            while ((Get-Date) -lt $deadline) {
                if ($startedAnprProc.HasExited) {
                    Write-Warning "Python ANPR thoát sớm (code $($startedAnprProc.ExitCode)). Web sẽ dùng Tesseract.js dự phòng."
                    $startedAnprProc = $null
                    break
                }
                try {
                    $h = Invoke-RestMethod -Uri "http://127.0.0.1:$AnprPort/health" -TimeoutSec 2
                    if ($h.status -eq 'ok') {
                        $rd = Invoke-RestMethod -Uri "http://127.0.0.1:$AnprPort/ready" -TimeoutSec 3
                        if ($rd.ready) {
                            $anprReady = $true
                            $anprEngine = $rd.engine
                            $anprDetectorLoaded = [bool]$rd.detector.loaded
                            break
                        }
                    }
                } catch {
                    Start-Sleep -Milliseconds 500
                }
            }
            if ($anprReady) {
                $candidateAnpr = Build-ProcessRecord $startedAnprProc $AnprPort 'anpr' $venvPython $true
                if ($candidateAnpr) {
                    $anprEntry = $candidateAnpr
                    Write-Output "Python ANPR sẵn sàng: engine=$anprEngine | detector.loaded=$anprDetectorLoaded (rootPID=$($anprEntry.pid), listenerPID=$($anprEntry.listenerPid))."
                } else {
                    Write-Warning "Không xác thực được ancestry của listener cổng $AnprPort. Dọn tiến trình ANPR vừa mở và dùng Tesseract.js dự phòng."
                    Stop-OwnedTree $startedAnprProc.Id $startedAnprTicks
                    $startedAnprProc = $null
                    $anprReady = $false
                    $anprEngine = 'none'
                }
            } elseif ($startedAnprProc) {
                Write-Warning "Python ANPR chưa sẵn sàng sau ${AnprReadyTimeoutSec}s. Dọn tiến trình con vừa mở và dùng Tesseract.js dự phòng."
                Stop-OwnedTree $startedAnprProc.Id $startedAnprTicks
                $startedAnprProc = $null
            }
        } catch {
            Write-Warning "Không khởi động được Python ANPR: $($_.Exception.Message). Web sẽ dùng Tesseract.js dự phòng."
            if ($startedAnprProc) {
                Stop-OwnedTree $startedAnprProc.Id $startedAnprTicks
                $startedAnprProc = $null
            }
        }
    }

    # Start Web server
    $env:ASPNETCORE_ENVIRONMENT = $Environment
    $webContentRoot = $repoRoot
    $publishedRoot = Split-Path -Parent $webFile
    if ($AppExe -and (Test-Path (Join-Path $publishedRoot 'wwwroot\js\parking.js')) -and (Test-Path (Join-Path $publishedRoot 'appsettings.json'))) {
        $webContentRoot = $publishedRoot
    }
    $env:ASPNETCORE_CONTENTROOT = $webContentRoot
    $env:Simulation__Enabled = 'false'
    $env:Otp__DemoEnabled = if ($EnableDemoOtp) { 'true' } else { 'false' }
    if ($ConnectionString) {
        $env:ConnectionStrings__DefaultConnection = $ConnectionString
    }
    if ($anprReady) {
        $env:Anpr__Enabled = 'true'
        $env:Anpr__BaseUrl = "http://127.0.0.1:$AnprPort"
    } else {
        $env:Anpr__Enabled = 'false'
    }

    $webUrl = "http://127.0.0.1:$WebPort"
    Write-Output "Đang khởi động SmartParking web trên $webUrl (Anpr__Enabled=$($env:Anpr__Enabled)) ..."
    $webProc = Start-Process -FilePath $webFile `
        -ArgumentList @('--urls', $webUrl) `
        -WorkingDirectory $webContentRoot `
        -WindowStyle Hidden `
        -PassThru
    $webTicks = $webProc.StartTime.ToUniversalTime().Ticks

    $webOk = $false
    $webDeadline = (Get-Date).AddSeconds($HealthTimeoutSec)
    while ((Get-Date) -lt $webDeadline) {
        if ($webProc.HasExited) { break }
        try {
            $resp = Invoke-WebRequest -Uri "$webUrl/" -UseBasicParsing -TimeoutSec 3
            if ($resp.StatusCode -eq 200) {
                $webOk = $true
                break
            }
        } catch {
            Start-Sleep -Milliseconds 400
        }
    }

    if (-not $webOk) {
        Stop-OwnedTree $webProc.Id $webTicks
        if ($startedAnprProc) {
            Stop-OwnedTree $startedAnprProc.Id $startedAnprTicks
        }
        throw "SmartParking web không phản hồi HTTP 200 trên $webUrl sau ${HealthTimeoutSec}s."
    }

    $webEntry = Build-ProcessRecord $webProc $WebPort 'web' $webFile $anprReady
    if (-not $webEntry) {
        Stop-OwnedTree $webProc.Id $webTicks
        if ($startedAnprProc) {
            Stop-OwnedTree $startedAnprProc.Id $startedAnprTicks
        }
        throw "Không xác thực được listener cổng web $WebPort thuộc cây tiến trình vừa mở (nghi race). Đã dọn tiến trình sở hữu."
    }
    $stateObj = @{
        startedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
        web = $webEntry
        anpr = $anprEntry
    }
    Save-State $stateObj

    Write-Output "SmartParking sẵn sàng tại $webUrl (rootPID=$($webEntry.pid), listenerPID=$($webEntry.listenerPid)) | ANPR=$anprEngine (detector.loaded=$anprDetectorLoaded)"
} finally {
    if ($hasLock) { $mutex.ReleaseMutex() | Out-Null }
    $mutex.Dispose()
}
