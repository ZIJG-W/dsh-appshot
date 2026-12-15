Add-Type @"
using System;
using System.Runtime.InteropServices;
public class FixtureTest {
 [DllImport("user32.dll",EntryPoint="SendMessageW",CharSet=CharSet.Unicode,ExactSpelling=true)] public static extern IntPtr Send(IntPtr h,int m,IntPtr a,IntPtr b);
 [DllImport("user32.dll",EntryPoint="SendMessageW",CharSet=CharSet.Unicode,ExactSpelling=true)] public static extern IntPtr Find(IntPtr h,int m,IntPtr a,string b);
}
"@

$ErrorActionPreference="Stop"
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing
$fixture = Start-Process -WindowStyle Hidden -FilePath powershell.exe -ArgumentList '-NoProfile -STA -Command "Add-Type -AssemblyName System.Windows.Forms; $f=New-Object Windows.Forms.Form; $f.Text=''AppShot-Fixture-813''; $b=New-Object Windows.Forms.Button; $b.Text=''测试按钮813''; $b.Width=200; $b.BackColor=[Drawing.Color]::Lime; $f.Controls.Add($b); $p=New-Object Windows.Forms.TextBox; $p.Top=50; $p.UseSystemPasswordChar=$true; $p.AccessibleName=''hidden813''; $p.Text=''hidden813''; $f.Controls.Add($p); $f.Show(); $f.Hide(); $f.ShowDialog()"' -PassThru
function Find-Control($a,$prop,$val){
  $cond=[System.Windows.Automation.PropertyCondition]::new($prop,$val)
  for($i=0;$i -lt 3;$i++){
    $el=$a.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$cond)
    if($el){return $el}
    Start-Sleep -Milliseconds 150
  }
  throw "Missing $val"
}
function Invoke-Button($label){
  $button=Find-Control $root ([System.Windows.Automation.AutomationElement]::NameProperty) $label
  for($i=0;$i -lt 70 -and !$button.Current.IsEnabled;$i++){Start-Sleep -Milliseconds 150}
  [void][FixtureTest]::Send([intptr]$button.Current.NativeWindowHandle,0xf5,[intptr]::Zero,[intptr]::Zero)
}
try {
  Start-Sleep -Seconds 2
  $info=[Diagnostics.ProcessStartInfo]::new("$PSScriptRoot\AppShot.exe")
  $info.UseShellExecute=$false; $info.RedirectStandardOutput=$true; $info.StandardOutputEncoding=[Text.Encoding]::UTF8
  $proc=[Diagnostics.Process]::Start($info)
  $task=$proc.StandardOutput.ReadToEndAsync()
  Start-Sleep -Seconds 1
  $root=[System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
  $box=$root.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition) | Where-Object {$_.Current.ClassName -like '*COMBOBOX*'} | Select-Object -First 1
  $h=[intptr]$box.Current.NativeWindowHandle
  $idx=[FixtureTest]::Find($h,0x158,[intptr](-1),'powershell  ·  AppShot-Fixture-813')
  if($idx.ToInt32() -lt 0){throw "fixture unavailable"}
  [void][FixtureTest]::Send($h,0x14e,$idx,[intptr]::Zero)
  if($box.Current.Name -notlike '*Fixture-813'){throw 'selection failed'}
  Invoke-Button '生成预览'
  Start-Sleep -Milliseconds 650
  Invoke-Button '加入草稿'
  if(!$proc.WaitForExit(5000)){throw "picker hung"}
  $result=$task.Result | ConvertFrom-Json
  $result.tree
  if($result.tree -notmatch '测试按钮813' -or $result.tree -match 'hidden813'){throw 'tree mismatch'}
  $img=[Drawing.Bitmap]::new([IO.MemoryStream]::new([Convert]::FromBase64String($result.png)))
  $green=0
  for($x=0;$x -lt $img.Width;$x+=5){for($y=0;$y -lt $img.Height;$y+=5){$c=$img.GetPixel($x,$y); if($c.G -gt 180 -and $c.R -lt 110){$green++}}}
  "PNG $($img.Width)x$($img.Height) green samples $green"
  if(!$green){throw 'missing green button'}
  $proc=[Diagnostics.Process]::Start($info)
  Start-Sleep -Seconds 1
  [void]$proc.CloseMainWindow()
  if(!$proc.WaitForExit(3000) -or $proc.StandardOutput.ReadToEnd()){throw 'cancel failed'}
  "cancel OK"
} finally {
  if($proc -and !$proc.HasExited){$proc.Kill()}
  if(!$fixture.HasExited){$fixture.Kill()}
}







