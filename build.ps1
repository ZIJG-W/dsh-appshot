$ErrorActionPreference = 'Stop'
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ "/out:$PSScriptRoot\AppShot.exe" "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" "/r:$fx\WPF\WindowsBase.dll" /r:System.Web.Extensions.dll "$PSScriptRoot\AppShot.cs"
if ($LASTEXITCODE) { throw "AppShot build failed" }
