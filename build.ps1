# ==============================================================================
#  Pomodoro Timer - Build-Skript
#  Erzeugt die portierbare Einzel-EXE unter release\win-x64\PomodoroTimer.exe
#
#  Voraussetzung: .NET SDK 10 (dotnet auf dem Pfad)
#  Aufruf:  .\build.ps1            (Test + Publish)
#           .\build.ps1 -SkipTests (nur Publish)
#
#  Hinweis: Dieses Skript bleibt bewusst ASCII, damit PowerShell 5.1 es
#  einwandfrei parst (UTF-8 ohne BOM waere als ANSI missverstanden).
# ==============================================================================
param(
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

Write-Host ""
Write-Host "==> Pomodoro Timer - Build" -ForegroundColor Cyan

# 1) ---------------------------------------------------------------------------
#  Unit-Tests (Timer-Engine, Settings, Statistik, Persistenz, Single Instance)
# ------------------------------------------------------------------------------
if (-not $SkipTests) {
    Write-Host "==> Unit-Tests (Pomodoro.Core) ..." -ForegroundColor Cyan
    dotnet test "tests\Pomodoro.Core.Tests" --nologo -v minimal
    if ($LASTEXITCODE -ne 0) {
        Write-Error "Tests fehlgeschlagen - Build abgebrochen."
        exit 1
    }
}

# 2) ---------------------------------------------------------------------------
#  Publish: self-contained, Single File, win-x64
# ------------------------------------------------------------------------------
# Eine laufende App-Instanz haelt die EXE gesperrt - vor dem Publish beenden.
$running = Get-Process -Name "PomodoroTimer" -ErrorAction SilentlyContinue
if ($null -ne $running) {
    Write-Host "==> Beende laufende App-Instanz (PID $($running.Id)) ..." -ForegroundColor Cyan
    $running | Stop-Process -Force
    Start-Sleep -Seconds 1
}

Write-Host "==> Publish (Release, win-x64, Self-Contained, Single-File) ..." -ForegroundColor Cyan
dotnet publish "src\Pomodoro.App\Pomodoro.App.csproj" `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -o "release\win-x64" `
    --nologo -v minimal

if ($LASTEXITCODE -ne 0) {
    Write-Error "Publish fehlgeschlagen."
    exit 1
}

# PDB-Dateien sind fuer den portablen Ordner irrelevant - wegraeumen.
Get-ChildItem (Join-Path $root "release\win-x64\*.pdb") -ErrorAction SilentlyContinue |
    Remove-Item -Force

# 3) ---------------------------------------------------------------------------
#  Ergebnis pruefen
# ------------------------------------------------------------------------------
$exe = Join-Path $root "release\win-x64\PomodoroTimer.exe"
if (-not (Test-Path $exe)) {
    Write-Error "Erwartete EXE nicht gefunden: $exe"
    exit 1
}

$sizeMb = [math]::Round((Get-Item $exe).Length / 1MB, 1)
Write-Host ""
Write-Host "==> Fertig." -ForegroundColor Green
Write-Host "    EXE:      release\win-x64\PomodoroTimer.exe ($sizeMb MB)"
Write-Host "    Portabel: EXE einfach kopieren - kein Install, kein Admin,"
Write-Host "              kein .NET-Setup, komplett offline."
