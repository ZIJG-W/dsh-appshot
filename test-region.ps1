param([string]$Sample,[string]$OutputFile,[int]$Left=50,[int]$Top=70,[int]$Width=340,[int]$Height=213,[switch]$SwitchBack)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class RegionTestApi {
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(IntPtr cls,string name);
    [DllImport("user32.dll")] public static extern int GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd,int msg,int param,int pos);
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Box box);
    public struct Box {public int L,T,R,B;}
    public static Box Bounds(IntPtr hwnd){
        IntPtr old=SetThreadDpiAwarenessContext(new IntPtr(-4));
        Box box;
        GetWindowRect(hwnd,out box);
        SetThreadDpiAwarenessContext(old);
        return box;
    }
}
"@
function Get-TestHwnd([string]$Name,[int]$OwnerId){
    for($i=0;$i -lt 35;$i++){
        $handle=[RegionTestApi]::FindWindow([IntPtr]::Zero,$Name)
        $foundId=0
        [void][RegionTestApi]::GetWindowThreadProcessId($handle,[ref]$foundId)
        if($foundId -eq $OwnerId){return $handle}
        Start-Sleep -Milliseconds 100
    }
    throw "Missing window $Name"
}
function Invoke-PickerControl([string]$Id){
    $filter=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,$Id)
    $el=$root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$filter)
    if(!$el -or !$el.Current.IsEnabled){throw "Disabled or missing $Id"}
    $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
$fixtureScript=@'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
Add-Type 'using System;using System.Runtime.InteropServices;public class TestDpi{[DllImport("user32.dll")]public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr v);}'
[void][TestDpi]::SetThreadDpiAwarenessContext([intptr](-4))
$f=[Windows.Forms.Form]::new()
$f.FormBorderStyle='None'
$f.TopMost=$true; $f.StartPosition='Manual'
$f.Location=[Drawing.Point]::new(0,0)
$f.AutoScaleMode='None'
$f.Text='AppShot region sample'
$f.BackColor=[Drawing.Color]::Lime
$f.Size=[Drawing.Size]::new(620,440)
if($env:APPSHOT_TEST_SAMPLE){
    $bmp=[Drawing.Bitmap]::new($env:APPSHOT_TEST_SAMPLE)
    $f.BackgroundImageLayout='None'
    $f.BackgroundImage=$bmp
    $f.Size=$bmp.Size
}
$f.Show(); $f.Hide()
$tiny=[Windows.Forms.Form]::new()
$tiny.FormBorderStyle='None'
$tiny.Text='AppShot tiny test'
$tiny.Size=[Drawing.Size]::new(45,45)
$tiny.StartPosition='Manual'
$tiny.Location=[Drawing.Point]::new(1,1)
$tiny.ShowInTaskbar=$false
$f.Add_Activated({if(!$tiny.Visible){$tiny.Show($f)}})
$f.ShowDialog()
'@
$env:APPSHOT_TEST_SAMPLE=$Sample
$fixture=Start-Process powershell.exe -WindowStyle Hidden -ArgumentList '-NoProfile','-STA','-EncodedCommand',([Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($fixtureScript))) -PassThru
try {
    Start-Sleep -Milliseconds 2200
    $fixture.Refresh()
    $target=Get-TestHwnd 'AppShot region sample' $fixture.Id
    if(!$target.ToInt64()){throw "fixture not visible"}
    $area=[RegionTestApi]::Bounds($target)
    $info=[Diagnostics.ProcessStartInfo]::new("$PSScriptRoot\AppShot.exe")
    $info.UseShellExecute=$false; $info.RedirectStandardOutput=$true; $info.StandardOutputEncoding=[Text.Encoding]::UTF8
    $proc=[Diagnostics.Process]::Start($info)
    $task=$proc.StandardOutput.ReadToEndAsync()
    $h=Get-TestHwnd '应用快照    ·    DeepSeek Harness' $proc.Id
    Start-Sleep -Milliseconds 800
    $root=[System.Windows.Automation.AutomationElement]::FromHandle($h)
    $filter=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,'Windows')
    $box=$root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$filter)
    $expand=$box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
    $expand.Expand()
    Start-Sleep -Milliseconds 350
    $entries=$box.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
    if($entries.Current.Name -contains 'powershell  ·  AppShot tiny test'){throw 'floating control listed'}
    $item=$entries | Where-Object {$_.Current.Name -eq 'powershell  ·  AppShot region sample'} | Select-Object -First 1
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    if($expand.Current.ExpandCollapseState -ne 'Collapsed'){$expand.Collapse()}
    Start-Sleep -Milliseconds 150
    Invoke-PickerControl 'SelectArea'
    $overlay=Get-TestHwnd '应用快照 · 框选区域' $proc.Id
    Start-Sleep -Milliseconds 350
    $screen=[RegionTestApi]::Bounds($overlay)
    $w=$Width

    $x=$area.L+$left-$screen.L
    $y=$area.T+$top-$screen.T
    "Overlay $($screen.R-$screen.L)x$($screen.B-$screen.T); offset $x,$y"
    if($x -lt 0 -or $y -lt 0 -or $area.L+$left+$w -gt $area.R -or $area.T+$top+$height -gt $area.B){throw 'outside fixture'}
    $from=($y+$height)*65536+$x+$w
    $to=$y*65536+$x
    [void][RegionTestApi]::PostMessage($overlay,0x201,1,$from)
    [void][RegionTestApi]::PostMessage($overlay,0x200,1,$to)
    [void][RegionTestApi]::PostMessage($overlay,0x202,0,$to)
    Start-Sleep -Milliseconds 650
    Invoke-PickerControl 'SelectArea'
    $overlay=Get-TestHwnd '应用快照 · 框选区域' $proc.Id
    Start-Sleep -Milliseconds 300
    [void][RegionTestApi]::PostMessage($overlay,0x100,27,0)
    Start-Sleep -Milliseconds 550
    if($SwitchBack){
        Invoke-PickerControl 'Preview'
        Start-Sleep -Milliseconds 1100
    }
    Invoke-PickerControl 'Add'
    if(!$proc.WaitForExit(4000)){throw 'timeout'}
    $result=$task.Result | ConvertFrom-Json
    if($SwitchBack){
        if(!$result.png -or $result.tree -notmatch 'AppShot region sample'){throw 'window settings lost'}
        'Window settings restored'
        return
    }
    if($result.tree -or !$result.png){throw 'expected image only'}
    $bytes=[Convert]::FromBase64String($result.png)
    $img=[Drawing.Bitmap]::new([IO.MemoryStream]::new($bytes))
    if($img.Width -ne $w -or $img.Height -ne $height){throw 'size mismatch'}
    if($Sample){$ref=[Drawing.Bitmap]::new($Sample)}
    $errors=0;$total=0
    for($i=0;$i -lt $w;$i+=3){
      for($j=0;$j -lt $height;$j+=3){
        $expected=if($Sample){$ref.GetPixel($left+$i,$top+$j)}else{[Drawing.Color]::Lime}
        if($expected.ToArgb() -ne $img.GetPixel($i,$j).ToArgb()){$errors++}
        $total++
      }
    }
    "Different samples $errors / $total"
    if($errors){throw 'crop mismatch'}
    if($OutputFile){[IO.File]::WriteAllBytes($OutputFile,$bytes)}
    "Region and cancel OK"
} finally {

    if($proc -and !$proc.HasExited){$proc.Kill()}
    if(!$fixture.HasExited){$fixture.Kill()}
    $env:APPSHOT_TEST_SAMPLE=$null
}
