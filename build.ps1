$ErrorActionPreference = 'Stop'
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ "/out:$PSScriptRoot\AppShot.exe" /r:System.Windows.Forms.dll "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\PresentationFramework.dll" /r:System.Xaml.dll /r:System.Web.Extensions.dll "/resource:$PSScriptRoot\Picker.xaml,Picker.xaml" "$PSScriptRoot\AppShot.cs" "$PSScriptRoot\RegionPicker.cs"
if ($LASTEXITCODE) { throw "AppShot build failed" }
