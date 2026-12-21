param([string]$OutputDirectory = $PSScriptRoot)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$out = [IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($out) | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (!(Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.x C# compiler not found.' }
$sources = @('Core.cs', 'MapPoints.cs', 'MissionCatalog.cs', 'FloorCatalog.cs', 'PickupGuides.cs', 'MapCanvas.cs', 'DesktopStyle.cs', 'BrandMark.cs', 'TaskPicker.cs', 'CompactToolbar.cs', 'ShotCleanup.cs', 'MainForm.cs', 'Program.cs', 'Tests.cs') | ForEach-Object { Join-Path $root $_ }
$flags = @('/nologo','/target:winexe','/platform:anycpu','/optimize+','/codepage:65001','/utf8output','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll')
$bootstrap = Join-Path $out 'FieldAtlas.BrandBuild.exe'
$assets = Join-Path $out 'brand'
& $compiler @flags "/out:$bootstrap" $sources
if ($LASTEXITCODE -ne 0) { throw "Build failed: $LASTEXITCODE" }
$si = New-Object System.Diagnostics.ProcessStartInfo($bootstrap, ('--brand-assets "' + $assets + '"'))
$si.UseShellExecute = $false
$p = [Diagnostics.Process]::Start($si)
try { if (!$p.WaitForExit(10000)) { $p.Kill(); throw 'Brand asset generation timed out' }; if ($p.ExitCode -ne 0) { throw 'Brand asset generation failed' } }
finally { $p.Dispose() }
[IO.File]::Delete($bootstrap)
$brandIcon = Join-Path $assets 'FieldAtlas.ico'
& $compiler @flags "/win32icon:$brandIcon" "/out:$out\TarkovLocator.exe" $sources
if ($LASTEXITCODE -ne 0) { throw "Build failed: $LASTEXITCODE" }
Write-Host "Built: $out\TarkovLocator.exe"
