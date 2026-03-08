$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$publishDir = Join-Path $root "dist\publish\win-x64"
$distDir = Join-Path $root "dist"
$stageDir = Join-Path $distDir "installer-stage"
$setupPath = Join-Path $distDir "FastNoteSetup.exe"
$zipPath = Join-Path $distDir "FastNote-win-x64.zip"
$sedPath = Join-Path $PSScriptRoot "FastNoteSetup.sed"

if (-not (Test-Path $publishDir)) {
    throw "Publish output not found: $publishDir"
}

$publishFiles = Get-ChildItem -Path $publishDir -File | Sort-Object Name
$files = @($publishFiles.Name + @("install.cmd", "install.ps1"))

New-Item -ItemType Directory -Force -Path $distDir | Out-Null
if (Test-Path $stageDir) {
    Remove-Item $stageDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $stageDir | Out-Null

Copy-Item (Join-Path $publishDir "*") -Destination $stageDir -Force
Copy-Item (Join-Path $PSScriptRoot "install.cmd") -Destination (Join-Path $stageDir "install.cmd") -Force
Copy-Item (Join-Path $PSScriptRoot "install.ps1") -Destination (Join-Path $stageDir "install.ps1") -Force

if (Test-Path $zipPath) {
    Remove-Item $zipPath -Force
}
Compress-Archive -Path (Join-Path $publishDir "*") -DestinationPath $zipPath -Force

$stringLines = for ($index = 0; $index -lt $files.Count; $index++) {
    'FILE{0}="{1}"' -f $index, $files[$index]
}
$sourceLines = for ($index = 0; $index -lt $files.Count; $index++) {
    '%FILE{0}%=' -f $index
}

$stringBlock = $stringLines -join [Environment]::NewLine
$sourceBlock = $sourceLines -join [Environment]::NewLine

$sed = @"
[Version]
Class=IEXPRESS
SEDVersion=3
[Options]
PackagePurpose=InstallApp
ShowInstallProgramWindow=0
HideExtractAnimation=0
UseLongFileName=1
InsideCompressed=0
CAB_FixedSize=0
CAB_ResvCodeSigning=0
RebootMode=N
InstallPrompt=
DisplayLicense=
FinishMessage=FastNote has been installed to %LOCALAPPDATA%\Programs\FastNote.
TargetName=$setupPath
FriendlyName=FastNote Setup
AppLaunched=install.cmd
PostInstallCmd=<None>
AdminQuietInstCmd=install.cmd
UserQuietInstCmd=install.cmd
SourceFiles=SourceFiles
[Strings]
$stringBlock
[SourceFiles]
SourceFiles0=$stageDir
[SourceFiles0]
$sourceBlock
"@

Set-Content -Path $sedPath -Value $sed -Encoding ASCII

$iexpress = Join-Path $env:WINDIR "System32\iexpress.exe"
if (-not (Test-Path $iexpress)) {
    throw "IExpress not found: $iexpress"
}

& $iexpress /N $sedPath | Out-Null

if (-not (Test-Path $setupPath)) {
    throw "Installer was not created: $setupPath"
}

Write-Host "Created installer: $setupPath"
Write-Host "Created release zip: $zipPath"
