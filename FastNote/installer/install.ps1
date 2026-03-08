$ErrorActionPreference = "Stop"

$packageRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$installRoot = Join-Path $env:LOCALAPPDATA "Programs\FastNote"
$startMenuDir = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\FastNote"
$desktopShortcut = Join-Path ([Environment]::GetFolderPath("Desktop")) "FastNote.lnk"
$startMenuShortcut = Join-Path $startMenuDir "FastNote.lnk"
$excludedNames = @(
    "install.ps1",
    "install.cmd",
    "build_installer.ps1",
    "FastNoteSetup.sed"
)

Write-Host "Installing FastNote to $installRoot"

Get-Process FastNote -ErrorAction SilentlyContinue | Stop-Process -Force

New-Item -ItemType Directory -Force -Path $installRoot | Out-Null
New-Item -ItemType Directory -Force -Path $startMenuDir | Out-Null

Get-ChildItem -Path $packageRoot -Force | Where-Object { $excludedNames -notcontains $_.Name } | ForEach-Object {
    $destination = Join-Path $installRoot $_.Name
    if ($_.PSIsContainer) {
        if (Test-Path $destination) {
            Remove-Item $destination -Recurse -Force
        }
        Copy-Item $_.FullName -Destination $destination -Recurse -Force
    }
    else {
        Copy-Item $_.FullName -Destination $destination -Force
    }
}

$shell = New-Object -ComObject WScript.Shell

$desktop = $shell.CreateShortcut($desktopShortcut)
$desktop.TargetPath = Join-Path $installRoot "FastNote.exe"
$desktop.WorkingDirectory = $installRoot
$desktop.IconLocation = Join-Path $installRoot "FastNote.exe"
$desktop.Save()

$startMenu = $shell.CreateShortcut($startMenuShortcut)
$startMenu.TargetPath = Join-Path $installRoot "FastNote.exe"
$startMenu.WorkingDirectory = $installRoot
$startMenu.IconLocation = Join-Path $installRoot "FastNote.exe"
$startMenu.Save()

Write-Host "FastNote installation completed."
