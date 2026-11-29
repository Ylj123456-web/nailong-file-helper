param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist'))
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$output = (Resolve-Path -LiteralPath $OutputDirectory).Path
$src = Join-Path $PSScriptRoot 'src'
$assets = Join-Path $PSScriptRoot 'assets\reference'
$resources = Get-ChildItem -LiteralPath $assets -File | ForEach-Object { "/resource:$($_.FullName),reference.$($_.Name)" }
if ($resources.Count -lt 16) { throw 'Reference assets are missing. See tools/extract_sprites.py and tools/extract_audio.py.' }
$icon = Join-Path $output 'dragon.ico'
python (Join-Path $src 'make_icon.py') $icon
if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed (requires Pillow).' }
$app = Join-Path $output 'DragonFileHelper.exe'
$setup = Join-Path $output 'DragonFileHelper-Setup.exe'
$files = @('App.cs', 'ScreenCoordinates.cs', 'DesktopPet.cs', 'DragOrigin.cs', 'FileTarget.cs', 'PetBubble.cs', 'LayeredWindow.cs', 'Targets.cs', 'Dragon.cs', 'Voice.cs', 'Version.cs') | ForEach-Object { Join-Path $src $_ }
$uiReferences = @('UIAutomationClient', 'UIAutomationTypes', 'WindowsBase') | ForEach-Object { $assembly = Get-ChildItem (Join-Path $env:WINDIR "Microsoft.NET\assembly\GAC_MSIL\$_") -Recurse -Filter "$_.dll" | Select-Object -First 1; "/reference:$($assembly.FullName)" }
& $csc /nologo /warn:4 /warnaserror /codepage:65001 /target:winexe /optimize+ "/out:$app" "/win32icon:$icon" "/win32manifest:$src\app.manifest" $uiReferences $resources $files
if ($LASTEXITCODE -ne 0) { throw 'Application compilation failed.' }
& $csc /nologo /warn:4 /warnaserror /codepage:65001 /target:winexe /optimize+ "/out:$setup" "/win32icon:$icon" "/resource:$app,app.exe" (Join-Path $src 'Setup.cs') (Join-Path $src 'Version.cs')
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
