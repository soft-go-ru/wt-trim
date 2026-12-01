# build.ps1
$ErrorActionPreference = 'Stop'

$env:Path = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')

$root = $PSScriptRoot
$framework = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$compiler = Join-Path $framework 'csc.exe'

$buildDir = Join-Path $root 'bin\release'
$distDir = Join-Path $root 'dist'
$desktop = [Environment]::GetFolderPath('DesktopDirectory')

$appExe = Join-Path $buildDir 'WTTrim.exe'
$helperExe = Join-Path $buildDir 'WTTrimVSCode.exe'
$vsixPath = Join-Path $distDir 'wt-trim.vsix'
$setupExe = Join-Path $distDir 'WTTrimSetup.exe'
$desktopExe = Join-Path $desktop 'WTTrimSetup.exe'

New-Item -ItemType Directory -Force $buildDir, $distDir | Out-Null

Write-Host '[1/5] Building WT Trim...' -ForegroundColor Cyan

& $compiler `
  /nologo `
  /target:winexe `
  /platform:x64 `
  /optimize+ `
  "/out:$appExe" `
  "/win32icon:$root\assets\wt-trim-tray.ico" `
  /r:System.Windows.Forms.dll `
  /r:System.Drawing.dll `
  "/r:$framework\WPF\UIAutomationClient.dll" `
  "/r:$framework\WPF\UIAutomationTypes.dll" `
  "/r:$framework\WPF\WindowsBase.dll" `
  "$root\Program.cs"

if ($LASTEXITCODE -ne 0) {
  throw 'Application build failed.'
}

Write-Host '[2/5] Building VS Code extension...' -ForegroundColor Cyan

Push-Location "$root\vscode"

try {
  npx --yes @vscode/vsce package `
    --no-dependencies `
    --allow-missing-repository `
    --skip-license `
    --out $vsixPath

  if ($LASTEXITCODE -ne 0) {
    throw 'VS Code extension build failed.'
  }
}
finally {
  Pop-Location
}

Write-Host '[3/5] Building VS Code helper...' -ForegroundColor Cyan

& $compiler `
  /nologo `
  /target:winexe `
  /platform:x64 `
  /optimize+ `
  "/out:$helperExe" `
  /r:System.Web.Extensions.dll `
  "/resource:$vsixPath,WTTrim.vsix" `
  "$root\installer\VSCodeHelper.cs" `
  "$root\installer\VSCodeIntegration.cs"

if ($LASTEXITCODE -ne 0) {
  throw 'VS Code helper build failed.'
}

Write-Host '[4/5] Building installer...' -ForegroundColor Cyan

& $compiler `
  /nologo `
  /target:winexe `
  /platform:x64 `
  /optimize+ `
  "/out:$setupExe" `
  "/win32icon:$root\assets\wt-trim-tray.ico" `
  /r:System.Windows.Forms.dll `
  /r:Microsoft.CSharp.dll `
  "/win32manifest:$root\installer\app.manifest" `
  "/resource:$root\LICENSE,LICENSE" `
  "/resource:$appExe,WTTrim.exe" `
  "/resource:$helperExe,WTTrimVSCode.exe" `
  "$root\installer\Program.cs" `
  "$root\installer\VSCodeSetup.cs"

if ($LASTEXITCODE -ne 0) {
  throw 'Installer build failed.'
}

Write-Host '[5/5] Copying installer to Desktop...' -ForegroundColor Cyan

Copy-Item $setupExe $desktopExe -Force

$sourceHash = (Get-FileHash $setupExe -Algorithm SHA256).Hash
$desktopHash = (Get-FileHash $desktopExe -Algorithm SHA256).Hash

if ($sourceHash -ne $desktopHash) {
  throw 'Installer checksum mismatch.'
}

Write-Host "`nBuild completed successfully." -ForegroundColor Green

Get-Item $appExe, $helperExe, $vsixPath, $setupExe, $desktopExe |
  Select-Object Name, Length, FullName |
  Format-Table -AutoSize

Write-Host "SHA256: $sourceHash"
Write-Host "Installer: $desktopExe" -ForegroundColor Green
