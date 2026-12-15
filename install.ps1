$ErrorActionPreference='Stop'
$profileDir=Join-Path $HOME '.dsh\profiles\desktop'
$manifest=Join-Path $profileDir 'package.json'
$lock=Join-Path $profileDir 'pnpm-lock.yaml'
$link=Join-Path $profileDir 'node_modules\@local\dsh-appshot'
$key='@local/dsh-appshot'
$path=$PSScriptRoot.Replace('\','/')
if(!(Test-Path "$PSScriptRoot\AppShot.exe")){ & "$PSScriptRoot\build.ps1" }
$json=Get-Content $manifest -Raw -Encoding UTF8
$pkg=$json | ConvertFrom-Json
$yaml=Get-Content $lock -Raw -Encoding UTF8
if($pkg.dependencies.$key -or (Test-Path $link) -or $yaml.Contains($key)){throw 'Already registered. Check the existing local plugin before reinstalling.'}
if(!$yaml.Contains("    dependencies:") -or !$pkg.dsh.profile.bundles){throw 'Unexpected profile layout'}
$backup=Join-Path $profileDir ('.plugin-manager\backup-appshot-'+(Get-Date -Format yyyyMMdd-HHmmss))
New-Item -ItemType Directory -Path $backup | Out-Null
Copy-Item -LiteralPath $manifest,$lock -Destination $backup
$pkg.dependencies | Add-Member NoteProperty $key "link:$path"
$pkg.dsh.profile.bundles+= $key
$yaml=([regex]'(?m)^    dependencies:').Replace($yaml,"    dependencies:`n      '$key':`n        specifier: link:$path`n        version: link:$path",1)
$utf8=[Text.UTF8Encoding]::new($false)
New-Item -ItemType Junction -Path $link -Target $PSScriptRoot | Out-Null
try {
  [IO.File]::WriteAllText($lock,$yaml,$utf8)
  [IO.File]::WriteAllText($manifest,($pkg | ConvertTo-Json -Depth 80)+"`n",$utf8)
  Push-Location $profileDir
  try {
    node --input-type=module -e "import {apply} from '@local/dsh-appshot'; console.log(typeof apply,import.meta.resolve('@local/dsh-appshot/client'))"
    if($LASTEXITCODE){ throw 'Plugin resolution failed' }
  } finally { Pop-Location }
} catch {
  Copy-Item -LiteralPath "$backup\package.json","$backup\pnpm-lock.yaml" -Destination $profileDir -Force
  if((Get-Item -LiteralPath $link).LinkType -eq 'Junction'){[IO.Directory]::Delete($link)}
  throw
}
"Backup: $backup"
