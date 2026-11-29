param([switch]$NoLaunch, [string]$InstallDirectory, [string]$DesktopDirectory, [string]$StartMenuDirectory)
$ErrorActionPreference = 'Stop'
if (-not $InstallDirectory) { $InstallDirectory = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\DragonFileHelper' }
if (-not $DesktopDirectory) { $DesktopDirectory = [Environment]::GetFolderPath('DesktopDirectory') }
if (-not $StartMenuDirectory) { $StartMenuDirectory = [Environment]::GetFolderPath('Programs') }
$target = Join-Path $InstallDirectory 'DragonFileHelper.exe'
$desktop = Join-Path $DesktopDirectory '小龙文件助手.lnk'
$menu = Join-Path $StartMenuDirectory '小龙文件助手.lnk'
$installDirectory = Split-Path -Parent $target
New-Item -ItemType Directory -Path $installDirectory -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'dist\DragonFileHelper.exe') -Destination $target
$shell = New-Object -ComObject WScript.Shell
foreach ($link in @($desktop, $menu)) {
    $shortcut = $shell.CreateShortcut($link)
    $shortcut.TargetPath = $target
    $shortcut.WorkingDirectory = $installDirectory
    $shortcut.IconLocation = $target + ',0'
    $shortcut.Save()
}
foreach ($path in @($target, $desktop, $menu)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Missing installed file: $path" }
    Write-Output "Verified: $path"
}
$shortcut = $shell.CreateShortcut($desktop)
if ($shortcut.TargetPath -ne $target) { throw 'Desktop shortcut target mismatch.' }
if ((Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'dist\DragonFileHelper.exe')).Hash) { throw 'Installed binary hash mismatch.' }
if (-not $NoLaunch) {
    Start-Process -FilePath $target -WindowStyle Hidden
    Start-Sleep -Seconds 2
    $running = Get-Process -Name DragonFileHelper -ErrorAction Stop
    Write-Output "Running: $($running.Id)"
} else { Write-Output 'Installed. Open the desktop shortcut to start in your normal desktop session.' }
