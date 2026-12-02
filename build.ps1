# Compiles ClaudeWEBg.cs into ClaudeWEBg.exe next to it, with the .NET Framework compiler that ships with Windows.
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fw\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 /out:"$PSScriptRoot\ClaudeWEBg.exe" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.Web.Extensions.dll `
    "$PSScriptRoot\ClaudeWEBg.cs"
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
