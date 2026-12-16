# Web 빌드 실측 한 회 — 새 Chrome 프로필(캐시 없음) · 창 1280×720 고정 · 콘솔을 파일로 받아 [CG2METER]/[CG2FIRST] 줄을 뽑는다.
# 사용: powershell -File Tools/measure_web.ps1 -Url http://127.0.0.1:8081 -Tag A_dev_1 -Seconds 50
#   프레임 제한 끔(추가 측정): -Extra "--disable-gpu-vsync --disable-frame-rate-limit"
param([string]$Url, [string]$Tag, [int]$Seconds = 50, [string]$Extra = "", [string]$Out = "$PSScriptRoot\..\Measurements")
$chrome = "C:\Program Files\Google\Chrome\Application\chrome.exe"
$profile = Join-Path $env:TEMP "cg2_chrome_$Tag"
if (Test-Path $profile) { Remove-Item $profile -Recurse -Force }
New-Item -ItemType Directory -Force $Out | Out-Null
$args = @("--user-data-dir=`"$profile`"", "--no-first-run", "--no-default-browser-check", "--disable-extensions",
          "--window-position=0,0", "--window-size=1280,720", "--enable-logging", "--v=0", "--new-window")
if ($Extra) { $args += $Extra.Split(" ") }
$args += $Url
$p = Start-Process $chrome -ArgumentList $args -PassThru
Start-Sleep -Seconds $Seconds
taskkill /T /F /PID $p.Id | Out-Null
Start-Sleep -Seconds 2
$log = Join-Path $profile "chrome_debug.log"
$lines = if (Test-Path $log) { Select-String -Path $log -Pattern 'CG2METER|CG2FIRST' -Encoding utf8 | ForEach-Object { $_.Line } } else { @("NO LOG") }
$lines | Set-Content -Encoding utf8 (Join-Path $Out "$Tag.txt")
$lines
