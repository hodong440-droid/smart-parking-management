<#
.SYNOPSIS
    Stops ONLY SmartParking web and Python ANPR processes (and their owned child listeners) launched by start.ps1.
#>
param(
    [string]$StateFile = '',
    [int]$WebPort = 5075
)

$ErrorActionPreference = 'Stop'
$repoRoot = $PSScriptRoot
if (-not $StateFile) {
    $StateFile = Join-Path $repoRoot '.run\smartparking.json'
}

if (-not (Test-Path $StateFile)) {
    Write-Output "Không có tệp trạng thái ($StateFile). Không dừng tiến trình nào."
    exit 0
}

try {
    $state = Get-Content $StateFile -Raw | ConvertFrom-Json
} catch {
    Write-Warning "Tệp trạng thái hỏng ($StateFile). Bỏ qua để không dừng nhầm tiến trình ngoài."
    Remove-Item -Path $StateFile -Force -ErrorAction SilentlyContinue
    exit 0
}

$lockPort = if ($state.web -and $state.web.port) { [int]$state.web.port } else { $WebPort }
$mutexName = "Local\SmartParkingLauncher_$lockPort"
$mutex = [System.Threading.Mutex]::new($false, $mutexName)
$hasLock = $false
try {
    try {
        $hasLock = $mutex.WaitOne([TimeSpan]::FromSeconds(30))
    } catch [System.Threading.AbandonedMutexException] {
        $hasLock = $true
    }
    if (-not $hasLock) {
        throw "Không lấy được khóa dừng ($mutexName). Một tiến trình start/stop khác đang chạy."
    }

function Stop-VerifiedPid([int]$pidVal, [long]$expectedTicks, [string]$label) {
    if ($pidVal -le 0 -or $expectedTicks -le 0) { return $false }
    $proc = Get-Process -Id $pidVal -ErrorAction SilentlyContinue
    if (-not $proc) { return $false }
    try {
        if ($proc.StartTime.ToUniversalTime().Ticks -ne $expectedTicks) {
            Write-Warning "Bỏ qua PID $pidVal ($label): StartTime không khớp (nghi PID reuse)."
            return $false
        }
    } catch {
        Write-Warning "Không xác minh được StartTime của PID $pidVal ($label). Bỏ qua để an toàn."
        return $false
    }
    Stop-Process -Id $pidVal -Force -ErrorAction SilentlyContinue
    $proc.WaitForExit(5000) | Out-Null
    Write-Output "Đã dừng $label (PID $pidVal)."
    return $true
}

function Stop-OwnedEntry($entry, [string]$label) {
    if (-not $entry) { return }
    $stoppedAny = $false
    # 1. Stop verified child tree starting from root PID if root is still owned
    if ($entry.pid -and $entry.startTicks) {
        $root = Get-Process -Id ([int]$entry.pid) -ErrorAction SilentlyContinue
        if ($root) {
            $rootMatches = $false
            try { $rootMatches = ($root.StartTime.ToUniversalTime().Ticks -eq [long]$entry.startTicks) } catch {}
            if ($rootMatches) {
                $children = @()
                try {
                    $all = Get-CimInstance Win32_Process -ErrorAction SilentlyContinue
                    $queue = [System.Collections.Generic.Queue[int]]::new()
                    $queue.Enqueue([int]$entry.pid)
                    $seen = [System.Collections.Generic.HashSet[int]]::new()
                    $seen.Add([int]$entry.pid) | Out-Null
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
                    Write-Output "Đã dừng tiến trình con $label (PID $cpid)."
                    $stoppedAny = $true
                }
                Stop-Process -Id ([int]$entry.pid) -Force -ErrorAction SilentlyContinue
                $root.WaitForExit(5000) | Out-Null
                Write-Output "Đã dừng $label (PID $($entry.pid), cổng $($entry.port))."
                $stoppedAny = $true
            } else {
                Write-Warning "Bỏ qua root PID $($entry.pid) ($label): StartTime không khớp (nghi PID reuse)."
            }
        }
    }
    # 2. If root exited earlier but actual TCP listener child still survives with verified ticks, stop it too.
    if ($entry.listenerPid -and $entry.listenerStartTicks -and ([int]$entry.listenerPid -ne [int]$entry.pid)) {
        if (Stop-VerifiedPid ([int]$entry.listenerPid) ([long]$entry.listenerStartTicks) "$label listener") {
            $stoppedAny = $true
        }
    }
    if (-not $stoppedAny) {
        Write-Output "$label không còn tiến trình sở hữu nào đang chạy."
    }
}

Stop-OwnedEntry $state.web 'SmartParking Web'
Stop-OwnedEntry $state.anpr 'Python ANPR'

Remove-Item -Path $StateFile -Force -ErrorAction SilentlyContinue
Write-Output 'Hoàn tất dọn trạng thái launcher.'
} finally {
    if ($hasLock) { $mutex.ReleaseMutex() | Out-Null }
    $mutex.Dispose()
}
