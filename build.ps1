# build.ps1
$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
$framework = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$compiler = Join-Path $framework 'csc.exe'

$buildDir = Join-Path $root 'bin\release'
$distDir = Join-Path $root 'dist'
$desktop = [Environment]::GetFolderPath('DesktopDirectory')

$appExe = Join-Path $buildDir 'WTTrim.exe'
$setupExe = Join-Path $distDir 'WTTrimSetup.exe'
$desktopExe = Join-Path $desktop 'WTTrimSetup.exe'

New-Item -ItemType Directory -Force $buildDir, $distDir | Out-Null

Write-Host '[1/3] Building WT Trim...' -ForegroundColor Cyan

& $compiler `
  /nologo `
  /target:winexe `
  /platform:x64 `
  /optimize+ `
  "/out:$appExe" `
  /r:System.Windows.Forms.dll `
  /r:System.Drawing.dll `
  "/r:$framework\WPF\UIAutomationClient.dll" `
  "/r:$framework\WPF\UIAutomationTypes.dll" `
  "/r:$framework\WPF\WindowsBase.dll" `
  "$root\Program.cs"

if ($LASTEXITCODE -ne 0) {
  throw 'Application build failed.'
}

Write-Host '[2/3] Building installer...' -ForegroundColor Cyan

& $compiler `
  /nologo `
  /target:winexe `
  /platform:x64 `
  /optimize+ `
  "/out:$setupExe" `
  /r:System.Windows.Forms.dll `
  /r:Microsoft.CSharp.dll `
  "/win32manifest:$root\installer\app.manifest" `
  "/resource:$appExe,WTTrim.exe" `
  "$root\installer\Program.cs"

if ($LASTEXITCODE -ne 0) {
  throw 'Installer build failed.'
}

Write-Host '[3/3] Copying installer to Desktop...' -ForegroundColor Cyan

Copy-Item $setupExe $desktopExe -Force

$sourceHash = (Get-FileHash $setupExe -Algorithm SHA256).Hash
$desktopHash = (Get-FileHash $desktopExe -Algorithm SHA256).Hash

if ($sourceHash -ne $desktopHash) {
  throw 'Installer checksum mismatch.'
}

Write-Host "`nBuild completed successfully." -ForegroundColor Green

Get-Item $appExe, $setupExe, $desktopExe |
  Select-Object Name, Length, FullName |
  Format-Table -AutoSize

Write-Host "SHA256: $sourceHash"
Write-Host "Installer: $desktopExe" -ForegroundColor Green
