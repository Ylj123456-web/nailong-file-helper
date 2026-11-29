param([switch]$AnimationOnly)
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$files = @('App.cs', 'ScreenCoordinates.cs', 'DesktopPet.cs', 'DragOrigin.cs', 'FileTarget.cs', 'PetBubble.cs', 'LayeredWindow.cs', 'Targets.cs', 'Dragon.cs', 'Voice.cs', 'Version.cs') | ForEach-Object { Join-Path $PSScriptRoot "src\$_" }
$uiReferences = @('UIAutomationClient', 'UIAutomationTypes', 'WindowsBase') | ForEach-Object { $assembly = Get-ChildItem (Join-Path $env:WINDIR "Microsoft.NET\assembly\GAC_MSIL\$_") -Recurse -Filter "$_.dll" | Select-Object -First 1; "/reference:$($assembly.FullName)" }
$resources = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'assets\reference') -File | ForEach-Object { "/resource:$($_.FullName),reference.$($_.Name)" }
$entry = if ($AnimationOnly) { 'AnimationTiming' } else { 'Smoke' }
$qa = Join-Path $PSScriptRoot ("dist\" + $entry + '.exe')
& $csc /nologo /warn:4 /warnaserror /codepage:65001 /target:exe /reference:System.Web.Extensions.dll "/main:$entry" "/out:$qa" "/win32manifest:$PSScriptRoot\src\app.manifest" $uiReferences $resources $files (Join-Path $PSScriptRoot 'tests\Smoke.cs') (Join-Path $PSScriptRoot 'tests\MotionRecorder.cs') (Join-Path $PSScriptRoot 'tests\OriginalPhotoSurface.cs') (Join-Path $PSScriptRoot 'tests\RealDragDriver.cs') (Join-Path $PSScriptRoot 'tests\AnimationTiming.cs')
if ($LASTEXITCODE -ne 0) { throw 'Smoke compilation failed.' }
& $qa
if ($LASTEXITCODE -ne 0) { throw 'Smoke checks failed.' }
