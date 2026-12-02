# Builds ClaudeWEBg.exe, compiles tests\Tests.cs against it and runs them. Needs no Claude window
# and no Wallpaper Engine: the wallpaper tests build a fake Steam library in a temp folder.
$root = Split-Path $PSScriptRoot
& "$root\build.ps1"
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fw\csc.exe" /nologo /target:exe /codepage:65001 /out:"$PSScriptRoot\Tests.exe" `
    /r:"$root\ClaudeWEBg.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll `
    "$PSScriptRoot\Tests.cs"
if ($LASTEXITCODE -ne 0) { throw "Test build failed" }
& "$PSScriptRoot\Tests.exe" "$root\ClaudeWEBg.exe"
if ($LASTEXITCODE -ne 0) { throw "$LASTEXITCODE test(s) failed" }
