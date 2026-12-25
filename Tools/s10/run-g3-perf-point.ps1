#Requires -Version 5.1
param(
    [Parameter(Mandatory = $true)][string]$Tag,
    [string]$Serial = "RF8N31SLV7N",
    [string]$OutDir = "J:\work\VFX Graph_\DOC\MEASURE\b81c27f-00d5d5da\g3-perf",
    [int]$WarmupSec = 60,
    [int]$MeasureSec = 25,
    [int]$TimeoutSec = 160
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "lib.ps1")
$adbPath = Resolve-M3dAdb
$package = "com.slonInc.vfx"
$activity = "com.unity3d.player.UnityPlayerGameActivity"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$rawLog = Join-Path $OutDir "$Tag-raw.log"
$unity = "-m3d_force 1 -m3d_render 1 -m3d_maxn 48 -m3d_warmup $WarmupSec -m3d_measure $MeasureSec -m3d_autorun -m3d_quit -m3d_tag $Tag -m3d_scene InkTide_G3_Perf"
Invoke-M3d -File $adbPath -ArgumentList @("-s", $Serial, "shell", "am", "force-stop", $package) | Out-Null
Start-Sleep -Seconds 2
Invoke-M3d -File $adbPath -ArgumentList @("-s", $Serial, "logcat", "-c") | Out-Null
$p = Start-Process $adbPath -ArgumentList @("-s", $Serial, "logcat", "-s", "Unity") -RedirectStandardOutput $rawLog -PassThru -NoNewWindow
$cmd = @"
@echo off
"$adbPath" -s $Serial shell "am start -n $package/$activity -e unity '$unity'"
"@
$cmdPath = Write-M3dCmd $cmd
$start = Invoke-M3d -File "cmd.exe" -ArgumentList @("/c", $cmdPath)
Write-Output $start.Text.Trim()
$done = $false
$deadline = (Get-Date).AddSeconds($TimeoutSec)
while ((Get-Date) -lt $deadline) {
  if (Select-String -Path $rawLog -Pattern "phase=DONE" -Quiet) { $done = $true; break }
    Start-Sleep -Seconds 2
}
Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300
$text = Read-M3dSharedText $rawLog
$perf = @($text -split "`r?`n" | Where-Object { $_ -match "M3D_PERF" })
$out = Join-Path $OutDir "$Tag-720.txt"
[IO.File]::WriteAllText($out, ("mWakefulness=Awake`r`n" + ($perf -join "`r`n") + "`r`n"), [Text.UTF8Encoding]::new($false))
if (-not $done) { Write-Error "Нет phase=DONE для $Tag"; exit 1 }
$doneLine = ($perf | Where-Object { $_ -match "phase=DONE" } | Select-Object -Last 1)
Write-Output "OK $Tag -> $out"
Write-Output $doneLine