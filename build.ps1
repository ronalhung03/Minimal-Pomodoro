param([string]$OutputName = 'Minimal-Pomodoro.exe')
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$output = Join-Path $PSScriptRoot $OutputName
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "/win32icon:$PSScriptRoot\Minimal-Pomodoro.ico" "/out:$output" "$PSScriptRoot\PixelPomodoro.cs" "$PSScriptRoot\PomodoroPanel.cs" "$PSScriptRoot\SessionJournal.cs" "$PSScriptRoot\ActivityJournal.cs" "$PSScriptRoot\JournalWindow.cs" "$PSScriptRoot\GoalTimeInput.cs" "$PSScriptRoot\Locale.cs" "$PSScriptRoot\StudioTheme.cs"
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }







