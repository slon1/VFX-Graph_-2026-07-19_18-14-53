#Requires -Version 5.1
param(
    [string]$Serial = "RF8N31SLV7N",
    [string]$OutDir = "J:\work\VFX Graph_\DOC\MEASURE\b81c27f-00d5d5da\g3-phone\pair",
    [int]$WaitSec = 95
)

$ErrorActionPreference = "Stop"
$Adb = Join-Path $env:LOCALAPPDATA "Android\Sdk\platform-tools\adb.exe"
if (-not (Test-Path $Adb)) { throw "adb not found: $Adb" }
$package = "com.slonInc.vfx"
$activity = "com.unity3d.player.UnityPlayerGameActivity"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

& $Adb -s $Serial shell svc power stayon usb
& $Adb -s $Serial shell input keyevent KEYCODE_WAKEUP

$status = New-Object System.Collections.Generic.List[string]
foreach ($bonus in 0, 1) {
    foreach ($pi in 0..4) {
        foreach ($branch in @("prepared", "direct")) {
            $name = "pair${pi}_${branch}_b${bonus}.txt"
            $log = Join-Path $OutDir $name
            & $Adb -s $Serial shell am force-stop $package
            Start-Sleep -Seconds 2
            & $Adb -s $Serial logcat -c
            $p = Start-Process $Adb -ArgumentList @("-s", $Serial, "logcat", "-s", "Unity") `
                -RedirectStandardOutput $log -PassThru -NoNewWindow
            $unity = "-m3d_scene InkTide_G3_Play -inkG3Pair $pi -inkG3Branch $branch -inkG3Bonus $bonus"
            & $Adb -s $Serial shell "am start -n ${package}/${activity} -e unity '$unity'"
            Start-Sleep -Seconds $WaitSec
            Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
            $ok = Select-String -Path $log -Pattern "INK_G3_PAIR metrics" -Quiet
            $line = "$name metrics=$ok"
            $status.Add($line) | Out-Null
            Write-Output $line
        }
    }
}
$status | Set-Content -Encoding utf8 (Join-Path $OutDir "batch-status.txt")