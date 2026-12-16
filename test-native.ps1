param([switch]$TextOnly,[ValidateSet("Normal","Covered","Minimized","MinimizeAfterSelection","Recreated")][string]$Scenario="Normal")
$ErrorActionPreference="Stop"
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing
$key="AppShot-"+[guid]::NewGuid().ToString('N')
$signal=[Threading.EventWaitHandle]::new($false,'AutoReset',$key)
$fixtureScript=@'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$eventHandle=[Threading.EventWaitHandle]::OpenExisting('EVENT_ID')
$f=[Windows.Forms.Form]::new()
$f.Text='AppShot-Fixture-813'
$b=[Windows.Forms.Button]::new()
$b.Text='测试按钮813'; $b.Width=200; $b.BackColor=[Drawing.Color]::Lime
$f.Controls.Add($b)
$p=[Windows.Forms.TextBox]::new()
$p.Top=50; $p.UseSystemPasswordChar=$true; $p.AccessibleName='hidden813'; $p.Text='hidden813'
$f.Controls.Add($p)
$cover=[Windows.Forms.Form]::new()
$cover.FormBorderStyle='None'; $cover.StartPosition='Manual'
$cover.BackColor=[Drawing.Color]::Magenta
$cover.TopMost=$true
$timer=[Windows.Forms.Timer]::new()
$timer.Interval=40
$timer.Add_Tick({
    if(!$eventHandle.WaitOne(0)){return}
    switch('SCENARIO'){
      'Covered' {$cover.Bounds=$f.Bounds; $cover.Show()}
      'Recreated' {$f.ShowInTaskbar=$false; $f.ShowInTaskbar=$true}
      default {$f.WindowState='Minimized'}
    }
})
$timer.Start()
$f.Show(); $f.Hide(); [Windows.Forms.Application]::Run($f)
'@
$fixtureScript=$fixtureScript.Replace('EVENT_ID',$key).Replace('SCENARIO',$Scenario)
$fixture=Start-Process powershell.exe -WindowStyle Hidden -ArgumentList '-NoProfile','-STA','-EncodedCommand',([Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($fixtureScript))) -PassThru
function Find-Control($a,$prop,$val){
  $cond=[System.Windows.Automation.PropertyCondition]::new($prop,$val)
  for($i=0;$i -lt 18;$i++){
    $el=$a.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$cond)
    if($el){return $el}
    Start-Sleep -Milliseconds 150
  }
  throw "Missing $val"
}
function Invoke-Button($label){
  $button=Find-Control $root ([System.Windows.Automation.AutomationElement]::NameProperty) $label
  if(!$button.Current.IsEnabled){
    $status=Find-Control $root ([System.Windows.Automation.AutomationElement]::AutomationIdProperty) 'Status'
    throw "Disabled $label - $($status.Current.Name)"
  }
  $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
try {
  Start-Sleep -Seconds 2
  $initial=$fixture.MainWindowHandle; $target=[System.Windows.Automation.AutomationElement]::FromHandle($initial)
  $state=$target.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern)
  if($Scenario -eq 'Minimized'){[void]$signal.Set(); Start-Sleep -Milliseconds 450}
  $info=[Diagnostics.ProcessStartInfo]::new("$PSScriptRoot\AppShot.exe")
  $info.UseShellExecute=$false; $info.RedirectStandardOutput=$true; $info.StandardOutputEncoding=[Text.Encoding]::UTF8
  $proc=[Diagnostics.Process]::Start($info)
  $task=$proc.StandardOutput.ReadToEndAsync()
  Start-Sleep -Seconds 1
  $root=[System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
  $box=Find-Control $root ([System.Windows.Automation.AutomationElement]::AutomationIdProperty) 'Windows'
  $expand=$box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
  $expand.Expand()
  Start-Sleep -Milliseconds 300
  $item=Find-Control $box ([System.Windows.Automation.AutomationElement]::NameProperty) 'powershell  ·  AppShot-Fixture-813'
  $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
  if($expand.Current.ExpandCollapseState -ne 'Collapsed'){$expand.Collapse()}
  Start-Sleep -Milliseconds 300
  if($Scenario -in 'Covered','Recreated','MinimizeAfterSelection'){
    [void]$signal.Set()
    Start-Sleep -Milliseconds 500
  }
  $isMini=$Scenario -in 'Minimized','MinimizeAfterSelection'
  if($isMini -and $state.Current.WindowVisualState -ne 'Minimized'){throw 'fixture was not minimized'}
  if($Scenario -eq 'Recreated'){
    $fixture.Refresh()
    if($fixture.MainWindowHandle -eq $initial){throw 'handle did not change'}
  }
  Invoke-Button '生成预览'
  Start-Sleep -Milliseconds 300
  $preview=Find-Control $root ([System.Windows.Automation.AutomationElement]::AutomationIdProperty) 'Preview'
  for($i=0;$i -lt 100 -and !$preview.Current.IsEnabled;$i++){Start-Sleep -Milliseconds 120}
  Start-Sleep -Milliseconds 450
  if($isMini -and $state.Current.WindowVisualState -ne 'Minimized'){throw 'fixture left open'}
  if($TextOnly){
    $picture=Find-Control $root ([System.Windows.Automation.AutomationElement]::AutomationIdProperty) 'Picture'
    $picture.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
  }
  Invoke-Button '加入草稿'
  if(!$proc.WaitForExit(5000)){throw "picker hung"}
  $result=$task.Result | ConvertFrom-Json
  $result.tree
  if($result.tree -notmatch '测试按钮813' -or $result.tree -match 'hidden813'){throw 'tree mismatch'}
  if($TextOnly){
    if($result.png){throw 'unexpected screenshot'}
    "Text only OK"
    return
  }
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
  $signal.Dispose()
}
